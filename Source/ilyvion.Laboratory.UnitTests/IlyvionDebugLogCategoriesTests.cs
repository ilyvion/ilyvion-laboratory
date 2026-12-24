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
}
