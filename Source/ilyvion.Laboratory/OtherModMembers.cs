// OtherModMembers.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Looks up types and members of another mod by name, for
/// <see cref="IlyvionMod.BindIntegration"/>. A lookup that finds nothing throws an exception that
/// names what is missing, which turns off the integration.
/// </summary>
[SinceVersion(0, 38, 0)]
public sealed class OtherModMembers
{
    private readonly string _modName;
    private readonly IReadOnlyList<Assembly> _assemblies;

    internal OtherModMembers(string modName, IReadOnlyList<Assembly> assemblies)
    {
        _modName = modName;
        _assemblies = assemblies;
    }

    /// <summary>
    /// Finds a type in the other mod's own assemblies, public or not.
    /// </summary>
    /// <param name="name">
    /// The type's full name, with its namespace. The name of a nested type comes after that of the
    /// type it is in and a <c>+</c>.
    /// </param>
    /// <param name="otherNames">
    /// Names that the type has in other versions of the mod, tried in order.
    /// </param>
    /// <returns>The type with the first of the names that exists.</returns>
    /// <exception cref="TypeLoadException">The mod has no type with any of the names.</exception>
    [SinceVersion(0, 38, 0)]
    public Type RequireType(string name, params string[] otherNames)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(otherNames);

        string[] names = [name, .. otherNames];
        return names
                .SelectMany(n => _assemblies.Select(a => a.GetType(n, throwOnError: false)))
                .FirstOrDefault(type => type != null)
            ?? throw new TypeLoadException(
                $"{_modName} has no type named {string.Join(" or ", names)}"
            );
    }

    /// <summary>
    /// Finds a method of a type or its base types, whether it is public or not and static or not.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="name">The method's name.</param>
    /// <param name="parameters">
    /// The types of the method's parameters. If <see langword="null"/>, the method may have any
    /// parameters; if there are several with the name, the one without parameters is used.
    /// </param>
    /// <returns>The method.</returns>
    /// <exception cref="MissingMethodException">There is no such method.</exception>
    /// <exception cref="AmbiguousMatchException">
    /// <paramref name="parameters"/> is <see langword="null"/>, and there are several methods with
    /// the name, all with parameters.
    /// </exception>
    [SinceVersion(0, 38, 0)]
    public MethodInfo RequireMethod(Type type, string name, Type[]? parameters = null)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(name);

        return AccessTools.Method(type, name, parameters)
            ?? throw new MissingMethodException(
                Missing(
                    type,
                    "method",
                    parameters == null
                        ? name
                        : $"{name}({string.Join(", ", parameters.Select(p => p.Name))})"
                )
            );
    }

    /// <summary>
    /// Finds a field of a type or its base types, whether it is public or not and static or not.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="name">The field's name.</param>
    /// <returns>The field.</returns>
    /// <exception cref="MissingFieldException">There is no such field.</exception>
    [SinceVersion(0, 38, 0)]
    public FieldInfo RequireField(Type type, string name)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(name);

        return AccessTools.Field(type, name)
            ?? throw new MissingFieldException(Missing(type, "field", name));
    }

    /// <summary>
    /// Finds a property of a type or its base types, whether it is public or not and static or not.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="name">The property's name.</param>
    /// <returns>The property.</returns>
    /// <exception cref="MissingMemberException">There is no such property.</exception>
    [SinceVersion(0, 38, 0)]
    public PropertyInfo RequireProperty(Type type, string name)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(name);

        return AccessTools.Property(type, name)
            ?? throw new MissingMemberException(Missing(type, "property", name));
    }

    private string Missing(Type type, string kind, string name) =>
        $"{_modName}: {type.FullName} has no {kind} named {name}";
}
