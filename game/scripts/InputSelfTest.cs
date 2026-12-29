using System.Collections.Generic;
using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>
/// Headless check of the input bindings (godot --headless --path game -- --input-selftest): feeds synthetic
/// gamepad and keyboard events through Godot's input map and checks the button bitmask the simulation would get.
/// </summary>
public static class InputSelfTest
{
    public static int Run()
    {
        GameInput.EnsureActions();
        Input.UseAccumulatedInput = false;
        var failures = new List<string>();

        void Check(string name, Buttons expected)
        {
            var f = GameInput.Sample();
            bool ok = f.Buttons == expected;
            GD.Print($"[input] {(ok ? "PASS" : "FAIL")} {name}: {f} (expected {new InputFrame(expected)})");
            if (!ok) failures.Add(name);
        }

        void Axis(JoyAxis axis, float value) => Input.ParseInputEvent(new InputEventJoypadMotion { Axis = axis, AxisValue = value, Device = 0 });
        void Pad(JoyButton button, bool pressed) => Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = button, Pressed = pressed, Device = 0 });
        void KeyEvent(Key key, bool pressed) => Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = pressed });

        Check("idle", Buttons.None);

        Axis(JoyAxis.LeftX, -1f);
        Check("stick full left", Buttons.Left);
        Axis(JoyAxis.LeftX, 0.6f);
        Check("stick 60% right = right", Buttons.Right);
        Axis(JoyAxis.LeftX, 0.3f);
        Check("stick 30% right = nothing (digital threshold)", Buttons.None);
        Axis(JoyAxis.LeftX, 0f);
        Axis(JoyAxis.LeftY, 1f);
        Check("stick down", Buttons.Down);
        Axis(JoyAxis.LeftY, 0f);

        Pad(JoyButton.DpadRight, true);
        Pad(JoyButton.A, true);
        Check("d-pad right + A = run-jump", Buttons.Right | Buttons.Jump);
        Pad(JoyButton.A, false);
        Pad(JoyButton.DpadRight, false);

        Pad(JoyButton.B, true);
        Pad(JoyButton.X, true);
        Check("B + X = dash + shoot", Buttons.Dash | Buttons.Shoot);
        Pad(JoyButton.B, false);
        Pad(JoyButton.X, false);

        Axis(JoyAxis.TriggerRight, 1f);
        Check("right trigger = dash", Buttons.Dash);
        Axis(JoyAxis.TriggerRight, 0f);

        Pad(JoyButton.LeftShoulder, true);
        Pad(JoyButton.RightShoulder, true);
        Check("LB + RB = weapon reset", Buttons.WeaponPrev | Buttons.WeaponNext);
        Pad(JoyButton.LeftShoulder, false);
        Pad(JoyButton.RightShoulder, false);

        KeyEvent(Key.D, true);
        KeyEvent(Key.Space, true);
        KeyEvent(Key.Shift, true);
        Check("keyboard D + Space + Shift = dash-jump right", Buttons.Right | Buttons.Jump | Buttons.Dash);
        KeyEvent(Key.D, false);
        KeyEvent(Key.Space, false);
        KeyEvent(Key.Shift, false);

        KeyEvent(Key.Left, true);
        KeyEvent(Key.J, true);
        Check("keyboard Left + J = run-shoot left", Buttons.Left | Buttons.Shoot);
        KeyEvent(Key.Left, false);
        KeyEvent(Key.J, false);

        KeyEvent(Key.R, true);
        Check("keyboard R = weapon reset", Buttons.WeaponPrev | Buttons.WeaponNext);
        KeyEvent(Key.R, false);

        KeyEvent(Key.U, true);
        Check("keyboard U = vent", Buttons.Vent);
        KeyEvent(Key.U, false);

        KeyEvent(Key.C, true);
        Check("keyboard C = use coolant", Buttons.Coolant);
        KeyEvent(Key.C, false);

        Pad(JoyButton.Y, true);
        Check("gamepad Y = vent", Buttons.Vent);
        Pad(JoyButton.Y, false);

        Axis(JoyAxis.TriggerLeft, 1f);
        Check("left trigger = use coolant", Buttons.Coolant);
        Axis(JoyAxis.TriggerLeft, 0f);

        Check("all released", Buttons.None);
        foreach (var (key, pad, action) in new[]
        {
            (Key.Space, JoyButton.A, SimEvents.Jumped),
            (Key.Shift, JoyButton.B, SimEvents.DashStarted),
            (Key.J, JoyButton.X, SimEvents.Shot),
        })
        foreach (bool usePad in new[] { false, true })
        {
            var world = new World(Climb.Build(), new Tuning());
            world.Step(InputFrame.Idle);
            if (usePad) Pad(pad, true); else KeyEvent(key, true);
            world.Step(GameInput.Sample());
            string test = $"{(usePad ? pad : key)} -> {action} on first sampled tick";
            if ((world.Events & action) == 0) failures.Add(test);
            GD.Print($"[input] {test}: {world.Events}");
            if (usePad) Pad(pad, false); else KeyEvent(key, false);
        }

        GD.Print($"[input] {(failures.Count == 0 ? "all bindings OK" : $"{failures.Count} failures")}");
        return failures.Count == 0 ? 0 : 1;
    }
}
