// ColorExtensions.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.Extensions;

[SinceVersion(0, 4, 0)]
public static class ColorExtensions
{
    [SinceVersion(0, 4, 0)]
    public static Color Muted(this Color color, float factor = 2f)
    {
        Color.RGBToHSV(color, out var H, out var S, out var V);
        S /= factor;
        V /= factor;
        var muted = Color.HSVToRGB(H, S, V);
        muted.a = color.a;
        return muted;
    }
}
