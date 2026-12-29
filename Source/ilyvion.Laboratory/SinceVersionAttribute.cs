// SinceVersionAttribute.cs
// Copyright (c) 2025–2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

[SinceVersion(0, 19, 0)]
[method: SinceVersion(0, 19, 0)]
[AttributeUsage(AttributeTargets.All, Inherited = false, AllowMultiple = false)]
#pragma warning disable CA1019 // Define accessors for attribute arguments
public sealed class SinceVersionAttribute(int major, int minor, int build) : Attribute
#pragma warning restore CA1019 // Define accessors for attribute arguments
{
    [SinceVersion(0, 19, 0)]
    public Version Version { get; } = new Version(major, minor, build);
}
