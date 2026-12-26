// RenameChain.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Follows renames to the name that is used now, since something can be renamed more than once.
/// </summary>
internal static class RenameChain
{
    /// <summary>
    /// The renames that lead from <paramref name="name"/> to the first name that exists, in order.
    /// If none does, these are all renames that follow from it, without going in circles.
    /// </summary>
    /// <param name="name">The old name.</param>
    /// <param name="renameOf">Gives the rename of a name, if any.</param>
    /// <param name="newNameOf">Gives the new name of a rename.</param>
    /// <param name="exists">Whether there is something with a name.</param>
    internal static List<TRename> Follow<TRename>(
        string name,
        Func<string, TRename?> renameOf,
        Func<TRename, string> newNameOf,
        Func<string, bool> exists
    )
        where TRename : class
    {
        List<TRename> renames = [];
        HashSet<string> seen = [name];
        while (!exists(name) && renameOf(name) is { } rename && seen.Add(newNameOf(rename)))
        {
            renames.Add(rename);
            name = newNameOf(rename);
        }
        return renames;
    }
}
