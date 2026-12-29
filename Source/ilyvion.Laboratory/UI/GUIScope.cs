// GUIScope.cs
// Copyright (c) 2023 bradson
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder
// Taken from
// <https://github.com/bbradson/Adaptive-Storage-Framework/blob/main/Source/GUIScope.cs>
// and adapted to my needs

namespace ilyvion.Laboratory.UI;

/// <summary>
/// Changes GUI state until the returned scope is disposed.
/// </summary>
/// <remarks>
/// The scopes are structs, so a <c>using</c> doesn't allocate. Don't dispose copies of a scope: each
/// copy restores the state. A <c>default</c> scope does nothing when disposed.
/// </remarks>
[SinceVersion(0, 2, 0)]
public static class GUIScope
{
    // A method can't be overloaded on its return type alone, so the factories that return a struct
    // differ from the obsolete ones in passing their argument with or without `in`.

#pragma warning disable CA1034 // Top-level names like ColorScope could clash with other mods' types.
    [SinceVersion(0, 35, 0)]
    public record struct WidgetGroupScope : IDisposable
    {
        internal WidgetGroupScope(in Rect rect)
        {
            Widgets.BeginGroup(rect);
        }

        private bool _active = true;

        [SinceVersion(0, 35, 0)]
        public void Dispose()
        {
            if (_active)
            {
                Widgets.EndGroup();
                _active = false;
            }
        }
    }

    [SinceVersion(0, 35, 0)]
    public record struct TextAnchorScope : IDisposable
    {
        private readonly TextAnchor _original;

        internal TextAnchorScope(TextAnchor anchor)
        {
            _original = Text.Anchor;
            Text.Anchor = anchor;
        }

        private bool _active = true;

        [SinceVersion(0, 35, 0)]
        public void Dispose()
        {
            if (_active)
            {
                Text.Anchor = _original;
                _active = false;
            }
        }
    }

    [SinceVersion(0, 35, 0)]
    public record struct WordWrapScope : IDisposable
    {
        private readonly bool _original;

        internal WordWrapScope(bool wordWrap)
        {
            _original = Text.WordWrap;
            Text.WordWrap = wordWrap;
        }

        private bool _active = true;

        [SinceVersion(0, 35, 0)]
        public void Dispose()
        {
            if (_active)
            {
                Text.WordWrap = _original;
                _active = false;
            }
        }
    }

    [SinceVersion(0, 35, 0)]
    public record struct ColorScope : IDisposable
    {
        private readonly Color _original;

        internal ColorScope(Color color)
        {
            _original = GUI.color;
            GUI.color = color;
        }

        private bool _active = true;

        [SinceVersion(0, 35, 0)]
        public void Dispose()
        {
            if (_active)
            {
                GUI.color = _original;
                _active = false;
            }
        }
    }

    [SinceVersion(0, 35, 0)]
    public record struct FontScope : IDisposable
    {
        private readonly GameFont _original;

        internal FontScope(GameFont font)
        {
            _original = Text.Font;
            Text.Font = font;
        }

        private bool _active = true;

        [SinceVersion(0, 35, 0)]
        public void Dispose()
        {
            if (_active)
            {
                Text.Font = _original;
                _active = false;
            }
        }
    }

    [SinceVersion(0, 35, 0)]
    public record struct FontSizeScope : IDisposable
    {
        private readonly int _original;

        internal FontSizeScope(int size)
        {
            var curFontStyle = Text.CurFontStyle;

            _original = curFontStyle.fontSize;
            curFontStyle.fontSize = size;
        }

        private bool _active = true;

        [SinceVersion(0, 35, 0)]
        public void Dispose()
        {
            if (_active)
            {
                Text.CurFontStyle.fontSize = _original;
                _active = false;
            }
        }
    }

    [SinceVersion(0, 35, 0)]
    public record struct FontStyleScope : IDisposable
    {
        private readonly FontStyle _original;

        internal FontStyleScope(FontStyle fontStyle)
        {
            var curFontStyle = Text.CurFontStyle;

            _original = curFontStyle.fontStyle;
            curFontStyle.fontStyle = fontStyle;
        }

        private bool _active = true;

        [SinceVersion(0, 35, 0)]
        public void Dispose()
        {
            if (_active)
            {
                Text.CurFontStyle.fontStyle = _original;
                _active = false;
            }
        }
    }

    [SinceVersion(0, 35, 0)]
    public record struct CustomFontScope : IDisposable
    {
        private readonly string? _original;

        internal CustomFontScope(string key)
        {
            _original = CustomFontManager.Instance.CurrentFontKey;
            CustomFontManager.Instance.UseFont(key);
        }

        private bool _active = true;

        [SinceVersion(0, 35, 0)]
        public void Dispose()
        {
            if (_active)
            {
                CustomFontManager.Instance.SetCurrentFontKey(_original);
                _active = false;
            }
        }
    }

    [SinceVersion(0, 37, 0)]
    public record struct EnabledScope : IDisposable
    {
        private readonly bool _original;

        internal EnabledScope(bool enabled)
        {
            _original = GUI.enabled;
            GUI.enabled = enabled;
        }

        private bool _active = true;

        [SinceVersion(0, 37, 0)]
        public void Dispose()
        {
            if (_active)
            {
                GUI.enabled = _original;
                _active = false;
            }
        }
    }

    [SinceVersion(0, 37, 0)]
    public record struct MatrixScope : IDisposable
    {
        private readonly Matrix4x4 _original;

        internal MatrixScope(Matrix4x4 matrix)
        {
            _original = GUI.matrix;
            GUI.matrix = matrix;
        }

        private bool _active = true;

        [SinceVersion(0, 37, 0)]
        public void Dispose()
        {
            if (_active)
            {
                GUI.matrix = _original;
                _active = false;
            }
        }
    }

    [SinceVersion(0, 35, 0)]
    public record struct MultiScope : IDisposable
    {
        // Not readonly or nullable: disposing a copy wouldn't mark the scope itself as disposed.
        private FontStyleScope _fontStyleScope;
        private FontSizeScope _fontSizeScope;
        private FontScope _fontScope;
        private ColorScope _colorScope;
        private WordWrapScope _wordWrapScope;
        private TextAnchorScope _textAnchorScope;

        internal MultiScope(
            int? fontSize,
            GameFont? gameFont,
            Color? color,
            bool? wordWrap,
            TextAnchor? textAnchor,
            FontStyle? fontStyle
        )
        {
            // The font size and style belong to the current font, so they are set after the font
            // and restored before it.
            if (gameFont.HasValue)
            {
                _fontScope = new FontScope(gameFont.Value);
            }
            if (fontSize.HasValue)
            {
                _fontSizeScope = new FontSizeScope(fontSize.Value);
            }
            if (fontStyle.HasValue)
            {
                _fontStyleScope = new FontStyleScope(fontStyle.Value);
            }
            if (color.HasValue)
            {
                _colorScope = new ColorScope(color.Value);
            }
            if (wordWrap.HasValue)
            {
                _wordWrapScope = new WordWrapScope(wordWrap.Value);
            }
            if (textAnchor.HasValue)
            {
                _textAnchorScope = new TextAnchorScope(textAnchor.Value);
            }
        }

        [SinceVersion(0, 35, 0)]
        public void Dispose()
        {
            _fontStyleScope.Dispose();
            _fontSizeScope.Dispose();
            _fontScope.Dispose();
            _colorScope.Dispose();
            _wordWrapScope.Dispose();
            _textAnchorScope.Dispose();
        }
    }
#pragma warning restore CA1034

    [SinceVersion(0, 35, 0)]
    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
    public static WidgetGroupScope WidgetGroup(Rect rect) => new(rect);

    [SinceVersion(0, 2, 0)]
    [Obsolete(
        "Pass the rect without in to use the overload that returns a WidgetGroupScope. "
            + "Will be removed in 0.40.0."
    )]
    public static IDisposable WidgetGroup(in Rect rect) => new WidgetGroupScope(rect);

    [SinceVersion(0, 2, 0)]
    public static ScrollViewScope ScrollView(
        Rect outRect,
        ScrollViewStatus scrollViewStatus,
        bool showScrollbars = true
    ) =>
        new(
            outRect,
            scrollViewStatus ?? throw new ArgumentNullException(nameof(scrollViewStatus)),
            showScrollbars
        );

    [SinceVersion(0, 35, 0)]
    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
    public static TextAnchorScope TextAnchor(in TextAnchor textAnchor) => new(textAnchor);

    [SinceVersion(0, 2, 0)]
    [Obsolete(
        "Use the overload that returns a TextAnchorScope, which C# 13 and later choose by default. "
            + "Will be removed in 0.40.0."
    )]
    public static IDisposable TextAnchor(TextAnchor textAnchor) => new TextAnchorScope(textAnchor);

    [SinceVersion(0, 35, 0)]
    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
    public static WordWrapScope WordWrap(in bool wordWrap) => new(wordWrap);

    [SinceVersion(0, 2, 0)]
    [Obsolete(
        "Use the overload that returns a WordWrapScope, which C# 13 and later choose by default. "
            + "Will be removed in 0.40.0."
    )]
    public static IDisposable WordWrap(bool wordWrap) => new WordWrapScope(wordWrap);

    [SinceVersion(0, 35, 0)]
    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
    public static ColorScope Color(in Color color) => new(color);

    [SinceVersion(0, 2, 0)]
    [Obsolete(
        "Use the overload that returns a ColorScope, which C# 13 and later choose by default. "
            + "Will be removed in 0.40.0."
    )]
    public static IDisposable Color(Color color) => new ColorScope(color);

    [SinceVersion(0, 35, 0)]
    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
    public static FontScope Font(in GameFont gameFont) => new(gameFont);

    [SinceVersion(0, 2, 0)]
    [Obsolete(
        "Use the overload that returns a FontScope, which C# 13 and later choose by default. "
            + "Will be removed in 0.40.0."
    )]
    public static IDisposable Font(GameFont gameFont) => new FontScope(gameFont);

    [SinceVersion(0, 35, 0)]
    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
    public static FontSizeScope FontSize(in int fontSize) => new(fontSize);

    [SinceVersion(0, 2, 0)]
    [Obsolete(
        "Use the overload that returns a FontSizeScope, which C# 13 and later choose by default. "
            + "Will be removed in 0.40.0."
    )]
    public static IDisposable FontSize(int fontSize) => new FontSizeScope(fontSize);

    [SinceVersion(0, 35, 0)]
    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
    public static FontStyleScope FontStyle(in FontStyle fontStyle) => new(fontStyle);

    [SinceVersion(0, 21, 0)]
    [Obsolete(
        "Use the overload that returns a FontStyleScope, which C# 13 and later choose by default. "
            + "Will be removed in 0.40.0."
    )]
    public static IDisposable FontStyle(FontStyle fontStyle) => new FontStyleScope(fontStyle);

    /// <summary>
    /// Draws text in the font registered for <paramref name="key"/> with
    /// <see cref="CustomFontManager.AddFont"/>, and goes back to the font that was in use before,
    /// custom or not, when disposed.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
    public static CustomFontScope CustomFont(in string key) => new(key);

    /// <inheritdoc cref="CustomFont(in string)"/>
    [SinceVersion(0, 33, 0)]
    [Obsolete(
        "Use the overload that returns a CustomFontScope, which C# 13 and later choose by default. "
            + "Will be removed in 0.40.0."
    )]
    public static IDisposable CustomFont(string key) => new CustomFontScope(key);

    /// <summary>
    /// Sets <see cref="GUI.enabled"/>, and restores it when disposed. Inside a scope that disables
    /// controls, <c>Enabled(true)</c> enables them again.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public static EnabledScope Enabled(bool enabled) => new(enabled);

    /// <summary>
    /// Replaces <see cref="GUI.matrix"/>, and restores it when disposed. The game's UI scale is part
    /// of that matrix, so multiply with the current one to keep it.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public static MatrixScope Matrix(Matrix4x4 matrix) => new(matrix);

    [SinceVersion(0, 35, 0)]
    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
    public static MultiScope Multiple(
        int? fontSize = null,
        GameFont? gameFont = null,
        Color? color = null,
        bool? wordWrap = null,
        TextAnchor? textAnchor = null,
        FontStyle? fontStyle = null
    ) => new(fontSize, gameFont, color, wordWrap, textAnchor, fontStyle);

    // Without default values, so that calls that leave out arguments aren't ambiguous before C# 13.
    [SinceVersion(0, 3, 0)]
    [Obsolete(
        "Use the overload that returns a MultiScope, which C# 13 and later choose by default. "
            + "Will be removed in 0.40.0."
    )]
    public static IDisposable Multiple(
        int? fontSize,
        GameFont? gameFont,
        Color? color,
        bool? wordWrap,
        TextAnchor? textAnchor
    ) => new MultiScope(fontSize, gameFont, color, wordWrap, textAnchor, null);
}

[SinceVersion(0, 2, 0)]
public class ScrollViewStatus
{
    internal Vector2 Position;
    internal float Height;
    internal bool Disposed;
}

[SinceVersion(0, 2, 0)]
public readonly record struct ScrollViewScope : IDisposable
{
    private readonly ScrollViewStatus _scrollViewStatus;

    private readonly float _outRectHeight;

#pragma warning disable IDE0032 // Use auto property
    private readonly Rect _viewRect;
#pragma warning restore IDE0032 // Use auto property
    [SinceVersion(0, 2, 0)]
    public Rect ViewRect => _viewRect;

    [SinceVersion(0, 2, 0)]
    public ref float Height => ref _scrollViewStatus.Height;

    [SinceVersion(0, 2, 0)]
    public ScrollViewScope(Rect outRect, ScrollViewStatus scrollViewStatus, bool showScrollbars)
    {
        _scrollViewStatus =
            scrollViewStatus ?? throw new ArgumentNullException(nameof(scrollViewStatus));
        _outRectHeight = outRect.height;
        _viewRect = new(0f, 0f, outRect.width, Math.Max(Height, _outRectHeight));
        if (Height - 0.1f >= outRect.height)
        {
            _viewRect.width -= 16f;
        }

        Height = 0f;
        ResetForNewScope(_scrollViewStatus);
        Widgets.BeginScrollView(outRect, ref _scrollViewStatus.Position, _viewRect, showScrollbars);
    }

    [SinceVersion(0, 2, 0)]
    public void Dispose()
    {
        if (TryMarkDisposed(_scrollViewStatus))
        {
            Widgets.EndScrollView();
        }
    }

    /// <summary>
    /// Marks <paramref name="scrollViewStatus"/> as not yet disposed, so a status object reused
    /// across multiple <see cref="ScrollViewScope"/> instances gets its own <see cref="Dispose"/>
    /// call honored instead of being permanently skipped by a previous scope's disposal.
    /// </summary>
    internal static void ResetForNewScope(ScrollViewStatus scrollViewStatus) =>
        scrollViewStatus.Disposed = false;

    /// <summary>
    /// Marks <paramref name="scrollViewStatus"/> as disposed and reports whether this call is
    /// the one that did so, so <see cref="Dispose"/> ends the scroll view at most once.
    /// </summary>
    internal static bool TryMarkDisposed(ScrollViewStatus scrollViewStatus)
    {
        if (scrollViewStatus.Disposed)
        {
            return false;
        }

        scrollViewStatus.Disposed = true;
        return true;
    }

    [SinceVersion(0, 2, 0)]
    public bool CanCull(float entryHeight, float entryY) =>
        IsOutsideViewport(_scrollViewStatus.Position.y, _outRectHeight, entryHeight, entryY);

    /// <summary>
    /// Whether an entry is entirely outside the viewport that shows
    /// [<paramref name="scrollY"/>, <paramref name="scrollY"/> + <paramref name="viewportHeight"/>].
    /// An entry touching either edge counts as visible.
    /// </summary>
    internal static bool IsOutsideViewport(
        float scrollY,
        float viewportHeight,
        float entryHeight,
        float entryY
    ) => entryY + entryHeight < scrollY || entryY > scrollY + viewportHeight;

    /// <summary>
    /// Gets the rows of a list with rows of equal height that are at least partly visible, so that
    /// a long list only has to loop over those: from <paramref name="first"/> up to, but not
    /// including, <paramref name="end"/>. They are equal if no row is visible.
    /// </summary>
    /// <remarks>
    /// Set <see cref="Height"/> to the height of all rows, not just the visible ones.
    /// </remarks>
    /// <param name="count">The number of rows in the list.</param>
    /// <param name="rowHeight">The height of each row, including any gap below it.</param>
    /// <param name="first">The index of the first visible row.</param>
    /// <param name="end">The index after that of the last visible row.</param>
    /// <param name="listY">Where the first row of the list starts in the scroll view.</param>
    [SinceVersion(0, 37, 0)]
    public void VisibleRange(
        int count,
        float rowHeight,
        out int first,
        out int end,
        float listY = 0f
    ) =>
        (first, end) = RowsInViewport(
            _scrollViewStatus.Position.y - listY,
            _outRectHeight,
            count,
            rowHeight
        );

    /// <summary>
    /// The rows that <see cref="IsOutsideViewport"/> counts as visible, for a list that starts at
    /// 0, as the first index and the one after the last.
    /// </summary>
    internal static (int First, int End) RowsInViewport(
        float scrollY,
        float viewportHeight,
        int count,
        float rowHeight
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rowHeight);

        var first = Math.Ceiling((double)scrollY / rowHeight) - 1;
        var end = Math.Floor(((double)scrollY + viewportHeight) / rowHeight) + 1;

        // Limited before the conversion, since a double outside the range of int doesn't convert.
        var firstIndex = (int)Math.Min(Math.Max(first, 0), count);
        var endIndex = (int)Math.Min(Math.Max(end, firstIndex), count);
        return (firstIndex, endIndex);
    }
}
