// BackCompatConversionsTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class BackCompatConversionsTests : IDisposable
{
    private const string ClassName = "SomeMod.RemovedClass";

    private static readonly Assembly Own = typeof(BackCompatConversionsTests).Assembly;

    private static readonly GetBackCompatibleType Custom = (_, _, _) => typeof(int);

    private readonly BackCompatConversions _conversions = new();

    // The default needs the game.
    public BackCompatConversionsTests()
    {
        InvolvedPatches.NameOfMod = _ => null;
    }

    public void Dispose() => InvolvedPatches.ResetNameOfMod();

    private static TypeReplacement Replacement() => new(typeof(string), Own);

    private int Total() => _conversions.GetAll().Sum(conversion => conversion.Count);

    [Fact]
    public void ObjectsAreCountedPerClassAndReplacement()
    {
        var replacement = Replacement();
        _conversions.BeginLoading();

        _conversions.Record(ClassName, replacement);
        _conversions.Record(ClassName, replacement);
        _conversions.Record("Other", replacement);
        for (var i = 0; i < 3; i++)
        {
            _conversions.Record(ClassName, typeof(int), Custom);
        }

        Assert.Equal(
            ["Other String 1", "SomeMod.RemovedClass Int32 3", "SomeMod.RemovedClass String 2"],
            _conversions
                .GetAll()
                .Select(c => $"{c.ClassName} {c.NewType.Name} {c.Count}")
                .OrderBy(text => text, StringComparer.Ordinal)
        );
    }

    [Fact]
    public void ACustomReplacementBelongsToTheAssemblyOfItsFunction()
    {
        _conversions.BeginLoading();
        _conversions.Record(ClassName, typeof(int), (_, _, _) => typeof(int));

        Assert.Equal([Own], _conversions.GetAll().Single().Sources.Distinct());
    }

    [Fact]
    public void NothingIsCountedWhileNoSaveIsLoaded()
    {
        _conversions.Record(ClassName, Replacement());
        Assert.Equal(0, Total());

        _conversions.BeginLoading();
        _conversions.Record(ClassName, Replacement());
        _conversions.EndLoading();
        _conversions.Record(ClassName, Replacement());

        Assert.Equal(1, Total());
    }

    [Fact]
    public void LoadingAnotherSaveStartsOver()
    {
        _conversions.BeginLoading();
        _conversions.Record(ClassName, Replacement());
        _conversions.EndLoading();

        _conversions.BeginLoading();

        Assert.Equal(0, Total());
    }

    [Fact]
    public void ClearForgetsTheConversions()
    {
        _conversions.BeginLoading();
        _conversions.Record(ClassName, Replacement());

        _conversions.Clear();

        Assert.Equal(0, Total());
    }

    // The compiler's name for a lambda used to be shown, such as 'MyMod+<>c.<.ctor>b__0_0'.
    [Fact]
    public void ALambdaThatFailsIsNamedAfterTheMethodItIsWrittenIn()
    {
        const string name =
            $"{nameof(BackCompatConversionsTests)}.{nameof(ALambdaThatFailsIsNamedAfterTheMethodItIsWrittenIn)}";

        BackCompatFailedEvent failure = new(
            (_, _, _) => typeof(int),
            typeof(object),
            ClassName,
            new InvalidOperationException("expected")
        );

        Assert.Equal(name, failure.Subject);
        Assert.StartsWith(
            $"Error in the custom type replacement {name} for class '{ClassName}'",
            failure.LogText,
            StringComparison.Ordinal
        );
    }

    // Lambdas in the same method have the same name, and used to be shown as one problem with only the
    // latest error.
    [Fact]
    public void LambdasInTheSameMethodThatFailAreDifferentProblems()
    {
        DiagnosticsRegistry registry = new();
        GetBackCompatibleType[] replacements =
        [
            (_, _, _) => typeof(int),
            (_, _, _) => typeof(long),
        ];
        foreach (var replacement in replacements)
        {
            registry.Record(
                new BackCompatFailedEvent(
                    replacement,
                    typeof(object),
                    ClassName,
                    new InvalidOperationException("expected")
                )
            );
        }

        Assert.Equal(2, registry.GetEvents().Count);
        Assert.Contains(
            $"{nameof(LambdasInTheSameMethodThatFailAreDifferentProblems)} #2 for class '{ClassName}'",
            registry.GetEvents()[1].ReportText,
            StringComparison.Ordinal
        );
    }

    private sealed class Generic<T>
    {
        internal Type? Replace(Type baseType, string providedClassName, System.Xml.XmlNode node) =>
            throw new InvalidOperationException(typeof(T).Name);
    }

    [Fact]
    public void AGenericReplacementIsOneProblemForAllItsTypes()
    {
        DiagnosticsRegistry registry = new();
        GetBackCompatibleType[] replacements =
        [
            new Generic<int>().Replace,
            new Generic<string>().Replace,
        ];
        foreach (var replacement in replacements)
        {
            registry.Record(
                new BackCompatFailedEvent(
                    replacement,
                    typeof(object),
                    ClassName,
                    new InvalidOperationException("expected")
                )
            );
        }

        Assert.StartsWith(
            $"Error in the custom type replacement Generic<string>.Replace for class '{ClassName}'",
            Assert.Single(registry.GetEvents()).ReportText,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void AReplacementMayBelongToTheModOfItsNewType() =>
        Assert.Equal([Own, typeof(string).Assembly], Replacement().Sources);
}
