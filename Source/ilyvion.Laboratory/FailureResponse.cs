// FailureResponse.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.Coroutines;

/// <summary>
/// What happens to a callback of <see cref="TickCallbacks.RunEvery"/> after it threw an exception.
/// </summary>
[SinceVersion(0, 38, 0)]
public enum FailureResponse
{
    /// <summary>Keep calling it. The next call comes at its usual time.</summary>
    [SinceVersion(0, 38, 0)]
    Continue,

    /// <summary>Don't call it again.</summary>
    [SinceVersion(0, 38, 0)]
    Stop,
}
