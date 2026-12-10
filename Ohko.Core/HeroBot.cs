using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Ohko.Core;

/// <summary>
/// Tuning for <see cref="HeroBot"/>. The defaults are a fair, beatable opponent;
/// difficulty levels can be added as more instances later.
/// </summary>
public sealed record BotSettings
{
    /// <summary>Delay before the bot "sees" what the opponent started doing.</summary>
    public TimeSpan MinReactionTime { get; init; } = TimeSpan.FromMilliseconds(200);
    public TimeSpan MaxReactionTime { get; init; } = TimeSpan.FromMilliseconds(380);

    /// <summary>How often the bot considers a proactive action in neutral.</summary>
    public TimeSpan MinThinkInterval { get; init; } = TimeSpan.FromMilliseconds(450);
    public TimeSpan MaxThinkInterval { get; init; } = TimeSpan.FromMilliseconds(900);

    /// <summary>Breather after its own move ends before doing anything else.</summary>
    public TimeSpan MinPauseAfterMove { get; init; } = TimeSpan.FromMilliseconds(150);
    public TimeSpan MaxPauseAfterMove { get; init; } = TimeSpan.FromMilliseconds(450);

    /// <summary>Chance to respond to an incoming attack that would connect.</summary>
    public float DefendChance { get; init; } = 0.5f;

    /// <summary>Chance to punish the opponent while they are stuck in recovery or hit stun.</summary>
    public float PunishChance { get; init; } = 0.6f;

    /// <summary>Chance to attack when an attack would connect in neutral.</summary>
    public float Aggression { get; init; } = 0.5f;

    /// <summary>Chance to close the distance when out of reach.</summary>
    public float ApproachChance { get; init; } = 0.45f;

    /// <summary>Chance to do something random instead of the sensible thing.</summary>
    public float MistakeChance { get; init; } = 0.1f;

    public static BotSettings Normal { get; } = new();
}

/// <summary>
/// Computer opponent. It knows nothing about specific heroes: it reads the
/// <see cref="MoveInfo"/> of its own hero and of the opponent (reach, startup, recovery,
/// travel), so a new persona's moves are used, and defended against, automatically.
///
/// Priorities each update, once its hero can act:
///   1. Defend: an opponent attack it has noticed would connect before it lands.
///   2. Punish: the opponent is stuck in recovery / hit stun and an attack would land.
///   3. Neutral (every think interval): attack if in range, approach if too far,
///      back off if too close, or wait.
/// </summary>
public class HeroBot(Hero hero, BotSettings? settings = null) : IEntity
{
    private readonly BotSettings _settings = settings ?? BotSettings.Normal;
    private readonly Random _random = new();

    private TimeSpan _now;
    private TimeSpan _nextThinkAt;
    private TimeSpan? _actionableSince;
    private TimeSpan _pauseAfterMove;

    // What the bot has noticed about the opponent's current state.
    private (int MoveCount, bool HitStun, bool Idle)? _opponentPhase;
    private TimeSpan _perceivedAt;
    private bool _willDefend;
    private bool _willPunish;
    private bool _respondedToPhase;

    private Hero Opponent => hero.Face;

    public void Reset()
    {
        _now = TimeSpan.Zero;
        _actionableSince = null;
        _pauseAfterMove = TimeSpan.Zero;
        _nextThinkAt = RandomBetween(_settings.MinThinkInterval, _settings.MaxThinkInterval);
        _opponentPhase = null;
        _respondedToPhase = true;
    }

    public void Update(GameTime gameTime)
    {
        _now += gameTime.ElapsedGameTime;

        if (hero.IsKnockedOut || Opponent.IsKnockedOut)
        {
            return;
        }

        TrackOpponent();

        if (!hero.CanAct)
        {
            _actionableSince = null;
            return;
        }

        _actionableSince ??= _now;
        if (_now - _actionableSince.Value < _pauseAfterMove)
        {
            return;
        }

        var distance = Math.Abs(Opponent.Position.X - hero.Position.X);

        if (TryDefend(distance) || TryPunish(distance))
        {
            return;
        }

        if (_now >= _nextThinkAt)
        {
            _nextThinkAt = _now + RandomBetween(_settings.MinThinkInterval, _settings.MaxThinkInterval);
            Neutral(distance);
        }
    }

    /// <summary>
    /// Notices when the opponent starts something new (a move, getting hit, going idle) and
    /// decides up front whether it will react to it, so reactions are delayed and imperfect.
    /// </summary>
    private void TrackOpponent()
    {
        var phase = (Opponent.MoveCount, Opponent.IsInHitStun, Opponent.IsIdle);
        if (phase == _opponentPhase)
        {
            return;
        }

        _opponentPhase = phase;
        _perceivedAt = _now + RandomBetween(_settings.MinReactionTime, _settings.MaxReactionTime);
        _willDefend = Roll(_settings.DefendChance);
        _willPunish = Roll(_settings.PunishChance);
        _respondedToPhase = false;
    }

    private bool HasNoticed => _now >= _perceivedAt && !_respondedToPhase;

    private bool TryDefend(float distance)
    {
        if (Opponent.CurrentMove is not { Kind: MoveKind.Attack } threat || !_willDefend || !HasNoticed)
        {
            return false;
        }

        var timeToHit = threat.Startup - Opponent.MoveElapsed;
        if (timeToHit <= TimeSpan.Zero || !threat.CanHitAt(distance, hero.HurtExtent))
        {
            // Too late, or it will whiff anyway: stay put and look for the punish instead.
            return false;
        }

        _respondedToPhase = true;

        var counters = hero.Moves
            .Where(m => m.Kind == MoveKind.Attack
                        && m.Startup < timeToHit
                        && m.CanHitAt(distance, Opponent.HurtExtent))
            .ToList();

        // Backing off only helps if it takes us out of the attack's reach.
        var escapes = hero.Moves
            .Where(m => m.Kind == MoveKind.Evade
                        || (m.Kind == MoveKind.Retreat && !threat.CanHitAt(distance - m.Displacement, hero.HurtExtent)))
            .ToList();

        if (counters.Count > 0 && (escapes.Count == 0 || Roll(0.4f)))
        {
            Perform(counters.MaxBy(m => m.Damage)!);
            return true;
        }

        if (escapes.Count > 0)
        {
            // Prefer stepping back (keeps us close enough to punish) over evading.
            Perform(escapes.FirstOrDefault(m => m.Kind == MoveKind.Retreat) ?? escapes[0]);
            return true;
        }

        return false;
    }

    private bool TryPunish(float distance)
    {
        var opponentIsStuck =
            Opponent.IsInHitStun
            || (Opponent.CurrentMove is { } move
                && (move.Kind != MoveKind.Attack || Opponent.MoveElapsed >= move.ActiveEnd));

        if (!opponentIsStuck || !_willPunish || !HasNoticed)
        {
            return false;
        }

        // The opponent can only be hit once they're vulnerable again, so the attack should land
        // just after they recover: before they get a chance to do anything.
        var window = Opponent.TimeUntilActionable;
        var punishes = hero.Moves
            .Where(m => m.Kind == MoveKind.Attack
                        && m.CanHitAt(distance, Opponent.HurtExtent)
                        && (m.Startup >= window || Opponent.IsVulnerable)
                        && m.Startup - window < TimeSpan.FromMilliseconds(300))
            .ToList();

        if (punishes.Count == 0)
        {
            // Nothing lands yet; keep waiting while they're still stuck.
            return false;
        }

        _respondedToPhase = true;
        Perform(punishes.MaxBy(m => m.Damage)!);
        return true;
    }

    private void Neutral(float distance)
    {
        if (hero.Moves.Count == 0)
        {
            return;
        }

        if (Roll(_settings.MistakeChance))
        {
            Perform(hero.Moves[_random.Next(hero.Moves.Count)]);
            return;
        }

        var attacks = hero.Moves.Where(m => m.Kind == MoveKind.Attack).ToList();
        var inRange = attacks.Where(m => m.CanHitAt(distance, Opponent.HurtExtent)).ToList();

        if (inRange.Count > 0)
        {
            // Attacking an opponent who is busy mostly whiffs; only commit when they're open.
            if (Opponent.IsIdle && Roll(_settings.Aggression))
            {
                Perform(PickWeighted(inRange, m => m.Damage / Math.Max(0.1, m.Duration.TotalSeconds)));
            }

            return;
        }

        var farthestReach = attacks.Count == 0 ? 0f : attacks.Max(m => m.ReachMax + Opponent.HurtExtent.Max);
        if (distance >= farthestReach)
        {
            // Too far: use whatever carries us forward, preferring moves that end up in range.
            var approaches = hero.Moves.Where(m => m.Displacement > 1f).ToList();
            if (approaches.Count > 0 && Roll(_settings.ApproachChance))
            {
                Perform(approaches.MinBy(m => Math.Abs(distance - m.Displacement - farthestReach * 0.8f))!);
            }

            return;
        }

        // Too close for any attack: make some room now and then.
        var retreats = hero.Moves.Where(m => m.Kind == MoveKind.Retreat).ToList();
        if (retreats.Count > 0 && Roll(0.5f))
        {
            Perform(retreats[_random.Next(retreats.Count)]);
        }
    }

    private void Perform(MoveInfo move)
    {
        hero.AddCombo(move.Buttons.ToList());
        _actionableSince = null;
        _pauseAfterMove = RandomBetween(_settings.MinPauseAfterMove, _settings.MaxPauseAfterMove);
    }

    private MoveInfo PickWeighted(IReadOnlyList<MoveInfo> moves, Func<MoveInfo, double> weight)
    {
        var weights = moves.Select(m => Math.Max(0.01, weight(m))).ToList();
        var pick = _random.NextDouble() * weights.Sum();
        for (var i = 0; i < moves.Count; i++)
        {
            pick -= weights[i];
            if (pick <= 0)
            {
                return moves[i];
            }
        }

        return moves[^1];
    }

    private bool Roll(float chance) => _random.NextDouble() < chance;

    private TimeSpan RandomBetween(TimeSpan min, TimeSpan max) =>
        min + (max - min) * _random.NextDouble();
}
