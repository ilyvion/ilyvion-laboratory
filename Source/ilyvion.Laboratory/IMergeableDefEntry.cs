// IMergeableDefEntry.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Comp properties or a mod extension of which a def needs only one. When several mods each add one
/// to the same def, such as with XML patches, the library merges them into one with the values of
/// all of them.
/// </summary>
/// <remarks>
/// Implement this in a class that derives from <c>DefModExtension</c>, or from the class for the
/// comps of a kind of def that comes with the game, such as <c>CompProperties</c> or
/// <c>HediffCompProperties</c>. Without it, RimWorld makes a comp for each of the properties, and
/// <c>Def.GetModExtension</c> only returns the first of several extensions of a class.
/// <para>
/// Entries are merged whenever the game loads its defs: after the references to other defs in them
/// have been filled in, and before their <c>ResolveReferences</c> is called. Defs that are made or
/// changed later aren't looked at.
/// </para>
/// <para>
/// An exception is logged and shown in the mod health window. The def then keeps the entries that
/// haven't been merged yet.
/// </para>
/// </remarks>
[SinceVersion(0, 38, 0)]
public interface IMergeableDefEntry
{
    /// <summary>
    /// Decides which entry stays on the def: the one with the highest priority, or the first of
    /// those with the same priority. The others are merged into it from the highest priority to the
    /// lowest, in the order that they are on the def.
    /// </summary>
    [SinceVersion(0, 38, 0)]
    int Priority { get; }

    /// <summary>
    /// Whether <paramref name="other"/> can be merged into this entry. If not, both stay on the def.
    /// </summary>
    /// <param name="other">
    /// Another entry of the same def, of exactly the same class as this one.
    /// </param>
    [SinceVersion(0, 38, 0)]
    bool CanMerge(IMergeableDefEntry other);

    /// <summary>
    /// Takes over the values of <paramref name="other"/>, which is removed from the def afterwards.
    /// </summary>
    /// <param name="other">An entry for which <see cref="CanMerge"/> returned true.</param>
    [SinceVersion(0, 38, 0)]
    void Merge(IMergeableDefEntry other);
}
