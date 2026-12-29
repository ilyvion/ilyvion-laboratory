// FrameProfilerLabels.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

#if v1_7_OR_GREATER
using System.Collections.Concurrent;
using Waylith.Profiling;

namespace ilyvion.Laboratory;

/// <summary>
/// The labels of one mod's <see cref="ProfilerScope"/>s in the game's frame profiler, where they
/// begin with the mod's name. It works from any thread.
/// </summary>
internal sealed class FrameProfilerLabels(string modName)
{
    // Keeps the combined text from being built for each scope.
    private readonly ConcurrentDictionary<string, ProfilerLabelId> _ids = new();

    /// <summary>Begins a scope in the game's frame profiler if that is recording.</summary>
    /// <returns>
    /// Whether a scope was begun, which <see cref="FrameProfiler.LeaveScope"/> then has to end on
    /// the same thread.
    /// </returns>
    internal bool TryEnter(string label)
    {
        if (!FrameProfiler.IsCapturing)
        {
            return false;
        }
        if (!_ids.TryGetValue(label, out var id))
        {
            _ids[label] = id = FrameProfiler.GetOrCreateLabelId($"{modName}: {label}");
        }
        return FrameProfiler.TryEnterScope(id);
    }
}
#endif
