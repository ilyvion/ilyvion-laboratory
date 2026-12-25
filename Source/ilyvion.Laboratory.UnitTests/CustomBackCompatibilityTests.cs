// CustomBackCompatibilityTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class CustomBackCompatibilityTests
{
    private static void AssertThrowsForNull(string parameter, Action register) =>
        Assert.Equal(parameter, Assert.Throws<ArgumentNullException>(register).ParamName);

    [Fact]
    public static void RegisteringANullBaseTypeThrows() =>
        AssertThrowsForNull(
            "baseType",
            () => CustomBackCompatibility.RegisterBaseTypeReplacement(null!, typeof(object))
        );

    [Fact]
    public static void RegisteringANullReplacementOfABaseTypeThrows() =>
        AssertThrowsForNull(
            "newBaseType",
            () => CustomBackCompatibility.RegisterBaseTypeReplacement(typeof(object), null!)
        );

    [Fact]
    public static void RegisteringANullClassNameThrows() =>
        AssertThrowsForNull(
            "providedClassName",
            () =>
                CustomBackCompatibility.RegisterProvidedClassNameReplacement(null!, typeof(object))
        );

    [Fact]
    public static void RegisteringANullReplacementOfAClassNameThrows() =>
        AssertThrowsForNull(
            "newType",
            () =>
                CustomBackCompatibility.RegisterProvidedClassNameReplacement(
                    "SomeMod.RemovedClass",
                    null!
                )
        );

    [Fact]
    public static void RegisteringANullCustomReplacementThrows() =>
        AssertThrowsForNull(
            "customReplacement",
            () => CustomBackCompatibility.RegisterCustomReplacement(null!)
        );
}
