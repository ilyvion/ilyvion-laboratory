[![RimWorld 1.3](https://img.shields.io/badge/RimWorld-1.3-brightgreen.svg)](http://rimworldgame.com/) [![RimWorld 1.4](https://img.shields.io/badge/RimWorld-1.4-brightgreen.svg)](http://rimworldgame.com/) [![RimWorld 1.5](https://img.shields.io/badge/RimWorld-1.5-brightgreen.svg)](http://rimworldgame.com/) [![RimWorld 1.6](https://img.shields.io/badge/RimWorld-1.6-brightgreen.svg)](http://rimworldgame.com/) [![RimWorld 1.7](https://img.shields.io/badge/RimWorld-1.7-brightgreen.svg)](http://rimworldgame.com/) [![Build](https://github.com/ilyvion/ilyvion-laboratory/actions/workflows/ci.yml/badge.svg)](https://github.com/ilyvion/ilyvion-laboratory/actions/workflows/ci.yml)

> [!IMPORTANT]  
> You might be used to downloading people's GitHub mods by using the **Code -> Download ZIP** method, but this won't work on my repos[^badpractice]; I make use of proper releases and you can always find the latest version of the mod for download on the [Releases page](https://github.com/ilyvion/ilyvion-laboratory/releases/latest).


ilyvion's Laboratory is a library/framework mod for use by my other mods to avoid code duplication across my mods. Anyone is free to make use of this as a dependency, but I don't want to promise that things won't break for third parties, so depend on it at your own risk. I'll do my utmost to prevent breakage, though, so there's a very low (but still non-zero) chance you'll be screwed.

For players: you only need this mod because another mod you use depends on it. It doesn't change the game on its own, apart from a main-menu popup announcing updates to the mods that use it (which can be turned off with its Turn off button or in this mod's settings, and is off by default while the Show Mod Updates mod is active) and a warning popup when a mod that another mod needs is missing, has the wrong version or loads in the wrong order.

Just to be perfectly clear: **_I take no responsibility whatsoever if your mod blows up due to me making a change to this mod — depend on it at your own risk and don't @ me if something breaks for you!_**

## Reporting bugs

Report any bugs on the [issue tracker](https://github.com/ilyvion/ilyvion-laboratory/issues).

When you report a bug, please include your log, since it often shows what went wrong. The easiest way is to install [Log Publisher from HugsLib](https://steamcommunity.com/sharedfiles/filedetails/?id=2873415404), make the bug happen, and then, before you close the game, click 'Upload log with health report' in the mod settings of ilyvion's Laboratory. This uploads your log to a public server and gives you a link to paste into your report. Nothing is uploaded until you confirm it.

Log Publisher doesn't support RimWorld 1.3, but the button also works with [HugsLib](https://steamcommunity.com/sharedfiles/filedetails/?id=818773962), which does. If you can't or don't want to upload your log, click 'Copy health report' instead and paste the health report into your bug report.

## Building from source

ilyvion's Laboratory is part of a family of mods that share build tooling. To build it, check out this sibling repository alongside this one (i.e. `../rimworld-utils` relative to this repo):

- [`rimworld-utils`](https://github.com/ilyvion/rimworld-utils) — shared MSBuild props/targets and build scripts.

The test projects are only built in the Debug configuration, and additionally need [`SmashPhil-DevTools`](https://github.com/ilyvion/SmashPhil-DevTools) checked out at `../Third-Party/DevTools`.

Then build with the .NET SDK (targets `net481` for RimWorld 1.3 through 1.6, `net10.0` for RimWorld 1.7):

```sh
dotnet build --configuration Release --property RimWorldVersion=1.7 ilyvion.Laboratory.slnx
```

Or use `scripts/build.sh`, which builds and copies the mod's files into your RimWorld `Mods` folder (see `.vscode/build_config.sh` for the target path).

## Translating

Translations are welcome as pull requests. Everything this mod shows to players is in these folders:

- `Common/Languages/English/Keyed`
- `Integrations/TabulaRasa/Common/Languages/English/Keyed` (only shown when Tabula Rasa is active)

To add a language:

1. Copy each `English` folder to a folder next to it with the name RimWorld uses for your language, such as `French` or `ChineseSimplified`.
2. Translate the text between the tags. Leave the tags, `\n` (a line break) and placeholders like `{0}` as they are; the comments in the files say what the placeholders stand for.
3. Optionally, translate the update notes: copy `CHANGELOG.md` to `Common/Languages/<language>/ChangeLogs/IlyvionLaboratory_ChangeLog.md` and translate the text of as many versions as you like. Keep the version headers (`## [1.2.3] - 2026-01-31`) as they are. Versions that aren't in the translation are shown in English.

The changelog of any mod that announces its updates with an `UpdateDef` in `ChangeLog` mode can be translated in the same way, either in that mod or in a separate translation mod. The file is `Languages/<language>/ChangeLogs/<defName>.md`, where `<defName>` is the `defName` of the `UpdateDef`.

## License

Licensed under either of

-   Apache License, Version 2.0, ([LICENSE.Apache-2.0](LICENSE.Apache-2.0) or http://www.apache.org/licenses/LICENSE-2.0)
-   MIT license ([LICENSE.MIT](LICENSE.MIT) or http://opensource.org/licenses/MIT)

at your option.

`SPDX-License-Identifier: Apache-2.0 OR MIT`

### Contribution

Unless you explicitly state otherwise, any contribution intentionally submitted
for inclusion in the work by you, as defined in the Apache-2.0 license, shall be
dual licensed as above, without any additional terms or conditions.

[^badpractice]: I think this is really bad practice, but I won't fault less experienced developers for not setting up a whole build and release workflow since it's a rather advanced DevOps topic. Still, you won't find me doing it because, again, I think it's really bad practice for a whole host of reasons.
