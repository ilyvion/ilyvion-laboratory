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
    /// as do overloads, and the namespace and type parameters are left out. Its exact text can change
    /// between versions of the library or the compiler, so don't compare it, save it or look anything
    /// up with it.
    /// </para>
    /// </remarks>
    /// <param name="method">The method. One without a name gives an empty string.</param>
    [SinceVersion(0, 39, 0)]
    public static string GetReadableName(this MethodBase method)
    {
        ArgumentNullException.ThrowIfNull(method);

        return
            method
                is {
                    Name: nameof(System.Collections.IEnumerator.MoveNext),
                    DeclaringType: { } type
                }
            && GetWrittenName(type.Name) != null
            ? GetReadableTypeName(type)
            : Qualify(GetWrittenName(method.Name) ?? method.Name, method.DeclaringType);
    }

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
    internal static string GetReadableTypeName(Type type) =>
        GetWrittenName(type.Name) is { } name
            ? Qualify(name, type.DeclaringType)
            : GetNameWithoutArity(type);

    /// <summary>
    /// Gets the name of a type without the number of type parameters that .NET adds to that of a
    /// generic one, as in 'List`1'.
    /// </summary>
    private static string GetNameWithoutArity(Type type) => type.Name.Split('`')[0];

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

    private static string Qualify(string name, Type? declaringType)
    {
        // Closure classes and iterator types are generated, and nested in the written class.
        while (declaringType is { DeclaringType: not null } && IsGenerated(declaringType.Name))
        {
            declaringType = declaringType.DeclaringType;
        }
        if (declaringType == null)
        {
            return name;
        }

        var typeName = GetNameWithoutArity(declaringType);
        return name switch
        {
            // The names of generated types have '-' in place of '.'.
            ".ctor" or "-ctor" => $"{typeName} constructor",
            ".cctor" or "-cctor" => $"{typeName} static constructor",
            _ => $"{typeName}.{name}",
        };
    }
}
