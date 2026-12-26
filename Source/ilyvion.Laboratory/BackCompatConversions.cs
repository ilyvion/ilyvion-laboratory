// BackCompatConversions.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// The type that a mod has registered in <see cref="CustomBackCompatibility"/> in place of another.
/// </summary>
/// <param name="newType">The type to create.</param>
/// <param name="registeredBy">The assembly that registered it.</param>
internal sealed class TypeReplacement(Type newType, Assembly registeredBy)
{
    internal Type NewType { get; } = newType;

    /// <summary>
    /// The assemblies whose mod the replacement may belong to, the likeliest first. The library's own
    /// type for dummies doesn't tell anything about the mod.
    /// </summary>
    internal IReadOnlyList<Assembly> Sources { get; } =
        newType.Assembly == typeof(TypeReplacement).Assembly
            ? [registeredBy]
            : [registeredBy, newType.Assembly];
}

/// <summary>
/// Objects of one class in a save that a mod's replacement had loaded as another type.
/// </summary>
/// <param name="ClassName">The class name in the save.</param>
/// <param name="NewType">The type that the objects were loaded as.</param>
/// <param name="Sources">
/// The assemblies whose mod the replacement may belong to, the likeliest first.
/// </param>
/// <param name="Count">How many objects there were.</param>
internal sealed record BackCompatConversion(
    string ClassName,
    Type NewType,
    IReadOnlyList<Assembly> Sources,
    int Count
);

/// <summary>
/// Counts what the replacements in <see cref="CustomBackCompatibility"/> do while a save is loaded.
/// </summary>
internal sealed class BackCompatConversions
{
    private sealed class Conversion(IReadOnlyList<Assembly> sources)
    {
        internal readonly IReadOnlyList<Assembly> Sources = sources;
        internal int Count;
    }

    /// <summary>The conversions made on the current save. Tests substitute their own.</summary>
    internal static BackCompatConversions Current { get; set; } = new();

    /// <summary>
    /// Whether this thread is only looking up what a class would be loaded as, which isn't counted.
    /// </summary>
    [field: ThreadStatic]
    internal static bool IsOnlyLookingUp { get; set; }

    private readonly Lock _gate = new();

    // The replacement is a TypeReplacement or a GetBackCompatibleType.
    private readonly Dictionary<
        (string ClassName, Type NewType, object Replacement),
        Conversion
    > _conversions = [];
    private bool _isLoading;

    /// <summary>Starts over, for a save that is about to be loaded.</summary>
    internal void BeginLoading()
    {
        lock (_gate)
        {
            _conversions.Clear();
            _isLoading = true;
        }
    }

    /// <summary>
    /// Stops counting. Other files that are loaded later, such as settings, aren't part of the save.
    /// </summary>
    internal void EndLoading()
    {
        lock (_gate)
        {
            _isLoading = false;
        }
    }

    /// <summary>Forgets the conversions, because the player leaves the game.</summary>
    internal void Clear()
    {
        lock (_gate)
        {
            _conversions.Clear();
        }
    }

    /// <summary>Counts an object that is loaded as the type of a registered replacement.</summary>
    internal void Record(string className, TypeReplacement replacement) =>
        Record(className, replacement.NewType, replacement);

    /// <summary>
    /// Counts an object that is loaded as the type that <paramref name="replacement"/> has chosen.
    /// </summary>
    internal void Record(string className, Type newType, GetBackCompatibleType replacement) =>
        Record(className, newType, (object)replacement);

    // Runs for every converted object in a save, so it only does more than count for the first one.
    private void Record(string className, Type newType, object replacement)
    {
        if (IsOnlyLookingUp)
        {
            return;
        }

        lock (_gate)
        {
            if (!_isLoading)
            {
                return;
            }
            if (!_conversions.TryGetValue((className, newType, replacement), out var conversion))
            {
                conversion = new Conversion(
                    replacement is TypeReplacement registered
                        ? registered.Sources
                        : [.. DiagnosticEvent.SourcesOf((Delegate)replacement)]
                );
                _conversions.Add((className, newType, replacement), conversion);
            }
            conversion.Count++;
        }
    }

    /// <summary>A copy of the conversions so far.</summary>
    internal List<BackCompatConversion> GetAll()
    {
        lock (_gate)
        {
            return
            [
                .. _conversions.Select(entry => new BackCompatConversion(
                    entry.Key.ClassName,
                    entry.Key.NewType,
                    entry.Value.Sources,
                    entry.Value.Count
                )),
            ];
        }
    }
}

/// <summary>
/// A function registered with <see cref="CustomBackCompatibility.RegisterCustomReplacement"/> that
/// threw an exception.
/// </summary>
/// <param name="replacement">The function.</param>
/// <param name="baseType">The type that the object was loaded as.</param>
/// <param name="className">The class name in the save.</param>
/// <param name="exception">What was thrown.</param>
internal sealed class BackCompatFailedEvent(
    GetBackCompatibleType replacement,
    Type baseType,
    string className,
    Exception exception
) : DiagnosticEvent(NameOf(replacement), SourcesOf(replacement))
{
    // As text, so that the event doesn't keep any of the game's objects alive.
    private readonly string _exceptionText = exception.ToString();
    private readonly string _messages = PatchAllFailedEvent.MessagesOf(exception);
    private readonly string _className = className;
    private readonly InvolvedPatches _involvedPatches = new(exception);

    // The object is loaded as if there were no replacement, so it may be lost.
    internal override HealthStatus Status => HealthStatus.Broken;

    internal string LogText { get; } =
        $"Error in the custom type replacement {NameOf(replacement)} for class '{className}' (base type '{baseType}').";

    internal override string ReportText =>
        _involvedPatches.AddToReportText($"{LogText}\n{_exceptionText}", Sources);

    internal override string DisplayText =>
        _involvedPatches.AddToDisplayText(
            LanguageData.Diagnostics.BackCompatFailed(Subject, _className, _messages),
            Sources
        );

    private static string NameOf(GetBackCompatibleType replacement) =>
        $"{replacement.Method.DeclaringType?.FullName}.{replacement.Method.Name}";
}
