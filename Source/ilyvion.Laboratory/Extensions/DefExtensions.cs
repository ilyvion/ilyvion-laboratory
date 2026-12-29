// DefExtensions.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.Extensions;

[SinceVersion(0, 38, 0)]
public static class DefExtensions
{
    /// <summary>
    /// Gives a def that was created in code after the game loaded its defs, such as in a
    /// <c>[StaticConstructorOnStartup]</c> class, a short hash of its own, and lets
    /// <see cref="DefDatabase{T}.GetByShortHash"/> find it. Without this, saves can't refer to the
    /// def where they use short hashes, such as for terrain, roofs, rocks and deep resources.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Add the def to its <see cref="DefDatabase{T}"/> first. For a def whose class derives from
    /// another def class that isn't abstract, that is the database of the topmost such class, such
    /// as <c>DefDatabase&lt;ThingDef&gt;</c> for a class derived from <see cref="ThingDef"/>. The
    /// game keeps short hashes only there.
    /// </para>
    /// <para>
    /// A def that is a copy of another one, including its short hash, gets a new one. A def that
    /// already has a short hash of its own keeps it. While the game is still loading and hasn't
    /// given out short hashes yet, this does nothing, since the game gives the def one.
    /// </para>
    /// <para>
    /// The short hash depends on the def's name, and on which ones are already taken. Create the
    /// same defs in the same order each time the game starts, so that they keep the short hashes
    /// that are in saves. Only call this on the main thread.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException">The def isn't in the database described above.</exception>
    [SinceVersion(0, 38, 0)]
    public static void GiveShortHash(this Def def)
    {
        ArgumentNullException.ThrowIfNull(def);

        var give =
            (Action<Def>)
                Delegate.CreateDelegate(
                    typeof(Action<Def>),
                    ((Action<Def>)GiveShortHashIn<Def>)
                        .Method.GetGenericMethodDefinition()
                        .MakeGenericMethod(DatabaseTypeOf(def.GetType()))
                );
        give(def);
    }

    /// <summary>
    /// Returns the type whose <see cref="DefDatabase{T}"/> has the short hashes of defs of the type
    /// <paramref name="defType"/>, as <see cref="GenDefDatabase.AllDefTypesWithDatabases"/> does.
    /// </summary>
    private static Type DatabaseTypeOf(Type defType)
    {
        var result = defType;
        for (var type = defType.BaseType; type != null && type != typeof(Def); type = type.BaseType)
        {
            if (!type.IsAbstract)
            {
                result = type;
            }
        }
        return result;
    }

    private static void GiveShortHashIn<TDef>(Def def)
        where TDef : Def
    {
        if (DefDatabase<TDef>.GetNamedSilentFail(def.defName) != def)
        {
            throw new ArgumentException(
                $"{def.defName} has to be added to DefDatabase<{typeof(TDef).Name}> before it is given a short hash.",
                nameof(def)
            );
        }

        var defsByShortHash = DefDatabase<TDef>.defsByShortHash;
        if (!PlayDataLoader.Loaded && defsByShortHash.Count == 0)
        {
            return;
        }

        if (def.shortHash != 0)
        {
            if (defsByShortHash.TryGetValue(def.shortHash, out var owner) && owner == def)
            {
                return;
            }
            if (
                DefDatabase<TDef>.AllDefsListForReading.Any(d =>
                    d != def && d.shortHash == def.shortHash
                )
            )
            {
                def.shortHash = 0;
            }
        }

        if (!ShortHashGiver.takenHashesPerDeftype.TryGetValue(typeof(TDef), out var takenHashes))
        {
            takenHashes = [];
            ShortHashGiver.takenHashesPerDeftype.Add(typeof(TDef), takenHashes);
        }
        if (def.shortHash == 0)
        {
#if v1_4_OR_GREATER
            ShortHashGiver.GiveShortHash(def, typeof(TDef), takenHashes);
#else
            ShortHashGiver.GiveShortHash(def, typeof(TDef));
#endif
        }
        else
        {
            _ = takenHashes.Add(def.shortHash);
        }

        // DefDatabase.Add doesn't do this, and the game only does it once, while it loads.
        defsByShortHash[def.shortHash] = (TDef)def;
    }
}
