using System;
using System.Collections.Generic;
using System.Linq;
using AsepriteDotNet.Aseprite;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;
using MonoGame.Aseprite;

namespace Ohko.Core;

public class ControlPad(Hero hero)
{
    private Texture2D _texture = null!;
    private readonly Button[] _buttons = new Button[9];
    private Point? _gameBounds = null;
    private int _bottomMargin;
    private TextureRegion region = null!;
    bool leftButtonPressed = false;

    public void LoadContent(ContentManager content, GraphicsDevice graphicsDevice)
    {
        var tilesFile = content.Load<AsepriteFile>("tiles");
        var atlas = tilesFile.CreateTextureAtlas(
            graphicsDevice,
            layers: tilesFile.Layers.ToArray().Select(l => l.Name).ToList());
        region = atlas.GetRegion("tiles 0");

        _texture = new Texture2D(graphicsDevice, 1, 1);
        _texture.SetData([Color.White]);
    }

    bool started = false;
    private List<ButtonPosition> combo = new(10);

    /// <summary>
    /// Keyboard layout of the 3x3 pad: the numpad as it sits on the keyboard (7-8-9 is the top row),
    /// plus Q-W-E / A-S-D / Z-X-C for keyboards without one.
    /// </summary>
    private static readonly Dictionary<Keys, ButtonPosition> KeyMap = new()
    {
        [Keys.NumPad7] = ButtonPosition.TopLeft,
        [Keys.NumPad8] = ButtonPosition.TopCenter,
        [Keys.NumPad9] = ButtonPosition.TopRight,
        [Keys.NumPad4] = ButtonPosition.MiddleLeft,
        [Keys.NumPad5] = ButtonPosition.Center,
        [Keys.NumPad6] = ButtonPosition.MiddleRight,
        [Keys.NumPad1] = ButtonPosition.BottomLeft,
        [Keys.NumPad2] = ButtonPosition.BottomCenter,
        [Keys.NumPad3] = ButtonPosition.BottomRight,

        [Keys.Q] = ButtonPosition.TopLeft,
        [Keys.W] = ButtonPosition.TopCenter,
        [Keys.E] = ButtonPosition.TopRight,
        [Keys.A] = ButtonPosition.MiddleLeft,
        [Keys.S] = ButtonPosition.Center,
        [Keys.D] = ButtonPosition.MiddleRight,
        [Keys.Z] = ButtonPosition.BottomLeft,
        [Keys.X] = ButtonPosition.BottomCenter,
        [Keys.C] = ButtonPosition.BottomRight,
    };

    /// <summary>
    /// A keyboard combo is sent once no mapped key has been held for this long, so rolling
    /// through keys (5, 4, 5, 6, 9) doesn't end the combo in the gap between two presses.
    /// </summary>
    private static readonly TimeSpan KeyComboGrace = TimeSpan.FromMilliseconds(120);

    private readonly HashSet<Keys> _heldKeys = [];
    private readonly List<ButtonPosition> _keyCombo = new(10);
    private TimeSpan _sinceKeysReleased;

    /// <param name="bottomMargin">
    /// Pixels to keep free at the bottom of the screen. On iOS this keeps the pad clear of the
    /// home indicator, where swiping down triggers Reachability (which apps can't disable).
    /// The pad keeps its size (40% of the screen) and moves up by this much.
    /// </param>
    public void Update(Point gameBounds, GameTime gameTime, int bottomMargin = 0)
    {
        if (_gameBounds != gameBounds || _bottomMargin != bottomMargin)
        {
            var height = gameBounds.Y * 0.4;
            var offset = gameBounds.Y - height - bottomMargin;
            var width = gameBounds.X;
            var idx = 0;
            for (var i = 0; i < 3; i++)
            {
                for (var j = 0; j < 3; j++)
                {
                    var colorBytes = new byte[3];
                    Random.Shared.NextBytes(colorBytes);
                    var size = new Point((int)(width / 3f), (int)(height / 3f));
                    var location = new Point(size.X * i, (int)(offset + (size.Y * j)));
                    // TODO: remember previous state.
                    _buttons[idx] = new Button(location, size, (ButtonPosition)(idx + 1));
                    idx++;
                }
            }
            _gameBounds = gameBounds;
            _bottomMargin = bottomMargin;
        }

        var state = TouchPanel.GetState();
        foreach (var touchLocation in state)
        {
            if (touchLocation.State == TouchLocationState.Released)
            {
                hero.AddCombo(combo.ToList());

                started = false;
                combo.Clear();
                foreach (var button in _buttons)
                {
                    button.IsEnabled = false;
                }
            }
            else if (touchLocation.State == TouchLocationState.Pressed)
            {
                var button = _buttons.FirstOrDefault(b => b.Contains(touchLocation.Position.ToPoint()));
                if (button is not null && object.ReferenceEquals(button, _buttons[4]))
                {
                    started = true;
                    button.IsEnabled = true;
                    combo.Add(button.Position);
                }
            }
            else if (touchLocation.State == TouchLocationState.Moved && started)
            {
                var button = _buttons.FirstOrDefault(b => b.Contains(touchLocation.Position.ToPoint()));
                if (button is not null)
                {
                    button.IsEnabled = true;
                    if (combo.Last() != button.Position)
                    {
                        combo.Add(button.Position);
                    }
                }
            }
        }

        UpdateKeyboard(gameTime);

        var mouseState = Mouse.GetState();

        if (leftButtonPressed && mouseState.LeftButton == ButtonState.Released)
        {
            hero.AddCombo(combo.ToList());

            started = false;
            combo.Clear();
            foreach (var button in _buttons)
            {
                button.IsEnabled = false;
            }
        }
        else if (!leftButtonPressed && mouseState.LeftButton == ButtonState.Pressed)
        {
            var button = _buttons.FirstOrDefault(b => b.Contains(new  Point(mouseState.Position.X, mouseState.Position.Y)));
            if (button is not null && object.ReferenceEquals(button, _buttons[4]))
            {
                started = true;
                button.IsEnabled = true;
                combo.Add(button.Position);
            }
        }
        else if (leftButtonPressed && mouseState.LeftButton == ButtonState.Pressed && started)
        {
            var button = _buttons.FirstOrDefault(b => b.Contains(new  Point(mouseState.Position.X, mouseState.Position.Y)));
            if (button is not null)
            {
                button.IsEnabled = true;
                if (combo.Last() != button.Position)
                {
                    combo.Add(button.Position);
                }
            }
        }

        leftButtonPressed = mouseState.LeftButton == ButtonState.Pressed;
    }

    private void UpdateKeyboard(GameTime gameTime)
    {
        var keyboard = Keyboard.GetState();
        var anyHeld = false;

        foreach (var (key, position) in KeyMap)
        {
            if (keyboard.IsKeyDown(key))
            {
                anyHeld = true;
                if (_heldKeys.Add(key))
                {
                    OnKeyPressed(position);
                }
            }
            else
            {
                _heldKeys.Remove(key);
            }
        }

        if (_keyCombo.Count == 0)
        {
            return;
        }

        if (anyHeld)
        {
            _sinceKeysReleased = TimeSpan.Zero;
            return;
        }

        _sinceKeysReleased += gameTime.ElapsedGameTime;
        if (_sinceKeysReleased >= KeyComboGrace)
        {
            hero.AddCombo(_keyCombo.ToList());
            _keyCombo.Clear();
            if (!started)
            {
                DisableButtons();
            }
        }
    }

    private void OnKeyPressed(ButtonPosition position)
    {
        // Same rule as touch: a combo starts in the center.
        if (_keyCombo.Count == 0 ? position != ButtonPosition.Center : _keyCombo[^1] == position)
        {
            return;
        }

        _keyCombo.Add(position);
        _sinceKeysReleased = TimeSpan.Zero;
        if (_buttons[(int)position - 1] is { } button)
        {
            button.IsEnabled = true;
        }
    }

    private void DisableButtons()
    {
        foreach (var button in _buttons)
        {
            if (button is not null)
            {
                button.IsEnabled = false;
            }
        }
    }

    /// <summary>Drops any combo in progress, e.g. when the round ends mid-swipe.</summary>
    public void Reset()
    {
        started = false;
        combo.Clear();
        _keyCombo.Clear();

        // Keys still held from before the reset shouldn't start a new combo.
        var keyboard = Keyboard.GetState();
        _heldKeys.Clear();
        _heldKeys.UnionWith(KeyMap.Keys.Where(keyboard.IsKeyDown));

        leftButtonPressed = Mouse.GetState().LeftButton == ButtonState.Pressed;
        foreach (var button in _buttons)
        {
            if (button is not null)
            {
                button.IsEnabled = false;
            }
        }
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        foreach (var button in _buttons)
        {
            // Buttons are laid out on the first Update (e.g. not yet while the splash is up).
            if (button is null)
            {
                continue;
            }

            var sourceRec = !button.IsEnabled
                ? new Rectangle(
                    new Point(32, 32),
                    new Point(32, 32))
                : new Rectangle(
                    new Point(64, 32),
                    new Point(32, 32));
            spriteBatch.Draw(
                region.Texture,
                new Rectangle(
                    new Point(button.Bounds.X, button.Bounds.Y),
                    button.Bounds.Size),
                sourceRec,
                Color.White,
                rotation: 0,
                origin: Vector2.One,
                effects: SpriteEffects.None,
                layerDepth: 1f);
        }
    }

    public enum ButtonPosition : byte
    {
        Unknown = 0,
        TopLeft = 1,
        MiddleLeft = 2,
        BottomLeft = 3,
        TopCenter = 4,
        Center = 5,
        BottomCenter = 6,
        TopRight = 7,
        MiddleRight = 8,
        BottomRight = 9,
    }

    private class Button(Point location, Point size, ButtonPosition position)
    {
        private readonly Color colorDisabled = Color.Red;
        // new Color(Random.Shared.Next(0, 255), Random.Shared.Next(0, 255), Random.Shared.Next(0, 255));
        private readonly Color colorEnabled = Color.Green;

        public Rectangle Bounds { get; } = new Rectangle(location, size);
        public Color Color => IsEnabled ? colorEnabled : colorDisabled;
        public ButtonPosition Position => position;

        public bool IsEnabled { get; set; } = false;

        public bool Contains(Point location)
        {
            return Bounds.Contains(location);
        }
    }
}