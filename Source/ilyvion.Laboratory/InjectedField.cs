// InjectedField.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// A field that a mod adds to a class it doesn't own.
/// </summary>
/// <param name="Assembly">The assembly that declares the field's accessor.</param>
/// <param name="Name">The full name of the accessor.</param>
internal sealed record InjectedField(Assembly Assembly, string Name)
{
    /// <summary>The name with the assembly's, as error messages show it.</summary>
    internal string QualifiedName => $"{Assembly.GetName().Name}: {Name}";
}

/// <summary>
/// Something that kept injected fields of a mod from being bound.
/// </summary>
/// <param name="subject"><inheritdoc cref="DiagnosticEvent" path="/param[@name='subject']"/></param>
/// <param name="assembly">The assembly with the accessors.</param>
internal abstract class InjectedFieldProblemEvent(string subject, Assembly assembly)
    : DiagnosticEvent(subject, [assembly]);

/// <summary>
/// An injected field that isn't bound, so its accessors throw an exception.
/// </summary>
/// <param name="error">The name of the field and what is wrong with it.</param>
/// <param name="exception">What was thrown while binding it, if anything.</param>
/// <param name="assembly">The assembly with the accessors.</param>
internal sealed class InjectedFieldNotBoundEvent(
    string error,
    Exception? exception,
    Assembly assembly
) : InjectedFieldProblemEvent(error, assembly)
{
    internal override HealthStatus Status => HealthStatus.Broken;

    internal override string ReportText =>
        $"Injected field {Subject}" + (exception == null ? "" : $"\n{exception}");

    internal override string DisplayText
    {
        get
        {
            VerbatimDetails details = new();
            return details.InsertInto(
                LanguageData.Diagnostics.InjectedField.NotBound(
                    details.Add(
                        exception == null
                            ? Subject
                            : $"{Subject}\n{PatchAllFailedEvent.MessagesOf(exception)}"
                    )
                )
            );
        }
    }
}

/// <summary>
/// A type that could not be searched for injected fields. It may not have any.
/// </summary>
/// <param name="typeName">The full name of the type.</param>
/// <param name="exception">What was thrown.</param>
/// <param name="assembly">The assembly with the type.</param>
internal sealed class InjectedFieldScanSkippedEvent(
    string typeName,
    Exception exception,
    Assembly assembly
) : InjectedFieldProblemEvent(typeName, assembly)
{
    internal override HealthStatus Status => HealthStatus.Degraded;

    internal override string ReportText =>
        $"Injected field scan skipped {Subject} ({exception.GetType().Name}: {exception.Message})";

    internal override string DisplayText
    {
        get
        {
            VerbatimDetails details = new();
            return details.InsertInto(
                LanguageData.Diagnostics.InjectedField.ScanSkipped(
                    details.Add(Subject),
                    details.Add(PatchAllFailedEvent.MessagesOf(exception))
                )
            );
        }
    }
}
