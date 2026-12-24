// UpdateDetailsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class UpdateDetailsTests
{
    private static UpdateEntry MakeEntry(
        string text,
        List<UpdateLink>? links = null,
        string? linkUrl = null
    ) =>
        new(
            "key",
            "Test mod",
            new DateTime(2024, 1, 1),
            null,
            [new UpdateContentItem { text = text }],
            links,
            linkUrl,
            false
        );

    [Test]
    public static void DetailsAreKeptForTheSameEntryAndReplacedForAnother()
    {
        var first = MakeEntry("**first**");
        var second = MakeEntry("**second**");

        var details = UpdateDetails.For(first);

        Expect.IsTrue(ReferenceEquals(details, UpdateDetails.For(first)), "Kept for the same");
        Expect.AreEqual("<b>first</b>", details.Items[0].Text![0].RichText);
        Expect.AreEqual("<b>second</b>", UpdateDetails.For(second).Items[0].Text![0].RichText);
    }

    [Test]
    public static void LinksWithoutAUrlAreLeftOutButKeepTheirPosition()
    {
        var links = new List<UpdateLink>
        {
            new() { linkUrl = "https://example.com/a", linkLabel = "A" },
            new() { linkLabel = "No URL" },
        };

        var details = UpdateDetails.For(MakeEntry("text", links, "https://example.com/b"));

        Expect.AreEqual(2, details.Links.Count);
        Expect.AreEqual(0, details.Links[0].Position);
        Expect.AreEqual("A", details.Links[0].Tooltip);
        Expect.AreEqual(2, details.Links[1].Position);
        Expect.AreEqual("https://example.com/b", details.Links[1].Url);
        Expect.AreEqual("https://example.com/b", details.Links[1].Tooltip);
        Expect.AreEqual(2, links.Count, "The entry's own list is unchanged");
    }

    [Test]
    public static void AMissingTextureIsLookedUpOnlyOnce()
    {
        var lookups = 0;
        var texture = new LazyTexture(
            "path",
            _ =>
            {
                lookups++;
                return null;
            }
        );

        Expect.IsTrue(texture.Get() == null);
        Expect.IsTrue(texture.Get() == null);
        Expect.AreEqual(1, lookups);
    }

    // Changing the language destroys and reloads every mod texture.
    [Test]
    public static void ATextureIsLookedUpAgainOnlyAfterItIsDestroyed()
    {
        var created = new List<Texture2D>();
        var texture = new LazyTexture(
            "path",
            _ =>
            {
                created.Add(new Texture2D(1, 1));
                return created[^1];
            }
        );

        try
        {
            _ = texture.Get();
            _ = texture.Get();
            Expect.AreEqual(1, created.Count);

            UnityEngine.Object.DestroyImmediate(created[0]);

            Expect.IsTrue(texture.Get() != null, "The texture is loaded again");
            Expect.AreEqual(2, created.Count);
        }
        finally
        {
            foreach (var item in created.Where(item => item != null))
            {
                UnityEngine.Object.DestroyImmediate(item);
            }
        }
    }
}
