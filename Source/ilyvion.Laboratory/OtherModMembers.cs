// OtherModMembers.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory;

/// <summary>
/// Looks up types and members of another mod by name, for
/// <see cref="IlyvionMod.BindIntegration"/>. A lookup that finds nothing turns off the integration.
/// </summary>
/// <remarks>
/// The <c>Require</c> methods throw an exception that names what is missing, so only the first
/// missing type or member is reported. The <c>Expect</c> methods return <see langword="null"/>
/// instead, so that the lookups go on and all that is missing is reported together.
/// </remarks>
[SinceVersion(0, 38, 0)]
public sealed class OtherModMembers
{
    private readonly string _modName;
    private readonly IReadOnlyList<Assembly> _assemblies;
    private readonly List<string> _missing = [];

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
                        : $"{name}({string.Join(", ", parameters.Select(ReadableNameExtensions.GetArgumentName))})"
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

    /// <summary>
    /// Finds a type like <see cref="RequireType"/>, but goes on if there is none. The integration is
    /// then turned off after all lookups.
    /// </summary>
    /// <param name="name"><inheritdoc cref="RequireType" path="/param[@name='name']"/></param>
    /// <param name="otherNames">
    /// <inheritdoc cref="RequireType" path="/param[@name='otherNames']"/>
    /// </param>
    /// <returns>
    /// The type with the first of the names that exists, or <see langword="null"/> if there is none.
    /// </returns>
    [SinceVersion(0, 39, 0)]
    public Type? ExpectType(string name, params string[] otherNames) =>
        Expect(() => RequireType(name, otherNames));

    /// <summary>
    /// Finds a method like <see cref="RequireMethod"/>, but goes on if there is none, or if several
    /// match. The integration is then turned off after all lookups.
    /// </summary>
    /// <param name="type">
    /// The type. If it is <see langword="null"/> because an earlier <c>Expect</c> method didn't find
    /// it, nothing is looked up, and only what that method didn't find is reported.
    /// </param>
    /// <param name="name"><inheritdoc cref="RequireMethod" path="/param[@name='name']"/></param>
    /// <param name="parameters">
    /// <inheritdoc cref="RequireMethod" path="/param[@name='parameters']"/>
    /// </param>
    /// <returns>The method, or <see langword="null"/> if it wasn't found.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="type"/> is <see langword="null"/>, but no <c>Expect</c> method has failed to
    /// find something.
    /// </exception>
    [SinceVersion(0, 39, 0)]
    public MethodInfo? ExpectMethod(Type? type, string name, Type[]? parameters = null) =>
        ExpectMember(type, t => RequireMethod(t, name, parameters), "method", name);

    /// <summary>
    /// Finds a field like <see cref="RequireField"/>, but goes on if there is none. The integration
    /// is then turned off after all lookups.
    /// </summary>
    /// <param name="type"><inheritdoc cref="ExpectMethod" path="/param[@name='type']"/></param>
    /// <param name="name"><inheritdoc cref="RequireField" path="/param[@name='name']"/></param>
    /// <returns>The field, or <see langword="null"/> if it wasn't found.</returns>
    /// <exception cref="ArgumentNullException">
    /// <inheritdoc cref="ExpectMethod" path="/exception"/>
    /// </exception>
    [SinceVersion(0, 39, 0)]
    public FieldInfo? ExpectField(Type? type, string name) =>
        ExpectMember(type, t => RequireField(t, name), "field", name);

    /// <summary>
    /// Finds a property like <see cref="RequireProperty"/>, but goes on if there is none. The
    /// integration is then turned off after all lookups.
    /// </summary>
    /// <param name="type"><inheritdoc cref="ExpectMethod" path="/param[@name='type']"/></param>
    /// <param name="name"><inheritdoc cref="RequireProperty" path="/param[@name='name']"/></param>
    /// <returns>The property, or <see langword="null"/> if it wasn't found.</returns>
    /// <exception cref="ArgumentNullException">
    /// <inheritdoc cref="ExpectMethod" path="/exception"/>
    /// </exception>
    [SinceVersion(0, 39, 0)]
    public PropertyInfo? ExpectProperty(Type? type, string name) =>
        ExpectMember(type, t => RequireProperty(t, name), "property", name);

    /// <summary>
    /// Runs <paramref name="bind"/> with these members, and throws if anything is missing.
    /// </summary>
    /// <exception cref="MissingMemberException">
    /// An <c>Expect</c> method didn't find something. The message has a line for each thing that is
    /// missing. If <paramref name="bind"/> threw an exception after that, it is the inner one.
    /// </exception>
    internal void Bind(Action<OtherModMembers> bind)
    {
        try
        {
            bind(this);
        }
        catch (Exception e) when (_missing.Count > 0)
        {
            throw new MissingMemberException(string.Join("\n", _missing), e);
        }

        if (_missing.Count > 0)
        {
            throw new MissingMemberException(string.Join("\n", _missing));
        }
    }

    private T? ExpectMember<T>(Type? type, Func<Type, T> require, string kind, string name)
        where T : MemberInfo
    {
        ArgumentNullException.ThrowIfNull(name);
        if (type == null)
        {
            // Returning null without anything missing would leave the integration on.
            return _missing.Count > 0 ? null : throw new ArgumentNullException(nameof(type));
        }

        try
        {
            return Expect(() => require(type));
        }
        catch (AmbiguousMatchException)
        {
            AddMissing($"{_modName}: {type.FullName} has more than one {kind} named {name}");
            return null;
        }
    }

    private T? Expect<T>(Func<T> require)
        where T : MemberInfo
    {
        try
        {
            return require();
        }
        catch (Exception e) when (e is TypeLoadException or MissingMemberException)
        {
            AddMissing(e.Message);
            return null;
        }
    }

    private void AddMissing(string message)
    {
        if (!_missing.Contains(message))
        {
            _missing.Add(message);
        }
    }

    private string Missing(Type type, string kind, string name) =>
        $"{_modName}: {type.FullName} has no {kind} named {name}";
}
