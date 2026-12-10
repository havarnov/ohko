using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Ohko.Core;

/// <summary>
/// Tiny built-in 5x7 bitmap font drawn with a 1x1 pixel texture, so UI text
/// doesn't depend on a SpriteFont in the content pipeline.
/// </summary>
public static class PixelFont
{
    public const int GlyphWidth = 5;
    public const int GlyphHeight = 7;
    private const int Spacing = 1;

    private static readonly Dictionary<char, string[]> Glyphs = new()
    {
        ['A'] = ["01110", "10001", "10001", "11111", "10001", "10001", "10001"],
        ['B'] = ["11110", "10001", "10001", "11110", "10001", "10001", "11110"],
        ['C'] = ["01110", "10001", "10000", "10000", "10000", "10001", "01110"],
        ['D'] = ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
        ['E'] = ["11111", "10000", "10000", "11110", "10000", "10000", "11111"],
        ['F'] = ["11111", "10000", "10000", "11110", "10000", "10000", "10000"],
        ['G'] = ["01110", "10001", "10000", "10111", "10001", "10001", "01111"],
        ['H'] = ["10001", "10001", "10001", "11111", "10001", "10001", "10001"],
        ['I'] = ["01110", "00100", "00100", "00100", "00100", "00100", "01110"],
        ['J'] = ["00111", "00010", "00010", "00010", "00010", "10010", "01100"],
        ['K'] = ["10001", "10010", "10100", "11000", "10100", "10010", "10001"],
        ['L'] = ["10000", "10000", "10000", "10000", "10000", "10000", "11111"],
        ['M'] = ["10001", "11011", "10101", "10101", "10001", "10001", "10001"],
        ['N'] = ["10001", "10001", "11001", "10101", "10011", "10001", "10001"],
        ['O'] = ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
        ['P'] = ["11110", "10001", "10001", "11110", "10000", "10000", "10000"],
        ['Q'] = ["01110", "10001", "10001", "10001", "10101", "10010", "01101"],
        ['R'] = ["11110", "10001", "10001", "11110", "10100", "10010", "10001"],
        ['S'] = ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
        ['T'] = ["11111", "00100", "00100", "00100", "00100", "00100", "00100"],
        ['U'] = ["10001", "10001", "10001", "10001", "10001", "10001", "01110"],
        ['V'] = ["10001", "10001", "10001", "10001", "10001", "01010", "00100"],
        ['W'] = ["10001", "10001", "10001", "10101", "10101", "10101", "01010"],
        ['X'] = ["10001", "10001", "01010", "00100", "01010", "10001", "10001"],
        ['Y'] = ["10001", "10001", "01010", "00100", "00100", "00100", "00100"],
        ['Z'] = ["11111", "00001", "00010", "00100", "01000", "10000", "11111"],
        ['0'] = ["01110", "10001", "10011", "10101", "11001", "10001", "01110"],
        ['1'] = ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
        ['2'] = ["01110", "10001", "00001", "00010", "00100", "01000", "11111"],
        ['3'] = ["11111", "00010", "00100", "00010", "00001", "10001", "01110"],
        ['4'] = ["00010", "00110", "01010", "10010", "11111", "00010", "00010"],
        ['5'] = ["11111", "10000", "11110", "00001", "00001", "10001", "01110"],
        ['6'] = ["00110", "01000", "10000", "11110", "10001", "10001", "01110"],
        ['7'] = ["11111", "00001", "00010", "00100", "01000", "01000", "01000"],
        ['8'] = ["01110", "10001", "10001", "01110", "10001", "10001", "01110"],
        ['9'] = ["01110", "10001", "10001", "01111", "00001", "00010", "01100"],
        ['.'] = ["00000", "00000", "00000", "00000", "00000", "01100", "01100"],
        ['!'] = ["00100", "00100", "00100", "00100", "00100", "00000", "00100"],
        ['-'] = ["00000", "00000", "00000", "11111", "00000", "00000", "00000"],
        ['/'] = ["00001", "00001", "00010", "00100", "01000", "10000", "10000"],
        [' '] = ["00000", "00000", "00000", "00000", "00000", "00000", "00000"],
    };

    public static Vector2 Measure(string text, int scale)
    {
        if (text.Length == 0)
        {
            return Vector2.Zero;
        }

        return new Vector2(
            (text.Length * (GlyphWidth + Spacing) - Spacing) * scale,
            GlyphHeight * scale);
    }

    public static void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        string text,
        Vector2 position,
        int scale,
        Color color,
        float layerDepth = 1f)
    {
        var x = (int)position.X;
        var y = (int)position.Y;

        foreach (var c in text.ToUpperInvariant())
        {
            if (Glyphs.TryGetValue(c, out var rows))
            {
                for (var row = 0; row < GlyphHeight; row++)
                {
                    for (var col = 0; col < GlyphWidth; col++)
                    {
                        if (rows[row][col] == '1')
                        {
                            spriteBatch.Draw(
                                pixel,
                                new Rectangle(x + col * scale, y + row * scale, scale, scale),
                                null,
                                color,
                                0f,
                                Vector2.Zero,
                                SpriteEffects.None,
                                layerDepth);
                        }
                    }
                }
            }

            x += (GlyphWidth + Spacing) * scale;
        }
    }

    /// <summary>Draws text centered horizontally on <paramref name="centerX"/>, with a drop shadow.</summary>
    public static void DrawCentered(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        string text,
        float centerX,
        float y,
        int scale,
        Color color)
    {
        var size = Measure(text, scale);
        var position = new Vector2(centerX - size.X / 2f, y);
        Draw(spriteBatch, pixel, text, position + new Vector2(scale, scale), scale, Color.Black * 0.8f);
        Draw(spriteBatch, pixel, text, position, scale, color);
    }
}
