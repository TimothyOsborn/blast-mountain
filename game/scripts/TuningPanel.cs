using System;
using System.Collections.Generic;
using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>
/// Live physics tuning (F1). One slider per <see cref="Tuning.Params"/> entry. Sliders never take keyboard focus,
/// so you can keep driving with the keyboard while dragging them with the mouse.
/// </summary>
public partial class TuningPanel : PanelContainer
{
    public event Action<string, double>? ValueChanged;
    public event Action? ResetRequested;
    public event Action? SaveRequested;

    private readonly Dictionary<string, (HSlider slider, Label value)> _rows = new();
    private bool _updating;
    private Label _status = null!;

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(470, 0);
        AnchorLeft = 1; AnchorRight = 1; AnchorTop = 0; AnchorBottom = 1;
        OffsetLeft = -480; OffsetRight = -10; OffsetTop = 10; OffsetBottom = -10;
        var style = new StyleBoxFlat { BgColor = new Color(0.05f, 0.07f, 0.09f, 0.88f), CornerRadiusBottomLeft = 6, CornerRadiusTopLeft = 6, CornerRadiusBottomRight = 6, CornerRadiusTopRight = 6 };
        style.SetContentMarginAll(10);
        AddThemeStyleboxOverride("panel", style);

        var outer = new VBoxContainer();
        AddChild(outer);

        var title = new Label { Text = "PHYSICS TUNING (live)  -  F1 to close" };
        title.AddThemeColorOverride("font_color", new Color(1f, 0.62f, 0.18f));
        outer.AddChild(title);

        var buttons = new HBoxContainer();
        outer.AddChild(buttons);
        var reset = new Button { Text = "Reset to defaults", FocusMode = FocusModeEnum.None };
        reset.Pressed += () => ResetRequested?.Invoke();
        buttons.AddChild(reset);
        var save = new Button { Text = "Save as my defaults", FocusMode = FocusModeEnum.None };
        save.Pressed += () => SaveRequested?.Invoke();
        buttons.AddChild(save);

        _status = new Label { Text = "Changes are recorded into the replay." };
        _status.AddThemeFontSizeOverride("font_size", 12);
        outer.AddChild(_status);

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        outer.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(list);

        string group = "";
        foreach (var p in Tuning.Params)
        {
            if (p.Group != group)
            {
                group = p.Group;
                var g = new Label { Text = group.ToUpperInvariant() };
                g.AddThemeColorOverride("font_color", new Color(0.3f, 0.8f, 0.78f));
                list.AddChild(g);
            }
            var row = new HBoxContainer { TooltipText = p.Description };
            var name = new Label { Text = p.Key, CustomMinimumSize = new Vector2(170, 0), TooltipText = p.Description, MouseFilter = MouseFilterEnum.Pass };
            name.AddThemeFontSizeOverride("font_size", 13);
            var slider = new HSlider
            {
                MinValue = p.Min, MaxValue = p.Max, Step = p.Step,
                SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None,
                TooltipText = p.Description, CustomMinimumSize = new Vector2(160, 0),
            };
            var value = new Label { CustomMinimumSize = new Vector2(70, 0), HorizontalAlignment = HorizontalAlignment.Right };
            value.AddThemeFontSizeOverride("font_size", 13);
            string key = p.Key;
            slider.ValueChanged += v =>
            {
                value.Text = Format(v);
                if (!_updating) ValueChanged?.Invoke(key, v);
            };
            row.AddChild(name);
            row.AddChild(slider);
            row.AddChild(value);
            list.AddChild(row);
            _rows[p.Key] = (slider, value);
        }
    }

    public void ShowStatus(string text) => _status.Text = text;

    public void SetEditable(bool editable)
    {
        foreach (var (slider, _) in _rows.Values) slider.Editable = editable;
    }

    public void Refresh(Tuning tuning)
    {
        _updating = true;
        foreach (var p in Tuning.Params)
        {
            if (!_rows.TryGetValue(p.Key, out var row)) continue;
            double v = p.Get(tuning);
            row.slider.SetValueNoSignal(v);
            row.value.Text = p.Key == "LeanMode" ? (v >= 0.5 ? "VOLT" : "ANALOG") : Format(v);
        }
        _updating = false;
    }

    private static string Format(double v) => Math.Abs(v) >= 100 ? v.ToString("0") : v.ToString("0.###");
}
