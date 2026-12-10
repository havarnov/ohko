using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace Ohko.Core;

/// <summary>
/// The "OH, KO" wordmark (Content/ohko-wordmark.png, the 1x pixel source from the logo set).
/// Drawn at whole-number scales with point sampling so it stays crisp.
/// </summary>
public class Logo
{
    /// <summary>Background color of the logo set (LaunchBackground in the iOS asset catalog).</summary>
    public static readonly Color Background = new(0x16, 0x0C, 0x30);

    public Texture2D Wordmark { get; private set; } = null!;

    public void LoadContent(ContentManager content)
    {
        Wordmark = content.Load<Texture2D>("ohko-wordmark");
    }

    /// <summary>Largest whole-number scale at which the wordmark fits in <paramref name="width"/> pixels.</summary>
    public int ScaleToFit(float width) => Math.Max(1, (int)(width / Wordmark.Width));

    public Vector2 Size(int scale) => new(Wordmark.Width * scale, Wordmark.Height * scale);

    public void DrawCentered(SpriteBatch spriteBatch, Vector2 center, int scale, float alpha = 1f)
    {
        var size = Size(scale);
        var topLeft = new Vector2(MathF.Round(center.X - size.X / 2f), MathF.Round(center.Y - size.Y / 2f));
        spriteBatch.Draw(Wordmark, new Rectangle(topLeft.ToPoint(), size.ToPoint()), Color.White * alpha);
    }
}
