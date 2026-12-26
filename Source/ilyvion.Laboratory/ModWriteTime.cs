// ModWriteTime.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Security;

namespace ilyvion.Laboratory;

/// <summary>
/// Tells whether a mod's files have changed, for mods that have no version.
/// </summary>
internal static class ModWriteTime
{
    // Deep enough for <version>/Assemblies. Going through all files of all mods takes too long.
    private const int FolderDepth = 2;

    /// <summary>
    /// When a mod was last written to, in seconds since 1970, or <see langword="null"/> if it can't
    /// be read. It covers the folders of the first levels, whose time changes when a file in them is
    /// added, replaced or removed, and the files directly in the mod's folder and in About.
    /// </summary>
    internal static long? Of(string modFolder)
    {
        try
        {
            var root = new DirectoryInfo(modFolder);
            if (!root.Exists)
            {
                return null;
            }
            var newest = FoldersIn(root, FolderDepth)
                .Append(root)
                .Concat(FilesIn(root))
                .Concat(FilesIn(new DirectoryInfo(Path.Combine(modFolder, "About"))))
                .Max(entry => entry.LastWriteTimeUtc);
            return new DateTimeOffset(newest).ToUnixTimeSeconds();
        }
        catch (Exception e)
            when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
    }

    // Hidden ones, such as .git, change without the mod changing.
    private static bool IsHidden(FileSystemInfo entry) => entry.Name[0] == '.';

    private static IEnumerable<FileSystemInfo> FilesIn(DirectoryInfo folder) =>
        folder.Exists ? folder.GetFiles().Where(file => !IsHidden(file)) : [];

    private static IEnumerable<FileSystemInfo> FoldersIn(DirectoryInfo folder, int depth) =>
        depth == 0
            ? []
            : folder
                .GetDirectories()
                .Where(child => !IsHidden(child))
                .SelectMany(child => FoldersIn(child, depth - 1).Prepend(child));
}
