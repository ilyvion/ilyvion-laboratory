// MarkdownLiteTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class MarkdownLiteTests
{
    [Test]
    public static void ConvertsBold() =>
        Expect.AreEqual("<b>bold</b>", MarkdownLite.ToRichText("**bold**"));

    [Test]
    public static void ConvertsAsteriskItalic() =>
        Expect.AreEqual("<i>italic</i>", MarkdownLite.ToRichText("*italic*"));

    [Test]
    public static void ConvertsUnderscoreItalic() =>
        Expect.AreEqual("<i>italic</i>", MarkdownLite.ToRichText("_italic_"));

    // Regression guard: underscores inside a word used to be taken for italics.
    [Test]
    public static void UnderscoresInsideAWordAreNotReformattedAsItalic() =>
        Expect.AreEqual(
            "Renamed some_def_name to _other_def.",
            MarkdownLite.ToRichText("Renamed some_def_name to _other_def.")
        );

    [Test]
    public static void UnderscoreItalicKeepsUnderscoresInsideItsWords() =>
        Expect.AreEqual(
            "<i>some_def_name is gone</i>",
            MarkdownLite.ToRichText("_some_def_name is gone_")
        );

    [Test]
    public static void ConvertsUnderscoreItalicNextToPunctuationAndOtherFormatting() =>
        Expect.AreEqual(
            "(<i>one</i>), <b>two</b><i>three</i>.",
            MarkdownLite.ToRichText("(_one_), **two**_three_.")
        );

    // Regression guard: emphasis inside other emphasis used to keep its asterisks and underscores.
    [TestCase("**a *b* c**", ExpectedResult = "<b>a <i>b</i> c</b>")]
    [TestCase("**a _b_ c**", ExpectedResult = "<b>a <i>b</i> c</b>")]
    [TestCase("*a **b** c*", ExpectedResult = "<i>a <b>b</b> c</i>")]
    [TestCase("_a **b** c_", ExpectedResult = "<i>a <b>b</b> c</i>")]
    [TestCase("*a _b_ c*", ExpectedResult = "<i>a <i>b</i> c</i>")]
    [TestCase("_a *b* c_", ExpectedResult = "<i>a <i>b</i> c</i>")]
    [TestCase("*a **b _c_** d*", ExpectedResult = "<i>a <b>b <i>c</i></b> d</i>")]
    public static string ConvertsEmphasisInsideEmphasis(string markdown) =>
        MarkdownLite.ToRichText(markdown);

    // Regression guard: runs of three asterisks used to be split in the wrong place.
    [TestCase("***a***", ExpectedResult = "<b><i>a</i></b>")]
    [TestCase("***a* b**", ExpectedResult = "<b><i>a</i> b</b>")]
    [TestCase("***a** b*", ExpectedResult = "<i><b>a</b> b</i>")]
    [TestCase("**a *b***", ExpectedResult = "<b>a <i>b</i></b>")]
    [TestCase("*a **b***", ExpectedResult = "<i>a <b>b</b></i>")]
    [TestCase("***a*** and ***b***", ExpectedResult = "<b><i>a</i></b> and <b><i>b</i></b>")]
    public static string ConvertsBoldAndItalicThatStartOrEndTogether(string markdown) =>
        MarkdownLite.ToRichText(markdown);

    [TestCase("**2 * 3**", ExpectedResult = "<b>2 * 3</b>")]
    [TestCase("**2*3** and *x*", ExpectedResult = "<b>2*3</b> and <i>x</i>")]
    [TestCase("**a** b **c**", ExpectedResult = "<b>a</b> b <b>c</b>")]
    public static string BoldKeepsASingleAsteriskAndEndsAtTheNextPair(string markdown) =>
        MarkdownLite.ToRichText(markdown);

    [Test]
    public static void ConvertsInlineCodeToColoredText() =>
        Expect.AreEqual("<color=#8caaee>code</color>", MarkdownLite.ToRichText("`code`"));

    [Test]
    public static void LiteralAsterisksInsideInlineCodeAreNotReformattedAsBold() =>
        Expect.AreEqual("<color=#8caaee>**bold**</color>", MarkdownLite.ToRichText("`**bold**`"));

    [Test]
    public static void ConvertsLinksToPlainStyledText() =>
        Expect.AreEqual(
            "<color=#8caaee>label</color>",
            MarkdownLite.ToRichText("[label](https://example.com)")
        );

    [Test]
    public static void ConvertsLinksWithABracketedTagPrefixInTheLabel() =>
        Expect.AreEqual(
            "<color=#8caaee>[JGH] Colony Manager retexture</color>",
            MarkdownLite.ToRichText(
                "[[JGH] Colony Manager retexture](https://steamcommunity.com/sharedfiles/filedetails/?id=2603340242)"
            )
        );

    [Test]
    public static void BackslashEscapesRenderTheLiteralCharacter() =>
        Expect.AreEqual("Log*Once", MarkdownLite.ToRichText(@"Log\*Once"));

    [Test]
    public static void EscapedAsteriskDoesNotTriggerItalic() =>
        Expect.AreEqual("a *b* c", MarkdownLite.ToRichText(@"a \*b\* c"));

    [Test]
    public static void LiteralAngleBracketsAreEscapedSoTheyRenderInsteadOfBeingSwallowed() =>
        Expect.AreEqual(
            "‹ThingDef ParentName=\"x\"›",
            MarkdownLite.ToRichText("<ThingDef ParentName=\"x\">")
        );

    [Test]
    public static void EscapedAngleBracketsAlsoRenderAsTheLookalike() =>
        Expect.AreEqual("‹b›", MarkdownLite.ToRichText(@"\<b\>"));

    [Test]
    public static void PlainTextIsUnchanged() =>
        Expect.AreEqual(
            "plain text, nothing special.",
            MarkdownLite.ToRichText("plain text, nothing special.")
        );

    [Test]
    public static void ConvertsNakedUrlsToStyledText() =>
        Expect.AreEqual(
            "See <color=#8caaee>https://example.com</color> for details.",
            MarkdownLite.ToRichText("See https://example.com for details.")
        );

    [Test]
    public static void NakedUrlTrailingPunctuationStaysOutsideTheStyledSpan() =>
        Expect.AreEqual(
            "(<color=#8caaee>https://example.com</color>)",
            MarkdownLite.ToRichText("(https://example.com)")
        );

    // Regression guard: underscores in a URL used to be taken for italics, which garbled the URL.
    [Test]
    public static void UnderscoresInANakedUrlAreNotReformattedAsItalic() =>
        Expect.AreEqual(
            "<color=#8caaee>https://example.com/some_file_name</color>",
            MarkdownLite.ToRichText("https://example.com/some_file_name")
        );

    // Regression guard: a link inside bold text used to be shown as its raw Markdown.
    [Test]
    public static void ConvertsALinkInsideBold() =>
        Expect.AreEqual(
            "<b>See <color=#8caaee>label</color></b>",
            MarkdownLite.ToRichText("**See [label](https://example.com)**")
        );

    // Regression guard: formatting nested in other formatting used to turn into a private-use
    // placeholder character.
    [Test]
    public static void ConvertsFormattingInsideALinkLabel() =>
        Expect.AreEqual(
            "<color=#8caaee><b>bold</b> <color=#8caaee>code</color></color>",
            MarkdownLite.ToRichText("[**bold** `code`](https://example.com)")
        );

    [Test]
    public static void ConvertsANakedUrlInsideBold() =>
        Expect.AreEqual(
            "<b><color=#8caaee>https://example.com</color></b>",
            MarkdownLite.ToRichText("**https://example.com**")
        );

    [Test]
    public static void NakedUrlKeepsBalancedParentheses() =>
        Expect.AreEqual(
            "(<color=#8caaee>https://example.com/a_(b)</color>)",
            MarkdownLite.ToRichText("(https://example.com/a_(b))")
        );

    [Test]
    public static void NakedUrlInAngleBracketsDoesNotIncludeTheClosingBracket() =>
        Expect.AreEqual(
            "‹<color=#8caaee>https://example.com</color>›",
            MarkdownLite.ToRichText("<https://example.com>")
        );

    // Expects text to have exactly one link, with the given label (rich text tags included) and URL.
    private static void ExpectLink(string label, string url, MarkdownText text)
    {
        Expect.AreEqual(1, text.Links.Count);
        var link = text.Links[0];
        Expect.AreEqual(label, text.RichText[link.Start..link.End]);
        Expect.AreEqual(url, link.Url);
    }

    [Test]
    public static void LabeledLinkKeepsItsUrl() =>
        ExpectLink(
            "label",
            "https://example.com/some_file_name",
            MarkdownLite.ToText("See the **bold** [label](https://example.com/some_file_name).")
        );

    [Test]
    public static void LinkUrlKeepsParenthesesAndLeavesOutTheTitle() =>
        ExpectLink(
            "label",
            "https://example.com/a_(b)",
            MarkdownLite.ToText("[label](https://example.com/a_(b) \"Title\")")
        );

    [Test]
    public static void NakedUrlLinksToItself() =>
        ExpectLink(
            "https://example.com",
            "https://example.com",
            MarkdownLite.ToText("See https://example.com.")
        );

    [Test]
    public static void EscapedCharactersInAUrlAreRestored() =>
        ExpectLink(
            "https://example.com/a_b",
            "https://example.com/a_b",
            MarkdownLite.ToText(@"\*Escaped\* https://example.com/a\_b")
        );

    [Test]
    public static void LinkNestedInFormattingCoversItsLabel() =>
        ExpectLink(
            "a <b>b</b>",
            "https://example.com",
            MarkdownLite.ToText("Before\n*See [a **b**](https://example.com)*")
        );

    [Test]
    public static void LinkInABlockquoteCoversItsLabelAfterToTextJoinsTheBlocks() =>
        ExpectLink(
            "label",
            "https://example.com",
            MarkdownLite.ToText("Before\n> First\n> [label](https://example.com)\nAfter")
        );

    [Test]
    public static void LinksInInlineCodeAreNotClickable() =>
        Expect.AreEqual(0, MarkdownLite.ToText("`https://example.com`").Links.Count);

    [Test]
    public static void RelativeAndFileLinksAreStyledButNotClickable()
    {
        var text = MarkdownLite.ToText("[a](docs/a.md) [b](/etc/b) [c](file:///etc/c)");

        Expect.AreEqual(0, text.Links.Count);
        Expect.AreEqual(
            "<color=#8caaee>a</color> <color=#8caaee>b</color> <color=#8caaee>c</color>",
            text.RichText
        );
    }

    [Test]
    public static void ToBlocksSplitsAGitHubAdmonitionOutAsItsOwnBlockquoteBlock()
    {
        var blocks = MarkdownLite.ToBlocks(
            "> [!IMPORTANT]\n> This release requires an update to ilyvion's Laboratory!"
        );

        Expect.AreEqual(1, blocks.Count);
        Expect.IsTrue(blocks[0].IsBlockquote);
        Expect.AreEqual(AdmonitionKind.Important, blocks[0].Admonition);
        Expect.AreEqual(
            "This release requires an update to ilyvion's Laboratory!",
            blocks[0].RichText
        );
    }

    [Test]
    public static void ToBlocksAdmonitionBodyStillGetsInlineFormatting()
    {
        var blocks = MarkdownLite.ToBlocks("> [!NOTE]\n> See **the docs**.");

        Expect.AreEqual(1, blocks.Count);
        Expect.AreEqual(AdmonitionKind.Note, blocks[0].Admonition);
        Expect.AreEqual("See <b>the docs</b>.", blocks[0].RichText);
    }

    [Test]
    public static void ToBlocksPlainBlockquoteWithoutAnAdmonitionMarkerHasNoneAdmonition()
    {
        var blocks = MarkdownLite.ToBlocks("> Just a quote.");

        Expect.AreEqual(1, blocks.Count);
        Expect.IsTrue(blocks[0].IsBlockquote);
        Expect.AreEqual(AdmonitionKind.None, blocks[0].Admonition);
        Expect.AreEqual("Just a quote.", blocks[0].RichText);
    }

    [Test]
    public static void ToBlocksTextAroundABlockquoteBecomesSeparateTextBlocks()
    {
        var blocks = MarkdownLite.ToBlocks("Before\n> [!WARNING]\n> Careful.\nAfter");

        Expect.AreEqual(3, blocks.Count);
        Expect.IsFalse(blocks[0].IsBlockquote);
        Expect.AreEqual("Before", blocks[0].RichText);
        Expect.IsTrue(blocks[1].IsBlockquote);
        Expect.AreEqual(AdmonitionKind.Warning, blocks[1].Admonition);
        Expect.AreEqual("Careful.", blocks[1].RichText);
        Expect.IsFalse(blocks[2].IsBlockquote);
        Expect.AreEqual("After", blocks[2].RichText);
    }

    [Test]
    public static void ToRichTextFoldsABlockquoteInAsItalicizedInlineText() =>
        Expect.AreEqual("<i>Careful.</i>", MarkdownLite.ToRichText("> [!IMPORTANT]\n> Careful."));
}
