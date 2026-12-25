using System.Diagnostics;

namespace ilyvion.Laboratory;

[SinceVersion(0, 2, 0)]
public static class IlyvionDebugViewSettings
{
    internal static bool showUIHelpers;

    [SinceVersion(0, 2, 0)]
    [Obsolete("Use ShouldDrawUIHelpers instead. Will be removed in 0.38.0.")]
    public static bool DrawUIHelpers => showUIHelpers;

    [SinceVersion(0, 11, 0)]
    public static bool ShouldDrawUIHelpers => showUIHelpers;

    [SinceVersion(0, 11, 0)]
    [Conditional("DEBUG")]
    public static void DrawIfUIHelpers(Action drawAction)
    {
        if (drawAction == null)
        {
            return;
        }

        if (showUIHelpers)
        {
            drawAction();
        }
    }
}
