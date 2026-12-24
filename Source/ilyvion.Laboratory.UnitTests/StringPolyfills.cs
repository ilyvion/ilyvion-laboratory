// StringPolyfills.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

#if !v1_6_OR_GREATER
namespace ilyvion.Laboratory.UnitTests;

internal static class StringPolyfills
{
    public static bool Contains(this string text, string value, StringComparison comparison) =>
        text.IndexOf(value, comparison) >= 0;
}
#endif
