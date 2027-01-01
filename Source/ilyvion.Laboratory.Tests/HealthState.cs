// HealthState.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

internal static class HealthState
{
    /// <summary>
    /// Replaces everything that the health window shows with an empty state until the restorer is
    /// disposed.
    /// </summary>
    internal static StateRestorer Pin()
    {
        var restorer = new StateRestorer();
        // Setting Prefs.DevMode would also change other preferences.
        restorer.Set(() => Prefs.data.devMode, v => Prefs.data.devMode = v, false);
        restorer.Set(
            () => DiagnosticsRegistry.Current,
            v => DiagnosticsRegistry.Current = v,
            new DiagnosticsRegistry()
        );
        restorer.Set(() => SavedHealthReports.Current, v => SavedHealthReports.Current = v, null);
        restorer.Set(() => LogPublisher.Current, v => LogPublisher.Current = v, null);
        restorer.Set(
            () => LogPublisher.IsLogFileWritten,
            v => LogPublisher.IsLogFileWritten = v,
            () => true
        );
        restorer.Set(() => LogPublisher.OpenLogFile, v => LogPublisher.OpenLogFile = v, () => null);
        restorer.Set(() => FakePatchProblems.Shown, v => FakePatchProblems.Shown = v, null);
        restorer.Set(() => RunningVersionChecks.All, v => RunningVersionChecks.All = v, []);
        restorer.Set(() => RunningLoadOrder.All, v => RunningLoadOrder.All = v, []);
        restorer.Set(
            () => RunningHarmonyReferences.Section,
            v => RunningHarmonyReferences.Section = v,
            new HealthReportSection("", [])
        );
        restorer.Set(() => RunningXmlPatches.Failures, v => RunningXmlPatches.Failures = v, []);
        restorer.Set(
            () => RunningInjectedFields.Current,
            v => RunningInjectedFields.Current = v,
            new RunningInjectedFields([], BindingIsKnown: true)
        );
        restorer.Set(
            () => BackCompatConversions.Current,
            v => BackCompatConversions.Current = v,
            new BackCompatConversions()
        );
        restorer.Set(() => SavedModVersions.Changes, v => SavedModVersions.Changes = v, null);
        var settings = IlyvionsLaboratoryMod._mod.Settings;
        restorer.Set(
            () => settings.AcknowledgedVersionMismatches,
            v => settings.AcknowledgedVersionMismatches = v,
            []
        );
        return restorer;
    }
}
