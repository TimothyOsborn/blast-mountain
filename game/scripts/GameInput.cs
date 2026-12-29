using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>
/// Input actions (registered in code so the bindings live next to the docs) and per-frame sampling into the
/// simulation's button bitmask. Digital only: the stick counts as a d-pad past half tilt. No smoothing.
/// </summary>
public static class GameInput
{
    public const string MoveLeft = "move_left";
    public const string MoveRight = "move_right";
    public const string MoveUp = "move_up";
    public const string MoveDown = "move_down";
    public const string Jump = "jump";
    public const string Dash = "dash";
    public const string Shoot = "shoot";
    public const string Vent = "vent";
    public const string Coolant = "coolant";
    public const string WeaponPrev = "weapon_prev";
    public const string WeaponNext = "weapon_next";
    public const string WeaponReset = "weapon_reset";
    public const string Pause = "pause";
    public const string Restart = "debug_restart";
    public const string NextRoom = "debug_next_room";
    public const string SaveReplay = "save_replay";
    public const string PlayReplay = "play_replay";
    public const string ToggleTuning = "toggle_tuning";
    public const string ToggleOverlay = "toggle_overlay";
    public const string ToggleHitboxes = "toggle_hitboxes";

    /// <summary>Stick tilt that counts as a press.</summary>
    public const float StickThreshold = 0.5f;

    public static void EnsureActions()
    {
        Add(MoveLeft, StickThreshold, K(Key.Left), K(Key.A), B(JoyButton.DpadLeft), Axis(JoyAxis.LeftX, -1));
        Add(MoveRight, StickThreshold, K(Key.Right), K(Key.D), B(JoyButton.DpadRight), Axis(JoyAxis.LeftX, 1));
        Add(MoveUp, StickThreshold, K(Key.Up), K(Key.W), B(JoyButton.DpadUp), Axis(JoyAxis.LeftY, -1));
        Add(MoveDown, StickThreshold, K(Key.Down), K(Key.S), B(JoyButton.DpadDown), Axis(JoyAxis.LeftY, 1));
        Add(Jump, 0.5f, K(Key.Space), K(Key.K), B(JoyButton.A));
        Add(Dash, 0.5f, K(Key.Shift), K(Key.L), B(JoyButton.B), Axis(JoyAxis.TriggerRight, 1));
        Add(Shoot, 0.5f, K(Key.J), B(JoyButton.X));
        Add(Vent, 0.5f, K(Key.U), B(JoyButton.Y));
        Add(Coolant, 0.5f, K(Key.C), Axis(JoyAxis.TriggerLeft, 1));
        Add(WeaponPrev, 0.5f, K(Key.Q), B(JoyButton.LeftShoulder));
        Add(WeaponNext, 0.5f, K(Key.E), B(JoyButton.RightShoulder));
        Add(WeaponReset, 0.5f, K(Key.R));
        Add(Pause, 0.5f, K(Key.Escape), B(JoyButton.Start));
        Add(Restart, 0.5f, K(Key.F5), B(JoyButton.Back));
        Add(NextRoom, 0.5f, K(Key.F9));
        Add(SaveReplay, 0.5f, K(Key.F6));
        Add(PlayReplay, 0.5f, K(Key.F7));
        Add(ToggleTuning, 0.5f, K(Key.F1));
        Add(ToggleOverlay, 0.5f, K(Key.F2));
        Add(ToggleHitboxes, 0.5f, K(Key.F3));
    }

    public static InputFrame Sample()
    {
        Buttons b = Buttons.None;
        if (Input.IsActionPressed(MoveLeft)) b |= Buttons.Left;
        if (Input.IsActionPressed(MoveRight)) b |= Buttons.Right;
        if (Input.IsActionPressed(MoveUp)) b |= Buttons.Up;
        if (Input.IsActionPressed(MoveDown)) b |= Buttons.Down;
        if (Input.IsActionPressed(Jump)) b |= Buttons.Jump;
        if (Input.IsActionPressed(Dash)) b |= Buttons.Dash;
        if (Input.IsActionPressed(Shoot)) b |= Buttons.Shoot;
        if (Input.IsActionPressed(Vent)) b |= Buttons.Vent;
        if (Input.IsActionPressed(Coolant)) b |= Buttons.Coolant;
        if (Input.IsActionPressed(WeaponPrev)) b |= Buttons.WeaponPrev;
        if (Input.IsActionPressed(WeaponNext)) b |= Buttons.WeaponNext;
        // GDD: reset to blaster = both weapon buttons together.
        if (Input.IsActionPressed(WeaponReset)) b |= Buttons.WeaponPrev | Buttons.WeaponNext;
        return new InputFrame(b);
    }

    private static void Add(string action, float deadzone, params InputEvent[] events)
    {
        if (InputMap.HasAction(action)) return;
        InputMap.AddAction(action, deadzone);
        foreach (var e in events) InputMap.ActionAddEvent(action, e);
    }

    private static InputEventKey K(Key key) => new() { PhysicalKeycode = key };
    private static InputEventJoypadButton B(JoyButton button) => new() { ButtonIndex = button, Device = -1 };
    private static InputEventJoypadMotion Axis(JoyAxis axis, float sign) => new() { Axis = axis, AxisValue = sign, Device = -1 };
}
