using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Ohko.Core;

public enum MoveKind
{
    /// <summary>Has at least one hit box.</summary>
    Attack,

    /// <summary>No hit box and moves the hero backwards.</summary>
    Retreat,

    /// <summary>No hit box; used to get out of the way (e.g. a dodge).</summary>
    Evade,
}

/// <summary>
/// What a move (a combo and the animation chain it triggers) does, derived from the
/// hero's frame data: timing from Aseprite frame durations, reach from hit boxes, and
/// travel from move effects. Lets the AI reason about any hero without hardcoding moves.
/// All horizontal values are in pixels relative to the hero's position, facing right
/// (positive is "forward").
/// </summary>
public sealed record MoveInfo
{
    public required string Name { get; init; }
    public required List<ControlPad.ButtonPosition> Buttons { get; init; }
    public required IReadOnlyList<string> Animations { get; init; }
    public required MoveKind Kind { get; init; }
    public required int Damage { get; init; }

    /// <summary>Time from start until the first hit box frame. Zero for non-attacks.</summary>
    public required TimeSpan Startup { get; init; }

    /// <summary>Time from start until the last hit box frame ends. Zero for non-attacks.</summary>
    public required TimeSpan ActiveEnd { get; init; }

    /// <summary>Total time until the hero is back in idle.</summary>
    public required TimeSpan Duration { get; init; }

    /// <summary>Nearest forward extent of any hit box, including travel up to that frame.</summary>
    public required float ReachMin { get; init; }

    /// <summary>Farthest forward extent of any hit box, including travel up to that frame.</summary>
    public required float ReachMax { get; init; }

    /// <summary>Net horizontal travel over the whole move (negative is backwards).</summary>
    public required float Displacement { get; init; }

    public TimeSpan Recovery => Duration - ActiveEnd;

    /// <summary>
    /// Whether the move's hit boxes can reach a target at <paramref name="distance"/> (center to
    /// center) whose hurt box spans <paramref name="targetHurt"/> (relative to its own position,
    /// facing right). Assumes the target faces the attacker.
    /// </summary>
    public bool CanHitAt(float distance, (float Min, float Max) targetHurt)
    {
        if (Kind != MoveKind.Attack)
        {
            return false;
        }

        // A target facing the attacker has its hurt box mirrored: it spans
        // [distance - Max, distance - Min] along the attacker's forward axis.
        return distance - targetHurt.Max < ReachMax
               && distance - targetHurt.Min > ReachMin;
    }

    /// <summary>Pixels per second per unit of move effect speed (matches Hero.Update).</summary>
    internal const float MoveSpeedScale = 0.7f * 50f;

    internal static MoveInfo Analyze(
        ComboConfig combo,
        IReadOnlyDictionary<string, Animation> animations,
        Func<string, string?> continuation,
        Func<string, int> damage)
    {
        var chain = new List<string>();
        for (string? name = combo.AnimationName; name is not null && !chain.Contains(name); name = continuation(name))
        {
            chain.Add(name);
        }

        var time = TimeSpan.Zero;
        var travel = 0f;
        TimeSpan? startup = null;
        var activeEnd = TimeSpan.Zero;
        var reachMin = float.MaxValue;
        var reachMax = float.MinValue;
        var maxDamage = 0;

        foreach (var name in chain)
        {
            var animation = animations[name];
            var halfWidth = (float)Math.Ceiling(animation.FrameSize.X / 2f);

            foreach (var (frameIndex, duration) in animation.Frames)
            {
                var configs = animation.FrameConfigs.GetValueOrDefault(frameIndex) ?? [];

                var hitBoxes = configs.OfType<HitBoxConfig>().ToList();
                if (hitBoxes.Count > 0)
                {
                    startup ??= time;
                    activeEnd = time + duration;
                    maxDamage = Math.Max(maxDamage, damage(name));

                    foreach (var hitBox in hitBoxes)
                    {
                        reachMin = Math.Min(reachMin, hitBox.Rectangle.Left - halfWidth + travel);
                        reachMax = Math.Max(reachMax, hitBox.Rectangle.Right - halfWidth + travel);
                    }
                }

                foreach (var moveEffect in configs.OfType<MoveEffectConfig>())
                {
                    var direction = moveEffect.Vector;
                    if (direction != Vector2.Zero)
                    {
                        direction.Normalize();
                    }

                    travel += direction.X * moveEffect.Speed * MoveSpeedScale * (float)duration.TotalSeconds;
                }

                time += duration;
            }
        }

        var isAttack = startup is not null;
        return new MoveInfo
        {
            Name = combo.AnimationName,
            Buttons = combo.Buttons,
            Animations = chain,
            Kind = isAttack ? MoveKind.Attack : travel < -1f ? MoveKind.Retreat : MoveKind.Evade,
            Damage = maxDamage,
            Startup = startup ?? TimeSpan.Zero,
            ActiveEnd = activeEnd,
            Duration = time,
            ReachMin = isAttack ? reachMin : 0f,
            ReachMax = isAttack ? reachMax : 0f,
            Displacement = travel,
        };
    }
}
