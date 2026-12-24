using Godot;

namespace TidyRoom.App;

internal static class DialogStyle
{
    // The fingertip stays fixed outside the target while the palm pulses.
    internal static TextureRect AddTutorialHand(Node parent, string name)
    {
        var hand = new TextureRect
        {
            Name = name, Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore,
            Texture = DTidyRoom.Art.ArtTexture.Load("res://assets/art/ui/tutorial-hand.svg", 164),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Size = new Vector2(62, 71),
            PivotOffset = new Vector2(25, 1), TextureFilter = Control.TextureFilterEnum.LinearWithMipmaps
        };
        parent.AddChild(hand);
        var tap = hand.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine);
        tap.Pause();
        tap.TweenProperty(hand, "scale", Vector2.One * .82f, .24);
        tap.TweenProperty(hand, "scale", Vector2.One, .32);
        tap.TweenInterval(.22);
        hand.VisibilityChanged += () =>
        {
            if (hand.IsVisibleInTree()) tap.Play();
            else tap.Pause();
        };
        return hand;
    }

    internal static TextureRect AddWheelGuide(Node parent)
    {
        var mouse = new TextureRect
        {
            Name = "WheelGuide", Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore,
            Texture = DTidyRoom.Art.ArtTexture.Load("res://assets/art/ui/tutorial-mouse.svg", 188),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Size = new Vector2(68, 94),
            TextureFilter = Control.TextureFilterEnum.LinearWithMipmaps
        };
        parent.AddChild(mouse);
        // A moving wheel notch and two chevrons travel upwards together.
        var motion = new Control { Name = "ScrollUp", MouseFilter = Control.MouseFilterEnum.Ignore };
        mouse.AddChild(motion);
        motion.Draw += () =>
        {
            motion.DrawLine(new Vector2(29, 34), new Vector2(39, 34), new Color("fff7df"), 4, true);
            for (int y = -6; y >= -18; y -= 12)
            {
                Vector2[] arrow = [new(21, y), new(34, y - 9), new(47, y)];
                motion.DrawPolyline(arrow, new Color("573e2d"), 9, true);
                motion.DrawPolyline(arrow, new Color("ffda82"), 5, true);
            }
        };
        var scroll = motion.CreateTween().SetLoops();
        scroll.Pause();
        scroll.TweenProperty(motion, "position:y", -14f, .62).From(0f).SetTrans(Tween.TransitionType.Sine);
        scroll.Parallel().TweenProperty(motion, "modulate:a", 1f, .12).From(0f);
        scroll.Parallel().TweenProperty(motion, "modulate:a", 0f, .16).SetDelay(.46);
        scroll.TweenInterval(.12);
        mouse.VisibilityChanged += () =>
        {
            if (mouse.IsVisibleInTree()) scroll.Play();
            else scroll.Pause();
        };
        return mouse;
    }

    internal static PanelContainer CreateCard()
    {
        var paper = RoundedStyle(new Color("fff9ec"), new Color("e3d3b5"), 24);
        paper.SetBorderWidthAll(2);
        paper.ContentMarginLeft = paper.ContentMarginRight = 24.0f;
        paper.ContentMarginTop = paper.ContentMarginBottom = 22.0f;
        paper.ShadowColor = new Color("221c1266");
        paper.ShadowOffset = new Vector2(0.0f, 8.0f);
        paper.ShadowSize = 16;
        var card = new PanelContainer { CustomMinimumSize = new Vector2(435.0f, 0.0f) };
        card.AddThemeStyleboxOverride("panel", paper);
        return card;
    }

    internal static Label CreateLabel(string text, int size, Color color)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    internal static Button MakeButton(string text, string name, Color background, Color border, Color foreground)
    {
        var button = new Button { Name = name, Text = text, CustomMinimumSize = new Vector2(0.0f, 46.0f) };
        ApplyButtonStyle(button, background, border, foreground);
        return button;
    }

    internal static void ApplyButtonStyle(Button button, Color background, Color border, Color foreground)
    {
        button.AddThemeFontSizeOverride("font_size", 17);
        button.AddThemeColorOverride("font_color", foreground);
        button.AddThemeColorOverride("font_focus_color", foreground);
        button.AddThemeColorOverride("font_hover_color", foreground);
        button.AddThemeColorOverride("font_pressed_color", foreground);
        button.AddThemeColorOverride("font_hover_pressed_color", foreground);
        button.AddThemeStyleboxOverride("normal", RoundedStyle(background, border, 13));
        button.AddThemeStyleboxOverride("hover", RoundedStyle(background.Lightened(0.09f), border, 13));
        button.AddThemeStyleboxOverride("pressed", RoundedStyle(background.Darkened(0.045f), border, 13));
        button.AddThemeStyleboxOverride("hover_pressed", RoundedStyle(background.Darkened(0.045f), border, 13));
        button.AddThemeStyleboxOverride("focus", FocusStyle());
    }

    internal static StyleBoxFlat RoundedStyle(Color background, Color border, int radius)
    {
        var style = new StyleBoxFlat { BgColor = background, BorderColor = border };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(radius);
        style.ContentMarginLeft = style.ContentMarginRight = 12.0f;
        return style;
    }

    internal static StyleBoxFlat SliderTrack(Color color)
    {
        var track = new StyleBoxFlat { BgColor = color };
        track.SetCornerRadiusAll(4);
        track.ContentMarginTop = track.ContentMarginBottom = 3.5f;
        return track;
    }

    internal static StyleBoxFlat FocusStyle()
    {
        var outline = new StyleBoxFlat { BorderColor = new Color("789179"), DrawCenter = false };
        outline.SetBorderWidthAll(2);
        outline.SetCornerRadiusAll(12);
        outline.SetExpandMarginAll(3.0f);
        return outline;
    }

    internal static void SetFocusLoop(params Control[] controls)
    {
        for (int index = 0; index < controls.Length; index++)
        {
            Control control = controls[index];
            NodePath previous = control.GetPathTo(controls[(index + controls.Length - 1) % controls.Length]);
            NodePath next = control.GetPathTo(controls[(index + 1) % controls.Length]);
            control.FocusPrevious = control.FocusNeighborTop = control.FocusNeighborLeft = previous;
            control.FocusNext = control.FocusNeighborBottom = control.FocusNeighborRight = next;
        }
    }

    internal static StyleBoxFlat CreateGearStyle(Color background)
    {
        var border = new Color("bbcab8");
        var style = new StyleBoxFlat
        {
            BgColor = background,
            BorderColor = border,
            ShadowColor = border,
            ShadowOffset = new Vector2(0.0f, 2.0f),
            ShadowSize = 2
        };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(13);
        return style;
    }
}
