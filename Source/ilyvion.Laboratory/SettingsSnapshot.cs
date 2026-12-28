// SettingsSnapshot.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// The values that declared settings had when <see cref="DeclaredSettings.TakeSnapshot"/> or
/// <see cref="Setting{T}.TakeSnapshot"/> was called, such as to undo what a test changes.
/// </summary>
[SinceVersion(0, 37, 0)]
public sealed class SettingsSnapshot
{
    // Each function sets the value without running callbacks, and returns whether that changed it.
    private readonly List<(ISetting Setting, Func<bool> RestoreValue)> _values;

    internal SettingsSnapshot(IEnumerable<ISetting> settings)
    {
        _values = [.. settings.Select(setting => (setting, setting.CaptureValue()))];
    }

    /// <summary>
    /// Creates a snapshot that sets <paramref name="target"/> to the values of
    /// <paramref name="source"/>, which is of the same class.
    /// </summary>
    internal SettingsSnapshot(DeclaredSettings target, DeclaredSettings source)
    {
        _values =
        [
            .. target.Settings.Zip(
                source.Settings,
                (setting, other) => (setting, (Func<bool>)(() => setting.CopyValueFrom(other)))
            ),
        ];
    }

    /// <summary>
    /// Sets the settings to the values in the snapshot, without checking them with
    /// <see cref="Setting{T}.Validator"/>. It can be called more than once.
    /// </summary>
    /// <remarks>
    /// Once all settings have their values, <see cref="Setting{T}.OnChanged"/> and
    /// <see cref="Setting{T}.OnChangeFinished"/> run for those that changed, so that anything the mod
    /// derives from them is updated too. The callbacks can't change the settings in the snapshot.
    /// </remarks>
    [SinceVersion(0, 37, 0)]
    public void Restore()
    {
        var changed = _values
            .Where(value => value.RestoreValue())
            .Select(value => value.Setting)
            .ToList();

        SetReadOnly(true);
        try
        {
            foreach (var setting in changed)
            {
                setting.NotifyChanged();
            }
        }
        finally
        {
            SetReadOnly(false);
        }
    }

    private void SetReadOnly(bool isReadOnly)
    {
        foreach (var (setting, _) in _values)
        {
            setting.IsReadOnly = isReadOnly;
        }
    }
}
