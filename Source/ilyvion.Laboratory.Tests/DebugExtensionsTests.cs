// DebugExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class DebugExtensionsTests
{
    private const string LogPrefix = "[ilyvion's Laboratory][DEV]";

    [Test]
    public static void DumpLogsTheValueAndReturnsIt()
    {
        var value = Guid.NewGuid().ToString();
        string? returned = null;

        IlyvionModTests.WithPrefs(logVerbose: false, devMode: true, () => returned = value.Dump());

        Expect.AreEqual(value, returned);
        IlyvionModTests.ExpectLoggedOnce(LogPrefix, $"DUMP: {value}");
    }

    [Test]
    public static void DumpWithDumperLogsTheDumpedValueAndReturnsTheOriginal()
    {
        var value = Guid.NewGuid().ToString();
        string? returned = null;

        IlyvionModTests.WithPrefs(
            logVerbose: false,
            devMode: true,
            () => returned = value.Dump(v => $"dumped {v}")
        );

        Expect.AreEqual(value, returned);
        IlyvionModTests.ExpectLoggedOnce(LogPrefix, $"DUMP: dumped {value}");
    }
}
