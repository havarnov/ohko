using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;

namespace Ohko.Core;

/// <summary>
/// Drives the end of a round: a short freeze with a big "K.O." when someone goes down,
/// then the KO'd fighter's fall plays out, then a finish screen that waits for a tap to restart.
/// </summary>
public class KoScreen(Hero player, Hero opponent)
{
    public enum MatchPhase
    {
        Fighting,
        KnockOut,
        Finished,
    }

    private static readonly TimeSpan FreezeDuration = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan KnockOutDuration = TimeSpan.FromMilliseconds(2000);

    private TimeSpan _phaseTime = TimeSpan.Zero;
    private bool _pressSeen;
    private bool _mouseWasPressed;
    private bool _keyWasPressed;

    /// <summary>Keys that also "tap to play again" on desktop: Enter, Space, or the pad's center key.</summary>
    private static readonly Keys[] RestartKeys = [Keys.Enter, Keys.Space, Keys.NumPad5, Keys.S];

    public MatchPhase Phase { get; private set; } = MatchPhase.Fighting;

    /// <summary>True while the game world is frozen (hit-stop right after the KO).</summary>
    public bool IsFrozen => Phase == MatchPhase.KnockOut && _phaseTime < FreezeDuration;

    /// <summary>True for one update once the player has tapped to play again.</summary>
    public bool RestartRequested { get; private set; }

    public void Reset()
    {
        Phase = MatchPhase.Fighting;
        _phaseTime = TimeSpan.Zero;
        _pressSeen = false;
        RestartRequested = false;
    }

    public void Update(GameTime gameTime)
    {
        RestartRequested = false;

        if (Phase == MatchPhase.Fighting && (player.IsKnockedOut || opponent.IsKnockedOut))
        {
            Phase = MatchPhase.KnockOut;
            _phaseTime = TimeSpan.Zero;
        }

        if (Phase == MatchPhase.Fighting)
        {
            _mouseWasPressed = Mouse.GetState().LeftButton == ButtonState.Pressed;
            _keyWasPressed = IsRestartKeyDown();
            return;
        }

        _phaseTime += gameTime.ElapsedGameTime;

        if (Phase == MatchPhase.KnockOut && _phaseTime >= KnockOutDuration)
        {
            Phase = MatchPhase.Finished;
            _phaseTime = TimeSpan.Zero;
            _pressSeen = false;
        }

        UpdateInput();
    }

    private void UpdateInput()
    {
        var mousePressed = Mouse.GetState().LeftButton == ButtonState.Pressed;
        var touches = TouchPanel.GetState();
        var touchPressed = touches.Any(t => t.State is TouchLocationState.Pressed or TouchLocationState.Moved);
        var touchReleased = touches.Any(t => t.State == TouchLocationState.Released);
        var mouseReleased = _mouseWasPressed && !mousePressed;
        _mouseWasPressed = mousePressed;
        var keyPressed = IsRestartKeyDown();
        var keyReleased = _keyWasPressed && !keyPressed;
        _keyWasPressed = keyPressed;

        if (Phase != MatchPhase.Finished)
        {
            return;
        }

        // Only react to a press that started on the finish screen, so a swipe that was
        // in progress when the KO landed doesn't skip it.
        if ((mousePressed && !mouseReleased) || touchPressed || keyPressed)
        {
            _pressSeen = true;
        }
        else if (_pressSeen && (mouseReleased || touchReleased || keyReleased))
        {
            RestartRequested = true;
        }
    }

    private static bool IsRestartKeyDown()
    {
        var keyboard = Keyboard.GetState();
        return RestartKeys.Any(keyboard.IsKeyDown);
    }

    public void Draw(SpriteBatch spriteBatch, Texture2D pixel, Viewport viewport)
    {
        if (Phase == MatchPhase.Fighting)
        {
            return;
        }

        var unit = viewport.Width / 100f;
        var centerX = viewport.Width / 2f;
        var centerY = viewport.Height * 0.3f;

        if (Phase == MatchPhase.KnockOut)
        {
            // "K.O." pops in large and settles to its final size.
            var t = (float)Math.Min(1.0, _phaseTime.TotalMilliseconds / 150.0);
            var scale = Math.Max(2, (int)Math.Round(unit * MathHelper.Lerp(3.2f, 2.2f, t)));
            if (IsFrozen)
            {
                spriteBatch.Draw(pixel, viewport.Bounds, Color.White * (0.25f * (1f - t)));
            }

            var height = PixelFont.GlyphHeight * scale;
            PixelFont.DrawCentered(spriteBatch, pixel, "K.O.", centerX, centerY - height / 2f, scale, new Color(239, 68, 68));
            return;
        }

        // Finished: dim everything, show the result and a prompt to play again.
        var fadeIn = (float)Math.Min(1.0, _phaseTime.TotalMilliseconds / 250.0);
        spriteBatch.Draw(pixel, viewport.Bounds, Color.Black * (0.65f * fadeIn));

        var (title, color) = (player.IsKnockedOut, opponent.IsKnockedOut) switch
        {
            (true, true) => ("DRAW", Color.White),
            (false, true) => ("YOU WIN!", new Color(250, 204, 21)),
            _ => ("YOU LOSE", new Color(239, 68, 68)),
        };

        var titleScale = Math.Max(2, (int)Math.Round(unit * 1.2f));
        var promptScale = Math.Max(1, (int)Math.Round(unit * 0.55f));

        PixelFont.DrawCentered(spriteBatch, pixel, "K.O.", centerX, centerY - titleScale * 12, titleScale, Color.White * 0.5f * fadeIn);
        PixelFont.DrawCentered(spriteBatch, pixel, title, centerX, centerY, titleScale, color * fadeIn);

        var winner = player.IsKnockedOut ? opponent : player;
        var healthLeft = $"{winner.Health}/{winner.MaxHealth} HP LEFT";
        if (!(player.IsKnockedOut && opponent.IsKnockedOut))
        {
            PixelFont.DrawCentered(spriteBatch, pixel, healthLeft, centerX, centerY + titleScale * 10, promptScale, Color.White * 0.8f * fadeIn);
        }

        // Blink the prompt once the screen has faded in.
        var blinkOn = (int)(_phaseTime.TotalMilliseconds / 500) % 2 == 0;
        if (fadeIn >= 1f && blinkOn)
        {
            PixelFont.DrawCentered(spriteBatch, pixel, "TAP TO PLAY AGAIN", centerX, centerY + titleScale * 16, promptScale, Color.White);
        }
    }
}
