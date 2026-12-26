// InjectedFieldShimTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

/// <summary>
/// Stands in for <c>Waylith.Injection.InjectedFieldAttribute</c>, so the shim can be run on these
/// accessors on every RimWorld version without the game's own field injection picking them up.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property)]
internal sealed class TestInjectedFieldAttribute : Attribute
{
    public object? Default { get; set; }
    public string? Initializer { get; set; }
}

internal sealed class InjectionTarget(string name)
{
    public string Name { get; } = name;
}

internal enum InjectedMood
{
    Calm,
    Angry,
}

internal struct InjectedPair
{
    public int A;
    public object? B;
}

// An injected field accessor's body never reads its receiver.
#pragma warning disable CA1822 // Mark members as static
internal static class InjectionTargetFields
{
    internal static int ParameterlessInitializerCalls;

    extension(InjectionTarget target)
    {
        [TestInjectedField(Default = 7)]
        public int Count
        {
            get => throw new InvalidOperationException("not injected");
            set => throw new InvalidOperationException("not injected");
        }

        [TestInjectedField]
        public int Other
        {
            get => throw new InvalidOperationException("not injected");
            set => throw new InvalidOperationException("not injected");
        }

        [TestInjectedField]
        public ref InjectedPair Pair => throw new InvalidOperationException("not injected");

        [TestInjectedField(Default = 5L)]
        public ref long Counter => throw new InvalidOperationException("not injected");

        [TestInjectedField(Initializer = nameof(InitNames))]
        public List<string> Names
        {
            get => throw new InvalidOperationException("not injected");
            set => throw new InvalidOperationException("not injected");
        }

        [TestInjectedField(Initializer = nameof(InitTag))]
        public string Tag => throw new InvalidOperationException("not injected");

        [TestInjectedField(Default = InjectedMood.Angry)]
        public InjectedMood Mood
        {
            get => throw new InvalidOperationException("not injected");
            set => throw new InvalidOperationException("not injected");
        }

        [TestInjectedField(Default = "unnamed")]
        public string Label
        {
            get => throw new InvalidOperationException("not injected");
            set => throw new InvalidOperationException("not injected");
        }
    }

    [TestInjectedField]
    public static ref int Hits(InjectionTarget target) =>
        throw new InvalidOperationException("not injected");

    public static List<string> InitNames(InjectionTarget target) => [target.Name];

    public static string InitTag()
    {
        ParameterlessInitializerCalls++;
        return "tag";
    }
}

internal static class InvalidDefaultFields
{
    extension(InjectionTarget target)
    {
        [TestInjectedField(Default = 1)]
        public List<string> WithDefault => throw new InvalidOperationException("not injected");
    }
}

internal static class MissingInitializerFields
{
    extension(InjectionTarget target)
    {
        [TestInjectedField(Initializer = "DoesNotExist")]
        public List<string> WithMissingInitializer =>
            throw new InvalidOperationException("not injected");
    }
}

internal static class StructTargetFields
{
    [TestInjectedField]
    public static ref int OnStruct(InjectedPair pair) =>
        throw new InvalidOperationException("not injected");
}

internal static class GenericTargetFields
{
    extension<T>(List<T> list)
    {
        [TestInjectedField]
        public int OnGeneric => throw new InvalidOperationException("not injected");
    }
}

internal static class ClosedGenericTargetFields
{
    [TestInjectedField]
    public static ref int OnClosedGeneric(List<int> list) =>
        throw new InvalidOperationException("not injected");
}

internal static class ExternFields
{
    extension(InjectionTarget target)
    {
#pragma warning disable CS0626 // Method, operator, or accessor is marked external and has no attributes on it
        [TestInjectedField]
        public extern int ExternField { get; }
#pragma warning restore CS0626 // Method, operator, or accessor is marked external and has no attributes on it
    }
}

internal static class StaticExtensionFields
{
    extension(InjectionTarget)
    {
        [TestInjectedField]
        public static int StaticField => throw new InvalidOperationException("not injected");
    }
}

internal ref struct InjectedRefStruct;

internal static class RefStructFieldTypeFields
{
    [TestInjectedField]
    public static InjectedRefStruct RefStructField(InjectionTarget target) =>
        throw new InvalidOperationException("not injected");
}

internal static class WrongParameterCountFields
{
    [TestInjectedField]
    public static ref int TwoParameters(InjectionTarget target, int extra) =>
        throw new InvalidOperationException("not injected");
}

internal static class VoidReturnFields
{
    [TestInjectedField]
    public static void ReturnsNothing(InjectionTarget target) =>
        throw new InvalidOperationException("not injected");
}

/// <summary>
/// Marks only the accessor in <see cref="ScannedFields"/>, so that a scan of this whole assembly
/// doesn't bind or reject the other tests' declarations.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property)]
internal sealed class ScannedInjectedFieldAttribute : Attribute;

internal static class ScannedFields
{
    extension(InjectionTarget target)
    {
        [ScannedInjectedField]
        public int Scanned
        {
            get => throw new InvalidOperationException("not injected");
            set => throw new InvalidOperationException("not injected");
        }
    }
}

#pragma warning restore CA1822 // Mark members as static

internal sealed class NonStaticFieldHost
{
    [TestInjectedField]
    public static ref int InNonStaticClass(InjectionTarget target) =>
        throw new InvalidOperationException("not injected");
}

// An accessor is only processed once, so this one is for a single test.
internal sealed class UnboundField
{
    [TestInjectedField]
    public static ref int InNonStaticClass(InjectionTarget target) =>
        throw new InvalidOperationException("not injected");
}

/// <summary>
/// Binds the valid declarations before any test is JIT-compiled, because Mono inlines the original
/// accessors into a test compiled before they are patched.
/// </summary>
public sealed class ValidInjectedFields
{
    internal static InjectedFieldShim.Result Result { get; } = InjectedFieldShimTests.BindValid();

    public ValidInjectedFields()
    {
        _ = Result;
    }
}

public sealed class InjectedFieldShimTests : IClassFixture<ValidInjectedFields>
{
    private const string AttributeName = "ilyvion.Laboratory.UnitTests.TestInjectedFieldAttribute";

    internal static InjectedFieldShim.Result BindValid() =>
        InjectedFieldShim.Process(WithNested(typeof(InjectionTargetFields)), AttributeName);

    // Extension properties are declared on compiler-generated types nested in the class.
    private static Type[] WithNested(Type type) =>
        [type, .. type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)];

    private static List<string> ErrorsFor(Type type) =>
        InjectedFieldShim
            .Process(WithNested(type), AttributeName)
            .Errors.ConvertAll(e => e.ReportText);

    [Fact]
    public static void ValidDeclarationsBindWithoutErrors()
    {
        Assert.Empty(ValidInjectedFields.Result.Errors);
        // Count, Other, Pair, Counter, Names, Tag, Mood, Label and Hits.
        Assert.Equal(9, ValidInjectedFields.Result.Bound.Count);
    }

    [Fact]
    public static void ProcessingAgainBindsNothing()
    {
        var result = InjectedFieldShim.Process(
            WithNested(typeof(InjectionTargetFields)),
            AttributeName
        );

        Assert.Empty(result.Bound);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public static void OnlyAssembliesThatReferenceTheLibraryAreScanned()
    {
        var consumer = typeof(InjectedFieldShimTests).Assembly;
        var unrelated = typeof(Assert).Assembly;

        var types = InjectedFieldShim.GetTypesToScan([unrelated, consumer]).ToList();

        Assert.Contains(typeof(InjectionTargetFields), types);
        Assert.DoesNotContain(types, type => type.Assembly != consumer);
    }

    [Fact]
    public static void AnAssemblyListedTwiceIsScannedOnce()
    {
        var consumer = typeof(InjectedFieldShimTests).Assembly;

        var types = InjectedFieldShim.GetTypesToScan([consumer, consumer]);

        Assert.Single(types, typeof(InjectionTargetFields));
    }

    [Fact]
    public static void ScanningAnAssemblyBindsItsExtensionProperties()
    {
        var result = InjectedFieldShim.Process(
            InjectedFieldShim.GetTypesToScan([typeof(ScannedFields).Assembly]),
            typeof(ScannedInjectedFieldAttribute).FullName!
        );

        Assert.Empty(result.Errors);
        Assert.Equal(_scannedField, Assert.Single(result.Bound));
    }

    private const string Names = "ilyvion.Laboratory.UnitTests.";

    private static readonly InjectedField _scannedField = new(
        typeof(ScannedFields).Assembly,
        Names + "ScannedFields.Scanned"
    );

    // The outcome of binding isn't involved, so that it can be used where the game binds the fields.
    [Fact]
    public static void DeclaredFieldsAreFoundWithoutBindingThem()
    {
        var valid = InjectedFieldShim.FindDeclared(
            WithNested(typeof(InjectionTargetFields)),
            AttributeName
        );
        var invalid = InjectedFieldShim.FindDeclared(
            [typeof(NonStaticFieldHost), .. WithNested(typeof(GenericTargetFields))],
            AttributeName
        );
        var scanned = InjectedFieldShim.FindDeclared(
            InjectedFieldShim.GetTypesToScan([typeof(ScannedFields).Assembly]),
            typeof(ScannedInjectedFieldAttribute).FullName!
        );

        Assert.Equal(
            ValidInjectedFields.Result.Bound.Select(field => field.Name).OrderBy(name => name),
            valid.Select(field => field.Name).OrderBy(name => name)
        );
        Assert.Equal(
            [
                Names + "NonStaticFieldHost.InNonStaticClass",
                Names + "GenericTargetFields.OnGeneric",
            ],
            invalid.Select(field => field.Name)
        );
        Assert.Equal(_scannedField, Assert.Single(scanned));
    }

    [Fact]
    public static void TheOutcomeIsRecordedForTheAssemblyWithTheAccessors()
    {
        var original = DiagnosticsRegistry.Current;
        var registry = DiagnosticsRegistry.Current = new DiagnosticsRegistry();
        try
        {
            var assembly = typeof(ScannedFields).Assembly;
            var error = new InjectedFieldNotBoundEvent("Some.Field is wrong.", null, assembly);
            var result = new InjectedFieldShim.Result();
            result.Bound.Add(_scannedField);
            result.Errors.Add(error);

            InjectedFieldShim.RecordResult(result);
            InjectedFieldShim.RecordResult(result);

            Assert.Equal(_scannedField, Assert.Single(registry.GetInjectedFields()));
            Assert.Same(error, Assert.Single(registry.GetEvents()));
        }
        finally
        {
            DiagnosticsRegistry.Current = original;
        }
    }

    [Fact]
    public static void AFieldThatIsNotBoundBreaksTheModThatDeclaresIt()
    {
        var error = Assert.Single(
            InjectedFieldShim.Process([typeof(UnboundField)], AttributeName).Errors
        );

        Assert.Equal(HealthStatus.Broken, error.Status);
        Assert.Equal(typeof(UnboundField).Assembly, Assert.Single(error.Sources));
        Assert.Equal(
            $"Injected field {typeof(UnboundField).Assembly.GetName().Name}: "
                + $"{Names}UnboundField.InNonStaticClass must be declared in a static class.",
            error.ReportText
        );
    }

    [Fact]
    public static void AnExceptionWhileBindingIsReportedWhole()
    {
        var exception = new InvalidOperationException("outer", new ArgumentException("inner"));

        var error = new InjectedFieldNotBoundEvent(
            "Some.Field: binding failed.",
            exception,
            typeof(ScannedFields).Assembly
        );

        Assert.Equal($"Injected field Some.Field: binding failed.\n{exception}", error.ReportText);
    }

    // The type may have no injected fields, so nothing is known to be broken.
    [Fact]
    public static void ATypeThatCannotBeSearchedMakesTheModIncomplete()
    {
        var error = new InjectedFieldScanSkippedEvent(
            "Some.Type",
            new TypeLoadException("not there"),
            typeof(ScannedFields).Assembly
        );

        Assert.Equal(HealthStatus.Degraded, error.Status);
        Assert.Equal(
            "Injected field scan skipped Some.Type (TypeLoadException: not there)",
            error.ReportText
        );
    }

    [Fact]
    public static void DefaultIsTheInitialValue()
    {
        var target = new InjectionTarget("a");

        Assert.Equal(7, target.Count);
        Assert.Equal(5L, target.Counter);
        Assert.Equal(InjectedMood.Angry, target.Mood);
        Assert.Equal("unnamed", target.Label);
        Assert.Equal(0, target.Other);
    }

    [Fact]
    public static void SetterStoresTheValuePerInstance()
    {
        var first = new InjectionTarget("first");
        var second = new InjectionTarget("second");

        first.Count = 3;
        first.Label = "changed";

        Assert.Equal(3, first.Count);
        Assert.Equal(7, second.Count);
        Assert.Equal("changed", first.Label);
        Assert.Equal("unnamed", second.Label);
    }

    [Fact]
    public static void FieldsOfTheSameTypeAreIndependent()
    {
        var target = new InjectionTarget("a") { Other = 11 };

        Assert.Equal(7, target.Count);
        Assert.Equal(11, target.Other);
    }

    [Fact]
    public static void RefAccessorChangesTheStoredValueInPlace()
    {
        var target = new InjectionTarget("a");

        target.Pair.A = 4;
        target.Pair.B = "b";
        target.Counter++;
        ref var counter = ref target.Counter;
        counter += 10;

        Assert.Equal(4, target.Pair.A);
        Assert.Equal("b", target.Pair.B);
        Assert.Equal(16L, target.Counter);
    }

    [Fact]
    public static void InitializerTakingTheTargetRunsOncePerInstance()
    {
        var target = new InjectionTarget("named");

        var names = target.Names;
        names.Add("added");

        Assert.Same(names, target.Names);
        Assert.True(target.Names.SequenceEqual(["named", "added"]));
        Assert.True(new InjectionTarget("other").Names.SequenceEqual(["other"]));
    }

    [Fact]
    public static void SetterReplacesAnInitializedValue()
    {
        var target = new InjectionTarget("a");
        List<string> replacement = ["replacement"];

        target.Names = replacement;

        Assert.Same(replacement, target.Names);
    }

    [Fact]
    public static void ParameterlessInitializerRunsOncePerInstance()
    {
        var target = new InjectionTarget("a");
        var callsBefore = InjectionTargetFields.ParameterlessInitializerCalls;

        Assert.Equal("tag", target.Tag);
        Assert.Equal("tag", target.Tag);

        Assert.Equal(callsBefore + 1, InjectionTargetFields.ParameterlessInitializerCalls);
    }

    [Fact]
    public static void StaticAccessorMethodGetsAField()
    {
        var target = new InjectionTarget("a");

        InjectionTargetFields.Hits(target) += 2;
        InjectionTargetFields.Hits(target)++;

        Assert.Equal(3, InjectionTargetFields.Hits(target));
        Assert.Equal(0, InjectionTargetFields.Hits(new InjectionTarget("b")));
    }

    [Fact]
    public static void DefaultOnANonPrimitiveFieldIsRejected()
    {
        var errors = ErrorsFor(typeof(InvalidDefaultFields));

        _ = Assert.Single(errors);
        Assert.Contains(
            errors,
            e => e.Contains("Use an initializer instead", StringComparison.Ordinal)
        );
    }

    [Fact]
    public static void MissingInitializerIsRejected()
    {
        var errors = ErrorsFor(typeof(MissingInitializerFields));

        _ = Assert.Single(errors);
        Assert.Contains(
            errors,
            e => e.Contains("initializer DoesNotExist", StringComparison.Ordinal)
        );
    }

    [Fact]
    public static void StructTargetIsRejected()
    {
        var errors = ErrorsFor(typeof(StructTargetFields));

        _ = Assert.Single(errors);
        Assert.Contains(errors, e => e.Contains("must be a class", StringComparison.Ordinal));
    }

    [Fact]
    public static void GenericTargetIsRejected()
    {
        var errors = ErrorsFor(typeof(GenericTargetFields));

        _ = Assert.Single(errors);
        Assert.Contains(
            errors,
            e => e.Contains("extends a generic type", StringComparison.Ordinal)
        );
    }

    [Fact]
    public static void AccessorOutsideAStaticClassIsRejected()
    {
        var errors = ErrorsFor(typeof(NonStaticFieldHost));

        _ = Assert.Single(errors);
        Assert.Contains(
            errors,
            e => e.Contains("must be declared in a static class", StringComparison.Ordinal)
        );
    }

    [Fact]
    public static void ClosedGenericTargetIsRejected() =>
        ExpectSingleError(typeof(ClosedGenericTargetFields), "is generic");

    [Fact]
    public static void ExternAccessorIsRejected() =>
        ExpectSingleError(typeof(ExternFields), "has no method body (extern)");

    [Fact]
    public static void StaticExtensionPropertyIsRejected() =>
        ExpectSingleError(typeof(StaticExtensionFields), "is a static extension property");

    [Fact]
    public static void RefStructFieldTypeIsRejected() =>
        ExpectSingleError(typeof(RefStructFieldTypeFields), "cannot be stored in a field");

    [Fact]
    public static void AccessorWithTwoParametersIsRejected() =>
        ExpectSingleError(
            typeof(WrongParameterCountFields),
            "must take exactly the target instance"
        );

    [Fact]
    public static void AccessorReturningNothingIsRejected() =>
        ExpectSingleError(typeof(VoidReturnFields), "must take exactly the target instance");

    private static void ExpectSingleError(Type type, string text)
    {
        var errors = ErrorsFor(type);

        Assert.True(errors.Count == 1, string.Join("\n", errors));
        Assert.True(
            errors.Any(e => e.Contains(text, StringComparison.Ordinal)),
            string.Join("\n", errors)
        );
    }
}
