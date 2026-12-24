using System.Xml;

namespace ilyvion.Laboratory;

[SinceVersion(0, 7, 0)]
public class PatchOperationFindModById : PatchOperation
{
#pragma warning disable CS0649, CS8618 // Set by reflection
    private readonly List<string> mods;

    private readonly PatchOperation match;

    private readonly PatchOperation nomatch;
#pragma warning restore CS8618, CS0649

    protected override bool ApplyWorker(XmlDocument xml)
    {
        var matched = false;
        if (mods != null)
        {
            foreach (var mod in mods)
            {
                if (ModsConfig.IsActive(mod))
                {
                    matched = true;
                    break;
                }
            }
        }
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

    public override string ToString() => $"{base.ToString()}({mods.ToCommaList()})";
}
