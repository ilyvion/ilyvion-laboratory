# CLAUDE.local.md

## All changes must be non-breaking

Other mods compile against this library, and players update it independently of them. Every change must keep existing consumers working, both when recompiled and as already-compiled assemblies (binary compatibility). This covers everything reachable from outside the assembly: `public` and `protected` members, and Defs, translation keys and other named content.

- **New parameter:** add an overload and keep the existing signature, forwarding to the new one. Adding an optional parameter to an existing method changes its signature and breaks compiled callers.
- **Rename, move, or changed type/return type:** add the new member under the new name, keep the old one working by forwarding to it, and mark the old one `[Obsolete("...")]` with a message naming the replacement.
- **Removal:** mark `[Obsolete("...")]` and keep it working until its removal version. Leave out `error: true`, which breaks consumers on recompile.
- **Removal version:** every `[Obsolete]` message ends with `Will be removed in 0.X.0.`, where 0.X.0 is five minor versions after the one that marks it obsolete: a member marked in 0.33.0 is removed in 0.38.0. Don't remove it earlier. The build reports `LAB0006` for a message without a removal version, and `LAB0005` for a member whose removal version is the version being worked on or an earlier one (`ObsoleteRemovalAnalyzer` in `../rimworld-utils/LaboratoryVersionAnalyzer`). The version being worked on is the highest one in `[SinceVersion]` attributes, or `<VersionPrefix>` if that is higher.
- **Removals are on hold** while the Laboratory has frequent releases, until the user says otherwise: don't remove obsolete members, also when their removal version is reached. `LAB0005` is turned off in `ilyvion.Laboratory.csproj` for that time, which also makes `scripts/bump_version.sh` list the due members in a note and not stop the release. New `[Obsolete]` messages still get a removal version.
- **When `LAB0005` appears:** check that no sibling mod's source uses the member, remove it with its tests, and list the removal as "The API check in the build" below describes. Uses in published mods matter too: an assembly compiled against the removed member fails when it calls it.
- **Interfaces and abstract classes:** don't add members that existing implementers would have to implement. Add a new interface, or a `virtual` member with a default implementation.
- **Behavior:** keep the documented behavior of existing members, including defaults and exceptions thrown. Offer different behavior through a new member or an opt-in.

If a change can't be made without breaking consumers, stop and ask the user.

Only `0ilyvion.Laboratory.dll` is API. Nothing in `ilyvion.LaboratoryMod.dll` or `ilyvion.LaboratoryMod.TabulaRasa.dll` is, so make every type in them `internal`.

### The API check in the build

Building `ilyvion.Laboratory.csproj` compares its public API with the last release's (`ApiCheck.targets`), and fails with a `CP…` error on a removed or changed member, a new member that implementers of an interface must add, or a renamed parameter. It doesn't see changes in behavior, Defs or translation keys, or in the other assemblies.

- **On a `CP…` error:** restore the old member as described above. Only a break the user approved, or an obsolete member that reached its removal version, goes in `Source/ilyvion.Laboratory/CompatibilitySuppressions.<last release>.xml`, such as `CompatibilitySuppressions.0.39.0.xml`: run `ApiCompatGenerateSuppressionFile=true OBJ_DIR=obj/agent scripts/build.sh --release <version>`, which makes the file, for each RimWorld version that reports it, check that the file lists nothing else, and mention the break in the changelog.
- **The last release** is the newest version in `CHANGELOG.md` that is on GitHub. The build downloads it once and keeps it in `Source/ilyvion.Laboratory/obj/ApiBaseline/`; don't commit its DLLs.
- **On the warning `APICHECK0001`:** the file it names is for another release than the last one, and has no effect. After a release, the breaks in the file for the one before are part of it, so delete that file.

## Mark new public API with `[SinceVersion]`

Every `public` or `protected` type and member must have its own `[SinceVersion(major, minor, build)]` attribute giving the version that adds it, including enum members and the members of a type that is itself new. So must every non-public instance field of a `PatchOperation`, since patches set those by name, unless it has `[Unsaved]`. The build fails with `LAB0003` on one without it (`MissingSinceVersionAnalyzer` in `../rimworld-utils/LaboratoryVersionAnalyzer`); the version itself isn't checked. Use `[method: SinceVersion(...)]` on a type for its primary constructor, and `[property: SinceVersion(...)]` on a record's parameters. Overrides don't need it.

The version is always the released version with its second number raised by one and the third set to 0: when the released version is 0.32.x, use `[SinceVersion(0, 33, 0)]`. The released version is `<VersionPrefix>` in `Directory.Build.props`.
