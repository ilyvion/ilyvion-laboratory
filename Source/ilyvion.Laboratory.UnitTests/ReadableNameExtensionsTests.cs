// ReadableNameExtensionsTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using System.Reflection.Emit;
using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory.UnitTests;

public sealed class ReadableNameExtensionsTests
{
    private const string ClassName = nameof(ReadableNameExtensionsTests);

    private const BindingFlags AllDeclared =
        BindingFlags.DeclaredOnly
        | BindingFlags.Static
        | BindingFlags.Instance
        | BindingFlags.Public
        | BindingFlags.NonPublic;

    private sealed class Constructed
    {
        internal static readonly Func<int> FromStaticField = () => 1;

        internal Func<int> FromConstructor { get; }

        internal Func<int> FromConstructorWithClosure { get; }

        internal Constructed(int captured)
        {
            FromConstructor = () => 1;
            FromConstructorWithClosure = () => captured;
        }
    }

    private static void Ordinary() { }

    private static IEnumerable<int> Iterator()
    {
        yield return 1;
    }

    private static MethodInfo MoveNextOf(object generated) =>
        generated.GetType().GetMethod("MoveNext", AllDeclared)!;

    [Fact]
    public void AnOrdinaryMethodHasItsOwnNameWithThatOfItsClass()
    {
        Assert.Equal($"{ClassName}.{nameof(Ordinary)}", ((Action)Ordinary).GetReadableName());
        Assert.Equal(
            $"{ClassName}.{nameof(Ordinary)}",
            ((Action)Ordinary).Method.GetReadableName()
        );
    }

    [Fact]
    public void ALambdaIsNamedAfterTheMethodItIsWrittenIn()
    {
        const string name = $"{ClassName}.{nameof(ALambdaIsNamedAfterTheMethodItIsWrittenIn)}";
        var captured = 1;
        Func<int>[] lambdas =
        [
            () => captured,
            () => 1,
            ((Func<Func<int>>)(() => () => captured))(),
        ];

        Assert.All(lambdas, lambda => Assert.Equal(name, lambda.GetReadableName()));
    }

    [Fact]
    public void ALocalFunctionHasItsOwnName()
    {
        var captured = 1;
        static int Static()
        {
            return 1;
        }
        int Capturing()
        {
            return captured;
        }
        static IEnumerable<int> LocalIterator()
        {
            yield return 1;
        }

        Assert.Equal($"{ClassName}.{nameof(Static)}", ((Func<int>)Static).GetReadableName());
        Assert.Equal($"{ClassName}.{nameof(Capturing)}", ((Func<int>)Capturing).GetReadableName());
        Assert.Equal(
            $"{ClassName}.{nameof(LocalIterator)}",
            MoveNextOf(LocalIterator()).GetReadableName()
        );
    }

    [Fact]
    public void TheCodeOfAnIteratorIsNamedAfterItsMethod() =>
        Assert.Equal($"{ClassName}.{nameof(Iterator)}", MoveNextOf(Iterator()).GetReadableName());

    // The type of an async lambda has a generated name inside a generated name.
    [Theory]
    [InlineData("<<Method>b__1_0>d", "Method")]
    [InlineData("<Method>d__1", "Method")]
    [InlineData("<<Method>g__Local|1_0>d", "Local")]
    [InlineData("Written", null)]
    [InlineData("<>c__DisplayClass1_0", null)]
    [InlineData("<", null)]
    public void GeneratedTypesAreNamedAfterTheWrittenMethod(string typeName, string? method)
    {
        var outer = AssemblyBuilder
            .DefineDynamicAssembly(new("ReadableNames"), AssemblyBuilderAccess.Run)
            .DefineDynamicModule("ReadableNames")
            .DefineType("Outer");
        var nested = outer.DefineNestedType(typeName);

        Assert.Equal(
            method == null ? typeName : $"Outer.{method}",
            ReadableNameExtensions.GetReadableTypeName(nested)
        );
    }

    [Fact]
    public void ConstructorsAndTheirLambdasAreNamedAsConstructors()
    {
        const string name = $"{nameof(Constructed)} constructor";
        Constructed constructed = new(1);

        Assert.Equal(
            name,
            Assert
                .Single(typeof(Constructed).GetConstructors(AllDeclared), c => !c.IsStatic)
                .GetReadableName()
        );
        Assert.Equal(name, constructed.FromConstructor.GetReadableName());
        Assert.Equal(name, constructed.FromConstructorWithClosure.GetReadableName());
        Assert.Equal(
            $"{nameof(Constructed)} static constructor",
            Constructed.FromStaticField.GetReadableName()
        );
    }

    private sealed class Generic<T>
    {
        internal Func<Type> FromConstructor { get; } = () => typeof(T);

        internal static Type Method() => typeof(T);

        internal static IEnumerable<T> Iterator()
        {
            yield break;
        }

        internal static Func<(Type, TOther)> Lambda<TOther>(TOther captured) =>
            () => (typeof(T), captured);
    }

    // The names of generic classes have a suffix in .NET, such as 'Generic`1'.
    [Fact]
    public void GenericClassesAreNamedAsTheyAreWritten()
    {
        const string name = nameof(Generic<>);

        Assert.Equal(
            $"{name}.{nameof(Generic<>.Method)}",
            ((Func<Type>)Generic<int>.Method).GetReadableName()
        );
        Assert.Equal(
            $"{name}.{nameof(Generic<>.Iterator)}",
            MoveNextOf(Generic<int>.Iterator()).GetReadableName()
        );
        Assert.Equal(
            $"{name}.{nameof(Generic<>.Lambda)}",
            Generic<int>.Lambda("captured").GetReadableName()
        );
        Assert.Equal($"{name} constructor", new Generic<int>().FromConstructor.GetReadableName());
        Assert.Equal(name, ReadableNameExtensions.GetReadableTypeName(typeof(Generic<int>)));
    }

    [Fact]
    public void AMethodWithoutANameOrClassHasWhatThereIs()
    {
        Assert.Equal("", new DynamicMethod("", typeof(void), Type.EmptyTypes).GetReadableName());
        Assert.Equal(
            "Made",
            new DynamicMethod("Made", typeof(void), Type.EmptyTypes).GetReadableName()
        );
    }

    [Fact]
    public void NullIsRefused()
    {
        _ = Assert.Throws<ArgumentNullException>(() => ((MethodBase)null!).GetReadableName());
        _ = Assert.Throws<ArgumentNullException>(() => ((Delegate)null!).GetReadableName());
    }
}
