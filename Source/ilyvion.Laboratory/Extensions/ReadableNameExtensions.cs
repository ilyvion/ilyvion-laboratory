// ReadableNameExtensions.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.Extensions;

/// <summary>
/// Gets readable names for code, such as to say in the log which of a mod's callbacks failed.
/// </summary>
[SinceVersion(0, 39, 0)]
public static class ReadableNameExtensions
{
    /// <summary>
    /// Gets a readable name for a method, such as 'MyClass.MyMethod' or 'MyClass constructor'.
    /// </summary>
    /// <remarks>
    /// The compiler makes up names for some methods, such as
    /// <c>&lt;MyMethod&gt;b__0_0</c> for a lambda. A lambda gets the name of the method that it is
    /// written in, a local function its own name with that of the class, and the generated code of an
    /// iterator or async method the name of that method.
    /// <para>
    /// The name is only meant to be shown. It isn't unique: the lambdas in a method share its name,
    /// as do overloads, and the namespace is left out. Its exact text can change between versions of
    /// the library or the compiler, so don't compare it, save it or look anything up with it.
    /// </para>
    /// <para>
    /// Generic classes and methods have their type arguments in the name, such as
    /// 'MyCache&lt;Foo&gt;.Update'. Where these aren't known, which .NET doesn't always tell, it is
    /// 'MyCache&lt;&gt;.Update', or 'MyCache&lt;,&gt;.Update' for two. A class nested in a generic
    /// one has the name of that in front.
    /// </para>
    /// </remarks>
    /// <param name="method">The method. One without a name gives an empty string.</param>
    [SinceVersion(0, 39, 0)]
    public static string GetReadableName(this MethodBase method)
    {
        ArgumentNullException.ThrowIfNull(method);

        return GetName(method, showArguments: true);
    }

    /// <summary>
    /// Gets the name of a method without type arguments, such as 'MyCache&lt;&gt;.Update', which is the
    /// same for all of them.
    /// </summary>
    internal static string GetNameForAllTypes(MethodBase method) =>
        GetName(method, showArguments: false);

    private static string GetName(MethodBase method, bool showArguments) =>
        method is { Name: nameof(System.Collections.IEnumerator.MoveNext), DeclaringType: { } type }
        && GetWrittenName(type.Name) != null
            ? GetReadableTypeName(type, showArguments)
            : Qualify(
                GetWrittenName(method.Name) ?? method.Name,
                method.DeclaringType,
                [
                    .. ArgumentsOf(method.DeclaringType),
                    .. method.IsGenericMethod ? method.GetGenericArguments() : [],
                ],
                showArguments
            );

    /// <summary>
    /// Gets a readable name for the method that a delegate calls, such as a callback. If it calls
    /// several, it is that of the last one.
    /// </summary>
    /// <remarks><inheritdoc cref="GetReadableName(MethodBase)" path="/remarks"/></remarks>
    /// <param name="callback">The delegate.</param>
    [SinceVersion(0, 39, 0)]
    public static string GetReadableName(this Delegate callback)
    {
        ArgumentNullException.ThrowIfNull(callback);

        return callback.Method.GetReadableName();
    }

    /// <summary>
    /// Gets the name of the method or local function that the compiler generated
    /// <paramref name="type"/> for, as 'Class.Method', or the name of a type that is written in the
    /// code.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="showArguments">
    /// Whether the name has the type arguments that are known, or is the same for all of them.
    /// </param>
    internal static string GetReadableTypeName(Type type, bool showArguments = true) =>
        GetWrittenName(type.Name) is { } name
            ? Qualify(name, type.DeclaringType, ArgumentsOf(type), showArguments)
            : GetTypeName(type, ArgumentsOf(type), showArguments);

    private static Type[] ArgumentsOf(Type? type) =>
        type is { IsGenericType: true } ? type.GetGenericArguments() : [];

    /// <summary>Gets the name of a type with that of the generic ones it is nested in.</summary>
    /// <param name="type">The type, which can be the definition of a generic one.</param>
    /// <param name="arguments">
    /// The type arguments of <paramref name="type"/>, which start with those of the types it is nested
    /// in, and can be followed by others.
    /// </param>
    /// <param name="showArguments">Whether the name has the type arguments that are known.</param>
    /// <param name="alwaysShowOuter">
    /// Whether the name also has those of the types it is nested in that aren't generic.
    /// </param>
    private static string GetTypeName(
        Type type,
        Type[] arguments,
        bool showArguments,
        bool alwaysShowOuter = false
    )
    {
        var outer = type.DeclaringType;
        var outerCount = ArgumentsOf(outer).Length;
        var ownCount = ArgumentsOf(type).Length - outerCount;
        // .NET adds the number of type parameters to the name, as in 'List`1'.
        var name =
            type.Name.Split('`')[0]
            + FormatArguments([.. arguments.Skip(outerCount).Take(ownCount)], showArguments);
        return outer != null && (alwaysShowOuter || outer.IsGenericType)
            ? $"{GetTypeName(outer, arguments, showArguments, alwaysShowOuter)}.{name}"
            : name;
    }

    /// <summary>
    /// Gets the name of a type with its namespace and all types it is nested in, such as
    /// 'MyMod.Outer.MyCache&lt;Foo&gt;', to tell types with the same name apart.
    /// </summary>
    /// <param name="type">The type. One that the compiler generated keeps its own name.</param>
    /// <param name="showArguments">Whether the name has the type arguments that are known.</param>
    internal static string GetFullTypeName(Type type, bool showArguments = true)
    {
        var name = GetTypeName(type, ArgumentsOf(type), showArguments, alwaysShowOuter: true);
        return string.IsNullOrEmpty(type.Namespace) ? name : $"{type.Namespace}.{name}";
    }

    private static string FormatArguments(Type[] arguments, bool showArguments) =>
        arguments.Length == 0 ? ""
        : showArguments && Array.TrueForAll(arguments, IsKnown)
            ? $"<{string.Join(", ", arguments.Select(GetArgumentName))}>"
        : $"<{new string(',', arguments.Length - 1)}>";

    /// <summary>
    /// Whether a type argument is an actual type. Code that .NET shares between type arguments can
    /// have a placeholder there instead.
    /// </summary>
    private static bool IsKnown(Type argument) =>
        argument.GetElementType() is { } element
            ? IsKnown(element)
            : !argument.IsGenericParameter && argument.FullName != "System.__Canon";

    /// <summary>
    /// Gets the name of a type the way that it is written in C# as a type argument or the type of a
    /// parameter, such as 'int', 'Foo?', '(int, string)' or 'List&lt;string&gt;'. A reference, which
    /// only <see cref="GetParameterTypeName"/> can name as in C#, is like 'int&amp;'.
    /// </summary>
    internal static string GetArgumentName(Type argument)
    {
        // The name of an array is that of its element type with brackets behind it. C# has the
        // brackets of the outer array first, but .NET those of the inner one.
        var brackets = "";
        while (argument.IsArray && argument.GetElementType() is { } item)
        {
            brackets += argument.Name[item.Name.Length..];
            argument = item;
        }

        var name =
            argument.GetElementType() is { } element
                ? GetArgumentName(element) + argument.Name[element.Name.Length..]
            : argument.IsGenericParameter ? argument.Name
            : Nullable.GetUnderlyingType(argument) is { } underlying
                ? $"{GetArgumentName(underlying)}?"
            : _keywords.TryGetValue(argument, out var keyword) ? keyword
            : GetTupleElements(argument) is { Count: > 1 } elements && elements.TrueForAll(IsKnown)
                ? $"({string.Join(", ", elements.Select(GetArgumentName))})"
            : GetReadableTypeName(argument);
        return name + brackets;
    }

    /// <summary>
    /// Gets the name of the type of a parameter the way that it is written in C#, such as 'int' or
    /// 'ref int'.
    /// </summary>
    internal static string GetParameterTypeName(ParameterInfo parameter)
    {
        var type = parameter.ParameterType;
        if (!type.IsByRef || type.GetElementType() is not { } referenced)
        {
            return GetArgumentName(type);
        }

        var keyword = (parameter.IsIn, parameter.IsOut) switch
        {
            (true, false) => "in",
            (false, true) => "out",
            _ => "ref",
        };
        return $"{keyword} {GetArgumentName(referenced)}";
    }

    /// <summary>
    /// The types of the elements of a tuple, or an empty list if <paramref name="type"/> isn't one.
    /// </summary>
    private static List<Type> GetTupleElements(Type type)
    {
        const int MaxOwnElements = 7;
        if (
            type.Namespace != nameof(System)
            || !type.Name.StartsWith("ValueTuple`", StringComparison.Ordinal)
        )
        {
            return [];
        }

        // The elements that don't fit are in another tuple, which is the last type argument.
        var arguments = ArgumentsOf(type);
        return
            arguments.Length > MaxOwnElements
            && GetTupleElements(arguments[MaxOwnElements]) is { Count: > 0 } rest
            ? [.. arguments.Take(MaxOwnElements), .. rest]
            : [.. arguments];
    }

    /// <summary>The types that C# has a keyword for, which .NET has no list of.</summary>
    private static readonly Dictionary<Type, string> _keywords = new()
    {
        [typeof(bool)] = "bool",
        [typeof(byte)] = "byte",
        [typeof(sbyte)] = "sbyte",
        [typeof(char)] = "char",
        [typeof(decimal)] = "decimal",
        [typeof(double)] = "double",
        [typeof(float)] = "float",
        [typeof(int)] = "int",
        [typeof(uint)] = "uint",
        [typeof(long)] = "long",
        [typeof(ulong)] = "ulong",
        [typeof(short)] = "short",
        [typeof(ushort)] = "ushort",
        [typeof(object)] = "object",
        [typeof(string)] = "string",
        [typeof(void)] = "void",
    };

    /// <summary>
    /// Gets the name of a field, or that of the property that the compiler generated it for.
    /// </summary>
    internal static string GetReadableFieldName(FieldInfo field) =>
        field.Name.EndsWith(">k__BackingField", StringComparison.Ordinal)
            ? GetWrittenName(field.Name) ?? field.Name
            : field.Name;

    private static bool IsGenerated(string name) => name is ['<', ..];

    /// <summary>
    /// Gets the name of the method, local function or property that the compiler generated the given
    /// name from, or <see langword="null"/> if it isn't such a name.
    /// </summary>
    private static string? GetWrittenName(string name)
    {
        // Iterator types are named like '<Method>d__1' or '<<Method>g__LocalFunction|1_0>d', lambdas
        // like '<Method>b__1_0', local functions like '<Method>g__LocalFunction|1_0', and the types
        // of async lambdas like '<<Method>b__1_0>d'.
        var end = name.LastIndexOf('>');
        if (!IsGenerated(name) || end <= 1)
        {
            return null;
        }

        const string LocalFunctionMarker = ">g__";
        var marker = name.IndexOf(LocalFunctionMarker, StringComparison.Ordinal);
        if (marker >= 0)
        {
            return name[(marker + LocalFunctionMarker.Length)..].Split('|')[0];
        }

        var written = name[1..end];
        return GetWrittenName(written) ?? written;
    }

    /// <param name="name">The name of a method or local function.</param>
    /// <param name="declaringType">The type it is in, which can be generated.</param>
    /// <param name="arguments">
    /// The type arguments of <paramref name="declaringType"/> and then those of the method. A
    /// generated type also has those of the method it is generated for.
    /// </param>
    /// <param name="showArguments">Whether the name has the type arguments that are known.</param>
    private static string Qualify(
        string name,
        Type? declaringType,
        Type[] arguments,
        bool showArguments
    )
    {
        // Closure classes and iterator types are generated, and nested in the written class.
        while (declaringType is { DeclaringType: not null } && IsGenerated(declaringType.Name))
        {
            declaringType = declaringType.DeclaringType;
        }
        var methodArguments = FormatArguments(
            [.. arguments.Skip(ArgumentsOf(declaringType).Length)],
            showArguments
        );
        if (declaringType == null)
        {
            return name + methodArguments;
        }

        var typeName = GetTypeName(declaringType, arguments, showArguments);
        return name switch
        {
            // The names of generated types have '-' in place of '.'.
            ".ctor" or "-ctor" => $"{typeName} constructor",
            ".cctor" or "-cctor" => $"{typeName} static constructor",
            _ => $"{typeName}.{name}{methodArguments}",
        };
    }
}
