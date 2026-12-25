// MarkdownLiteTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class MarkdownLiteTests
{
    [Fact]
    public static void ConvertsBold() =>
        Assert.Equal("<b>bold</b>", MarkdownLite.ToRichText("**bold**"));

    [Fact]
    public static void ConvertsAsteriskItalic() =>
        Assert.Equal("<i>italic</i>", MarkdownLite.ToRichText("*italic*"));

    [Fact]
    public static void ConvertsUnderscoreItalic() =>
        Assert.Equal("<i>italic</i>", MarkdownLite.ToRichText("_italic_"));

    // Regression guard: underscores inside a word used to be taken for italics.
    [Fact]
    public static void UnderscoresInsideAWordAreNotReformattedAsItalic() =>
        Assert.Equal(
            "Renamed some_def_name to _other_def.",
            MarkdownLite.ToRichText("Renamed some_def_name to _other_def.")
        );

    [Fact]
    public static void UnderscoreItalicKeepsUnderscoresInsideItsWords() =>
        Assert.Equal(
            "<i>some_def_name is gone</i>",
            MarkdownLite.ToRichText("_some_def_name is gone_")
        );

    [Fact]
    public static void ConvertsUnderscoreItalicNextToPunctuationAndOtherFormatting() =>
        Assert.Equal(
            "(<i>one</i>), <b>two</b><i>three</i>.",
            MarkdownLite.ToRichText("(_one_), **two**_three_.")
        );

    // Regression guard: emphasis inside other emphasis used to keep its asterisks and underscores.
    [Theory]
    [InlineData("**a *b* c**", "<b>a <i>b</i> c</b>")]
    [InlineData("**a _b_ c**", "<b>a <i>b</i> c</b>")]
    [InlineData("*a **b** c*", "<i>a <b>b</b> c</i>")]
    [InlineData("_a **b** c_", "<i>a <b>b</b> c</i>")]
    [InlineData("*a _b_ c*", "<i>a <i>b</i> c</i>")]
    [InlineData("_a *b* c_", "<i>a <i>b</i> c</i>")]
    [InlineData("*a **b _c_** d*", "<i>a <b>b <i>c</i></b> d</i>")]
    public static void ConvertsEmphasisInsideEmphasis(string markdown, string expected) =>
        Assert.Equal(expected, MarkdownLite.ToRichText(markdown));

    // Regression guard: runs of three asterisks used to be split in the wrong place.
    [Theory]
    [InlineData("***a***", "<b><i>a</i></b>")]
    [InlineData("***a* b**", "<b><i>a</i> b</b>")]
    [InlineData("***a** b*", "<i><b>a</b> b</i>")]
    [InlineData("**a *b***", "<b>a <i>b</i></b>")]
    [InlineData("*a **b***", "<i>a <b>b</b></i>")]
    [InlineData("***a*** and ***b***", "<b><i>a</i></b> and <b><i>b</i></b>")]
    public static void ConvertsBoldAndItalicThatStartOrEndTogether(
        string markdown,
        string expected
    ) => Assert.Equal(expected, MarkdownLite.ToRichText(markdown));

    [Theory]
    [InlineData("**2 * 3**", "<b>2 * 3</b>")]
    [InlineData("**2*3** and *x*", "<b>2*3</b> and <i>x</i>")]
    [InlineData("**a** b **c**", "<b>a</b> b <b>c</b>")]
    public static void BoldKeepsASingleAsteriskAndEndsAtTheNextPair(
        string markdown,
        string expected
    ) => Assert.Equal(expected, MarkdownLite.ToRichText(markdown));

    // Regression guard: "__bold__" used to be shown as italic text between underscores.
    [Theory]
    [InlineData("__bold__", "<b>bold</b>")]
    [InlineData("(__one__), __two__.", "(<b>one</b>), <b>two</b>.")]
    [InlineData("__some_def_name__", "<b>some_def_name</b>")]
    [InlineData("__some__def__name__", "<b>some__def__name</b>")]
    [InlineData("_italic_ __bold__ _italic_", "<i>italic</i> <b>bold</b> <i>italic</i>")]
    public static void ConvertsUnderscoreBold(string markdown, string expected) =>
        Assert.Equal(expected, MarkdownLite.ToRichText(markdown));

    [Theory]
    [InlineData("some__def__name")]
    [InlineData("some__def__ name")]
    [InlineData("Some __def")]
    public static void DoubleUnderscoresThatDoNotSurroundWordsAreUnchanged(string text) =>
        Assert.Equal(text, MarkdownLite.ToRichText(text));

    [Theory]
    [InlineData("__a _b_ c__", "<b>a <i>b</i> c</b>")]
    [InlineData("__a *b* c__", "<b>a <i>b</i> c</b>")]
    [InlineData("_a __b__ c_", "<i>a <b>b</b> c</i>")]
    [InlineData("*a __b__ c*", "<i>a <b>b</b> c</i>")]
    [InlineData("___a___", "<b><i>a</i></b>")]
    [InlineData("___a_ b__", "<b><i>a</i> b</b>")]
    [InlineData("___a__ b_", "<i><b>a</b> b</i>")]
    [InlineData("__a _b___", "<b>a <i>b</i></b>")]
    [InlineData("__a _some_def___", "<b>a <i>some_def</i></b>")]
    [InlineData("_a __b___", "<i>a <b>b</b></i>")]
    public static void ConvertsUnderscoreBoldCombinedWithItalic(string markdown, string expected) =>
        Assert.Equal(expected, MarkdownLite.ToRichText(markdown));

    [Fact]
    public static void ConvertsALinkInsideUnderscoreBold() =>
        Assert.Equal(
            "<b>See <color=#8caaee>label</color></b>",
            MarkdownLite.ToRichText("__See [label](https://example.com/some__file__name)__")
        );

    [Fact]
    public static void ConvertsInlineCodeToColoredText() =>
        Assert.Equal("<color=#8caaee>code</color>", MarkdownLite.ToRichText("`code`"));

    [Fact]
    public static void LiteralAsterisksInsideInlineCodeAreNotReformattedAsBold() =>
        Assert.Equal("<color=#8caaee>**bold**</color>", MarkdownLite.ToRichText("`**bold**`"));

    [Fact]
    public static void ConvertsLinksToPlainStyledText() =>
        Assert.Equal(
            "<color=#8caaee>label</color>",
            MarkdownLite.ToRichText("[label](https://example.com)")
        );

    [Fact]
    public static void ConvertsLinksWithABracketedTagPrefixInTheLabel() =>
        Assert.Equal(
            "<color=#8caaee>[JGH] Colony Manager retexture</color>",
            MarkdownLite.ToRichText(
                "[[JGH] Colony Manager retexture](https://steamcommunity.com/sharedfiles/filedetails/?id=2603340242)"
            )
        );

    [Fact]
    public static void BackslashEscapesRenderTheLiteralCharacter() =>
        Assert.Equal("Log*Once", MarkdownLite.ToRichText(@"Log\*Once"));

    [Fact]
    public static void EscapedAsteriskDoesNotTriggerItalic() =>
        Assert.Equal("a *b* c", MarkdownLite.ToRichText(@"a \*b\* c"));

    [Fact]
    public static void LiteralAngleBracketsAreEscapedSoTheyRenderInsteadOfBeingSwallowed() =>
        Assert.Equal(
            "‹ThingDef ParentName=\"x\"›",
            MarkdownLite.ToRichText("<ThingDef ParentName=\"x\">")
        );

    [Fact]
    public static void EscapedAngleBracketsAlsoRenderAsTheLookalike() =>
        Assert.Equal("‹b›", MarkdownLite.ToRichText(@"\<b\>"));

    [Fact]
    public static void PlainTextIsUnchanged() =>
        Assert.Equal(
            "plain text, nothing special.",
            MarkdownLite.ToRichText("plain text, nothing special.")
        );

    [Fact]
    public static void ConvertsNakedUrlsToStyledText() =>
        Assert.Equal(
            "See <color=#8caaee>https://example.com</color> for details.",
            MarkdownLite.ToRichText("See https://example.com for details.")
        );

    [Fact]
    public static void NakedUrlTrailingPunctuationStaysOutsideTheStyledSpan() =>
        Assert.Equal(
            "(<color=#8caaee>https://example.com</color>)",
            MarkdownLite.ToRichText("(https://example.com)")
        );

    // Regression guard: underscores in a URL used to be taken for italics, which garbled the URL.
    [Fact]
    public static void UnderscoresInANakedUrlAreNotReformattedAsItalic() =>
        Assert.Equal(
            "<color=#8caaee>https://example.com/some_file_name</color>",
            MarkdownLite.ToRichText("https://example.com/some_file_name")
        );

    // Regression guard: a link inside bold text used to be shown as its raw Markdown.
    [Fact]
    public static void ConvertsALinkInsideBold() =>
        Assert.Equal(
            "<b>See <color=#8caaee>label</color></b>",
            MarkdownLite.ToRichText("**See [label](https://example.com)**")
        );

    // Regression guard: formatting nested in other formatting used to turn into a private-use
    // placeholder character.
    [Fact]
    public static void ConvertsFormattingInsideALinkLabel() =>
        Assert.Equal(
            "<color=#8caaee><b>bold</b> <color=#8caaee>code</color></color>",
            MarkdownLite.ToRichText("[**bold** `code`](https://example.com)")
        );

    [Fact]
    public static void ConvertsANakedUrlInsideBold() =>
        Assert.Equal(
            "<b><color=#8caaee>https://example.com</color></b>",
            MarkdownLite.ToRichText("**https://example.com**")
        );

    [Fact]
    public static void NakedUrlKeepsBalancedParentheses() =>
        Assert.Equal(
            "(<color=#8caaee>https://example.com/a_(b)</color>)",
            MarkdownLite.ToRichText("(https://example.com/a_(b))")
        );

    [Fact]
    public static void NakedUrlInAngleBracketsDoesNotIncludeTheClosingBracket() =>
        Assert.Equal(
            "‹<color=#8caaee>https://example.com</color>›",
            MarkdownLite.ToRichText("<https://example.com>")
        );

    // Expects text to have exactly one link, with the given label (rich text tags included) and URL.
    private static void ExpectLink(string label, string url, MarkdownText text)
    {
        _ = Assert.Single(text.Links);
        var link = text.Links[0];
        Assert.Equal(label, text.RichText[link.Start..link.End]);
        Assert.Equal(url, link.Url);
    }

    [Fact]
    public static void LabeledLinkKeepsItsUrl() =>
        ExpectLink(
            "label",
            "https://example.com/some_file_name",
            MarkdownLite.ToText("See the **bold** [label](https://example.com/some_file_name).")
        );

    [Fact]
    public static void LinkUrlKeepsParenthesesAndLeavesOutTheTitle() =>
        ExpectLink(
            "label",
            "https://example.com/a_(b)",
            MarkdownLite.ToText("[label](https://example.com/a_(b) \"Title\")")
        );

    [Fact]
    public static void NakedUrlLinksToItself() =>
        ExpectLink(
            "https://example.com",
            "https://example.com",
            MarkdownLite.ToText("See https://example.com.")
        );

    [Fact]
    public static void EscapedCharactersInAUrlAreRestored() =>
        ExpectLink(
            "https://example.com/a_b",
            "https://example.com/a_b",
            MarkdownLite.ToText(@"\*Escaped\* https://example.com/a\_b")
        );

    [Fact]
    public static void LinkNestedInFormattingCoversItsLabel() =>
        ExpectLink(
            "a <b>b</b>",
            "https://example.com",
            MarkdownLite.ToText("Before\n*See [a **b**](https://example.com)*")
        );

    [Fact]
    public static void LinkInABlockquoteCoversItsLabelAfterToTextJoinsTheBlocks() =>
        ExpectLink(
            "label",
            "https://example.com",
            MarkdownLite.ToText("Before\n> First\n> [label](https://example.com)\nAfter")
        );

    [Fact]
    public static void LinksInInlineCodeAreNotClickable() =>
        Assert.Empty(MarkdownLite.ToText("`https://example.com`").Links);

    [Fact]
    public static void RelativeAndFileLinksAreStyledButNotClickable()
    {
        var text = MarkdownLite.ToText("[a](docs/a.md) [b](/etc/b) [c](file:///etc/c)");

        Assert.Empty(text.Links);
        Assert.Equal(
            "<color=#8caaee>a</color> <color=#8caaee>b</color> <color=#8caaee>c</color>",
            text.RichText
        );
    }

    [Fact]
    public static void ToBlocksSplitsAGitHubAdmonitionOutAsItsOwnBlockquoteBlock()
    {
        var blocks = MarkdownLite.ToBlocks(
            "> [!IMPORTANT]\n> This release requires an update to ilyvion's Laboratory!"
        );

        _ = Assert.Single(blocks);
        Assert.True(blocks[0].IsBlockquote);
        Assert.Equal(AdmonitionKind.Important, blocks[0].Admonition);
        Assert.Equal(
            "This release requires an update to ilyvion's Laboratory!",
            blocks[0].RichText
        );
    }

    [Fact]
    public static void ToBlocksAdmonitionBodyStillGetsInlineFormatting()
    {
        var blocks = MarkdownLite.ToBlocks("> [!NOTE]\n> See **the docs**.");

        _ = Assert.Single(blocks);
        Assert.Equal(AdmonitionKind.Note, blocks[0].Admonition);
        Assert.Equal("See <b>the docs</b>.", blocks[0].RichText);
    }

    [Fact]
    public static void ToBlocksPlainBlockquoteWithoutAnAdmonitionMarkerHasNoneAdmonition()
    {
        var blocks = MarkdownLite.ToBlocks("> Just a quote.");

        _ = Assert.Single(blocks);
        Assert.True(blocks[0].IsBlockquote);
        Assert.Equal(AdmonitionKind.None, blocks[0].Admonition);
        Assert.Equal("Just a quote.", blocks[0].RichText);
    }

    [Fact]
    public static void ToBlocksTextAroundABlockquoteBecomesSeparateTextBlocks()
    {
        var blocks = MarkdownLite.ToBlocks("Before\n> [!WARNING]\n> Careful.\nAfter");

        Assert.Equal(3, blocks.Count);
        Assert.False(blocks[0].IsBlockquote);
        Assert.Equal("Before", blocks[0].RichText);
        Assert.True(blocks[1].IsBlockquote);
        Assert.Equal(AdmonitionKind.Warning, blocks[1].Admonition);
        Assert.Equal("Careful.", blocks[1].RichText);
        Assert.False(blocks[2].IsBlockquote);
        Assert.Equal("After", blocks[2].RichText);
    }

    [Fact]
    public static void ToRichTextFoldsABlockquoteInAsItalicizedInlineText() =>
        Assert.Equal("<i>Careful.</i>", MarkdownLite.ToRichText("> [!IMPORTANT]\n> Careful."));
}
