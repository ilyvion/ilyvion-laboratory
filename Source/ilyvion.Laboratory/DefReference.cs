// DefReference.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>What the library needs from a <see cref="DefReference{T}"/> of any type.</summary>
internal interface IDefReference
{
    string? DefName { get; }

    Def? Def { get; }
}

/// <summary>
/// A def that is referred to by its name and looked up each time <see cref="Def"/> is read, for a
/// <see cref="Setting{T}"/> that holds a def.
/// </summary>
/// <remarks>
/// <para>
/// The reference can be created, saved and loaded before the game has loaded any defs, and it keeps
/// the name of a def whose mod isn't active, so that the def is back once the mod is.
/// </para>
/// <para>
/// Once all defs are loaded, a <see cref="Setting{T}"/> replaces the names of defs that have been
/// renamed, by the game or a <see cref="MigrationDef"/>. A reference itself always keeps its name,
/// so read the setting again and don't keep a reference that was read before then.
/// </para>
/// <para>Two references are equal if they have the same type and name.</para>
/// </remarks>
/// <typeparam name="T">The type of the def, as used with <see cref="DefDatabase{T}"/>.</typeparam>
/// <param name="defName">
/// The name of the def, or <see langword="null"/> or an empty text to refer to no def.
/// </param>
[SinceVersion(0, 37, 0)]
[method: SinceVersion(0, 37, 0)]
public readonly struct DefReference<T>(string? defName) : IDefReference, IEquatable<DefReference<T>>
    where T : Def
{
    /// <summary>
    /// The name of the def, or <see langword="null"/> if this refers to no def.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public string? DefName { get; } = defName.NullOrEmpty() ? null : defName;

    /// <summary>
    /// The def, or <see langword="null"/> if this refers to no def or the def isn't loaded, either
    /// because its mod isn't active or because the game hasn't loaded any defs yet.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public T? Def => DefName == null ? null : DefDatabase<T>.GetNamedSilentFail(DefName);

    Def? IDefReference.Def => Def;

    /// <inheritdoc/>
    [SinceVersion(0, 37, 0)]
    public bool Equals(DefReference<T> other) =>
        string.Equals(DefName, other.DefName, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is DefReference<T> other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() =>
        DefName == null ? 0 : StringComparer.Ordinal.GetHashCode(DefName);

    /// <summary>The name of the def, or an empty text if this refers to no def.</summary>
    public override string ToString() => DefName ?? "";

    [SinceVersion(0, 37, 0)]
    public static bool operator ==(DefReference<T> left, DefReference<T> right)
    {
        return left.Equals(right);
    }

    [SinceVersion(0, 37, 0)]
    public static bool operator !=(DefReference<T> left, DefReference<T> right)
    {
        return !left.Equals(right);
    }

#pragma warning disable CA2225 // The constructor is the alternative to the operators
    [SinceVersion(0, 37, 0)]
    public static implicit operator DefReference<T>(string? defName)
    {
        return new(defName);
    }

    [SinceVersion(0, 37, 0)]
    public static implicit operator DefReference<T>(T? def)
    {
        return new(def?.defName);
    }
#pragma warning restore CA2225
}
