// BackCompatConversions.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory;

/// <summary>
/// The type that a mod has registered in <see cref="CustomBackCompatibility"/> or listed in a
/// <see cref="MigrationDef"/> in place of another.
/// </summary>
internal sealed class TypeReplacement
{
    /// <param name="newType">The type to create.</param>
    /// <param name="registeredBy">The assembly that registered it.</param>
    internal TypeReplacement(Type newType, Assembly registeredBy)
    {
        NewType = newType;
        Sources =
            newType.Assembly == typeof(TypeReplacement).Assembly
                ? [registeredBy]
                : [registeredBy, newType.Assembly];
    }

    /// <param name="newType">The type to create.</param>
    /// <param name="modPackageId">The mod whose def has it, if known.</param>
    internal TypeReplacement(Type newType, string? modPackageId)
    {
        NewType = newType;
        ModPackageId = modPackageId;
        Sources = [newType.Assembly];
    }

    internal Type NewType { get; }

    /// <summary>
    /// The mod whose def has the replacement, or <see langword="null"/> if it is registered from
    /// code.
    /// </summary>
    internal string? ModPackageId { get; }

    /// <summary>
    /// The assemblies whose mod the replacement may belong to, the likeliest first. The library's own
    /// type for dummies doesn't tell anything about the mod.
    /// </summary>
    internal IReadOnlyList<Assembly> Sources { get; }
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
/// <param name="ModPackageId">The mod that the replacement belongs to, if a def has it.</param>
internal sealed record BackCompatConversion(
    string ClassName,
    Type NewType,
    IReadOnlyList<Assembly> Sources,
    int Count,
    string? ModPackageId = null
);

/// <summary>
/// References in a save to a def that a mod's <see cref="MigrationDef"/> has renamed.
/// </summary>
/// <param name="DefType">The type that the def was loaded as.</param>
/// <param name="OldName">The def name in the save.</param>
/// <param name="NewName">
/// The name of the def that was loaded, or <see langword="null"/> if none was.
/// </param>
/// <param name="ModPackageId">The mod with the rename, if known.</param>
/// <param name="Count">How many references there were.</param>
internal sealed record DefConversion(
    Type DefType,
    string OldName,
    string? NewName,
    string? ModPackageId,
    int Count
);

/// <summary>
/// Counts what the replacements in <see cref="CustomBackCompatibility"/> and the
/// <see cref="MigrationDef"/>s do while a save is loaded.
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
    /// Whether this thread is only looking up what a class or def would be loaded as, which isn't
    /// counted.
    /// </summary>
    [field: ThreadStatic]
    internal static bool IsOnlyLookingUp { get; set; }

    private readonly Lock _gate = new();

    // The replacement is a TypeReplacement or a GetBackCompatibleType.
    private readonly Dictionary<
        (string ClassName, Type NewType, object Replacement),
        Conversion
    > _conversions = [];
    private readonly Dictionary<
        (Type DefType, string OldName, string? NewName, string? ModPackageId),
        int
    > _defConversions = [];
    private bool _isLoading;

    /// <summary>Starts over, for a save that is about to be loaded.</summary>
    internal void BeginLoading()
    {
        lock (_gate)
        {
            _conversions.Clear();
            _defConversions.Clear();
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
            _defConversions.Clear();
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

    /// <summary>Counts a reference to a def that is renamed or removed.</summary>
    internal void Record(Type defType, string oldName, DefMigration migration)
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
            var key = (
                defType,
                oldName,
                migration.IsRemoved ? null : migration.NewName,
                migration.ModPackageId
            );
            _ = _defConversions.TryGetValue(key, out var count);
            _defConversions[key] = count + 1;
        }
    }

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
                    entry.Value.Count,
                    (entry.Key.Replacement as TypeReplacement)?.ModPackageId
                )),
            ];
        }
    }

    /// <summary>A copy of the conversions of defs so far.</summary>
    internal List<DefConversion> GetAllDefs()
    {
        lock (_gate)
        {
            return
            [
                .. _defConversions.Select(entry => new DefConversion(
                    entry.Key.DefType,
                    entry.Key.OldName,
                    entry.Key.NewName,
                    entry.Key.ModPackageId,
                    entry.Value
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
)
    : DiagnosticEvent(
        ReadableNameExtensions.GetNameForAllTypes(replacement.Method),
        SourcesOf(replacement),
        replacement.Method
    )
{
    private readonly string _name = replacement.GetReadableName();

    // As text, so that the event doesn't keep any of the game's objects alive.
    private readonly string _exceptionText = ExceptionText.Of(exception);
    private readonly string _messages = PatchAllFailedEvent.MessagesOf(exception);
    private readonly string _className = className;
    private readonly InvolvedPatches _involvedPatches = new(exception);

    // The object is loaded as if there were no replacement, so it may be lost.
    internal override HealthStatus Status => HealthStatus.Broken;

    internal string LogText =>
        $"Error in the custom type replacement {Numbered(_name)} for class '{_className}' (base type '{baseType}').";

    internal override string ReportText =>
        _involvedPatches.AddToReportText($"{LogText}\n{_exceptionText}", Sources);

    internal override string DisplayText
    {
        get
        {
            VerbatimDetails details = new();
            var description = details.InsertInto(
                LanguageData.Diagnostics.BackCompatFailed(
                    details.Add(Numbered(_name)),
                    details.Add(_className),
                    details.Add(_messages)
                )
            );
            return _involvedPatches.AddToDisplayText(description, Sources);
        }
    }
}
