// ClearOnGameEndAttribute.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Clears a static field whenever the player leaves a game, by going to the main menu or loading a
/// save, so that nothing in it is mixed up with the things of the next game or keeps the old one in
/// memory.
/// </summary>
/// <remarks>
/// <code>
/// [ClearOnGameEnd]
/// private static readonly Dictionary&lt;Pawn, int&gt; ScoreCache = [];
/// </code>
/// What happens to the field depends on its value:
/// <list type="bullet">
/// <item><description>
/// A value of a class with a public <c>void Clear()</c> method, such as a collection or one of this
/// library's caches, is cleared with it, and stays in the field.
/// </description></item>
/// <item><description>
/// The elements of an array are set to their default value, and the array stays in the field.
/// </description></item>
/// <item><description>
/// Any other field is set to its default value, such as <see langword="null"/> or 0, and not to the
/// value of its initializer. Use <see cref="GameScoped{T}"/> for a value that has to be created again.
/// It can't be done to a <see langword="readonly"/> field, which is logged as an error.
/// </description></item>
/// </list>
/// <para>
/// The attribute works in the assemblies of mods that reference this library. It can't be used for
/// instance fields, fields in generic types or <see cref="ThreadStaticAttribute"/> fields, which is
/// logged as an error when the fields are cleared for the first time.
/// </para>
/// <para>
/// Clearing can happen on another thread than the main thread, while a loading screen is shown. It
/// runs the static constructor of the class with the field if that hasn't run yet.
/// </para>
/// </remarks>
[SinceVersion(0, 37, 0)]
[method: SinceVersion(0, 37, 0)]
[AttributeUsage(AttributeTargets.Field)]
public sealed class ClearOnGameEndAttribute() : Attribute;
