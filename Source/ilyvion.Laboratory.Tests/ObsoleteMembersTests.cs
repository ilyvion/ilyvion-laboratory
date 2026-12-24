// ObsoleteMembersTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class ObsoleteMembersTests
{
    private const BindingFlags DeclaredMembers =
        BindingFlags.Public
        | BindingFlags.NonPublic
        | BindingFlags.Instance
        | BindingFlags.Static
        | BindingFlags.DeclaredOnly;

    private static readonly Regex RemovalVersion = new(@" Will be removed in \d+\.\d+\.0\.$");

    // The compiler adds its own [Obsolete] to ref structs and to constructors of types with
    // required members, always along with this attribute.
    private static bool IsMarkedByCompiler(MemberInfo member) =>
        member
            .GetCustomAttributesData()
            .Any(a => a.AttributeType.Name == "CompilerFeatureRequiredAttribute");

    [Test]
    public static void MessagesStateTheVersionTheMemberIsRemovedIn()
    {
        var obsoleteMembers = typeof(IlyvionDebugViewSettings)
            .Assembly.GetTypes()
            .SelectMany(type => type.GetMembers(DeclaredMembers).Prepend(type))
            .Distinct()
            .Where(member =>
                member.IsDefined(typeof(ObsoleteAttribute), false) && !IsMarkedByCompiler(member)
            )
            .ToList();
        var withoutVersion = obsoleteMembers
            .Where(member =>
                !RemovalVersion.IsMatch(
                    member.GetCustomAttribute<ObsoleteAttribute>(false)?.Message ?? ""
                )
            )
            .Select(member => $"{member.DeclaringType?.Name}.{member}")
            .ToList();

        Expect.IsNotEmpty(obsoleteMembers);
        Expect.IsTrue(withoutVersion.Count == 0, string.Join("; ", withoutVersion));
    }
}
