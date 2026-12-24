# CLAUDE.local.md

## All changes must be non-breaking

Other mods compile against this library, and players update it independently of them. Every change must keep existing consumers working, both when recompiled and as already-compiled assemblies (binary compatibility). This covers everything reachable from outside the assembly: `public` and `protected` members, and Defs, translation keys and other named content.

- **New parameter:** add an overload and keep the existing signature, forwarding to the new one. Adding an optional parameter to an existing method changes its signature and breaks compiled callers.
- **Rename, move, or changed type/return type:** add the new member under the new name, keep the old one working by forwarding to it, and mark the old one `[Obsolete("...")]` with a message naming the replacement.
- **Removal:** mark `[Obsolete("...")]` and keep it working until its removal version. Leave out `error: true`, which breaks consumers on recompile.
- **Removal version:** every `[Obsolete]` message ends with `Will be removed in 0.X.0.`, where 0.X.0 is five minor versions after the one that marks it obsolete: a member marked in 0.33.0 is removed in 0.38.0. Don't remove it earlier.
- **Interfaces and abstract classes:** don't add members that existing implementers would have to implement. Add a new interface, or a `virtual` member with a default implementation.
- **Behavior:** keep the documented behavior of existing members, including defaults and exceptions thrown. Offer different behavior through a new member or an opt-in.

If a change can't be made without breaking consumers, stop and ask the user.

### The API check in the build

Building `ilyvion.Laboratory.csproj` compares its public API with the last release's (`ApiCheck.targets`), and fails with a `CP…` error on a removed or changed member, a new member that implementers of an interface must add, or a renamed parameter. It doesn't see changes in behavior, Defs or translation keys, or in the other assemblies.

- **On a `CP…` error:** restore the old member as described above. Only a break the user approved, or an obsolete member that reached its removal version, goes in `Source/ilyvion.Laboratory/CompatibilitySuppressions.xml`: build once with `--property ApiCompatGenerateSuppressionFile=true` for each RimWorld version that reports it, check that the file lists nothing else, and mention the break in the changelog.
- **The last release** is the newest version in `CHANGELOG.md` that is on GitHub. The build downloads it once and keeps it in `Source/ilyvion.Laboratory/obj/ApiBaseline/`; don't commit its DLLs.
- **After a release,** the breaks listed in `CompatibilitySuppressions.xml` are part of it, so delete that file.

## Mark new public API with `[SinceVersion]`

Every `public` or `protected` type and member must have its own `[SinceVersion(major, minor, build)]` attribute giving the version that adds it, including enum members and the members of a type that is itself new. The build fails with `LAB0003` on one without it (`MissingSinceVersionAnalyzer` in `../rimworld-utils/LaboratoryVersionAnalyzer`); the version itself isn't checked. Use `[method: SinceVersion(...)]` on a type for its primary constructor, and `[property: SinceVersion(...)]` on a record's parameters. Overrides don't need it.

The version is always the released version with its second number raised by one and the third set to 0: when the released version is 0.32.x, use `[SinceVersion(0, 33, 0)]`. The released version is `<VersionPrefix>` in `Directory.Build.props`.

## Unit tests that run without the game

`Source/ilyvion.Laboratory.UnitTests` (xunit) holds the tests of code that needs neither RimWorld nor Unity. CI runs them for every supported version in every build, through `.github/build_hooks/post_build_mod_hook`. Put a new test there if it can run without the game, and in `ilyvion.Laboratory.Tests` (DevTools) otherwise. Run them with:

```
OBJ_DIR=obj/agent Source/ilyvion.Laboratory.UnitTests/run.sh [--filter LruCacheTests] [<version>...]
```

- It runs every supported version by default. 1.7 runs on .NET; earlier versions run on Mono in a container, which needs podman or docker.
- Mono's class library is close to that of Unity's fork, but not the same, so a pass on 1.3–1.6 doesn't prove that every API used exists in the game.
- A failure to load `Assembly-CSharp`, `UnityEngine` or `UnityStubs` means the code under test uses a game type. On Mono, a lambda that uses a game type also breaks the other lambdas of its class.
- xunit doesn't construct the test class for a `static` test, so a class with setup in its constructor needs instance tests.
- Mono can inline a method into a test compiled before the method is patched, so apply Harmony patches in a class fixture.
- The tests run one at a time, because some replace static state.
