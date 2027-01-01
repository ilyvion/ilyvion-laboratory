// CodeName.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory;

/// <summary>
/// The readable name of a piece of code, or one that a mod has given it. Generic code has one that is
/// the same for all type arguments, and one with the type arguments.
/// </summary>
/// <param name="ForAllTypes">
/// The name without the type arguments, such as 'MyCache&lt;&gt;.Update', to compare and count by.
/// </param>
/// <param name="WithTypes">
/// The name to show, with the type arguments if they are known, such as
/// 'MyCache&lt;Foo&gt;.Update'.
/// </param>
internal sealed record CodeName(string ForAllTypes, string WithTypes)
{
    /// <summary>Uses a name that a mod has given to something.</summary>
    public static implicit operator CodeName(string name) => new(name, name);

    internal static CodeName Of(MethodBase method) =>
        new(ReadableNameExtensions.GetNameForAllTypes(method), method.GetReadableName());

    internal static CodeName Of(Delegate callback) => Of(callback.Method);

    /// <summary>
    /// Gets the name of a type, or of the method that the compiler generated it for.
    /// </summary>
    internal static CodeName Of(Type type) =>
        new(
            ReadableNameExtensions.GetReadableTypeName(type, showArguments: false),
            ReadableNameExtensions.GetReadableTypeName(type)
        );

    /// <summary>Adds <paramref name="text"/> to the end of both names.</summary>
    internal CodeName Append(string text) => new(ForAllTypes + text, WithTypes + text);
}
