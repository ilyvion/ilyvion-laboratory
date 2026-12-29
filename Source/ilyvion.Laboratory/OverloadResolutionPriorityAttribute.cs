// OverloadResolutionPriorityAttribute.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

#if !v1_7_OR_GREATER
namespace System.Runtime.CompilerServices;

/// <summary>The compiler recognizes this attribute by name; .NET Framework doesn't have it.</summary>
[AttributeUsage(
    AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Property,
    Inherited = false
)]
internal sealed class OverloadResolutionPriorityAttribute(int priority) : Attribute
{
    public int Priority { get; } = priority;
}
#endif
