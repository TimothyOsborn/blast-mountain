using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>
/// Input actions (registered in code so the bindings live next to the docs) and per-frame sampling into a
/// quantised <see cref="InputFrame"/>. No smoothing or filtering: what you press is what the simulation gets.
/// </summary>
public static class GameInput
{
    public const string Drive = "drive";
    public const string Brake = "brake";
    public const string LeanLeft = "lean_left";
    public const string LeanRight = "lean_right";
    public const string Turn = "turn";
    public const string ToggleLeanMode = "toggle_lean_mode";
    public const string Restart = "debug_restart";
    public const string SaveReplay = "save_replay";
    public const string PlayReplay = "play_replay";
    public const string ToggleTuning = "toggle_tuning";
    public const string ToggleOverlay = "toggle_overlay";
    public const string ToggleColliders = "toggle_colliders";

    public static void EnsureActions()
    {
        Add(Drive, 0.08f, Key(global::Godot.Key.W), Key(global::Godot.Key.Up), Axis(JoyAxis.TriggerRight, 1));
        Add(Brake, 0.08f, Key(global::Godot.Key.S), Key(global::Godot.Key.Down), Axis(JoyAxis.TriggerLeft, 1));
        Add(LeanLeft, 0.2f, Key(global::Godot.Key.A), Key(global::Godot.Key.Left), Axis(JoyAxis.LeftX, -1));
        Add(LeanRight, 0.2f, Key(global::Godot.Key.D), Key(global::Godot.Key.Right), Axis(JoyAxis.LeftX, 1));
        Add(Turn, 0.5f, Key(global::Godot.Key.F), Button(JoyButton.B));
        Add(ToggleLeanMode, 0.5f, Key(global::Godot.Key.Tab), Button(JoyButton.Back));
        Add(Restart, 0.5f, Key(global::Godot.Key.F5), Button(JoyButton.Start));
        Add(SaveReplay, 0.5f, Key(global::Godot.Key.F6));
        Add(PlayReplay, 0.5f, Key(global::Godot.Key.F7));
        Add(ToggleTuning, 0.5f, Key(global::Godot.Key.F1));
        Add(ToggleOverlay, 0.5f, Key(global::Godot.Key.F2));
        Add(ToggleColliders, 0.5f, Key(global::Godot.Key.F3));
    }

    public static InputFrame Sample()
    {
        double throttle = Input.GetActionStrength(Drive);
        double brake = Input.GetActionStrength(Brake);
        double lean = Input.GetActionStrength(LeanRight) - Input.GetActionStrength(LeanLeft);
        bool turn = Input.IsActionPressed(Turn);
        return InputFrame.FromAnalog(throttle, brake, lean, turn);
    }

    private static void Add(string action, float deadzone, params InputEvent[] events)
    {
        if (InputMap.HasAction(action)) return;
        InputMap.AddAction(action, deadzone);
        foreach (var e in events) InputMap.ActionAddEvent(action, e);
    }

    private static InputEventKey Key(Key key) => new() { PhysicalKeycode = key };
    private static InputEventJoypadButton Button(JoyButton button) => new() { ButtonIndex = button, Device = -1 };
    private static InputEventJoypadMotion Axis(JoyAxis axis, float sign) => new() { Axis = axis, AxisValue = sign, Device = -1 };
}
