// TickDuration.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using System.Xml;

namespace ilyvion.Laboratory;

/// <summary>
/// A number of ticks that can be written in defs as a duration, such as <c>2d 6h</c> for 135000.
/// </summary>
/// <remarks>
/// Use it as the type of a field of a def, comp properties or anything else that the game loads from
/// XML. The units are the game's own, in the letters that it uses in English:
/// <list type="bullet">
/// <item><description><c>y</c>: a year, 60 days or 3600000 ticks</description></item>
/// <item><description><c>d</c>: a day, 24 hours or 60000 ticks</description></item>
/// <item><description><c>h</c>: an hour of the game, 2500 ticks</description></item>
/// <item><description>
/// <c>s</c>: a real second at normal speed, 60 ticks. An hour has about 42 of them, not 3600.
/// </description></item>
/// </list>
/// There is no unit for minutes, since the game has none. Each unit can be used once, in any order,
/// with or without spaces, and with decimals, such as <c>1.5d</c>. The sum is rounded to whole ticks.
/// <para>
/// A number without a unit is a number of ticks, and can be negative. An <see cref="int"/> field for
/// ticks can therefore get this type without changes to the defs and patches that set it, and
/// converts to and from <see cref="int"/> by itself. Assemblies that use the field have to be
/// compiled again.
/// </para>
/// <para>
/// Text that can't be read is logged as an error that names the def and the field, and gives 0
/// ticks.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// public class CompProperties_Brewing : CompProperties
/// {
///     public TickDuration interval = GenDate.TicksPerDay;
/// }
/// </code>
/// <code>
/// &lt;li Class="MyMod.CompProperties_Brewing"&gt;
///     &lt;interval&gt;2d 6h&lt;/interval&gt;
/// &lt;/li&gt;
/// </code>
/// </example>
// A class, since the game's XML loaders lose what LoadDataFromXmlCustom sets in a struct.
[SinceVersion(0, 40, 0)]
public sealed record TickDuration
{
    private static readonly Regex WithUnits = new(
        @"^\s*(?:(?<amount>[0-9]+(?:\.[0-9]+)?)\s*(?<unit>[ydhsYDHS])\s*)+$",
        RegexOptions.CultureInvariant
    );

    /// <summary>Creates a duration of 0 ticks. The game needs this to load one from XML.</summary>
    [SinceVersion(0, 40, 0)]
    public TickDuration() { }

    /// <summary>Creates a duration.</summary>
    /// <param name="ticks">The number of ticks.</param>
    [SinceVersion(0, 40, 0)]
    public TickDuration(int ticks)
    {
        Ticks = ticks;
    }

    /// <summary>The duration as a number of ticks.</summary>
    [SinceVersion(0, 40, 0)]
    public int Ticks { get; private set; }

#pragma warning disable CA2225 // The constructor and Ticks are the alternatives to the operators
    /// <summary>Converts a number of ticks to a duration.</summary>
    /// <param name="ticks">The number of ticks.</param>
    [SinceVersion(0, 40, 0)]
    public static implicit operator TickDuration(int ticks) => new(ticks);

    /// <summary>
    /// Converts a duration to its number of ticks. <see langword="null"/> gives 0, like an
    /// <see cref="int"/> field that isn't set.
    /// </summary>
    /// <param name="duration">The duration.</param>
    [SinceVersion(0, 40, 0)]
    public static implicit operator int(TickDuration? duration) => duration?.Ticks ?? 0;
#pragma warning restore CA2225

    /// <summary>Returns the number of ticks as text.</summary>
    public override string ToString() => Ticks.ToString(CultureInfo.InvariantCulture);

    /// <summary>Sets the duration from an XML node. The game calls this when it loads a def.</summary>
    /// <param name="xmlRoot">The node of the field.</param>
    // The loaders of RimWorld 1.6 and later can only call it if it is public, and don't catch what
    // it throws.
    [SinceVersion(0, 40, 0)]
    public void LoadDataFromXmlCustom(XmlNode xmlRoot)
    {
        ArgumentNullException.ThrowIfNull(xmlRoot);

        if (TryParse(xmlRoot.InnerText, out var ticks))
        {
            Ticks = ticks;
            return;
        }

        Logger.LogError(
            $"'{xmlRoot.InnerText}' in {DescribeLocation(xmlRoot)} is not a duration, so 0 ticks are "
                + "used. Write a number of ticks, such as 135000, or use units, such as '2d 6h': "
                + "y (60 days), d (24 hours), h (2500 ticks) and s (60 ticks), each at most once. "
                + $"The longest duration is {int.MaxValue} ticks."
        );
    }

    internal static bool TryParse(string text, out int ticks)
    {
        // Plain numbers are read like the game reads an int field: with the same formats, and
        // without what is after the decimal point.
        if (
            int.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out ticks)
            || (
                double.TryParse(
                    text,
                    NumberStyles.Float | NumberStyles.AllowThousands,
                    CultureInfo.InvariantCulture,
                    out var number
                ) && TryConvert(Math.Truncate(number), out ticks)
            )
        )
        {
            return true;
        }

        var match = WithUnits.Match(text);
        if (!match.Success)
        {
            return false;
        }

        var amounts = match.Groups["amount"].Captures;
        var units = match.Groups["unit"].Captures;
        HashSet<int> usedUnits = [];
        var sum = 0.0;
        for (var i = 0; i < units.Count; i++)
        {
            var ticksPerUnit = TicksPerUnit(units[i].Value[0]);
            if (!usedUnits.Add(ticksPerUnit))
            {
                return false;
            }
            sum += double.Parse(amounts[i].Value, CultureInfo.InvariantCulture) * ticksPerUnit;
        }
        return TryConvert(Math.Round(sum, MidpointRounding.AwayFromZero), out ticks);
    }

    private static int TicksPerUnit(char unit) =>
        unit switch
        {
            'y' or 'Y' => GenDate.TicksPerYear,
            'd' or 'D' => GenDate.TicksPerDay,
            'h' or 'H' => GenDate.TicksPerHour,
            _ => GenTicks.TicksPerRealSecond,
        };

    private static bool TryConvert(double value, out int ticks)
    {
        var fits = value is >= int.MinValue and <= int.MaxValue;
        ticks = fits ? (int)value : 0;
        return fits;
    }

    /// <summary>
    /// Names the field by its path in the def, such as 'comps/li/interval of ThingDef MyMod_Vat'.
    /// </summary>
    private static string DescribeLocation(XmlNode node)
    {
        var path = node.Name;
        for (var parent = node.ParentNode; parent is XmlElement element; parent = parent.ParentNode)
        {
            if (element["defName"] is { } defName)
            {
                return $"{path} of {element.Name} {defName.InnerText}";
            }
            path = $"{element.Name}/{path}";
        }
        return path;
    }
}
