// ColorPickerField.cs
// Copyright (c) 2018 Karel Kroeze
// Copyright (c) 2026 Alexander Krivács Schrøder
// Adapted from https://github.com/fluffy-mods/ColourPicker, see LICENSE in this folder.

namespace ilyvion.Laboratory.UI.ColorPicker;

/// <summary>A text field of the <see cref="Dialog_ColorPicker"/>.</summary>
/// <param name="id">The name of the control, for moving the keyboard focus to it.</param>
/// <param name="toText">Returns the text for a value.</param>
/// <param name="parse">Reads a value, or returns null for a text that isn't valid.</param>
/// <param name="onTyped">Called with each valid value that the player types.</param>
internal sealed class ColorPickerField<T>(
    string id,
    Func<T, string> toText,
    Func<string, T?> parse,
    Action<T> onTyped
)
    where T : struct
{
    private string _text = "";
    private bool _isTyping;

    public string Id => id;

    /// <summary>
    /// Shows <paramref name="value"/>, unless it comes from the text that the player is typing in
    /// this field, which stays as they typed it.
    /// </summary>
    public void Show(T value)
    {
        if (!_isTyping)
        {
            _text = toText(value);
        }
    }

    public void Draw(Rect rect)
    {
        string text;
        using (GUIScope.Color(parse(_text) == null ? Color.red : Color.white))
        {
            GUI.SetNextControlName(id);
            text = Widgets.TextField(rect, _text);
        }
        if (text == _text)
        {
            return;
        }

        _text = text;
        if (parse(text) is { } value)
        {
            _isTyping = true;
            try
            {
                onTyped(value);
            }
            finally
            {
                _isTyping = false;
            }
        }
    }
}
