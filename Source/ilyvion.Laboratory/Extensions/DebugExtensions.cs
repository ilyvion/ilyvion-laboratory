// DebugExtensions.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.Extensions;

[SinceVersion(0, 4, 0)]
public static class DebugExtensions
{
    [SinceVersion(0, 4, 0)]
    public static T Dump<T>(this T dump)
    {
        Logger.LogDevMessage($"DUMP: {dump?.ToString() ?? "<null>"}");
        return dump;
    }

    [SinceVersion(0, 4, 0)]
    public static T Dump<T, TDumped>(this T dump, Func<T, TDumped> dumper)
    {
        ArgumentNullException.ThrowIfNull(dumper);
        Logger.LogDevMessage($"DUMP: {dumper(dump)?.ToString() ?? "<null>"}");
        return dump;
    }
}
