using System.Collections.Generic;
using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>
/// Headless check of the input bindings (godot --headless --path game -- --input-selftest): feeds synthetic
/// gamepad and keyboard events through Godot's input map and checks the quantised frames the simulation would get.
/// </summary>
public static class InputSelfTest
{
    public static int Run()
    {
        GameInput.EnsureActions();
        Input.UseAccumulatedInput = false;
        var failures = new List<string>();

        void Check(string name, InputFrame f, int throttle, int brake, int lean, bool turn, int tolerance = 2)
        {
            bool ok = System.Math.Abs(f.Throttle - throttle) <= tolerance && System.Math.Abs(f.Brake - brake) <= tolerance &&
                      System.Math.Abs(f.Lean - lean) <= tolerance && f.Turn == turn;
            GD.Print($"[input] {(ok ? "PASS" : "FAIL")} {name}: {f} (expected T{throttle} B{brake} L{lean}{(turn ? " TURN" : "")})");
            if (!ok) failures.Add(name);
        }

        void Axis(JoyAxis axis, float value) => Input.ParseInputEvent(new InputEventJoypadMotion { Axis = axis, AxisValue = value, Device = 0 });
        void Button(JoyButton button, bool pressed) => Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = button, Pressed = pressed, Device = 0 });
        void KeyEvent(Key key, bool pressed) => Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = pressed });

        Check("idle", GameInput.Sample(), 0, 0, 0, false);

        Axis(JoyAxis.TriggerRight, 1f);
        Check("right trigger full = drive", GameInput.Sample(), 255, 0, 0, false);
        Axis(JoyAxis.TriggerRight, 0.5f);
        Check("right trigger half (deadzone rescaled)", GameInput.Sample(), (int)System.Math.Round((0.5 - 0.08) / 0.92 * 255), 0, 0, false, 4);
        Axis(JoyAxis.TriggerRight, 0f);

        Axis(JoyAxis.TriggerLeft, 1f);
        Check("left trigger = brake", GameInput.Sample(), 0, 255, 0, false);
        Axis(JoyAxis.TriggerLeft, 0f);

        Axis(JoyAxis.LeftX, -1f);
        Check("left stick left = lean CCW", GameInput.Sample(), 0, 0, -127, false);
        Axis(JoyAxis.LeftX, 0.6f);
        Check("left stick 60% right (deadzone rescaled)", GameInput.Sample(), 0, 0, (int)System.Math.Round((0.6 - 0.2) / 0.8 * 127), false, 4);
        Axis(JoyAxis.LeftX, 0.1f);
        Check("left stick inside deadzone", GameInput.Sample(), 0, 0, 0, false);
        Axis(JoyAxis.LeftX, 0f);

        Button(JoyButton.B, true);
        Check("B = turn", GameInput.Sample(), 0, 0, 0, true);
        Button(JoyButton.B, false);

        KeyEvent(Key.W, true);
        KeyEvent(Key.D, true);
        Check("keyboard W + D", GameInput.Sample(), 255, 0, 127, false);
        KeyEvent(Key.W, false);
        KeyEvent(Key.D, false);
        KeyEvent(Key.Down, true);
        KeyEvent(Key.F, true);
        Check("keyboard Down + F", GameInput.Sample(), 0, 255, 0, true);
        KeyEvent(Key.Down, false);
        KeyEvent(Key.F, false);

        GD.Print($"[input] {(failures.Count == 0 ? "all bindings OK" : $"{failures.Count} failures")}");
        return failures.Count == 0 ? 0 : 1;
    }
}
