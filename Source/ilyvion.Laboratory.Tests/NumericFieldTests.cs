// NumericFieldTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class NumericFieldTests
{
    private sealed class SettingsHarness : IExposable
    {
        public NumericField<int> Port = new(1000);

        public void ExposeData() => Scribe_Values.Look(ref Port.Value, "port", 1000);
    }

    [Test]
    public static void BufferIsRebuiltWhenSettingsAreLoaded()
    {
        var saved = new SettingsHarness();
        saved.Port.Value = 3294;
        var loaded = new SettingsHarness();
        Expect.AreEqual("1000", loaded.Port.Buffer);

        ScribeRoundTrip.Run(saved, loaded);

        Expect.AreEqual(3294, loaded.Port.Value);
        Expect.AreEqual("3294", loaded.Port.Buffer);
    }

    private static string? _typedText;

    // Stands in for the player: leaves the text as it is when there is nothing typed.
    private static bool TypeText(string text, ref string __result)
    {
        __result = _typedText ?? text;
        return false;
    }

    private static IEnumerator ExpectChangesReported(Func<NumericField<int>, bool> draw) =>
        DrawingWindow.RunOnce(() =>
        {
            using var textField = new ScopedMethodHook(
                AccessTools.Method(
                    typeof(Widgets),
                    nameof(Widgets.TextField),
                    [typeof(Rect), typeof(string)]
                ),
                prefix: new HarmonyMethod(typeof(NumericFieldTests), nameof(TypeText))
            );
            var field = new NumericField<int>(5);

            _typedText = null;
            Expect.IsFalse(draw(field), "Nothing typed");

            _typedText = "7";
            Expect.IsTrue(draw(field), "Another number typed");
            Expect.AreEqual(7, field.Value);
            Expect.IsFalse(draw(field), "The same number still in the field");

            _typedText = null;
            field.Value = 9;
            Expect.IsFalse(draw(field), "Value assigned outside the field");
            Expect.AreEqual(9, field.Value);
        });

    private static Listing_Standard BeginListing()
    {
        var listing = new Listing_Standard();
        listing.Begin(new Rect(0f, 0f, 200f, 100f));
        return listing;
    }

    [Test]
    public static IEnumerator DrawingInARectReportsChanges() =>
        ExpectChangesReported(field =>
            field.DrawAndCheckChanged(new Rect(0f, 0f, 100f, 30f), max: 100f)
        );

    [Test]
    public static IEnumerator DrawingLabeledInARectReportsChanges() =>
        ExpectChangesReported(field =>
            field.DrawLabeledAndCheckChanged(new Rect(0f, 0f, 200f, 30f), "Label", max: 100f)
        );

    [Test]
    public static IEnumerator DrawingInAListingReportsChanges() =>
        ExpectChangesReported(field =>
        {
            var listing = BeginListing();
            var changed = field.DrawAndCheckChanged(listing, max: 100f);
            listing.End();
            return changed;
        });

    [Test]
    public static IEnumerator DrawingLabeledInAListingReportsChanges() =>
        ExpectChangesReported(field =>
        {
            var listing = BeginListing();
            var changed = field.DrawLabeledAndCheckChanged(listing, "Label", max: 100f);
            listing.End();
            return changed;
        });
}
