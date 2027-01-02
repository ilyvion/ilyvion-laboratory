// Dialog_ColorPicker.cs
// Copyright (c) 2018-2021 Karel Kroeze
// Copyright (c) 2026–2027 Alexander Krivács Schrøder
// Adapted from https://github.com/fluffy-mods/ColourPicker, see LICENSE in this folder.

using ilyvion.Laboratory.Extensions;
using Object = UnityEngine.Object;

namespace ilyvion.Laboratory.UI.ColorPicker;

/// <summary>
/// Lets the player choose a colour in a square of saturation and brightness, with strips for hue and
/// opacity, by typing numbers or a hex code, or from the colours they chose last.
/// </summary>
internal sealed class Dialog_ColorPicker : Window
{
    private const int PickerSize = 300;
    private const int StripWidth = 15;
    private const float PreviewSize = 90f;
    private const float RecentSize = 20f;
    private const float HandleSize = 10f;
    private const int CheckerSize = 10;
    private const float Gap = 6f;
    private const float ButtonHeight = 30f;
    private const float FieldHeight = 24f;

    private static readonly Color _checkerColor = new(0.85f, 0.85f, 0.85f);

    private enum Control
    {
        None,
        Square,
        Hue,
        Opacity,
    }

    private readonly Action<Color> _onChosen;
    private readonly Func<Color, bool> _isValid;

    private readonly ColorPickerField<float>[] _hsvFields;
    private readonly ColorPickerField<float>[] _rgbFields;
    private readonly ColorPickerField<Color> _hexField;
    private readonly string[] _fieldIds;

    private Color _oldColor;

    // Kept beside the colour, since black has no hue or saturation, and grey no hue.
    private float _hue;
    private float _saturation;
    private float _brightness;

    private Control _draggedControl;

    /// <param name="color">The current colour.</param>
    /// <param name="onChosen">Called with the new colour each time the player applies one.</param>
    /// <param name="isValid">Returns whether the player can apply a colour.</param>
    public Dialog_ColorPicker(Color color, Action<Color> onChosen, Func<Color, bool> isValid)
    {
        absorbInputAroundWindow = true;
        closeOnClickedOutside = true;

        _onChosen = onChosen;
        _isValid = isValid;
        _oldColor = color;

        _hsvFields =
        [
            Field("Hue", hue => SetHsv(hue, _saturation, _brightness)),
            Field("Saturation", saturation => SetHsv(_hue, saturation, _brightness)),
            Field("Value", brightness => SetHsv(_hue, _saturation, brightness)),
            Field("Alpha1", SetOpacity),
        ];
        _rgbFields =
        [
            Field("Red", r => SetColor(new Color(r, Chosen.g, Chosen.b, Chosen.a))),
            Field("Green", g => SetColor(new Color(Chosen.r, g, Chosen.b, Chosen.a))),
            Field("Blue", b => SetColor(new Color(Chosen.r, Chosen.g, b, Chosen.a))),
            Field("Alpha2", SetOpacity),
        ];
        _hexField = new ColorPickerField<Color>("Hex", ToHex, ParseHex, SetColor);
        _fieldIds =
        [
            .. _hsvFields.Select(field => field.Id),
            .. _rgbFields.Select(field => field.Id),
            _hexField.Id,
        ];

        SetColor(color);
    }

    /// <summary>The colour that the player has picked, but may not have applied.</summary>
    internal Color Chosen { get; private set; }

    internal Texture2D? SquareTexture { get; private set; }

    internal Texture2D? HueTexture { get; private set; }

    internal Texture2D? OpacityTexture { get; private set; }

    private Texture2D? _squareChecker;
    private Texture2D? _stripChecker;
    private Texture2D? _previewChecker;

    public override Vector2 InitialSize =>
        new(
            PickerSize + (2 * StripWidth) + (3 * Gap) + (2 * PreviewSize) + (2 * StandardMargin),
            PickerSize + (2 * StandardMargin)
        );

    internal void SetColor(Color color)
    {
        Color.RGBToHSV(color, out _hue, out _saturation, out _brightness);
        Chosen = color;
        Update();
    }

    internal void SetHsv(float hue, float saturation, float brightness)
    {
        _hue = Mathf.Clamp01(hue);
        _saturation = Mathf.Clamp01(saturation);
        _brightness = Mathf.Clamp01(brightness);
        var color = Color.HSVToRGB(_hue, _saturation, _brightness);
        color.a = Chosen.a;
        Chosen = color;
        Update();
    }

    internal void SetOpacity(float opacity)
    {
        Chosen = Chosen with { a = Mathf.Clamp01(opacity) };
        Update();
    }

    private void Update()
    {
        Show(_hsvFields, _hue, _saturation, _brightness, Chosen.a);
        Show(_rgbFields, Chosen.r, Chosen.g, Chosen.b, Chosen.a);
        _hexField.Show(Chosen);

        // Drawn again when they are next needed.
        DestroyTexture(SquareTexture);
        SquareTexture = null;
        DestroyTexture(OpacityTexture);
        OpacityTexture = null;
    }

    private static void Show(ColorPickerField<float>[] fields, params float[] values)
    {
        for (var i = 0; i < fields.Length; i++)
        {
            fields[i].Show(values[i]);
        }
    }

    /// <summary>Applies the picked colour if it is valid, and returns whether it is.</summary>
    internal bool Apply()
    {
        if (!_isValid(Chosen))
        {
            return false;
        }

        _oldColor = Chosen;
        RecentColors.Add(Chosen);
        _onChosen(Chosen);
        return true;
    }

    public override void OnAcceptKeyPressed()
    {
        if (Apply())
        {
            Close();
        }
        Event.current.Use();
    }

    public override void PostClose()
    {
        base.PostClose();
        DestroyTexture(SquareTexture);
        DestroyTexture(HueTexture);
        DestroyTexture(OpacityTexture);
        DestroyTexture(_squareChecker);
        DestroyTexture(_stripChecker);
        DestroyTexture(_previewChecker);
        SquareTexture = HueTexture = OpacityTexture = null;
        _squareChecker = _stripChecker = _previewChecker = null;
    }

    public override void DoWindowContents(Rect inRect)
    {
        using var font = GUIScope.Font(GameFont.Small);
        CreateTextures();

        var squareRect = new Rect(inRect.x, inRect.y, PickerSize, PickerSize);
        var hueRect = new Rect(squareRect.xMax + Gap, inRect.y, StripWidth, PickerSize);
        var opacityRect = new Rect(hueRect.xMax + Gap, inRect.y, StripWidth, PickerSize);
        DrawPickers(squareRect, hueRect, opacityRect);

        var column = new Rect(opacityRect.xMax + Gap, inRect.y, 2 * PreviewSize, PickerSize);
        DrawPreviews(column.TakeTopPart(PreviewSize));
        _ = column.TakeTopPart(Gap);
        DrawRecentColors(column.TakeTopPart(2 * RecentSize));

        DrawButtons(column.TakeBottomPart((2 * ButtonHeight) + Gap));
        _ = column.TakeBottomPart(Gap);
        DrawFields(column.TakeBottomPart((3 * FieldHeight) + (2 * Gap)));
    }

    private void DrawPickers(Rect squareRect, Rect hueRect, Rect opacityRect)
    {
        GUI.DrawTexture(squareRect, _squareChecker);
        GUI.DrawTexture(squareRect, SquareTexture);
        GUI.DrawTexture(hueRect, HueTexture);
        GUI.DrawTexture(opacityRect, _stripChecker);
        GUI.DrawTexture(opacityRect, OpacityTexture);

        DrawStripHandle(hueRect, _hue);
        DrawStripHandle(opacityRect, Chosen.a);
        DrawHandle(
            new Rect(
                HandleStart(
                    squareRect.x + (_saturation * squareRect.width),
                    squareRect.xMin,
                    squareRect.xMax
                ),
                HandleStart(
                    squareRect.yMax - (_brightness * squareRect.height),
                    squareRect.yMin,
                    squareRect.yMax
                ),
                HandleSize,
                HandleSize
            )
        );

        if (Drag(squareRect, Control.Square) is { } position)
        {
            SetHsv(_hue, position.x, position.y);
        }
        if ((Drag(hueRect, Control.Hue)?.y ?? Scroll(hueRect, _hue)) is { } hue)
        {
            SetHsv(hue, _saturation, _brightness);
        }
        if ((Drag(opacityRect, Control.Opacity)?.y ?? Scroll(opacityRect, Chosen.a)) is { } opacity)
        {
            SetOpacity(opacity);
        }
    }

    private void DrawStripHandle(Rect rect, float value) =>
        DrawHandle(
            new Rect(
                rect.x - 3f,
                HandleStart(rect.yMax - (value * rect.height), rect.yMin, rect.yMax),
                rect.width + 6f,
                HandleSize
            )
        );

    /// <summary>
    /// Where a handle centred on <paramref name="position"/> starts, moved so that all of it is
    /// between <paramref name="min"/> and <paramref name="max"/>, since the window clips the rest.
    /// </summary>
    private static float HandleStart(float position, float min, float max) =>
        Mathf.Clamp(position - (HandleSize / 2f), min, max - HandleSize);

    private void DrawHandle(Rect rect) =>
        Widgets.DrawBoxSolidWithOutline(rect, Chosen with { a = 1f }, Color.gray);

    /// <summary>
    /// While the player drags in <paramref name="rect"/>, also outside it once they have pressed the
    /// mouse in it, returns the position from its lower left corner, from 0 to 1 in each direction.
    /// </summary>
    private Vector2? Drag(Rect rect, Control control)
    {
        var current = Event.current;
        if (current.type == EventType.MouseDown && current.button == 0 && Mouse.IsOver(rect))
        {
            // A text field that keeps the focus would show what was typed in it.
            Verse.UI.UnfocusCurrentControl();
            _draggedControl = control;
        }
        else if (current.rawType == EventType.MouseUp || _draggedControl != control)
        {
            if (_draggedControl == control)
            {
                _draggedControl = Control.None;
            }
            return null;
        }
        else if (current.type != EventType.MouseDrag)
        {
            return null;
        }

        var position = current.mousePosition;
        current.Use();
        return new Vector2(
            Mathf.Clamp01((position.x - rect.x) / rect.width),
            Mathf.Clamp01((rect.yMax - position.y) / rect.height)
        );
    }

    private static float? Scroll(Rect rect, float value)
    {
        var current = Event.current;
        if (current.type != EventType.ScrollWheel || !Mouse.IsOver(rect))
        {
            return null;
        }

        var newValue = value - (current.delta.y / rect.height);
        current.Use();
        return newValue;
    }

    private void DrawPreviews(Rect rect)
    {
        var newRect = rect.LeftHalf();
        var oldRect = rect.RightHalf();
        GUI.DrawTexture(newRect, _previewChecker);
        GUI.DrawTexture(oldRect, _previewChecker);
        Widgets.DrawBoxSolid(newRect, Chosen);
        Widgets.DrawBoxSolid(oldRect, _oldColor);

        TooltipHandler.TipRegion(newRect, LanguageData.Settings.Color.New);
        TooltipHandler.TipRegion(oldRect, LanguageData.Settings.Color.Old);
        if (Widgets.ButtonInvisible(oldRect))
        {
            SetColor(_oldColor);
        }
    }

    private void DrawRecentColors(Rect rect)
    {
        var columns = (int)(rect.width / RecentSize);
        var count = Math.Min(RecentColors.Colors.Count, columns * (int)(rect.height / RecentSize));
        for (var i = 0; i < count; i++)
        {
            var color = RecentColors.Colors[i];
            var colorRect = new Rect(
                rect.x + (i % columns * RecentSize),
                rect.y + (i / columns * RecentSize),
                RecentSize,
                RecentSize
            );
            Widgets.DrawBoxSolid(colorRect, color);
            if (Mouse.IsOver(colorRect))
            {
                Widgets.DrawBox(colorRect);
            }
            if (Widgets.ButtonInvisible(colorRect))
            {
                SetColor(color);
            }
        }
    }

    private void DrawFields(Rect rect)
    {
        DrawFieldRow(rect.TakeTopPart(FieldHeight), LanguageData.Settings.Color.Hsv, _hsvFields);
        _ = rect.TakeTopPart(Gap);
        DrawFieldRow(rect.TakeTopPart(FieldHeight), LanguageData.Settings.Color.Rgb, _rgbFields);
        _ = rect.TakeTopPart(Gap);
        var labelWidth = rect.width / 5f;
        DrawFieldLabel(rect.TakeLeftPart(labelWidth), LanguageData.Settings.Color.Hex);
        _hexField.Draw(rect);

        MoveFocusWithTab();
    }

    private static void DrawFieldRow(Rect rect, string label, ColorPickerField<float>[] fields)
    {
        var width = rect.width / 5f;
        DrawFieldLabel(rect.TakeLeftPart(width), label);
        foreach (var field in fields)
        {
            field.Draw(rect.TakeLeftPart(width));
        }
    }

    private static void DrawFieldLabel(Rect rect, string label)
    {
        using (GUIScope.Font(GameFont.Tiny))
        using (GUIScope.TextAnchor(TextAnchor.MiddleCenter))
        using (GUIScope.Color(Color.gray))
        {
            Widgets.Label(rect, label);
        }
    }

    private void MoveFocusWithTab()
    {
        var current = Event.current;
        if (current.type != EventType.KeyDown || current.keyCode != KeyCode.Tab)
        {
            return;
        }

        var index = Array.IndexOf(_fieldIds, GUI.GetNameOfFocusedControl());
        GUI.FocusControl(
            _fieldIds[GenMath.PositiveMod(index + (current.shift ? -1 : 1), _fieldIds.Length)]
        );
        current.Use();
    }

    private void DrawButtons(Rect rect)
    {
        var isValid = _isValid(Chosen);
        var topRow = rect.TakeTopPart(ButtonHeight);
        var buttonWidth = (rect.width - Gap) / 2f;
        if (
            Widgets.ButtonText(
                topRow.LeftPartPixels(buttonWidth),
                LanguageData.Settings.Color.Apply,
                active: isValid
            )
        )
        {
            _ = Apply();
        }
        if (Widgets.ButtonText(topRow.RightPartPixels(buttonWidth), "CancelButton".Translate()))
        {
            Close();
        }

        _ = rect.TakeTopPart(Gap);
        if (Widgets.ButtonText(rect, "OK".Translate(), active: isValid) && Apply())
        {
            Close();
        }
    }

    /// <summary>Creates the textures that don't exist or that are outdated.</summary>
    internal void CreateTextures()
    {
        if (SquareTexture == null)
        {
            SquareTexture = CreateTexture(
                PickerSize,
                PickerSize,
                (x, y) =>
                    Color.HSVToRGB(_hue, x / (PickerSize - 1f), y / (PickerSize - 1f)) with
                    {
                        a = Chosen.a,
                    }
            );
        }
        if (OpacityTexture == null)
        {
            OpacityTexture = CreateTexture(
                1,
                PickerSize,
                (_, y) => Chosen with { a = y / (PickerSize - 1f) }
            );
        }
        if (HueTexture == null)
        {
            HueTexture = CreateTexture(
                1,
                PickerSize,
                (_, y) => Color.HSVToRGB(y / (PickerSize - 1f), 1f, 1f)
            );
        }
        if (_squareChecker == null)
        {
            _squareChecker = CreateTexture(PickerSize, PickerSize, CheckerPixel);
        }
        if (_stripChecker == null)
        {
            _stripChecker = CreateTexture(StripWidth, PickerSize, CheckerPixel);
        }
        if (_previewChecker == null)
        {
            _previewChecker = CreateTexture((int)PreviewSize, (int)PreviewSize, CheckerPixel);
        }
    }

    private static Color CheckerPixel(int x, int y) =>
        ((x / CheckerSize) + (y / CheckerSize)) % 2 == 0 ? Color.white : _checkerColor;

    private static Texture2D CreateTexture(int width, int height, Func<int, int, Color> pixel)
    {
        var pixels = new Color[width * height];
        for (var i = 0; i < pixels.Length; i++)
        {
            pixels[i] = pixel(i % width, i / width);
        }

        // Clamped, since the opposite edge would otherwise show at the ends of a strip.
        var texture = new Texture2D(width, height) { wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    private static void DestroyTexture(Texture2D? texture)
    {
        if (texture != null)
        {
            Object.Destroy(texture);
        }
    }

    private static ColorPickerField<float> Field(string id, Action<float> onTyped) =>
        new(
            id,
            value => value.ToString("0.##", CultureInfo.InvariantCulture),
            text =>
                float.TryParse(
                    text,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out var value
                ) && value is >= 0f and <= 1f
                    ? value
                    : null,
            onTyped
        );

    private static string ToHex(Color color)
    {
        Color32 bytes = color;
        return "#" + SettingUtility.ToHexColor(bytes.r, bytes.g, bytes.b, bytes.a);
    }

    private static Color? ParseHex(string text) =>
        SettingUtility.TryParseHexColor(text, out var components)
            ? new Color32(components.R, components.G, components.B, components.A)
            : null;
}
