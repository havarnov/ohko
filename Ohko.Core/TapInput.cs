using System.Linq;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;

namespace Ohko.Core;

/// <summary>
/// "Tap to continue" input for menu-like screens: a touch, a mouse click, or on desktop
/// Enter / Space / the pad's center key (numpad 5, S). Fires on release, and only for a press
/// that started after <see cref="Arm"/>, so a swipe or key held from gameplay doesn't skip a screen.
/// Only update it while the control pad isn't reading touches, since TouchPanel state is consumed.
/// </summary>
internal class TapInput
{
    private static readonly Keys[] TapKeys = [Keys.Enter, Keys.Space, Keys.NumPad5, Keys.S];

    private bool _mouseWasPressed;
    private bool _keyWasPressed;
    private bool _pressSeen;
    private bool _armed;

    /// <summary>Starts listening; presses already in progress are ignored.</summary>
    public void Arm()
    {
        _armed = true;
        _pressSeen = false;
    }

    public void Disarm() => _armed = false;

    /// <summary>Call once per update; returns true on the update the tap completes.</summary>
    public bool Update()
    {
        var mousePressed = Mouse.GetState().LeftButton == ButtonState.Pressed;
        var mouseReleased = _mouseWasPressed && !mousePressed;
        _mouseWasPressed = mousePressed;

        var keyboard = Keyboard.GetState();
        var keyPressed = TapKeys.Any(keyboard.IsKeyDown);
        var keyReleased = _keyWasPressed && !keyPressed;
        _keyWasPressed = keyPressed;

        if (!_armed)
        {
            return false;
        }

        var touches = TouchPanel.GetState();
        var touchPressed = touches.Any(t => t.State is TouchLocationState.Pressed or TouchLocationState.Moved);
        var touchReleased = touches.Any(t => t.State == TouchLocationState.Released);

        if (mousePressed || keyPressed || touchPressed)
        {
            _pressSeen = true;
            return false;
        }

        if (_pressSeen && (mouseReleased || keyReleased || touchReleased))
        {
            _pressSeen = false;
            return true;
        }

        return false;
    }
}
