// CustomBackCompatibility.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

using System.Xml;

namespace ilyvion.Laboratory;

/// <summary>
/// Chooses the type to load a saved object as. See <see cref="CustomBackCompatibility"/> for when
/// it is called.
/// </summary>
/// <param name="baseType">The type the object is loaded as, e.g. that of the field it is for.</param>
/// <param name="providedClassName">
/// The class name in the save, or the full name of <paramref name="baseType"/> if the save has none.
/// </param>
/// <param name="node">The saved object's XML node.</param>
/// <returns>The type to use, or <see langword="null"/> to leave the choice to others.</returns>
[SinceVersion(0, 5, 0)]
public delegate Type? GetBackCompatibleType(Type baseType, string providedClassName, XmlNode node);

/// <summary>
/// Replaces the types of saved objects while a save is loaded, e.g. for classes that have been
/// renamed or removed.
/// </summary>
/// <remarks>
/// The replacements are consulted for each <see cref="IExposable"/> object the game creates from a
/// save, before the game looks up its class, so they also apply to classes that still exist. The
/// first match is used, in this order:
/// <list type="number">
/// <item><description>
/// <see cref="RegisterBaseTypeReplacement"/> and <see cref="RegisterBaseTypeDummy"/>
/// </description></item>
/// <item><description>
/// <see cref="RegisterProvidedClassNameReplacement"/> and
/// <see cref="RegisterProvidedClassNameDummy"/>
/// </description></item>
/// <item><description>
/// <see cref="MigrationDef.classRenames"/> of <see cref="MigrationDef"/>s, which need no code
/// </description></item>
/// <item><description>
/// <see cref="RegisterCustomReplacement"/>, in the order they were registered
/// </description></item>
/// </list>
/// Register replacements at startup, before a save is loaded. They apply to every save and can't be
/// unregistered.
/// </remarks>
[SinceVersion(0, 5, 0)]
public static partial class CustomBackCompatibility
{
    internal static Dictionary<Type, TypeReplacement> TypeReplacements = [];
    internal static Dictionary<string, TypeReplacement> ProvidedClassNameReplacements = [];
    internal static List<GetBackCompatibleType> CustomReplacements = [];

    /// <summary>
    /// Loads every object that is loaded as a <paramref name="baseType"/> as a
    /// <paramref name="newBaseType"/>, whatever its class name in the save. Registering the same
    /// <paramref name="baseType"/> again logs a warning and overwrites the earlier replacement.
    /// </summary>
    /// <param name="baseType">
    /// The exact type objects are loaded as, e.g. that of the field they are for. Types derived from
    /// it are not affected.
    /// </param>
    /// <param name="newBaseType">The type to create.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    [SinceVersion(0, 5, 0)]
    // Not inlined, so that the calling assembly is that of the mod.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void RegisterBaseTypeReplacement(Type baseType, Type newBaseType) =>
        AddBaseTypeReplacement(baseType, newBaseType, Assembly.GetCallingAssembly());

    private static void AddBaseTypeReplacement(
        Type baseType,
        Type newBaseType,
        Assembly registeredBy
    )
    {
        ArgumentNullException.ThrowIfNull(baseType);
        ArgumentNullException.ThrowIfNull(newBaseType);

        if (TypeReplacements.ContainsKey(baseType))
        {
            Logger.LogWarning(
                $"A base type replacement for '{baseType}' is already registered; overwriting it."
            );
        }
        TypeReplacements[baseType] = new TypeReplacement(newBaseType, registeredBy);
    }

    /// <summary>
    /// Loads every object whose class name in the save is <paramref name="providedClassName"/> as a
    /// <paramref name="newType"/>. Registering the same <paramref name="providedClassName"/> again
    /// logs a warning and overwrites the earlier replacement.
    /// </summary>
    /// <param name="providedClassName">
    /// The class name exactly as it is in the save's <c>Class</c> attribute.
    /// </param>
    /// <param name="newType">The type to create.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    [SinceVersion(0, 5, 0)]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void RegisterProvidedClassNameReplacement(
        string providedClassName,
        Type newType
    ) => AddProvidedClassNameReplacement(providedClassName, newType, Assembly.GetCallingAssembly());

    private static void AddProvidedClassNameReplacement(
        string providedClassName,
        Type newType,
        Assembly registeredBy
    )
    {
        ArgumentNullException.ThrowIfNull(providedClassName);
        ArgumentNullException.ThrowIfNull(newType);

        if (ProvidedClassNameReplacements.ContainsKey(providedClassName))
        {
            Logger.LogWarning(
                $"A provided class name replacement for '{providedClassName}' is already "
                    + "registered; overwriting it."
            );
        }
        ProvidedClassNameReplacements[providedClassName] = new TypeReplacement(
            newType,
            registeredBy
        );
    }

    /// <summary>
    /// Registers a function that chooses the type of objects no other kind of replacement matches.
    /// If it throws, it is skipped for that object, and its first error is logged.
    /// </summary>
    /// <param name="customReplacement">
    /// The function, which returns <see langword="null"/> for objects it doesn't replace.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="customReplacement"/> is null.
    /// </exception>
    [SinceVersion(0, 5, 0)]
    public static void RegisterCustomReplacement(GetBackCompatibleType customReplacement)
    {
        ArgumentNullException.ThrowIfNull(customReplacement);

        CustomReplacements.Add(customReplacement);
    }

    /// <summary>
    /// Like <see cref="RegisterBaseTypeReplacement"/>, with a type that loads nothing, for objects
    /// that are no longer needed.
    /// </summary>
    /// <param name="baseType">The exact type objects are loaded as.</param>
    /// <exception cref="ArgumentNullException"><paramref name="baseType"/> is null.</exception>
    [SinceVersion(0, 5, 0)]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void RegisterBaseTypeDummy(Type baseType) =>
        AddBaseTypeReplacement(baseType, typeof(ExposableDummy), Assembly.GetCallingAssembly());

    /// <summary>
    /// Like <see cref="RegisterProvidedClassNameReplacement"/>, with a type that loads nothing, for
    /// objects whose class has been removed.
    /// </summary>
    /// <param name="providedClassName">
    /// The class name exactly as it is in the save's <c>Class</c> attribute.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="providedClassName"/> is null.
    /// </exception>
    [SinceVersion(0, 5, 0)]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void RegisterProvidedClassNameDummy(string providedClassName) =>
        AddProvidedClassNameReplacement(
            providedClassName,
            typeof(ExposableDummy),
            Assembly.GetCallingAssembly()
        );

    /// <summary>Whether <paramref name="type"/> is the one that loads nothing.</summary>
    internal static bool IsDummy(Type type) => type == typeof(ExposableDummy);
}
