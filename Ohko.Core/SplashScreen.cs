using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Ohko.Core;

/// <summary>
/// Title splash shown at launch: the "OH, KO" wordmark on the logo set's background, laid out like
/// the iOS launch screen (60% of the width, centered at 35% height) so the hand-over is seamless.
/// Waits for a tap, then fades out to reveal the arena.
/// </summary>
public class SplashScreen(Logo logo)
{
    private static readonly TimeSpan PromptDelay = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan FadeOutDuration = TimeSpan.FromMilliseconds(400);

    private readonly TapInput _tap = new();
    private TimeSpan _time;
    private TimeSpan? _fadeStartedAt;

    /// <summary>True while the splash covers the game (including while it fades out).</summary>
    public bool IsActive { get; private set; } = true;

    /// <summary>True while the splash still blocks the game from running.</summary>
    public bool IsBlocking => IsActive && _fadeStartedAt is null;

    public void Show()
    {
        IsActive = true;
        _time = TimeSpan.Zero;
        _fadeStartedAt = null;
        _tap.Arm();
    }

    public void Update(GameTime gameTime)
    {
        if (!IsActive)
        {
            return;
        }

        _time += gameTime.ElapsedGameTime;

        if (_fadeStartedAt is null)
        {
            if (_tap.Update() && _time >= PromptDelay)
            {
                _fadeStartedAt = _time;
                _tap.Disarm();
            }
        }
        else if (_time - _fadeStartedAt.Value >= FadeOutDuration)
        {
            IsActive = false;
        }
    }

    public void Draw(SpriteBatch spriteBatch, Texture2D pixel, Viewport viewport)
    {
        if (!IsActive)
        {
            return;
        }

        var alpha = _fadeStartedAt is { } fadeStart
            ? 1f - (float)Math.Min(1.0, (_time - fadeStart) / FadeOutDuration)
            : 1f;

        spriteBatch.Draw(pixel, viewport.Bounds, Logo.Background * alpha);

        var center = new Vector2(viewport.Width / 2f, viewport.Height * 0.35f);
        var scale = logo.ScaleToFit(viewport.Width * 0.6f);
        logo.DrawCentered(spriteBatch, center, scale, alpha);

        if (_fadeStartedAt is null && _time >= PromptDelay)
        {
            var unit = viewport.Width / 100f;
            var promptScale = Math.Max(1, (int)Math.Round(unit * 0.55f));
            var blinkOn = (int)((_time - PromptDelay).TotalMilliseconds / 500) % 2 == 0;
            if (blinkOn)
            {
                var y = center.Y + logo.Size(scale).Y / 2f + promptScale * 14;
                PixelFont.DrawCentered(spriteBatch, pixel, "TAP TO START", center.X, y, promptScale, Color.White);
            }
        }
    }
}
