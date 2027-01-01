// UploadedLogLimit.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Works out whether mods that upload the game's log leave out text at its end.
/// </summary>
internal static class UploadedLogLimit
{
    /// <summary>How many lines Log Publisher and HugsLib upload, unless the player allows more.</summary>
    internal const int MaxLines = 10_000;

    // Both mods put a line of their own before the log, which counts too.
    private const int HeaderLines = 1;

    /// <summary>
    /// Whether <paramref name="message"/> would go beyond <see cref="MaxLines"/> if it was added to
    /// the end of <paramref name="log"/>. Reads no more of the log than it has to.
    /// </summary>
    internal static bool CutsOff(string message, TextReader log)
    {
        var messageLines = message.Count(c => c == '\n') + 1;
        var linesLeft = MaxLines - HeaderLines - messageLines;

        var buffer = new char[8192];
        while (linesLeft >= 0)
        {
            var length = log.Read(buffer, 0, buffer.Length);
            if (length == 0)
            {
                return false;
            }
            for (var i = 0; i < length; i++)
            {
                if (buffer[i] == '\n')
                {
                    linesLeft--;
                }
            }
        }
        return true;
    }
}
