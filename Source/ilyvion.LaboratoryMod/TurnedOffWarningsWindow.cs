// TurnedOffWarningsWindow.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// Lists the version warnings the player turned off, with buttons that turn them back on.
/// </summary>
internal sealed class TurnedOffWarningsWindow : Window
{
    private const float TitleHeight = 40f;
    private const float MinRowHeight = 34f;
    private const float ButtonHeight = 30f;
    private const float RowButtonWidth = 130f;
    private const float Gap = 10f;
    private const float FooterHeight = 35f;
    private const float FooterButtonWidth = 200f;

    private readonly IlyvionsLaboratorySettings _settings;
    private readonly ScrollViewStatus _scrollStatus = new();

    public override Vector2 InitialSize =>
        new(Mathf.Min(700f, Verse.UI.screenWidth), Mathf.Min(520f, Verse.UI.screenHeight));

    public TurnedOffWarningsWindow(IlyvionsLaboratorySettings settings)
    {
        _settings = settings;

        doCloseX = true;
        forcePause = true;
        absorbInputAroundWindow = true;
    }

    public override void DoWindowContents(Rect inRect)
    {
        // A window starts with the font that the one drawn before it ended with.
        using var font = GUIScope.Font(GameFont.Small);
        using (GUIScope.Font(GameFont.Medium))
        {
            Widgets.Label(
                new Rect(inRect.x, inRect.y, inRect.width, TitleHeight),
                LanguageData.VersionCheck.TurnedOff.Title
            );
        }
        inRect.yMin += TitleHeight;

        if (_settings.AcknowledgedVersionMismatches.Count == 0)
        {
            Widgets.Label(inRect, LanguageData.VersionCheck.TurnedOff.Empty);
            return;
        }

        var footerRect = new Rect(
            inRect.xMax - FooterButtonWidth,
            inRect.yMax - FooterHeight,
            FooterButtonWidth,
            FooterHeight
        );
        inRect.yMax = footerRect.y - Gap;
        DoList(inRect);

        if (Widgets.ButtonText(footerRect, LanguageData.VersionCheck.TurnedOff.TurnAllBackOn))
        {
            _settings.AcknowledgedVersionMismatches.Clear();
        }
    }

    private void DoList(Rect rect)
    {
        using var scrollView = GUIScope.ScrollView(rect, _scrollStatus);
        var width = scrollView.ViewRect.width;
        var curY = 0f;
        AcknowledgedVersionMismatch? turnedBackOn = null;
        foreach (var entry in _settings.AcknowledgedVersionMismatches)
        {
            var text = entry.Description;
            var textWidth = width - RowButtonWidth - (2f * Gap);
            var height = Mathf.Max(MinRowHeight, Verse.Text.CalcHeight(text, textWidth) + 4f);
            var rowRect = new Rect(0f, curY, width, height);
            Widgets.DrawHighlightIfMouseover(rowRect);

            using (GUIScope.TextAnchor(TextAnchor.MiddleLeft))
            {
                Widgets.Label(new Rect(Gap, curY, textWidth, height), text);
            }

            var buttonRect = new Rect(
                width - RowButtonWidth,
                curY + ((height - ButtonHeight) / 2f),
                RowButtonWidth,
                ButtonHeight
            );
            if (Widgets.ButtonText(buttonRect, LanguageData.VersionCheck.TurnedOff.TurnBackOn))
            {
                turnedBackOn = entry;
            }
            curY += height;
        }
        scrollView.Height = curY;

        if (turnedBackOn != null)
        {
            _ = _settings.AcknowledgedVersionMismatches.Remove(turnedBackOn);
        }
    }
}
