// CameraDriverExtensions.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.Extensions;

[SinceVersion(0, 3, 0)]
public static class CameraDriverExtensions
{
#if !v1_3
    [SinceVersion(0, 3, 0)]
    public static bool IsPanning(this CameraDriver cameraDriver)
    {
        ArgumentNullException.ThrowIfNull(cameraDriver);

        return cameraDriver.panner.Moving;
    }
#endif
}
