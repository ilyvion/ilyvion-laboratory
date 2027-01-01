// ReadableNameExtensionsTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using System.Diagnostics;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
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

    private sealed class Foo;

    private sealed class Generic<T>
    {
        internal Func<Type> FromConstructor { get; } = () => typeof(T);

        internal static Type Method() => typeof(T);

        internal Type InstanceMethod() => typeof(T);

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static MethodBase FindOwnFrame() => new StackFrame(0).GetMethod()!;

        internal static IEnumerable<T> Iterator()
        {
            yield break;
        }

        internal static Func<(Type, TOther)> Lambda<TOther>(TOther captured) =>
            () => (typeof(T), captured);

        internal static Func<Type> LambdaWithoutClosure<TOther>() => () => typeof(TOther);

        internal static IEnumerable<TOther> GenericIterator<TOther>()
        {
            yield break;
        }

        internal sealed class Nested
        {
            internal Type Method() => typeof(T);
        }

        internal sealed class GenericNested<TOther>
        {
            internal Type Method() => typeof(TOther);
        }
    }

    private static Type GenericMethod<T>() => typeof(T);

    private static void AssertNames(string withTypes, string forAllTypes, MethodBase method)
    {
        Assert.Equal(withTypes, method.GetReadableName());
        Assert.Equal(forAllTypes, ReadableNameExtensions.GetNameForAllTypes(method));
    }

    // The names of generic classes have a suffix in .NET, such as 'Generic`1'.
    [Fact]
    public void GenericClassesHaveTheirTypeArguments()
    {
        AssertNames(
            "Generic<int>.Method",
            "Generic<>.Method",
            ((Func<Type>)Generic<int>.Method).Method
        );
        AssertNames(
            "Generic<Foo>.Method",
            "Generic<>.Method",
            ((Func<Type>)Generic<Foo>.Method).Method
        );
        AssertNames(
            "Generic<Foo>.InstanceMethod",
            "Generic<>.InstanceMethod",
            ((Func<Type>)new Generic<Foo>().InstanceMethod).Method
        );
        AssertNames(
            "Generic<Foo>.Iterator",
            "Generic<>.Iterator",
            MoveNextOf(Generic<Foo>.Iterator())
        );
        AssertNames(
            "Generic<Foo> constructor",
            "Generic<> constructor",
            new Generic<Foo>().FromConstructor.Method
        );
        Assert.Equal(
            "Generic<Foo>",
            ReadableNameExtensions.GetReadableTypeName(typeof(Generic<Foo>))
        );
    }

    [Fact]
    public void GenericMethodsHaveTheirTypeArguments()
    {
        AssertNames(
            $"{ClassName}.GenericMethod<int>",
            $"{ClassName}.GenericMethod<>",
            ((Func<Type>)GenericMethod<int>).Method
        );
        AssertNames(
            $"{ClassName}.GenericMethod<Foo>",
            $"{ClassName}.GenericMethod<>",
            ((Func<Type>)GenericMethod<Foo>).Method
        );
        AssertNames(
            "Generic<Foo>.Lambda<string>",
            "Generic<>.Lambda<>",
            Generic<Foo>.Lambda("captured").Method
        );
        AssertNames(
            "Generic<Foo>.LambdaWithoutClosure<string>",
            "Generic<>.LambdaWithoutClosure<>",
            Generic<Foo>.LambdaWithoutClosure<string>().Method
        );
        AssertNames(
            "Generic<Foo>.GenericIterator<string>",
            "Generic<>.GenericIterator<>",
            MoveNextOf(Generic<Foo>.GenericIterator<string>())
        );
    }

    [Fact]
    public void ClassesInGenericOnesAreNamedWithThem()
    {
        AssertNames(
            "Generic<Foo>.Nested.Method",
            "Generic<>.Nested.Method",
            ((Func<Type>)new Generic<Foo>.Nested().Method).Method
        );
        AssertNames(
            "Generic<Foo>.GenericNested<int>.Method",
            "Generic<>.GenericNested<>.Method",
            ((Func<Type>)new Generic<Foo>.GenericNested<int>().Method).Method
        );
    }

    [Theory]
    [InlineData(typeof(Generic<Foo[]>), "Generic<Foo[]>")]
    [InlineData(typeof(Generic<List<Foo>[,]>), "Generic<List<Foo>[,]>")]
    [InlineData(
        typeof(Dictionary<string, Generic<Foo>.Nested>),
        "Dictionary<string, Generic<Foo>.Nested>"
    )]
    [InlineData(typeof(Generic<int?>), "Generic<int?>")]
    [InlineData(typeof(Generic<DayOfWeek?[]>), "Generic<DayOfWeek?[]>")]
    [InlineData(typeof(Generic<List<bool>>), "Generic<List<bool>>")]
    [InlineData(typeof(Generic<object[]>), "Generic<object[]>")]
    // An enum has the type code of the integer that it is stored as.
    [InlineData(typeof(Generic<DayOfWeek>), "Generic<DayOfWeek>")]
    [InlineData(typeof(Generic<IntPtr>), "Generic<IntPtr>")]
    // .NET writes the brackets of arrays of arrays in the opposite order.
    [InlineData(typeof(Generic<int[][,]>), "Generic<int[][,]>")]
    [InlineData(typeof(Generic<Foo[,,][][,]>), "Generic<Foo[,,][][,]>")]
    [InlineData(typeof(Generic<(int, string)>), "Generic<(int, string)>")]
    [InlineData(typeof(Generic<(int, Foo[])?[]>), "Generic<(int, Foo[])?[]>")]
    [InlineData(typeof(Generic<((int, int), Foo)>), "Generic<((int, int), Foo)>")]
    // C# has no other way to write a tuple with one element.
    [InlineData(typeof(Generic<ValueTuple<int>>), "Generic<ValueTuple<int>>")]
    // .NET keeps the elements from the eighth on in another tuple.
    [InlineData(
        typeof(Generic<(int, int, int, int, int, int, int, string)>),
        "Generic<(int, int, int, int, int, int, int, string)>"
    )]
    [InlineData(
        typeof(Generic<(int, int, int, int, int, int, int, string, Foo)>),
        "Generic<(int, int, int, int, int, int, int, string, Foo)>"
    )]
    [InlineData(typeof(Generic<>), "Generic<>")]
    [InlineData(typeof(Dictionary<,>), "Dictionary<,>")]
    [InlineData(typeof(Generic<>.GenericNested<>), "Generic<>.GenericNested<>")]
    public void TypeArgumentsAreNamedWithTheirOwn(Type type, string name) =>
        Assert.Equal(name, ReadableNameExtensions.GetReadableTypeName(type));

    // .NET shares the compiled code between all classes as type arguments, so a stack frame only has
    // a placeholder for them. On Mono, which has no such placeholder, it has the actual ones.
    private static readonly Type? _placeholder = Type.GetType("System.__Canon");

    [Fact]
    public void AStackFrameOfSharedCodeIsNamedWithoutThePlaceholder()
    {
        var method = Generic<Foo>.FindOwnFrame();

        Assert.Equal(
            _placeholder == null ? "Generic<Foo>.FindOwnFrame" : "Generic<>.FindOwnFrame",
            method.GetReadableName()
        );
        Assert.Equal("Generic<>.FindOwnFrame", ReadableNameExtensions.GetNameForAllTypes(method));
    }

    [Fact]
    public void AnUnknownTypeArgumentLeavesAllOfThemOut()
    {
        var unknown = _placeholder ?? typeof(List<>).GetGenericArguments()[0];
        var type = typeof(Dictionary<,>).MakeGenericType(typeof(int), unknown);

        Assert.Equal("Dictionary<,>", ReadableNameExtensions.GetReadableTypeName(type));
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
