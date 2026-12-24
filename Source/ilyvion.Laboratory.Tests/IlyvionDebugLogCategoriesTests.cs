// IlyvionDebugLogCategoriesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class IlyvionDebugLogCategoriesTests
{
    private readonly string category = Guid.NewGuid().ToString();

    [TearDown]
    public void TearDown() => IlyvionDebugLogCategories.Disable(category);

    private static bool IsLogged(string? category)
    {
        var message = Guid.NewGuid().ToString();
        return LogCapture
            .Run(logVerbose: false, devMode: true, () => Logger.LogDebug(message, category))
            .Any(m => m.Contains(message, StringComparison.Ordinal));
    }

    [Test]
    public void DebugMessagesAreOnlyLoggedForEnabledCategories()
    {
        Expect.IsTrue(IsLogged(null), "Without a category");
        Expect.IsFalse(IsLogged(category), "With a category that is off");

        IlyvionDebugLogCategories.Enable(category);

        Expect.IsTrue(IsLogged(category), "With a category that is on");
    }
}
