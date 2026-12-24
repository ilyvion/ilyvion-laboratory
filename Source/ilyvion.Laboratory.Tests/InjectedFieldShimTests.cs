// InjectedFieldShimTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

/// <summary>
/// Stands in for <c>Waylith.Injection.InjectedFieldAttribute</c>, so the shim can be run on these
/// accessors on every RimWorld version without the game's own field injection picking them up.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property)]
internal sealed class TestInjectedFieldAttribute : Attribute
{
    public object? Default { get; set; }
}

// An injected field accessor's body never reads its receiver.
#pragma warning disable CA1822 // Mark members as static
internal static class InjectedThingFields
{
    extension(Thing thing)
    {
        [TestInjectedField(Default = 3)]
        public int InjectedThingValue
        {
            get => throw new InvalidOperationException("not injected");
            set => throw new InvalidOperationException("not injected");
        }
    }
}

#pragma warning restore CA1822 // Mark members as static

// What doesn't need the game is tested in ilyvion.Laboratory.UnitTests.
[TestFixture(TestType.MainMenu)]
internal sealed class InjectedFieldShimTests
{
    private const string AttributeName = "ilyvion.Laboratory.Tests.TestInjectedFieldAttribute";

    // Extension properties are declared on compiler-generated types nested in the class.
    [OneTimeSetUp]
    public static void BindDeclarations() =>
        _ = InjectedFieldShim.Process(
            [
                typeof(InjectedThingFields),
                .. typeof(InjectedThingFields).GetNestedTypes(
                    BindingFlags.Public | BindingFlags.NonPublic
                ),
            ],
            AttributeName
        );

    [Test]
    public static void GameTypesCanBeTargets()
    {
        var thing = new Thing();

        Expect.AreEqual(3, thing.InjectedThingValue);
        thing.InjectedThingValue = 9;
        Expect.AreEqual(9, thing.InjectedThingValue);
    }

    [Test]
    public static void BoundCountIsLoggedOnlyWithVerboseLoggingOn()
    {
        // Counts no other run has logged, because the log merges identical messages.
        var enabled = Math.Abs(Guid.NewGuid().GetHashCode() / 2) + 1;
        var disabled = enabled + 1;

        IlyvionModTests.WithPrefs(
            logVerbose: true,
            devMode: false,
            () => InjectedFieldShim.LogResult(new() { Bound = enabled })
        );
        IlyvionModTests.WithPrefs(
            logVerbose: false,
            devMode: true,
            () => InjectedFieldShim.LogResult(new() { Bound = disabled })
        );

        IlyvionModTests.ExpectLoggedOnce(
            "[ilyvion's Laboratory][VERBOSE]",
            $"Bound {enabled} injected field(s)."
        );
        Expect.IsEmpty(IlyvionModTests.LoggedTexts($"Bound {disabled} injected field(s)."));
    }
}
