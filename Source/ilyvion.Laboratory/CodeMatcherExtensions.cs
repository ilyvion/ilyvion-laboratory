// CodeMatcherExtensions.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Extensions for <see cref="CodeMatcher"/> that throw <see cref="TranspilerMismatchException"/>
/// when a search finds nothing, for use inside <see cref="TranspilerUtility.PatchOrOriginal"/>.
/// </summary>
[SinceVersion(0, 27, 0)]
public static class CodeMatcherExtensions
{
    /// <summary>
    /// Searches forward for an instruction matching <paramref name="predicate"/>.
    /// </summary>
    /// <param name="codeMatcher">The code matcher.</param>
    /// <param name="predicate">The predicate the instruction must match.</param>
    /// <param name="expected">
    /// What is searched for, e.g. <c>call to Widgets.Label</c>; the exception's detail is this
    /// followed by <c> not found.</c>
    /// </param>
    /// <exception cref="TranspilerMismatchException">No instruction matches.</exception>
    [SinceVersion(0, 27, 0)]
    public static CodeMatcher ExpectForward(
        this CodeMatcher codeMatcher,
        Func<CodeInstruction, bool> predicate,
        string expected
    )
    {
        ArgumentNullException.ThrowIfNull(codeMatcher);

        return codeMatcher.SearchForward(predicate).Expect(expected);
    }

    /// <summary>
    /// Searches backwards for an instruction matching <paramref name="predicate"/>.
    /// </summary>
    /// <inheritdoc cref="ExpectForward"/>
    [SinceVersion(0, 27, 0)]
    public static CodeMatcher ExpectBackwards(
        this CodeMatcher codeMatcher,
        Func<CodeInstruction, bool> predicate,
        string expected
    )
    {
        ArgumentNullException.ThrowIfNull(codeMatcher);

        return codeMatcher.SearchBackwards(predicate).Expect(expected);
    }

    /// <summary>
    /// Searches forward for a sequence of instructions matching <paramref name="matches"/> and
    /// moves to its first instruction.
    /// </summary>
    /// <param name="codeMatcher">The code matcher.</param>
    /// <param name="expected">
    /// What is searched for, e.g. <c>call to Widgets.Label</c>; the exception's detail is this
    /// followed by <c> not found.</c>
    /// </param>
    /// <param name="matches">The matches for the consecutive instructions of the sequence.</param>
    /// <exception cref="TranspilerMismatchException">No sequence matches.</exception>
    [SinceVersion(0, 33, 0)]
    public static CodeMatcher ExpectMatchStartForward(
        this CodeMatcher codeMatcher,
        string expected,
        params CodeMatch[] matches
    )
    {
        ArgumentNullException.ThrowIfNull(codeMatcher);

        return codeMatcher.MatchStartForward(matches).Expect(expected);
    }

    /// <summary>
    /// Searches forward for a sequence of instructions matching <paramref name="matches"/> and
    /// moves to its last instruction.
    /// </summary>
    /// <inheritdoc cref="ExpectMatchStartForward"/>
    [SinceVersion(0, 33, 0)]
    public static CodeMatcher ExpectMatchEndForward(
        this CodeMatcher codeMatcher,
        string expected,
        params CodeMatch[] matches
    )
    {
        ArgumentNullException.ThrowIfNull(codeMatcher);

        return codeMatcher.MatchEndForward(matches).Expect(expected);
    }

    /// <summary>
    /// Searches backwards for a sequence of instructions matching <paramref name="matches"/> and
    /// moves to its first instruction.
    /// </summary>
    /// <inheritdoc cref="ExpectMatchStartForward"/>
    [SinceVersion(0, 33, 0)]
    public static CodeMatcher ExpectMatchStartBackwards(
        this CodeMatcher codeMatcher,
        string expected,
        params CodeMatch[] matches
    )
    {
        ArgumentNullException.ThrowIfNull(codeMatcher);

        return codeMatcher.MatchStartBackwards(matches).Expect(expected);
    }

    /// <summary>
    /// Searches backwards for a sequence of instructions matching <paramref name="matches"/> and
    /// moves to its last instruction.
    /// </summary>
    /// <inheritdoc cref="ExpectMatchStartForward"/>
    [SinceVersion(0, 33, 0)]
    public static CodeMatcher ExpectMatchEndBackwards(
        this CodeMatcher codeMatcher,
        string expected,
        params CodeMatch[] matches
    )
    {
        ArgumentNullException.ThrowIfNull(codeMatcher);

        return codeMatcher.MatchEndBackwards(matches).Expect(expected);
    }

    /// <summary>
    /// Throws if the position of <paramref name="codeMatcher"/> is out of bounds, which is where
    /// a search or match that finds nothing leaves it.
    /// </summary>
    /// <param name="codeMatcher">The code matcher.</param>
    /// <param name="expected">
    /// What was searched for, e.g. <c>call to Widgets.Label</c>; the exception's detail is this
    /// followed by <c> not found.</c>
    /// </param>
    /// <exception cref="TranspilerMismatchException">The position is out of bounds.</exception>
    [SinceVersion(0, 33, 0)]
    public static CodeMatcher Expect(this CodeMatcher codeMatcher, string expected)
    {
        ArgumentNullException.ThrowIfNull(codeMatcher);

        return codeMatcher.IsValid
            ? codeMatcher
            : throw new TranspilerMismatchException($"{expected} not found.");
    }
}
