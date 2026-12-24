// Copyright (c) 2023 bradson
// Copyright (c) 2024 Alexander Krivács Schrøder
// Taken from
// <https://github.com/bbradson/Adaptive-Storage-Framework/blob/main/Source/GUIScope.cs>
// and adapted to my needs

namespace ilyvion.Laboratory.UI;

[SinceVersion(0, 2, 0)]
public static class GUIScope
{
    private record struct WidgetGroupScope : IDisposable
    {
        public WidgetGroupScope(in Rect rect)
        {
            Widgets.BeginGroup(rect);
        }

        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                Widgets.EndGroup();
                _disposed = true;
            }
        }
    }

    private record struct TextAnchorScope : IDisposable
    {
        private readonly TextAnchor _original;

        public TextAnchorScope(TextAnchor anchor)
        {
            _original = Text.Anchor;
            Text.Anchor = anchor;
        }

        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                Text.Anchor = _original;
                _disposed = true;
            }
        }
    }

    private record struct WordWrapScope : IDisposable
    {
        private readonly bool _original;

        public WordWrapScope(bool wordWrap)
        {
            _original = Text.WordWrap;
            Text.WordWrap = wordWrap;
        }

        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                Text.WordWrap = _original;
                _disposed = true;
            }
        }
    }

    private record struct ColorScope : IDisposable
    {
        private readonly Color _original;

        public ColorScope(Color color)
        {
            _original = GUI.color;
            GUI.color = color;
        }

        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                GUI.color = _original;
                _disposed = true;
            }
        }
    }

    private record struct FontScope : IDisposable
    {
        private readonly GameFont _original;

        public FontScope(GameFont font)
        {
            _original = Text.Font;
            Text.Font = font;
        }

        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                Text.Font = _original;
                _disposed = true;
            }
        }
    }

    private record struct FontSizeScope : IDisposable
    {
        private readonly int _original;

        public FontSizeScope(int size)
        {
            var curFontStyle = Text.CurFontStyle;

            _original = curFontStyle.fontSize;
            curFontStyle.fontSize = size;
        }

        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                Text.CurFontStyle.fontSize = _original;
                _disposed = true;
            }
        }
    }

    private record struct FontStyleScope : IDisposable
    {
        private readonly FontStyle _original;

        public FontStyleScope(FontStyle fontStyle)
        {
            var curFontStyle = Text.CurFontStyle;

            _original = curFontStyle.fontStyle;
            curFontStyle.fontStyle = fontStyle;
        }

        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                Text.CurFontStyle.fontStyle = _original;
                _disposed = true;
            }
        }
    }

    private record struct CustomFontScope : IDisposable
    {
        private readonly string? _original;

        public CustomFontScope(string key)
        {
            _original = CustomFontManager.Instance.CurrentFontKey;
            CustomFontManager.Instance.UseFont(key);
        }

        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                CustomFontManager.Instance.SetCurrentFontKey(_original);
                _disposed = true;
            }
        }
    }

    private readonly record struct MultiScope : IDisposable
    {
        private readonly FontSizeScope? _fontSizeScope;
        private readonly FontScope? _fontScope;
        private readonly ColorScope? _colorScope;
        private readonly WordWrapScope? _wordWrapScope;
        private readonly TextAnchorScope? _textAnchorScope;

        public MultiScope(
            int? fontSize,
            GameFont? gameFont,
            Color? color,
            bool? wordWrap,
            TextAnchor? textAnchor
        )
        {
            if (gameFont.HasValue)
            {
                _fontScope = new FontScope(gameFont.Value);
            }
            if (fontSize.HasValue)
            {
                _fontSizeScope = new FontSizeScope(fontSize.Value);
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

        public void Dispose()
        {
            _fontSizeScope?.Dispose();
            _fontScope?.Dispose();
            _colorScope?.Dispose();
            _wordWrapScope?.Dispose();
            _textAnchorScope?.Dispose();
        }
    }

    [SinceVersion(0, 2, 0)]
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

    [SinceVersion(0, 2, 0)]
    public static IDisposable TextAnchor(TextAnchor textAnchor) => new TextAnchorScope(textAnchor);

    [SinceVersion(0, 2, 0)]
    public static IDisposable WordWrap(bool wordWrap) => new WordWrapScope(wordWrap);

    [SinceVersion(0, 2, 0)]
    public static IDisposable Color(Color color) => new ColorScope(color);

    [SinceVersion(0, 2, 0)]
    public static IDisposable Font(GameFont gameFont) => new FontScope(gameFont);

    [SinceVersion(0, 2, 0)]
    public static IDisposable FontSize(int fontSize) => new FontSizeScope(fontSize);

    [SinceVersion(0, 21, 0)]
    public static IDisposable FontStyle(FontStyle fontStyle) => new FontStyleScope(fontStyle);

    /// <summary>
    /// Draws text in the font registered for <paramref name="key"/> with
    /// <see cref="CustomFontManager.AddFont"/>, and goes back to the font that was in use before,
    /// custom or not, when disposed.
    /// </summary>
    [SinceVersion(0, 33, 0)]
    public static IDisposable CustomFont(string key) => new CustomFontScope(key);

    [SinceVersion(0, 3, 0)]
    public static IDisposable Multiple(
        int? fontSize = null,
        GameFont? gameFont = null,
        Color? color = null,
        bool? wordWrap = null,
        TextAnchor? textAnchor = null
    ) => new MultiScope(fontSize, gameFont, color, wordWrap, textAnchor);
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
}
