# CLAUDE.local.md

## All changes must be non-breaking

Other mods compile against this library, and players update it independently of them. Every change must keep existing consumers working, both when recompiled and as already-compiled assemblies (binary compatibility). This covers everything reachable from outside the assembly: `public` and `protected` members, and Defs, translation keys and other named content.

- **New parameter:** add an overload and keep the existing signature, forwarding to the new one. Adding an optional parameter to an existing method changes its signature and breaks compiled callers.
- **Rename, move, or changed type/return type:** add the new member under the new name, keep the old one working by forwarding to it, and mark the old one `[Obsolete("...")]` with a message naming the replacement.
- **Removal:** don't remove; mark `[Obsolete("...")]` and keep it working. Leave out `error: true`, which breaks consumers on recompile.
- **Interfaces and abstract classes:** don't add members that existing implementers would have to implement. Add a new interface, or a `virtual` member with a default implementation.
- **Behavior:** keep the documented behavior of existing members, including defaults and exceptions thrown. Offer different behavior through a new member or an opt-in.

If a change can't be made without breaking consumers, stop and ask the user.

## Mark new public API with `[SinceVersion]`

Every new public type and every new public member must have a `[SinceVersion(major, minor, build)]` attribute giving the version that adds it. Members of a type that is itself new are covered by the attribute on the type.

The version is always the released version with its second number raised by one and the third set to 0: when the released version is 0.32.x, use `[SinceVersion(0, 33, 0)]`. The released version is `<VersionPrefix>` in `Directory.Build.props`.
