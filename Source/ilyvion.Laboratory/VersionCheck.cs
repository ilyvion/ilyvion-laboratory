using System.Diagnostics.CodeAnalysis;

namespace ilyvion.Laboratory;

public static class VersionCheck
{
    internal class VersionDialog : Dialog_MessageBox
    {
        public override Vector2 InitialSize => new(640f, 240f);

        internal VersionDialog(
            string text,
            string? buttonAText = null,
            Action? buttonAAction = null,
            string? buttonBText = null,
            Action? buttonBAction = null,
            string? title = null,
            bool buttonADestructive = false,
            Action? acceptAction = null,
            Action? cancelAction = null
        )
            : base(
                text,
                buttonAText,
                buttonAAction,
                buttonBText,
                buttonBAction,
                title,
                buttonADestructive,
                acceptAction,
                cancelAction
            ) { }
    }

    internal readonly record struct VersionRequirement(
        string TargetModId,
        string TargetModName,
        Version RequiredVersion,
        string ActualVersion
    );

    /// <summary>
    /// Parses a mod's version, ignoring a pre-release suffix: 1.2.0-beta.1 counts as 1.2.0.
    /// </summary>
    internal static bool TryParseModVersion(
        string? modVersion,
        [NotNullWhen(true)] out Version? version
    ) => Version.TryParse(modVersion?.Split('-')[0], out version);

    /// <summary>
    /// The unmet version requirements, by the name of the requiring mod and the uppercase package
    /// ID of the mod it requires a newer version of.
    /// </summary>
    internal static Dictionary<
        (string RequiringModName, string TargetModId),
        VersionRequirement
    >? RequiredVersionRequests { get; set; } = [];

    public static bool IsAtLeastVersion(Version requiredVersion) => OurVersion >= requiredVersion;

    public static Version OurVersion =>
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0);

    /// <summary>
    /// The package ID ilyvion's Laboratory itself is published under, i.e. the default a
    /// <see cref="VersionCheckDef"/> checks against when no other mod is specified.
    /// </summary>
    [SinceVersion(0, 23, 0)]
    public const string OurModId = "ilyvion.laboratory";
}
