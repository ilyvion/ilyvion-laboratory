// IlyvionDebugLogCategoriesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class IlyvionDebugLogCategoriesTests : IDisposable
{
    private readonly string category = Guid.NewGuid().ToString();

    public void Dispose() => IlyvionDebugLogCategories.Disable(category);

    [Fact]
    public void ACategoryIsOffUntilEnabledAndAfterDisabling()
    {
        Assert.False(IlyvionDebugLogCategories.IsEnabled(category));

        IlyvionDebugLogCategories.Enable(category);
        IlyvionDebugLogCategories.Enable(category);

        Assert.True(IlyvionDebugLogCategories.IsEnabled(category));
        Assert.False(IlyvionDebugLogCategories.IsEnabled(category + "2"), "Another category");

        IlyvionDebugLogCategories.Disable(category);

        Assert.False(IlyvionDebugLogCategories.IsEnabled(category));
    }

    [Fact]
    public void TheLibrarysOwnCategoryIsKnown() =>
        Assert.Contains("Coroutines", IlyvionDebugLogCategories.Known);

    [Fact]
    public void ARegisteredCategoryIsKnownButOff()
    {
        Assert.DoesNotContain(category, IlyvionDebugLogCategories.Known);

        IlyvionDebugLogCategories.Register(category);
        IlyvionDebugLogCategories.Register(category);

        _ = Assert.Single(IlyvionDebugLogCategories.Known, known => known == category);
        Assert.False(IlyvionDebugLogCategories.IsEnabled(category));
    }

    // It would disappear from the health window when it is turned off there otherwise.
    [Fact]
    public void ACategoryThatWasEnabledWithoutBeingRegisteredStaysKnown()
    {
        IlyvionDebugLogCategories.Enable(category);
        IlyvionDebugLogCategories.Disable(category);

        Assert.Contains(category, IlyvionDebugLogCategories.Known);
    }

    [Fact]
    public void TheMessageOfACategoryThatIsOffIsNotBuilt()
    {
        var evaluated = false;
        string Evaluate()
        {
            evaluated = true;
            return "";
        }

        Logger.LogDebug(category, $"Message {Evaluate()}");

        Assert.False(evaluated);
    }

    // The compiler leaves out calls to methods with this attribute, so the categories would do
    // nothing in the released library.
    [Fact]
    public void DebugMessagesAreNotLeftOutOfReleaseBuilds() =>
        Assert.False(
            Attribute.IsDefined(
                typeof(Logger).GetMethod(nameof(Logger.LogDebug))!,
                typeof(System.Diagnostics.ConditionalAttribute)
            )
        );
}
