using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Ohko.Core;

/// <summary>
/// Screen-space health bars for both fighters. The player's bar is on the left and
/// drains toward the left edge; the opponent's mirrors it on the right.
/// A lighter "damage trail" lingers behind the fill and catches up after a short delay.
/// </summary>
public class Hud(Hero player, Hero opponent)
{
    private static readonly Color FrameColor = new(20, 20, 28);
    private static readonly Color EmptyColor = new(70, 20, 24);
    private static readonly Color TrailColor = new(255, 236, 200);
    private static readonly Color HighColor = new(250, 204, 21);
    private static readonly Color LowColor = new(239, 68, 68);

    private static readonly TimeSpan TrailDelay = TimeSpan.FromMilliseconds(400);
    private const float TrailSpeed = 0.6f; // fraction of the bar per second

    private readonly HealthBarState _playerBar = new();
    private readonly HealthBarState _opponentBar = new();

    public Texture2D Pixel { get; private set; } = null!;

    public void LoadContent(GraphicsDevice graphicsDevice)
    {
        Pixel = new Texture2D(graphicsDevice, 1, 1);
        Pixel.SetData([Color.White]);
    }

    public void Reset()
    {
        _playerBar.Reset();
        _opponentBar.Reset();
    }

    public void Update(GameTime gameTime)
    {
        _playerBar.Update(gameTime, Fraction(player));
        _opponentBar.Update(gameTime, Fraction(opponent));
    }

    public void Draw(SpriteBatch spriteBatch, Viewport viewport)
    {
        var unit = viewport.Width / 100f;
        var margin = (int)(4 * unit);
        var barWidth = (int)(40 * unit);
        var barHeight = Math.Max(6, (int)(4 * unit));
        var border = Math.Max(2, (int)(unit * 0.6f));
        var labelScale = Math.Max(1, (int)Math.Round(unit * 0.5f));

        var playerRect = new Rectangle(margin, margin, barWidth, barHeight);
        var opponentRect = new Rectangle(viewport.Width - margin - barWidth, margin, barWidth, barHeight);

        DrawBar(spriteBatch, playerRect, border, Fraction(player), _playerBar.Trail, anchorRight: false);
        DrawBar(spriteBatch, opponentRect, border, Fraction(opponent), _opponentBar.Trail, anchorRight: true);

        var labelY = playerRect.Bottom + border + labelScale * 2;
        PixelFont.Draw(spriteBatch, Pixel, "YOU", new Vector2(playerRect.Left, labelY), labelScale, Color.White);

        var cpuLabel = "CPU";
        var cpuSize = PixelFont.Measure(cpuLabel, labelScale);
        PixelFont.Draw(spriteBatch, Pixel, cpuLabel, new Vector2(opponentRect.Right - cpuSize.X, labelY), labelScale, Color.White);
    }

    private void DrawBar(SpriteBatch spriteBatch, Rectangle rect, int border, float fraction, float trail, bool anchorRight)
    {
        spriteBatch.Draw(Pixel, new Rectangle(rect.X - border, rect.Y - border, rect.Width + border * 2, rect.Height + border * 2), FrameColor);
        spriteBatch.Draw(Pixel, rect, EmptyColor);

        spriteBatch.Draw(Pixel, Part(rect, trail, anchorRight), TrailColor);

        var fillColor = Color.Lerp(LowColor, HighColor, MathHelper.Clamp((fraction - 0.2f) / 0.5f, 0f, 1f));
        spriteBatch.Draw(Pixel, Part(rect, fraction, anchorRight), fillColor);

        // Subtle highlight along the top of the fill.
        var fill = Part(rect, fraction, anchorRight);
        spriteBatch.Draw(Pixel, new Rectangle(fill.X, fill.Y, fill.Width, Math.Max(1, rect.Height / 4)), Color.White * 0.25f);
    }

    private static Rectangle Part(Rectangle rect, float fraction, bool anchorRight)
    {
        var width = (int)Math.Round(rect.Width * MathHelper.Clamp(fraction, 0f, 1f));
        var x = anchorRight ? rect.Right - width : rect.Left;
        return new Rectangle(x, rect.Y, width, rect.Height);
    }

    private static float Fraction(Hero hero) => hero.MaxHealth <= 0 ? 0f : hero.Health / (float)hero.MaxHealth;

    private class HealthBarState
    {
        private float _lastFraction = 1f;
        private TimeSpan _sinceDamage = TimeSpan.Zero;

        public float Trail { get; private set; } = 1f;

        public void Reset()
        {
            _lastFraction = 1f;
            Trail = 1f;
            _sinceDamage = TimeSpan.Zero;
        }

        public void Update(GameTime gameTime, float fraction)
        {
            if (fraction < _lastFraction)
            {
                _sinceDamage = TimeSpan.Zero;
            }

            _lastFraction = fraction;
            _sinceDamage += gameTime.ElapsedGameTime;

            if (Trail < fraction)
            {
                Trail = fraction;
            }
            else if (_sinceDamage >= TrailDelay)
            {
                Trail = Math.Max(fraction, Trail - TrailSpeed * (float)gameTime.ElapsedGameTime.TotalSeconds);
            }
        }
    }
}
