// VersionMismatchDialog.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using ilyvion.Laboratory.UI;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// Warns about version mismatches, mods that aren't active and mods that load too early, with buttons
/// that open the pages of the affected mods. If the player doesn't want to be warned about them
/// again, closing it passes them to the <c>acknowledge</c> callback.
/// </summary>
internal sealed class VersionMismatchDialog : Window
{
    private const float Gap = 10f;
    private const float FooterHeight = 35f;
    private const float CloseButtonWidth = 160f;

    private readonly List<VersionMismatch> _mismatches;
    private readonly List<ModPages> _pages;
    private readonly Action<List<VersionMismatch>> _acknowledge;
    private readonly ScrollViewStatus _scrollStatus = new();

    internal string Text { get; }

    internal bool DontWarnAgain;

    public override Vector2 InitialSize =>
        new(Mathf.Min(700f, Verse.UI.screenWidth), Mathf.Min(520f, Verse.UI.screenHeight));

    public VersionMismatchDialog(
        List<VersionMismatch> mismatches,
        List<ModPages> pages,
        Action<List<VersionMismatch>> acknowledge
    )
    {
        _mismatches = mismatches;
        _pages = pages;
        _acknowledge = acknowledge;
        Text = Describe(mismatches);

        forcePause = true;
        absorbInputAroundWindow = true;
        onlyOneOfTypeAllowed = false;
        forceCatchAcceptAndCancelEventEvenIfUnfocused = true;
    }

    private static string Describe(List<VersionMismatch> mismatches)
    {
        // The lines are translations inside another one, so the names are only inserted at the end.
        VerbatimDetails details = new();
        var paragraphs = new List<string>();

        var missing = mismatches.Where(m => m.IsMissing).ToList();
        if (missing.Count > 0)
        {
            paragraphs.Add(
                LanguageData.VersionCheck.Dialog.MissingText(
                    ToLines(
                        missing,
                        m =>
                            m.TargetMod.Installed == null
                                ? LanguageData.VersionCheck.Dialog.NotInstalled(
                                    details.Add(m.RequiringModName),
                                    details.Add(m.TargetMod.Name)
                                )
                                : LanguageData.VersionCheck.Dialog.NotActive(
                                    details.Add(m.RequiringModName),
                                    details.Add(m.TargetMod.Name)
                                )
                    )
                )
            );
        }

        var tooEarly = mismatches.Where(m => m.LoadsTooEarly).ToList();
        if (tooEarly.Count > 0)
        {
            paragraphs.Add(
                LanguageData.VersionCheck.Dialog.LoadOrderText(
                    ToLines(
                        tooEarly,
                        m =>
                            LanguageData.VersionCheck.Dialog.LoadsTooEarly(
                                details.Add(m.RequiringModName),
                                details.Add(m.TargetMod.Name)
                            )
                    )
                )
            );
        }

        var tooOld = mismatches
            .Where(m => !m.IsMissing && !m.LoadsTooEarly && !m.IsTooNew)
            .ToList();
        if (tooOld.Count > 0)
        {
            paragraphs.Add(
                LanguageData.VersionCheck.Dialog.Text(
                    ToLines(
                        tooOld,
                        m =>
                            LanguageData.VersionCheck.Dialog.Requirement(
                                details.Add(m.RequiringModName),
                                details.Add(m.TargetMod.Name),
                                m.Limit.ToString(),
                                details.Add(m.ActualVersion)
                            )
                    )
                )
            );
        }

        var tooNew = mismatches.Where(m => m.IsTooNew).ToList();
        if (tooNew.Count > 0)
        {
            paragraphs.Add(
                LanguageData.VersionCheck.Dialog.TooNewText(
                    ToLines(
                        tooNew,
                        m =>
                            LanguageData.VersionCheck.Dialog.MaxVersion(
                                details.Add(m.RequiringModName),
                                details.Add(m.TargetMod.Name),
                                m.Limit.ToString(),
                                details.Add(m.ActualVersion)
                            )
                    )
                )
            );
        }

        return details.InsertInto(string.Join("\n\n", paragraphs));
    }

    private static string ToLines(
        List<VersionMismatch> mismatches,
        Func<VersionMismatch, string> describe
    ) => string.Join("\n", mismatches.Select(m => "\t- " + describe(m)));

    public override void DoWindowContents(Rect inRect)
    {
        using var font = GUIScope.Font(GameFont.Small);
        var footerRect = new Rect(inRect.x, inRect.yMax - FooterHeight, inRect.width, FooterHeight);
        DoFooter(footerRect);

        inRect.yMax = footerRect.y - Gap;
        using var scrollView = GUIScope.ScrollView(inRect, _scrollStatus);
        var width = scrollView.ViewRect.width;
        var textRect = new Rect(0f, 0f, width, Verse.Text.CalcHeight(Text, width));
        Widgets.Label(textRect, Text);

        var curY = textRect.yMax + Gap;
        foreach (var pages in _pages)
        {
            DoPages(new Rect(0f, curY, width, ModPages.RowHeight), pages);
            curY += ModPages.RowHeight;
        }
        scrollView.Height = curY;
    }

    private static void DoPages(Rect rect, ModPages pages)
    {
        Widgets.DrawHighlightIfMouseover(rect);

        ModPages.DrawButtons(ref rect, pages.Links);
        rect.xMin += 4f;
        using (GUIScope.Multiple(wordWrap: false, textAnchor: TextAnchor.MiddleLeft))
        {
            Widgets.Label(rect, pages.ModName.Truncate(rect.width));
        }
    }

    private void DoFooter(Rect rect)
    {
        var closeRect = new Rect(
            rect.xMax - CloseButtonWidth,
            rect.y,
            CloseButtonWidth,
            rect.height
        );
        if (Widgets.ButtonText(closeRect, "OK".Translate()))
        {
            Close();
        }

        var checkboxRect = new Rect(rect.x, rect.y, closeRect.x - rect.x - (2f * Gap), rect.height);
        TooltipHandler.TipRegion(checkboxRect, LanguageData.VersionCheck.Dialog.DontWarnAgain.Tip);
        Widgets.CheckboxLabeled(
            checkboxRect,
            LanguageData.VersionCheck.Dialog.DontWarnAgain.Self,
            ref DontWarnAgain
        );
    }

    public override void PostClose()
    {
        base.PostClose();
        if (DontWarnAgain)
        {
            _acknowledge(_mismatches);
        }
    }
}
