using System.Xml;

namespace ilyvion.Laboratory;

/// <summary>
/// An XML patch operation that applies <c>match</c> when any of the mods in <c>mods</c> is active,
/// and <c>nomatch</c> otherwise. With <c>requireAll</c>, all of the mods must be active for
/// <c>match</c> to be applied. Mods are identified by their package ID. Without any mods,
/// <c>nomatch</c> is applied. Everything but <c>mods</c> is optional.
/// </summary>
/// <example>
/// <code>
/// &lt;Operation Class="ilyvion.Laboratory.PatchOperationFindModById"&gt;
///     &lt;mods&gt;
///         &lt;li&gt;ludeon.rimworld.royalty&lt;/li&gt;
///         &lt;li&gt;ludeon.rimworld.ideology&lt;/li&gt;
///     &lt;/mods&gt;
///     &lt;requireAll&gt;true&lt;/requireAll&gt;
///     &lt;match Class="PatchOperationAdd"&gt;...&lt;/match&gt;
///     &lt;nomatch Class="PatchOperationAdd"&gt;...&lt;/nomatch&gt;
/// &lt;/Operation&gt;
/// </code>
/// </example>
[SinceVersion(0, 7, 0)]
public class PatchOperationFindModById : PatchOperation
{
#pragma warning disable CS0649, CS8618 // Set by reflection
    private readonly List<string> mods;

    private readonly bool requireAll;

    private readonly PatchOperation match;

    private readonly PatchOperation nomatch;
#pragma warning restore CS8618, CS0649

    protected override bool ApplyWorker(XmlDocument xml)
    {
        var matched =
            mods is { Count: > 0 }
            && (
                requireAll ? mods.TrueForAll(ModsConfig.IsActive) : mods.Exists(ModsConfig.IsActive)
            );
        if (matched)
        {
            if (match != null)
            {
                return match.Apply(xml);
            }
        }
        else if (nomatch != null)
        {
            return nomatch.Apply(xml);
        }
        return true;
    }

    /// <inheritdoc/>
    public override string ToString() =>
        $"{base.ToString()}({(mods is { Count: > 0 } ? mods.ToCommaList() : "no mods")})";
}
