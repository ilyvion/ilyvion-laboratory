// ThingDefExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class ThingDefExtensionsTests
{
    private class ParentComp : ThingComp;

    private sealed class ChildComp : ParentComp;

    private sealed class OtherComp : ThingComp;

    [Test]
    public static void FindsTheCompItself() =>
        Expect.IsTrue(DefWith(typeof(ParentComp)).HasCompOrChildCompOf(typeof(ParentComp)));

    [Test]
    public static void FindsAChildOfTheComp() =>
        Expect.IsTrue(DefWith(typeof(ChildComp)).HasCompOrChildCompOf(typeof(ParentComp)));

    [Test]
    public static void DoesNotFindAParentOfTheComp() =>
        Expect.IsFalse(DefWith(typeof(ParentComp)).HasCompOrChildCompOf(typeof(ChildComp)));

    [Test]
    public static void LooksAtEveryComp()
    {
        var def = DefWith(typeof(OtherComp), typeof(ChildComp));

        Expect.IsTrue(def.HasCompOrChildCompOf(typeof(ParentComp)));
    }

    [Test]
    public static void FindsNothingWithoutAMatchingComp()
    {
        Expect.IsFalse(DefWith().HasCompOrChildCompOf(typeof(ParentComp)));
        Expect.IsFalse(DefWith(typeof(OtherComp)).HasCompOrChildCompOf(typeof(ParentComp)));
    }

    [Test]
    public static void ThrowsOnNull()
    {
        _ = Expect.Throws<ArgumentNullException>(() =>
            _ = ((ThingDef)null!).HasCompOrChildCompOf(typeof(ParentComp))
        );
        _ = Expect.Throws<ArgumentNullException>(() => _ = DefWith().HasCompOrChildCompOf(null!));
    }

    private static ThingDef DefWith(params Type[] compClasses) =>
        new() { comps = [.. compClasses.Select(x => new CompProperties(x))] };
}
