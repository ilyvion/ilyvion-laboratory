# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.40.0] - 2027-01-02

### Added

- Mods can lay out a grid with a Rect for each cell, such as for a small table. DivideIntoGrid divides a Rect into cells of equal size, and IlyvionWidgets.BuildGridRects makes a grid from the width of each column and the height of each row. Both can leave gaps between the columns and between the rows.
- The 'Timings' tab of the mod health window and the copied health report tell mod authors why code that they measure with IlyvionMod.Profile has no times, or times that lack some runs. They name the code that ran on another thread, which isn't measured, and the code whose measuring was never ended because the mod didn't dispose what Profile returned.
- Mods can ask which modifier keys are held with ModifierKeys. Its Control also counts Command on macOS, where Ctrl+click is usually a right click, and ControlName gives the translated name of the key, 'Cmd' or 'Ctrl', for texts such as 'Ctrl+click'.
- Mods can add options with a check mark to float menus with FloatMenuToggleOption. The menu stays open when one is clicked, or chosen with Enter in a SearchableFloatMenu, so that players can change several things at once. The check mark always shows the current state.
- Mods can divide float menus into groups with FloatMenuDivider, a line with or without a title. Dividers disappear while the player searches in a SearchableFloatMenu.
- Mods can put the extra part of a float menu option, such as a button, at the left or right edge of the menu with AlignedFloatMenuOption, so that the extra parts of several options are below each other.
- Durations in defs can be written as '2d 6h' or '1.5d' if a mod gives the field the type TickDuration. The units are y (60 days), d, h (2500 ticks) and s (60 ticks). A plain number of ticks works too, so existing defs and patches still load when a mod changes an int field to it. Errors name the def and the field.

### Changed

- The k, M and G that shorten large numbers, such as 1.5 k for 1500 in graphs, can be translated. Mods that use FormatCount without unit prefixes of their own get the translated ones too.
- When an error happened in code that other mods patch, the mod health window and the copied health report also say which of these mods always replaces a whole method, with a prefix that always returns false. Such a mod is a likelier cause of the error.
- Measuring code with IlyvionMod.Profile costs less while the mod health window is open: about 60 ns per call on RimWorld 1.7 and 130 ns on 1.6, down from 80 and 150 ns. Code that has many short measured parts inside it therefore looks less slow than before in the 'Timings' tab.
- When the game's log is so long that Log Publisher or HugsLib would leave out the mod health report at its end, 'Upload log with health report' and 'Upload with log' now warn you first and say which options to change.
- Logging an exception with IlyvionMod's LogException takes less time in games with many mods and when other mods patch the code that failed, since the names of the mods that may be involved are found faster. Once the game has stopped logging because of too many messages, it takes practically no time, so a mod with an error in every tick slows the game down less.

### Fixed

- In a narrow mod health window, the date of a report in the 'Earlier reports' tab was broken in the middle of the number of the day. The buttons are now below the date if it doesn't fit beside them.
- The tooltip of the button 'Upload log with health report' in the settings now warns about Log Publisher's option 'Use previous log file', which uploads a log without the health report.
- In the mod health window, names of mods, types and methods and parts of error messages were shown with a capital letter that they don't have, such as 'Ilyvion.Laboratory.IlyvionMod', if they came after a colon or a line break. Anything in angle brackets, such as in the name of a generic type, was missing.
- In the 'Earlier reports' tab of the mod health window, the report of a session was missing problems that came shortly before RimWorld was closed or while it was closing.
- In the log, errors in different pieces of code with the same name, such as two lambdas in the same method, have the same number as in the mod health window and the copied health report, such as 'MyMod.Register #2'. This helps when a player only shares the log.
- The warning in the log about a MultiTickCachedValue that could not be updated names the method that updates it, and errors in a coroutine that was run immediately name the coroutine.
- Generic classes and methods are named with their types in the log, the mod health window and the copied health report, such as 'MyCache<Foo>.Update', so that you can see for which type something failed. Before, the name was like 'MyCache`1.Update'. Errors in the same code with different types are still counted as one problem, which shows the types of the latest error. Where the types aren't known or something is listed for all types together, the name is 'MyCache<>.Update'. Mods get these names from GetReadableName too. Types are written as in C#, such as 'int?', '(int, string)' and 'List<string>', also in the names of patched methods, which now include the class that a nested class is in and whether a parameter is ref, in or out.
- When a callback that a mod runs once with TickCallbacks.RunAfter fails, the log, the mod health window and the copied health report say that it was a delayed call. Before, they said that a coroutine had failed, although the mod's author never started one.
- In the 'Earlier reports' tab of the mod health window, the report of a session could say that an error happened once when it happened many times, and show its first exception. The report now gets the number of times and the latest exception when RimWorld closes and, in case it crashes, also every 5 minutes while errors keep happening.
- In the warning about mods that are missing, load too early or have the wrong version, the list of warnings you turned off, and the question before settings are pasted, names of mods and settings were shown with a capital letter that they don't have, such as 'Ilyvion's Laboratory'. Anything in angle brackets was missing from them.
- In the 'Coroutines' tab of the mod health window and in the copied health report, a callback that waits to be run once with TickCallbacks.RunAfter is listed as a delayed call, and the texts for pausing and cancelling it say so too. Before, it looked like a coroutine waiting for 'ResumeAfterTicks', although the mod's author never started one.
- In the 'Timings' tab of the mod health window and in the copied health report, the times of a piece of code and of all measured code of the mod together stopped changing until the window was opened again, if the mod once didn't dispose what IlyvionMod.Profile returned. Now only the runs that were never ended are missing.
- In the tooltips of graphs and of settings that depend on another setting, and where a chosen def isn't loaded, names and units were shown with a capital letter that they don't have if it came after a colon or the end of a sentence. Anything in angle brackets was missing from most of them.
- The dev mode debug action 'List coroutines' marks callbacks that wait to be run once with TickCallbacks.RunAfter as delayed calls, and says that they wait for the delay to end. Before, they looked like coroutines.
- In a SearchableFloatMenu with more than 60 options, the text stayed tiny when the search left only a few. It now gets its normal size when 60 or fewer options are left.
- On RimWorld 1.6 and earlier, errors in code that mods run with ilyvion's Laboratory often had no stack trace in the log, and the mod health report lost it when an error happened again. Both only said 'Duplicate stacktrace, see ref for original'.
- Text in all of the mod's windows could be tiny while another window was open.

## [0.39.0] - 2026-12-30

### Added

- Mods can measure how long parts of their code take with IlyvionMod.Profile, such as patches, code that runs every tick or parts of a window. The new 'Timings' tab of the mod health window and the copied health report show the average time per frame and per run and the longest run of each part, and the time of all of them together. Only code on the game's main thread is measured, and only while the mod health window is open. On RimWorld 1.7, the game's own 'Frame profiler' debug action shows these parts too, with the mod's name.
- The mod health window and the copied health report show errors in code that mods run with Debouncer or MainThreadDispatcher. A mod with such an error is red.
- Mods can let work on another thread wait for something from the game with MainThreadDispatcher's RunAndWait, which runs a function on the game's main thread and returns its result. The wait can be cancelled, and ends with an exception if the player leaves the game. RunAndWaitAlways also runs the function after that.
- Mods can prepare a method for a patch that they apply later in the game with HarmonyTargetUtility.PreventInlining. On RimWorld 1.3 to 1.6, code that ran before such a patch was applied could ignore it if the method is small. The mod has to call PreventInlining before the code that uses the method runs for the first time. On RimWorld 1.7, it does nothing, since such patches already work there.
- On RimWorld 1.6 and earlier, mods depending on ilyvion's Laboratory can use Harmony 3's infix patches: prefixes, postfixes and finalizers for a single method call, property or field access, object creation or constant inside a method. The same [HarmonyInfix] and [HarmonyOuter] declarations compile and work on every RimWorld version. On 1.7 Harmony applies them itself. On earlier versions, __resultRef and delegate parameters are not supported, neither is adding infix patches with harmony.Patch, and InfixOuterBody.Auto only works in classes that name their target in [HarmonyPatch].
- On RimWorld 1.6 and earlier, the mod health window lists infix patches as inner prefixes, postfixes and finalizers.
- The copied mod health report lists the active mods that were built against a newer version of Harmony than the one that is running, with that version. Such a mod can fail if it uses something that the running version doesn't have yet. It is only a hint, and doesn't change a mod's status. Nothing is listed if there are no such mods.
- Mods can get a readable name for a method or a callback with GetReadableName, such as to say in the log which callback failed. A lambda gets the name of the method that it is written in, such as 'MyMod.Register', where the compiler's own name is like 'MyMod+<>c.<Register>b__0_0'.
- With Log Publisher from HugsLib or HugsLib itself, you can also get a link to a mod health report from before a crash or restart. The new button 'Upload with log' beside each report in the 'Earlier reports' tab of the mod health window adds the report to the game's log, says there which session it is from, and opens that mod's upload window.
- Mods can save something last when RimWorld closes, with the GameLifecycle.Quitting event or by overriding IlyvionMod.OnQuitting. It comes when the player quits to the desktop or closes the window, but not if the game is killed, and usually not if it crashes.
- Mods can let a Debouncer run its waiting code when RimWorld closes, with its new property RunsWhenQuitting. Without it, waiting code is still lost then.
- Mods can set a longest wait for a Debouncer with its new property MaxWaitSeconds, so that its code also runs regularly when something never stops changing, such as to save it. Without it, the code still waits until the changes stop.
- Mods that look up types and members of another mod with IlyvionMod.BindIntegration can use ExpectType, ExpectMethod, ExpectField and ExpectProperty, which name all that are missing, such as after an update. The Require methods only name the first one.

### Changed

- While the player searches in a SearchableFloatMenu, a submenu opens with only the options that match the search, unless the text of the submenu itself matches. When only one option is left there, pressing Enter again chooses it. Before, Enter closed the submenu.
- In development mode, the mod health window names the code that no longer runs when you pause or cancel a coroutine that does a mod's regular work, such as 'Every 60 ticks', which runs everything the mod does with TickCallbacks.RunEvery at that interval. Before, nothing said that all of it stops.
- In the mod health window, the 'Changes since save' tab also has buttons for a removed mod that is no longer installed, which open its Workshop page and website, so that you can find the mod again. This works for saves written with this version or later.
- The message in the log about what changed since you last saved a game only lists mods that were updated and updates of RimWorld itself. It no longer lists added and removed mods, which filled it for players who switch between mod lists. The 'Changes since save' tab of the mod health window still shows those.
- Errors that mods log with IlyvionMod's LogException, LogExceptionOnce or LogExceptionThrottled name the other mods that may be involved, below the stack trace: mods whose code the error came from, and mods with patches on the methods in the stack trace. This helps when a player only shares the log.

### Fixed

- On RimWorld 1.5 and 1.6, the mod health window and the copied health report list a cache that is first used in a constructor under that constructor and its mod, not under whatever called the constructor, which could be in another mod. This only affected caches that the mod has not given a name and that don't know the method that works out their values.
- For errors in code that mods run for the events in GameLifecycle or to merge the entries of a def, the mod health window no longer says that this code is turned off if it happens too often. That only applies to features that use FailureGuard.
- The mod health report is also saved when an XML patch failed in a mod and the latest report only has the same failed patch in another mod. Before, no report was saved if the file of the patch wasn't known.
- For errors in code that mods run regularly with TickCallbacks.RunEvery, the mod health window and the copied health report no longer say from the first error on that a coroutine stopped or failed. They say that there was an error in the code, and only say that it was stopped once that has happened.
- Errors in code that mods run for the events in GameLifecycle, or register with CustomBackCompatibility.RegisterCustomReplacement or UpdateNotifications.RegisterUpdateSource, name the method that the code is written in, also if it is a lambda. This applies to the log, and for the first two also to the mod health window and the copied health report. Before, a lambda had a name such as 'MyMod+<>c.<.ctor>b__0_0'.
- The mod health window and the copied health report list errors in different pieces of code with the same name as separate problems, such as two lambdas in the same method. From the second one on, the name has a number, such as 'MyMod.Register #2'. Before, they were counted as one problem, with only the latest error.
- Constructors are named like 'MyMod constructor' in the log, the mod health window and the copied health report, also for code in a lambda that is written in one. Before, the name was like 'MyMod..ctor'.
- The error in the log about a property whose field has the ClearOnGameEnd attribute, but can't be cleared, has the name of the property. Before, it had the compiler's name for the field, such as '<Cache>k__BackingField'.
- In a SearchableFloatMenu on RimWorld 1.6 and earlier, the player can type on in the search field after a submenu has opened. Before, the field stopped getting the letters.

## [0.38.0] - 2026-12-29

### Added

- The mod health window and the copied health report list the XML patches that failed in mods that use ilyvion's Laboratory, with the file that each one is in. A mod with failed XML patches is amber.
- Mods that need ilyvion's Laboratory but load before it are named in a warning when the game starts, with how to fix it, and in the new 'Load order' tab of the mod health window and the copied health report. Such a mod is red if the game could not load some of its code, and amber otherwise.
- Mods can draw a row with a cell of equal width for each value of an enum with IlyvionWidgets.EnumRow, such as a row of toggles to choose one of the values.
- The settings page of mods that declare their settings with DeclaredSettings has buttons to copy all of the mod's settings as text and to paste them, such as to share them or use them in another installation of the game. Pasting asks for confirmation first, and lists the settings whose copied values can't be used, such as because they are from another version of the mod.
- Mods can draw bars that show a value with FillableBar, such as how close a stock is to its target. A bar can fill up in any of the four directions, show an amount that is expected to be added as a second segment, and have any number of marks. MaxForTarget gives a scale that reaches a little past a target, so that its mark isn't at the very end.
- Mods can draw a label with a checkbox with IlyvionWidgets.DrawToggle. The whole row can be clicked, which plays the sound of the game's checkboxes, and the checkbox can also show that only some of a group are on.
- Mods can draw long lists whose rows differ in height with CullingScrollList, which skips the rows that are scrolled out of view.
- The mod health report is saved while you play when a mod that uses ilyvion's Laboratory has a problem, so that you can still copy it after the game crashed or you restarted it. Problems that are already there when the game starts, such as version mismatches, a wrong load order or failed XML patches, are only saved if the latest report doesn't have them yet. The last few reports are in the new 'Earlier reports' tab of the mod health window. As in the copied report, user names in file paths and Steam IDs are removed.
- In the mod health window, the 'Changes since save' tab has buttons that open the changelog on the Workshop and the website of each mod that was updated, added or removed. A removed mod only has them if it is still installed.
- The mod health window and the copied health report say when a mod always replaces a whole method that a mod patches, with a prefix that always returns false. Changes that mods make inside such a method with a transpiler have no effect. This doesn't change a mod's status.
- Mods can open a float menu with a search field above its options with SearchableFloatMenu, which takes the same options as the game's FloatMenu. A submenu made with FloatSubMenu is also found by the options inside it. When only one option is left, Enter chooses it, or opens it if it is a submenu. Mods choose with FocusSearchOnOpen whether the player can type right away or has to click the field first.
- Mods can integrate with another mod by looking up its types and members by name with IlyvionMod.BindIntegration, without a separate assembly for the integration. If one of them doesn't exist, such as after an update of the other mod, only that integration is turned off. The mod health window and the copied health report then name what is missing, and the mod is amber.
- Mods can have their comps and mod extensions merged when several mods add the same one to a def, such as with XML patches, by implementing IMergeableDefEntry in the class. The def then has one of them, with the values of all, where the game would create the comp several times or only use the first mod extension. This works for things, hediffs, abilities, precepts, ritual outcomes and visual effects, storytellers and world objects, and for mod extensions on any def.
- Mods can use TickCallbacks.RunEvery to do something regularly for many things without slowing down single ticks. The calls are spread evenly over the ticks, so 600 things that each need a call every 60 ticks get 10 calls per tick. The calls for a thing end when it is despawned, and an error in one of them doesn't stop the others. After 3 errors in a row, something is no longer called, which is logged, unless the mod decides with failedCallback whether to continue or stop.
- Mods can use TickCallbacks.RunAfter to run code once after a number of game ticks, such as at the next tick. It can be cancelled, is left out if the thing it is for is no longer spawned, and can optionally also count down while the game is paused. A mod can be told about an error in the code with failedCallback.
- Mods can spread the updates of the values in a CachedValues or an OwnerCache over the ticks with staggerUpdates. Values that were updated on the same tick, such as right after loading a save, then don't all go out of date together, which avoids doing the work for all of them on one tick. A value is never kept for longer than its update interval.
- Mods can log warnings, errors and exceptions at most once per interval with IlyvionMod's LogWarningThrottled, LogErrorThrottled and LogExceptionThrottled, so that a problem that happens every tick doesn't fill the log, but is still seen if it comes back later. A LogThrottle field remembers when each one was last logged. The interval is in real time, one minute by default, and each message says how many were left out since the last one.
- Mods can limit how often they do something with RealTimeThrottle.Every, which counts seconds and also works while the game is paused, and TickThrottle.Every, which counts game ticks. A field remembers when it was last done.
- Mods can use a Debouncer to run code once something has stopped changing for a while, such as to filter a long list when the player stops typing. It also works while the game is paused and in the main menu. Mods choose whether waiting code is dropped or still runs when the player leaves the game.
- For errors in features, coroutines, cached values and save conversions, the mod health window also names the other mods whose own code was running when the error happened, since one of them may be involved. The copied health report lists the method of each one.
- When the game starts, the log lists the mods that were updated, added or removed since you last saved a game, and whether RimWorld itself was updated. This helps to find out why the game no longer starts, or why a save no longer loads, after an update. It covers all active mods, and nothing is logged when nothing has changed. It works once you have saved a game with this version.
- Mods that create defs in code after the game has loaded can use GiveShortHash to give them the short hash that saves use for terrain, roofs, rocks and deep resources, among others. DefDatabase.GetByShortHash then finds the def too. A def that was made as a copy of another one gets a short hash of its own.
- With Log Publisher from HugsLib or HugsLib itself, you can get a link to the mod health report to paste into a bug report. The new button 'Upload log with health report' in the settings of ilyvion's Laboratory adds the report to the game's log and opens that mod's upload window.

### Changed

- Members that have been obsolete since 0.33.0 or earlier are removed: IlyvionDebugViewSettings.DrawUIHelpers, the CachedValue constructor that takes an initial value without 'updated', MultiTickCachedValue.DoUpdateIfNeeded with a force argument, CustomFontManager's public constructor, and the overloads of RunImmediatelyToCompletion and RunCoroutineImmediatelyToCompletion without exceptions. Mods that still use them need to be updated.
- During a game, 'Show mod health' closes the settings, so that the game can run while you look at the window.

## [0.37.0] - 2026-12-27

### Added

- Mods can use FailureGuard to turn off a feature that keeps failing, such as a patch that runs every tick, so that it doesn't cause the same error over and over. By default, a feature is off after 3 errors, until the game is restarted. The mod health window has a 'Features' tab with the features that had errors, and the copied health report lists them too. A mod is red while such a feature has errors, and amber once it is turned off.
- For errors in features, coroutines, cached values and save conversions, the mod health window names the other mods that patch the methods in which the error happened, since one of them may be involved. The copied health report also lists the patched methods and the kinds of patches.
- Mods can cut a slice off a side of a Rect with TakeTopPart, TakeBottomPart, TakeLeftPart and TakeRightPart. They return the slice and shrink the original to what is left, so a window can be laid out from one side to the other without calculating positions.
- Mods can add a button to a WidgetRow with ButtonCycleEnum that shows the value of an enum and changes it to the next one when clicked.
- ScrollViewScope has VisibleRange, which returns which rows of a list with rows of equal height are visible, so that mods can draw long lists without going through every row.
- Mods can mark a static field with the ClearOnGameEnd attribute to have it cleared whenever the player leaves a game, by going to the main menu or loading a save, so that nothing from one game ends up in the next. Collections, arrays and the library's caches are emptied, and other fields are set to their default value. A field that can't be cleared is named in an error in the log.
- Mods can keep a value that belongs to one game in a GameScoped, which creates it when it is first used in a game and drops it when the player leaves that game.
- Mods can use the events in GameLifecycle to run code when a new game starts, a save is loaded, a game ends, the main menu opens, a map can be used or a map is removed. Mod classes that derive from IlyvionMod can override a method for each instead, such as OnGameLoaded. An error in one mod's code is logged and shown in the mod health window, and doesn't stop that of other mods.
- Mods can use MainThreadDispatcher.EnqueueOnGUI and EnqueueOnGUIAlways to run code in the next GUI event, such as to move the keyboard focus from code that doesn't run while the interface is drawn.
- Mods can use GameLifecycle.RunOnNextMapReady to run code once, for the next map that can be used.
- Mods can get a component of a map with GetCachedComponent, which remembers the last one it found, so that it doesn't search all of the map's components each time like the game's GetComponent.
- Mods can save data to a string and load it again with ScribeFileUtility.SaveToString and LoadFromString, such as to let players copy something to the clipboard and share it. HasRootNode checks whether a text is the expected kind of data before loading it.
- In the mod health window, select a mod to see how many other mods patch each method that it patches. Click the line to list them, with the kinds of patches they use. The copied health report lists them too. This doesn't change a mod's status, since mods that patch the same method usually work together.
- The mod health window and the copied health report mark patched methods that are obsolete, since the game may no longer use them, which leaves the patch without an effect.
- Mods can list defs and classes that they have renamed in a MigrationDef, so that saves with the old names still load, without any code. This also works for saves whose list of mods hasn't changed since they were made. A renamed def can be set to be left out without an error when its replacement doesn't exist, and a class rename can be limited to objects that are loaded as a certain type. When several defs rename the same thing, the one with the highest priority is used.
- The mod health window and the copied health report also list the references to renamed defs that mods converted with a MigrationDef when the current save was loaded.
- Mods can measure text with TextCache.Size and TextCache.Height, which remember the results, so that text that is drawn all the time doesn't have to be measured each time.
- GUIScope has Enabled and Matrix, with which mods can turn off controls or change the GUI matrix for a part of their interface, and have the previous state restored afterwards, also after an error.
- The mod health window and the copied health report list the mods that were updated, added or removed since the loaded save was written, and whether RimWorld itself was updated, to help find out why something stopped working. This covers all active mods, not only those that use ilyvion's Laboratory. For a mod without a version, it says whether the mod's files changed. Saves from before this update don't have the versions of the mods, so it only works for them once you have saved the game again.
- Mods can add submenus to float menus with FloatSubMenu, an option that opens another menu beside it when the mouse is moved over it or it is clicked. Submenus can have submenus of their own, and choosing an option closes all of the menus.
- Mods can declare each of their settings once, as a Setting field in a class that derives from DeclaredSettings. The library then saves the settings and draws the mod's settings page: a checkbox for an on/off setting, a slider or a text field for a number, and a dropdown for a list of choices. A setting that was changed has a button beside it to reset it, and another button resets all of them. Mods can draw a setting's row themselves, or only show it under a condition.
- Mods can refuse values of a declared setting that aren't valid, such as numbers outside a range, with Validator and the ready-made checks in SettingValidators. A number that isn't valid is red while it is typed, and a saved value that isn't valid or can't be read, such as after editing the settings file by hand, is replaced with the default.
- Mods can run code when a declared setting changes, with OnChanged, or with OnChangeFinished to wait until the player has released the slider or is done typing. OnLoaded runs when the settings are loaded instead, such as to correct settings that don't fit together.
- Mods can mark a declared setting with NeedsRestart, so that the settings page tells players to restart the game after they change it.
- Mods can divide their declared settings into sections with Section. The settings page then shows each section as a tab.
- A settings page with 10 or more declared settings has a search box, which finds settings in all sections by their name and tooltip.
- On the settings page of a mod with declared settings, a coloured line marks each setting that differs from its default.
- Mods can make a declared setting depend on another with DependsOn, or turn it off under any condition with DisabledReason. The player can't change such a setting, and its tooltip says why.
- Declared settings can hold a colour, which players choose in a colour picker with its opacity, a hex code and the colours they used last.
- Declared settings can hold a def with DefReference, which players choose from a searchable list. The setting can be read before the game has loaded any defs, keeps its value while the mod that adds the def isn't active, and follows defs that are renamed with a MigrationDef.
- Declared settings can hold lists and dictionaries, declared as IReadOnlyList and IReadOnlyDictionary. They are only on the settings page if the mod draws them.
- Mods can register an editor for a type with RegisterEditor, which draws the rows of all of their declared settings of that type.
- Mods can remember and restore their declared settings with TakeSnapshot, such as in tests.

### Fixed

- StringExtensions.Fits returns the right size after the player changes the UI scale.

## [0.36.0] - 2026-12-26

### Added

- A mod health window lists the mods that use ilyvion's Laboratory, with the patches they could not apply, such as after a game update changed the code they patch. Each mod is green when no problems were found, amber when the game runs without some of the mod's changes, and red when something in the mod causes errors when it is used. Each status also has its own icon and text. The window covers patches that use TranspilerUtility.PatchOrOriginal, HarmonyTargetUtility.ExpectSingle, IlyvionMod.PatchAll or IlyvionMod.PatchIntegration; mods don't have to change anything to be included.
- The mod health window lists the game methods that each mod has patched with IlyvionMod.PatchAll, and whether its integrations with other mods from IlyvionMod.PatchIntegration are active, with the methods that each integration has patched. A mod is red when PatchAll failed, and amber when an integration failed or was skipped because the other mod is too old.
- The mod settings of ilyvion's Laboratory sum up the health of all mods, with a button that opens the mod health window.
- The 'Copy health report' button in the mod settings of ilyvion's Laboratory copies a report to paste into a bug report, such as a GitHub issue. It has the problems found in each mod, the patches and integrations that are in place, the version of the game, and the active mods with their versions. User names in file paths and Steam IDs are removed from it.
- The dev mode debug action 'Fake patch problems...' opens the mod health window with made-up patch problems, to check how it looks.
- The mod health window and the copied health report show the version checks that mods do with a VersionCheckDef: the mod that is checked, the accepted versions, the installed version, and whether that is too old, too new or fine, or the mod is missing. A mod is amber when another mod is missing or has a version that it doesn't work with, also if you turned off the warning about it, which is marked.
- VersionCheckDef has optional. Set it to true for a mod that yours also works without: its version is only checked while it is active, and players without it aren't warned.
- The mod health window lists the coroutines that are running in the current game, with the mod each belongs to, whether it is running, paused or waiting and for what, how many ticks ago it was started, and how long it takes on average each time it runs. It also shows how long all coroutines of a mod take together per tick. The times are only measured while the window is open. The copied health report lists the coroutines too.
- The mod health window lists the coroutines that have failed since the game was started, with the error and how many times it has happened. This includes errors in the callbacks and finally blocks of coroutines. A mod with a failed coroutine is red. The latest 20 different failures of each mod are kept.
- The mod health window lists the values from MultiTickCachedValue that can't be updated because of an error, with how many updates have failed. A mod is amber while it still uses an old value because of that, and the window shows when the problem has gone away. The copied health report has the failed coroutines and updates too.
- The mod health window shows for each mod how often its cached values are used without an update, and how often they are updated. Select a mod to see this for each of its caches. A cache that is updated almost every time it is used saves no time, and one that is never updated may hold old values. It is only counted while the window is open, and the copied health report has it too if you copy it while the window is open.
- CachedValue, CachedValues, MultiTickCachedValue, OwnerCache and LruCache have DebugName, which mods can set to name a cache in the mod health window. Without it, a cache is named after the method that updates it or the one that uses it first, and caches of a mod with the same name are counted together.
- The mod health window and the copied health report list the injected fields of each mod, which are fields that a mod adds to classes of the game or of other mods. On RimWorld 1.6 and earlier, a mod with an injected field that could not be set up is red, and the window shows the error. On RimWorld 1.7 the game sets the fields up itself, so the window only lists them, and says which error to look for in the game's log if one doesn't work.
- The mod health window and the copied health report list the objects that mods converted when the current save was loaded with CustomBackCompatibility: the class each had in the save, the class it was loaded as or that its data was no longer needed, and how many there were. This is normal for saves from older versions. A mod is red when one of its functions from RegisterCustomReplacement has an error, and the window shows the first error of each.
- In development mode, the coroutines in the mod health window have buttons to pause, unpause and cancel them, which also affects the coroutines they started. Cancelling asks for confirmation first, since a cancelled coroutine can't be continued and the mod that started it may not expect it. The window and the copied health report also show when a coroutine is paused because the one that started it is, and which one that is.
- In development mode, the mod health window has a 'Debug log' tab while all mods are selected, with switches for categories of extra messages in the game's log. The Coroutines category logs what the library does with each coroutine in every tick. Mods can list their own categories there with IlyvionDebugLogCategories.Register.

### Changed

- The warning about mod versions in the main menu also lists mods that another mod checks with a VersionCheckDef and that aren't active, and says whether they are installed. If the About.xml of the mod with the VersionCheckDef lists the missing mod as a dependency, the warning has its name and buttons that open its pages, and there is no warning while one of the dependency's alternatives is active. Mods that use a VersionCheckDef for an optional mod can set optional to true in it, so that players without that mod aren't warned.

### Fixed

- Enabling the Coroutines category with IlyvionDebugLogCategories did nothing in the released version of the library. Its messages are now logged in development mode.
- When an integration from IlyvionMod.PatchIntegration failed on RimWorld 1.6 and earlier, removing its patches also removed the mod's own patches, or those of another integration, if they used the same patch methods. Only the failed integration's patches are now removed.
- When the updater of a MultiTickCachedValue threw an exception as soon as it was called, such as one that doesn't use yield, the update failed without a log message and LastFailure stayed null. It is now logged and reported like other failed updates.

## [0.35.0] - 2026-12-26

### Added

- PatchOperationFindModById has requireAll. Set it to true to apply 'match' only when all of the listed mods are active; by default, any one of them is enough.
- The update notes of mods that show their changelog can be translated. The mod itself or a separate translation mod can have a translated copy of the changelog in a language folder, named after the mod's UpdateDef, such as Languages/French/ChangeLogs/MyUpdateDef.md. Versions missing from it are shown untranslated.
- Coroutines can wait for several others with ResumeWhenAll, which resumes once all of them have finished, and ResumeWhenAny, which resumes once the first of them has. The waiting coroutine fails if one that ResumeWhenAll waited for, or the first one to end with ResumeWhenAny, failed or was cancelled.
- The dev mode debug action 'List coroutines' names all the coroutines that one waits for. Mods can get their names from CoroutineSnapshot.AwaitedDebugHandles.
- OwnerCache keeps one cached value for each object, such as a pawn or a map, and updates it when it is out of date. The value goes away together with the object, so mods don't have to clean it up.
- CachedValue can hold null as a result, such as when a search found nothing. Set allowNull in its constructor to allow it; by default, reading a null still throws an InvalidOperationException.
- Mods can apply the patches of an integration with another mod with IlyvionMod.PatchIntegration. It applies them only when the other mod is active and logs whether the integration is active. If one of the patches fails, it logs the error and removes the integration's other patches, and the rest of the mod keeps working. Pass a minVersion to skip the integration, with a warning in the log, when the other mod is older than that. If the other mod's version isn't known, as is the case for other mods on RimWorld 1.3, the patches are applied.
- Coroutines can limit how long they wait with WithTimeout, which works on every resume condition. If the condition isn't met within the given number of ticks, the waiting coroutine fails with a TimeoutException.
- Coroutines can wait for work on another thread with ResumeWhenTaskCompleted, which resumes once a Task has ended. The waiting coroutine fails if the task failed or was cancelled.
- CircularBuffer implements IReadOnlyList and has a Count property, so mods can pass it to code that expects a read-only list or collection.
- Mods can hand over work from another thread to the main thread with MainThreadDispatcher, in the main menu as well as in a game. Actions wait until loading screens are gone. By default, an action is dropped if the player has left or loaded a game since it was queued; EnqueueAlways runs it anyway.
- Coroutines can give a result. Start one with StartCoroutine<T>, such as StartCoroutine<int>(result => CountItems(map, result)), and set result.Value in the coroutine. Once it has finished, the value is in the Result of the CoroutineHandle<T> that StartCoroutine returned. Result throws an exception if the coroutine hasn't finished, failed or was cancelled; HasResult tells whether it can be read, and TryGetResult returns false instead of throwing.
- CachedValue can be made out of date by a signal. Create a CacheSignal, set it as the InvalidatedBy of any number of CachedValues, and call its Raise method when something they depend on changes. They are updated the next time they are read, and still go out of date after their update interval if the signal isn't raised.
- Mods can tell when the player changes the number in a NumericField. Draw it with DrawAndCheckChanged or DrawLabeledAndCheckChanged, which return true when the number was changed.
- GUIScope.Multiple can set the font style, with its fontStyle parameter.

### Changed

- The error from TranspilerUtility.InjectCallBeforeReturn says which method's call could not be injected and why. InjectCallBeforeReturnException is now a TranspilerMismatchException, so TranspilerUtility.PatchOrOriginal logs it and keeps the original instructions.
- Passing null to the methods of CustomBackCompatibility throws an ArgumentNullException right away, so the error points to the mod that registered the replacement and not to the loading of a save. The methods have documentation that says when replacements are used.
- CustomFontManager logs a warning when the player has none of the fonts registered for a key, with the key and the names of the fonts.
- Error messages about a PatchOperationFindModById patch without any mods say 'no mods' where the mods are listed.
- HttpListenerExtensions.WriteFile declares HTML, CSS, JavaScript, CSV and plain text files as UTF-8, so browsers show text in other languages correctly. To serve a file in another encoding, set the response's ContentType and use WriteBytes.
- HttpListenerExtensions.WriteFile sends the right content type for .mjs, .map, .xml, .csv, .webp, .woff and .woff2 files.
- HttpListenerExtensions.WriteFile throws an ArgumentNullException when the path is null.
- Creating a ResumeWhenTrue without a predicate throws an ArgumentNullException right away.
- Waiting for a null CoroutineHandle with ResumeWhenOtherCoroutineIsCompleted or ResumeWhenOtherCoroutineSucceeds throws an ArgumentNullException right away, so the error points to the code that passed it.
- The compiler warns when the value from CachedValue.TryGetValue is used without a null check, if the type of the CachedValue is nullable, such as CachedValue<string?>.
- ilyvion's Laboratory applies its patches with its package ID, ilyvion.laboratory, as Harmony ID. Mods that order their patches before or after the ones from ilyvion's Laboratory have to use this ID.
- If a RimWorld or Tabula Rasa update breaks the integration with Tabula Rasa, the integration is turned off and Tabula Rasa shows its own updates again.
- GUIScope's methods, such as GUIScope.Color, no longer allocate memory in a using statement, so windows create less garbage for the game to clean up. Mods get this when they are recompiled with C# 13 or later. The versions that return an IDisposable are obsolete and will be removed in 0.40.0; compiled mods keep working until then.
- Saving and loading an Either that holds a def with Scribe_Either is faster and creates less garbage for the game to clean up.

### Fixed

- Custom fonts that the player doesn't have installed are drawn at the size the mod asked for. The fallback font was always drawn at size 14 before.
- Registering another font for a CustomFontManager key that has already been drawn with replaces its font and measurements.
- Text.LineHeight and Text.SpaceBetweenLines have the values of the game's own font while a CustomFontManager key without a registered font is in use.
- StringExtensions.Fits returns the right size inside GUIScope.FontSize and GUIScope.FontStyle, and after leaving them.
- Text.LineHeight and Text.SpaceBetweenLines keep the right values for a custom font that is first measured inside GUIScope.FontSize or GUIScope.FontStyle.
- Mod updates are shown in the new language right after changing the game's language. They stayed in the previous language until the game was restarted before.
- RunCoroutineImmediatelyToCompletion stops running a coroutine that was started elsewhere once nothing waits for it any more.
- ColorExtensions.Muted keeps the transparency of the color. Graph series with a semi-transparent color got an opaque target line and an opaque legend entry when hidden before.
- Disabled buttons without a background, drawn with IlyvionWidgets.DisableableButtonText, no longer light up as if they could be clicked when the mouse is over them.
- Disposing a GUIScope.Multiple scope more than once no longer restores the font, color and other settings again.

## [0.34.0] - 2026-12-25

### Added

- The dev mode debug action 'List coroutines' shows the unfinished coroutines of the current game, with whether each has started or is paused, and what it is waiting for. Mods can get the same information from MultiTickCoroutineManager.GetCoroutineSnapshots, and a coroutine's name from CoroutineHandle.DebugHandle.
- A window with every update of your mods, grouped by mod, including old ones and those you have marked as read. Open it with the 'All updates' button of the update notifications on the main menu, or from this mod's settings, which also works during a game. Updates can be marked as read or unread there.
- The updates of a single mod can be muted in the window with all updates, which keeps them out of the update notifications on the main menu.
- The update notifications on the main menu show how many unread updates there are.
- The dev mode debug action 'Show mod updates' opens the window with all updates. It reads changelog files again each time it is opened, so mod authors can check how their updates look without restarting the game.
- UpdateEntry has SourcePackageId, for mods that add updates with UpdateNotifications.RegisterUpdateSource. It keeps a mod muted when its name changes.
- The warning about mods with the wrong version has buttons that open the Workshop page and website of the affected mods, where they are known.
- The warning about mods with the wrong version can be turned off for the versions it lists. It returns if one of those versions changes and they still don't match. This mod's settings have a list of the warnings you turned off, where you can turn them back on.
- VersionCheckDef has maxVersion, the newest version of the other mod that works. Players with a newer version are warned. A def can have a maximum version, a minimum version or both.
- A warning is logged when an UpdateDef in ChangeLog mode points to a changelog file that doesn't exist, with the path that was tried. In dev mode, an error is logged when such a def sets date or contentList, which are ignored in that mode.
- CachedValues has RemoveWhere, which removes every entry whose key matches a condition, such as those of dead pawns, and returns how many there were.

### Changed

- Coroutines started without a name are named after the class and method they come from in log messages, rather than 'Unnamed' and a number.
- The close button of the update notifications on the main menu hides them until the game is restarted. It turned them off for good before, which now has its own 'Turn off' button.
- The y axis of graphs of whole numbers ends at a rounder number and has only whole numbers on it. A graph with a highest value of 50 ends at 50 with steps of 10, where it ended at 51 with steps of 10.2 before.
- The warning about mods with the wrong version is shown once each time you start the game. It came back every time you returned to the main menu before.
- Graphs with several target lines are drawn faster, and graphs create less garbage for the game to clean up.

### Fixed

- The details of an update in the update notifications on the main menu start at the top when you select another update, rather than where the previous one was scrolled to.
- Very short stretches of a target line in a graph are drawn. They were left out before, such as when a target changed quickly in a graph with many entries.
- An error in one mod's custom type replacement (CustomBackCompatibility.RegisterCustomReplacement) no longer stops saved things of other mods from loading. The replacement is skipped, and its first error is logged with the name of the class it comes from.
- The check for outdated mods looks at the copy of a mod that is active. With several copies installed, such as a local and a Workshop one, it could look at another copy, and give a false warning or miss an outdated mod.
- On RimWorld 1.3, the check for an outdated ilyvion's Laboratory also works when a mod writes its package ID with capital letters.
- Updates that a mod writes directly in an UpdateDef, rather than in a changelog file, are also shown when dev mode is off.
- The check for outdated mods treats a version such as 1.2 as the same as 1.2.0. A mod with version 1.2 was reported as too old for a mod that requires 1.2.0 before.
- A custom ParentName (one starting with '::', such as the XPathParent handler) can now select a parent Def that has neither a Name nor a ParentName of its own. The Def using it no longer fails with a 'Cyclic inheritance hierarchy detected' error.
- A custom ParentName whose handler type is missing or broken logs its error once, not once for every Def that uses it.
- FormatCount and GraphRenderer show values that round up to 1000 with the next unit prefix, such as 1 M for 999999. It was shown as 1000 k before.
- A warning is logged when an update of a mod that uses Tabula Rasa for its update notifications can't be shown because its date is missing or invalid, with the names of the update and the mod. It was left out without any message before.
- On RimWorld 1.5 and earlier, WeakTable no longer uses more and more memory as its keys are garbage collected.
- One Tabula Rasa update that can't be read, or that an XML patch adds, no longer hides the updates of every other mod that uses Tabula Rasa for its update notifications. Only that update is left out, and the reason is logged once.
- An array rented with ArrayPool.RentWithSelfReturn() still equals itself and its copies after it is disposed, and keeps its hash code, so it can be found again in a HashSet or Dictionary. Comparing or disposing a default SelfReturningRent no longer throws a NullReferenceException.
- EnumerableUtility.EmptyIfNull and WhereNotNull no longer give nullability warnings in mods that pass them a sequence that can be null, or one with elements that can be null.
- GraphRenderer's Series can be replaced by an array of another length. ShownSeries is resized to match, with added series shown. This caused an error when the graph was drawn before.
- GraphRenderer's default 'No data' and 'Legend' texts follow the game's language when it changes.
- GraphRenderer shows its tooltips and marks the closest entry when it was created before this mod had loaded its textures. This caused errors when hovering over the graph before.
- Text between double underscores (__bold__) in update notifications is shown as bold. It was shown as italic text with underscores around it before.
- Update notifications that are read from a changelog file show list items that start with * or +, which were left out before.
- Update notifications that are read from a changelog file recognize versions without brackets (## 1.2.0 - 2025-01-01) and versions marked as [YANKED]. Their changes were added to the version above them before, as were those below any other ## header, which are now left out.
- Images in update notifications keep their proportions. They were stretched or squeezed to the width of the text before. An image that is too wide is scaled down to fit, and a smaller one is shown at its own size.
- An UpdateDef that an XML patch adds, which can't be shown, logs a warning that says why and what to do. It logged a NullReferenceException before.
- The library's setting in the dev mode debug settings is labelled 'Show UI Helpers', in the style of the game's own settings, rather than '_should Draw UI Helpers'.

## [0.33.0] - 2026-12-24

### Added

- ScribeMissingUtility helps load saved data that refers to things from a mod that is no longer active, without errors. LookLoadedDefs saves and loads a set or list of defs, leaving out the ones that are no longer loaded and telling you their names. LookValuesByDef does the same for a dictionary with defs as keys and simple values, and LookDefOrMissingName for a single def, which loads as null if it is no longer loaded. RemoveEntriesOfUnknownClass does the same for the entries of a deep-saved list whose class is no longer loaded, and RemoveEntriesOfMissingDef for those whose def is no longer loaded. IsMissingDef, HasMissingDef and IsOfUnknownClass check whether saved XML refers to a def or class that is not loaded.
- MissingDefEntries keeps the entries of a saved set of defs, or of a dictionary with defs as keys, whose defs are no longer loaded. They are left out when loading, without errors, and saved again with the rest, so they are back once their mod is active again. Useful for mod settings, which are shared by saves with different mod lists.
- Links in the update notifications on the main menu can be clicked to open them, and show their address in a tooltip.
- GraphRenderer can draw an x axis. Set XAxisLabelFormatter to a function that returns the text for an entry's index, such as a day, to show these texts below the graph and in its tooltips.
- GraphRenderer can draw float values, with a scale that fits small fractions too. An entry that is NaN or infinite leaves a gap in the line.
- GraphRenderer has ShowNegativeValues, which extends the graph below zero when it has negative values. Without it, the parts of a line below zero are cut off.
- CachedValues has Remove and Clear, so entries that are no longer needed can be dropped rather than kept until the game is closed, as well as Count and ContainsKey. GetOrAdd gets the value for a key, adding it with the given updater first if there is none.
- Coroutines can make progress while the game is paused, such as work a window waits for. Pass true for the new runWhileGamePaused argument of StartCoroutine, or set UpdateWhileGamePaused on a MultiTickCachedValue. The coroutines they start do so too, and CoroutineHandle.RunsWhileGamePaused tells whether a coroutine does. Other coroutines still wait until the game is unpaused.
- CodeMatcher has ExpectMatchStartForward, ExpectMatchEndForward, ExpectMatchStartBackwards and ExpectMatchEndBackwards, which find a sequence of instructions and throw a TranspilerMismatchException when there is none, so TranspilerUtility.PatchOrOriginal logs the mismatch and keeps the original instructions. Expect does the same check after any other CodeMatcher search.
- CustomFontManager works on RimWorld 1.3 and 1.4 too, so mods can use custom fonts on every supported version.
- The mod settings have tooltips, and their buttons confirm what they did with a message.
- The mod settings have a button to hide updates from before today in the update notifications, which undoes 'Show all old updates', and one to go back to the default for whether update notifications are shown.
- The mod's page in the in-game mod list now links to its GitHub repository, where you can find releases and report issues.
- The settings of the mod Tabula Rasa have a note saying that its mod updates are shown in ilyvion's Laboratory's update notifications, and that turning those off hides them too.
- GUIScope.CustomFont draws text in a CustomFontManager font until it is disposed, and then goes back to the font that was in use before, even after an exception or inside another such scope.
- CustomFontManager logs an error, once per key, when a mod uses a font key that has no font registered.
- TabView draws a row of tabs with the contents of the selected one below it, so mods no longer have to do so themselves. It leaves out tabs whose Show is false, and goes to the first visible tab when the selected one becomes hidden. Pass maxTabsPerRow to spread many tabs over several rows, and true for drawBackground to draw a menu section behind the contents.

### Changed

- Showing the details of an update in the update notifications on the main menu takes less processing power, most noticeably for updates with long texts.
- The warning about mods that need a newer version of another mod can be translated.
- CustomFontManager's public constructor is obsolete, since only fonts used through CustomFontManager.Instance have an effect. Mods that call it keep working.
- Obsolete members say which version they will be removed in: 0.38.0 for the current ones, such as DrawUIHelpers, DoUpdateIfNeeded with a force argument, and the RunImmediatelyToCompletion overload without exceptions. Mods that still use them keep working until then.

### Fixed

- Update notifications show web addresses with underscores in them, links inside bold or italic text, and formatting inside other formatting correctly.
- FormatCount shortens large negative numbers like it does positive ones, such as -1.5 k for -1500.
- The check for whether a mod is new enough for the mods that depend on it works for pre-releases too, such as 1.2.0-beta.1, which counts as 1.2.0. These were skipped, with a warning in the log.
- The list of update notifications on the main menu can be scrolled to show every unread update. Only the newest six were shown before.
- Update notifications show names with underscores in them, such as some_def_name, as written. Parts of them were shown in italics before, without the underscores.
- A mod's changelog that cannot be read, or that has a date that does not exist, such as 2025-02-30, no longer causes constant errors on the main menu or hides the update notifications of other mods. A version with such a date is left out, and the problem is logged once.
- FormatCount and GraphRenderer show units such as % as written. A value of 50 with the unit % was shown as 5000 % before, and some other characters in a unit were left out or changed the number.
- FormatCount and GraphRenderer shorten values from exactly 1000, which is shown as 1 k.
- The warning about outdated mods lists every mod that needs updating when one mod requires newer versions of several others. Only one of them was shown before.
- If a game update changes the code that CustomStreamReaderScribeLoader or CustomStreamScribeSaver is based on, using them throws an error that says they are unavailable. They could crash the game or misbehave before.
- GraphRenderer shows its 'No data' text when it has series but none of them have any entries yet. This caused constant errors before.
- ScribeFileUtility.Save keeps the existing file as it was when saving fails, and leaves no incomplete file behind if there was none. The existing file was replaced with an incomplete one before.
- On RimWorld 1.7, using both ilyvion's Laboratory and Tabula Rasa shows one combined update popup on the main menu, like on earlier versions. Both mods could show their own on top of each other before.
- CustomStreamReaderScribeLoader.InitLoading and CustomStreamScribeSaver.InitSaving throw an InvalidOperationException when ilyvion's Laboratory is not active as a mod or has not been loaded yet. They only logged an error before, so the calling mod carried on with saving or loading that had never started.
- The 'Note', 'Tip', 'Important', 'Warning' and 'Caution' labels in mod update notifications can now be translated.
- When a mod's integration with the update notifications on the main menu fails, the updates of every other mod are still shown, and the error is logged once.
- UpdateNotifications.RegisterUpdateSource works at any time, so the updates of a source registered after the main menu was first shown are no longer missing. Passing null throws an ArgumentNullException.

## [0.32.0] - 2026-12-22

### Added

- CoroutineHandle has Pause, Unpause and IsPaused. Pausing a coroutine also pauses the coroutines it started or starts later, and freezes the remaining ticks of ResumeAfterTicks. RunImmediatelyToCompletion and RunCoroutineImmediatelyToCompletion give up at once with an error if only paused coroutines keep them from completing.

## [0.31.1] - 2026-12-22

### Changed

- Graphs take about half as long to draw, which is most noticeable with many series.
- Graphs with many level or slowly changing series, or with values below zero, are cheaper to draw.
- Graphs with many series that change at every entry are several times cheaper to draw.

### Fixed

- A graph with values close to 2.1 billion no longer draws its lines far outside the graph with a meaningless scale.
- A graph series that stays at zero is visible along the bottom of the graph.
- RunImmediatelyToCompletion and RunCoroutineImmediatelyToCompletion no longer freeze the game for a moment and then give up with an error when the coroutine waits, through ResumeWhenOtherCoroutineIsCompleted or ResumeWhenOtherCoroutineSucceeds, for a coroutine that was started earlier, such as a MultiTickCachedValue update already in progress. The awaited coroutine is now run to completion too.

## [0.31.0] - 2026-12-08

### Added

- ResumeWhenOtherCoroutineSucceeds works like ResumeWhenOtherCoroutineIsCompleted, but if the awaited coroutine fails, the waiting coroutine fails with the same exception instead of resuming, and if the awaited coroutine is cancelled, the waiting coroutine fails with an OperationCanceledException.
- MultiTickCachedValue has LastFailure and IsFailed, which tell whether its latest update failed and why. While it has, Value is the value from before the failure.

### Changed

- A MultiTickCachedValue whose updates keep failing logs one warning for the first failure, rather than several warnings every time the update is retried. It logs again once an update has succeeded and a later one fails.

## [0.30.1] - 2026-12-08

### Added

- The main-menu mod updates panel has a close button that turns mod update notifications off. They can be turned back on in this mod's settings.

### Changed

- The main-menu mod update notifications are off by default while the 'Show Mod Updates' mod is active, since it already shows mod updates. Turning the setting on or off yourself overrides this default, and your choice is kept even if 'Show Mod Updates' is later enabled or disabled.

## [0.30.0] - 2026-12-02

### Added

- IlyvionMod.LogVerboseMessage and LogVerboseMessageOnce log a message only when RimWorld's 'Verbose logging' option is on, so mods can keep diagnostic output out of normal logs. LogVerboseMessage also accepts a function that builds the message, which is only called when the message will be logged.
- RunImmediatelyToCompletion and RunCoroutineImmediatelyToCompletion have an overload with an 'out List<Exception>? exceptions' argument, which gives the caller the exceptions thrown by the coroutine and by any coroutines started while it ran, or null if there were none.
- CoroutineHandle.IsCancelled tells whether a coroutine was cancelled before it finished or failed. IsCompleted is true in all three cases.

### Changed

- On RimWorld 1.6 and earlier, the startup message saying how many injected fields were bound is only logged when RimWorld's 'Verbose logging' option is on. Problems with injected fields are still always logged as errors.
- The overloads of RunImmediatelyToCompletion and RunCoroutineImmediatelyToCompletion without an 'exceptions' argument are obsolete. They still work, but mods should switch to the new overloads.

### Fixed

- Errors logged when Scribe_Either.Look can't work out a value's LookMode, or when the mod can't patch the game's save and load code, now start with the mod's name, so it's clear which mod they come from.
- One of the errors logged when the mod can't patch the game's save code no longer says that it was the load code that couldn't be patched.
- Passing a string to IlyvionMod.LogDevMessage no longer allocates memory when dev mode is off, so mods that call it often create less garbage. A mod that overrides the LogDevMessage overload taking a function only gets these messages through it when dev mode is on.
- Cancelling a coroutine now also cancels the coroutines it started right after calling RunImmediatelyToCompletion or RunCoroutineImmediatelyToCompletion. Before, those kept running.
- When a coroutine's finished or failed callback throws, a coroutine started afterwards is no longer treated as that coroutine's child, so it's no longer cancelled along with it.
- When a MultiTickCachedValue's updater throws, the cached value is kept instead of being replaced with 0, null or a partial result. The CoroutineHandle for the update reports the failure, and DoUpdateIfNeeded tries again once the update interval has passed.
- When a coroutine's finished or failed callback throws, other coroutines keep running, the callback is no longer called again every tick, and coroutines waiting for that coroutine resume. The exception is logged as an error. RunImmediatelyToCompletion and RunCoroutineImmediatelyToCompletion no longer throw it, but include it in 'exceptions'.
- Cancelling a MultiTickCachedValue's update before it has started running no longer keeps the value from ever being updated again.
- When a coroutine's resume condition throws, such as the function given to ResumeWhenTrue, or a coroutine yields null, only that coroutine fails, and other coroutines keep running. Before, the condition was checked again every tick and coroutines from any mod could stop running. The failure is reported like any other exception in a coroutine: through its CoroutineHandle, its failed callback and the 'exceptions' of RunImmediatelyToCompletion and RunCoroutineImmediatelyToCompletion.
- A CachedValue, CachedValues or MultiTickCachedValue that a mod keeps when the player starts or loads another game, such as in a static field, no longer treats the previous game's value as up to date. A MultiTickCachedValue also no longer stops updating when the previous game was left in the middle of an update.
- Cancelling a coroutine that requested a MultiTickCachedValue update no longer cancels the update, so other coroutines waiting for the same update get the new value. Cancelling the update's own CoroutineHandle still cancels it for everyone.
- When a coroutine's 'finally' block throws while the coroutine is being cancelled, the coroutine, the one that started it and any others being cancelled with it are still cancelled. The exception is logged as an error, and CoroutineHandle.Cancel no longer throws it. When RunImmediatelyToCompletion or RunCoroutineImmediatelyToCompletion gives up on coroutines that never complete, such exceptions are included in 'exceptions'.
- When the player goes to the main menu or loads another save, the coroutines of the game being left are cancelled, so their 'finally' blocks run and their CoroutineHandles complete. Before, they were abandoned, which could leave a mod's static state stuck in the next game. A coroutine started while the game is being left never runs, and its CoroutineHandle is already cancelled.
- When a coroutine is cancelled while it is running, such as by itself or by code it calls, its 'finally' blocks and 'using' disposals now always run, once it yields or ends. Its finished and failed callbacks are no longer called, and coroutines it starts after being cancelled never run. If it throws after being cancelled, the exception is logged as an error and included in the 'exceptions' of RunImmediatelyToCompletion and RunCoroutineImmediatelyToCompletion, but CoroutineHandle.Exception is not set.

## [0.29.0] - 2026-11-25

### Added

- On RimWorld 1.6 and earlier, mods depending on ilyvion's Laboratory can use RimWorld 1.7's [InjectedField] attribute (Waylith.Injection.InjectedFieldAttribute), so the same injected field declarations compile and work on every RimWorld version. On 1.7 the game adds real fields; on earlier versions ilyvion's Laboratory keeps the values in a ConditionalWeakTable, and a Default or Initializer value is set the first time a field is read on an instance, not when the instance is created. The accessors need a body that throws instead of being declared extern, and fields can only be added to non-generic classes.

## [0.28.0] - 2026-10-31

### Added

- The CodeInstruction extensions LocalVariableIndex, LoadsLocal, LoadSameLocal and StoreSameLocal let a transpiler work out which local variable a matched ldloc, ldloca or stloc uses, and load or store that same local, instead of hard-coding a local's index that changes when the patched method is compiled differently.

## [0.27.0] - 2026-10-30

### Added

- TranspilerUtility, with helpers for Harmony transpilers: InjectCallBeforeReturn inserts a method call before the last matching instruction ahead of a method's return (throwing InjectCallBeforeReturnException when the IL doesn't match), and WidenShortBranches turns short branch instructions into long ones so inserted instructions can't push a branch out of range.
- IlyvionMod.PatchAll applies every Harmony patch in the mod's own assembly, using the mod's package id as the Harmony id unless another is given, and IlyvionMod.LoadSettingsWhenFinished loads the mod's settings once the game has finished its current loading step, so they aren't first read in the middle of loading a save.
- TranspilerUtility.PatchOrOriginal runs a transpiler body on a CodeMatcher and, when the IL doesn't match what it expects, logs a standard 'Could not patch ..., IL does not match expectations: ...' error and returns the original instructions unchanged. The CodeMatcher extensions ExpectForward and ExpectBackwards search for an instruction and report a mismatch when none is found; a transpiler can also throw TranspilerMismatchException for its own checks.
- The CodeInstruction extensions CallsConstructor and CallsConstructorOf tell whether an instruction invokes a given constructor, or any constructor of a given type, through newobj or call, for matching constructor calls in transpilers.
- WeakTable, a ConditionalWeakTable (keys held weakly, entries dropped when their key is garbage collected) with AddOrUpdate, Clear and enumeration on every RimWorld version, including 1.5 and earlier, where ConditionalWeakTable lacks them.
- HttpListenerExtensions, helpers for mods that serve web pages from an HttpListener: WriteBytes writes a response body with its length, WriteFile also sets the content type from the file's extension, and PathParts splits a request URL's path into its segments.
- NumericField, a number edited through a text field that keeps the field's text in step with the number: when the number changes elsewhere, such as when settings are loaded, the field shows the new number. It can be drawn on its own, with a label, or in a Listing_Standard, can focus itself the first time it's drawn, and its Value can be passed straight to Scribe_Values.Look.
- HarmonyTargetUtility, for patches that target a method by name: FindMethods finds the methods on a type and on every type nested in it, including compiler-generated ones such as those holding lambdas and local functions, and ExpectSingle, returned from a patch's Prepare method, skips the patch and logs an error naming the candidates unless exactly one method was found.
- TranspilerUtility.IteratorThisField finds the field in which an instance iterator method's compiler-generated iterator keeps 'this', so a transpiler on the iterator's MoveNext can reach the object the iterator belongs to.
- IlyvionWidgets.LabelOutline draws a label with a 1px outline in a second colour, so it stays legible over a busy background such as a progress bar. It draws the label nine times, so use it sparingly.
- ThingGizmoSlider, a Gizmo_Slider for gizmos that are created anew every frame to control one Thing (available from RimWorld 1.5). Its hash code stays the same from frame to frame, so the gizmo's tooltip shows up when hovered.
- ScribeFileUtility, with Save and Load for writing data to and reading it from a file of your own with Scribe, outside the game's own save and load flow. Save writes the meta header and always finalizes the file, even if saving throws; Load skips the header's checks and stops Scribe if reading throws.

## [0.26.0] - 2026-10-20

### Added

- On RimWorld 1.6 and earlier, mods depending on ilyvion's Laboratory can use the generic overloads of Enum.GetValues, GetNames, GetName, IsDefined and Parse, so the same enum lookups compile on every RimWorld version.
- ActivatorUtility.CreateInstance creates an instance of a type cast to the requested type, and throws instead of returning null, so callers don't need their own null checks.

### Fixed

- On RimWorld 1.5 and earlier, code analysis (CA1062) now recognizes ArgumentNullException.ThrowIfNull as a null check in mods depending on ilyvion's Laboratory.

## [0.25.1] - 2026-10-14

### Fixed

- The release package now includes the 1.7 folder; version 0.25.0 was published without it, so it did not load the 1.7-specific assembly.

## [0.25.0] - 2026-10-14

### Added

- CachedValue has a new constructor taking an 'updated' argument, so the initial value can be declared fresh (a real value) or stale (a placeholder to be replaced on first use).
- Support for RimWorld 1.7.
- On RimWorld 1.6 and earlier, mods depending on ilyvion's Laboratory can use ArgumentNullException.ThrowIfNull and the ArgumentOutOfRangeException.ThrowIf\* helpers (ThrowIfNegative, ThrowIfZero, ThrowIfGreaterThan, etc.), so the same argument checks compile on every RimWorld version.
- On RimWorld 1.6 and earlier, mods depending on ilyvion's Laboratory can declare locks as Lock (System.Threading.Lock on 1.7), so the same lock fields and lock statements compile on every RimWorld version.
- On RimWorld 1.6 and earlier, mods depending on ilyvion's Laboratory can append an interpolated string to a StringBuilder with a format provider (StringBuilder.Append(IFormatProvider, $'...') and StringBuilder.AppendLine(IFormatProvider, $'...')), so the same culture-aware appends compile on every RimWorld version.
- On RimWorld 1.6 and earlier, mods depending on ilyvion's Laboratory can use Regex.Count, SHA256.HashData and Convert.ToHexString, so the same match counting, hashing and hex encoding compile on every RimWorld version.

### Changed

- The CachedValue constructor that takes only an initial value is now marked obsolete; it treats the initial value as fresh.

### Fixed

- A CachedValue created with an initial value now treats that value as fresh, instead of considering it stale until the first Update().

## [0.24.0] - 2026-09-13

### Added

- Added Widgets_TextField, a text field that loses focus when the player clicks outside of it instead of staying focused (and capturing keyboard input) until something else is clicked, matching vanilla's search-box behavior.

## [0.23.0] - 2026-08-05

### Added

- Added IlyvionDebugLogCategories, letting mods enable/disable specific debug log categories (such as coroutine scheduling diagnostics) at runtime for easier troubleshooting.
- Added LruCache, a reusable bounded cache that evicts only its least-recently-used entry once full, for mods that want the same eviction behaviour used internally for text-measurement caching.
- VersionCheckDefs (the outdated-version warning popup) can now target any installed mod, not just ilyvion's Laboratory itself, so mods can warn players when one of their own dependencies is out of date. This also lets a version requirement be as precise as a build/revision number, not just major.minor. Requires RimWorld 1.4 or newer to check a mod other than ilyvion's Laboratory; on 1.3 only ilyvion's Laboratory itself can still be checked.
- Added a main-menu update notification widget: any mod depending on ilyvion's Laboratory can define an UpdateDef to announce its own updates to players, either by authoring the content directly on the def or by pointing it at an existing Keep-a-Changelog-formatted CHANGELOG.md file to generate entries from. Includes settings to disable the popup, show all past updates again, or unmark everything as seen.
- Mods using both ilyvion's Laboratory and Tabula Rasa get a combined update popup instead of two competing ones; Tabula Rasa's own popup is disabled and its update defs (including its legacy plain-text content field) are folded into ilyvion's Laboratory's.

### Changed

- MultiTickCachedValue.DoUpdateIfNeeded(bool force) is now obsolete and will become private in a future version; use the new parameterless DoUpdateIfNeeded() or ForceUpdate() instead, which no longer break compile-time null-checking for calling code.

### Fixed

- The internal cache used to measure whether text fits a given width no longer wipes itself entirely once it fills up.
- The internal cache used to measure whether text fits a given width no longer confuses measurements between different custom fonts sharing the same base font size, which could make text using a custom font wrap or truncate incorrectly.
- Saving/loading an Either using the Reference, LocalTargetInfo, TargetInfo, GlobalTargetInfo, or BodyPart modes no longer silently loses the loaded value.
- Saving/loading an Either holding a null BodyPart value no longer crashes on load.
- CachedValues.Update() on a key that hadn't been added yet no longer stores a value that's immediately considered stale.
- Graph axis labels no longer crash when a plotted value is large enough to run past the k/M/G unit suffixes.
- Graph axis rounding now respects the requested precision for smaller values instead of always rounding to the nearest 10.
- Graphs drawn without target lines and without target data no longer crash.
- Clicking or right-clicking a graph legend entry now shows/hides the correct series when a hidden series is present.
- Graphs with only a single data point no longer misbehave when hovered.
- Graph series with a per-series unit label now use it in mouse-over tooltips instead of always falling back to the graph's Y-axis unit.
- Mousing over a graph whose series have unevenly-sized target lines no longer occasionally shows values or tooltips from the wrong series.
- GUIScope.Multiple() no longer permanently corrupts the game's shared font style when combining a font size change with a game font change.
- GUIScope.ScrollView() no longer ends the scroll view twice if disposed more than once.
- Saving/loading a CircularBuffer now correctly uses the requested look mode for its elements instead of always guessing based on the element type, and CircularBuffers of references (e.g. things) now load correctly instead of always coming back empty.
- Loading a CircularBuffer from a corrupted save (zero capacity or a missing values list) no longer crashes; it now recovers with an empty buffer instead.
- A coroutine forced to run to completion immediately no longer freezes the game forever if it starts a child coroutine or waits on a condition that can't be resolved right away; it now gives up and logs an error instead.
- A misbehaving custom parent-name handler used by a def's inheritance (ParentName starting with '::') no longer crashes def-loading entirely; the error is now logged and only that def fails to resolve.
- The mod XML data used to resolve custom ParentName inheritance is now released when a mod list is reloaded, instead of accumulating in memory for the rest of the session.
- A custom ParentName referencing a type that doesn't exist now logs a clear error instead of crashing with an undiagnostic exception.
- Text-fits-width measurements are no longer cached across different text sizes (e.g. tiny vs medium font), which could previously show stale results using the wrong font's measurement.
- CircularBuffer no longer silently returns the wrong element when accessed with a negative index; it now throws, matching how it already behaved for out-of-range positive indexes.
- A coroutine waiting a negative number of ticks no longer gets stuck forever; it now resumes right away, same as waiting zero ticks.
- Starting a coroutine while no game is loaded now fails with a clear error instead of an undiagnostic crash.
- VersionCheck.IsAtLeastVersion(version) now correctly returns true when the mod's version exactly matches the required version, instead of only when it's strictly newer.
- Dumping a null value via Dump() in dev mode now logs 'DUMP: <null>' instead of just 'DUMP: '.
- ArrayPool.RentWithSelfReturn() rentals no longer risk returning the same pooled array to the pool twice when the rental is copied, which could previously let two unrelated rentals end up sharing the same array.
- IlyvionMod.LogException() now prefixes logged messages with the mod's name, like the other logging methods, instead of leaving it off.
- Two loaded mods requiring an update to a newer version of ilyvion's Laboratory no longer crashes the version-check dialog when both mods share the same name; a warning is logged and the higher required version is kept instead.
- Two mods registering a custom back-compatibility type replacement for the same base type or class name no longer crashes the game with an undiagnostic exception; a warning is logged and the later registration takes precedence instead.
- Two mods registering a custom font under the same key no longer crashes the game with an undiagnostic exception; a warning is logged and the later registration takes precedence instead.
- A PatchOperationFindModById patch missing its 'mods' list no longer crashes def-loading; it's now treated as not matching any mod instead.

## [0.22.0] - 2026-07-31

### Added

- Either<TLeft, TRight>, an unbiased sum type for holding one of two possible values, with a full functional API (Map, Bind, Match, Reduce, TryGet, Deconstruct, equality, Scribe support, and more).

## [0.21.0] - 2026-07-27

### Added

- GUIScope.FontStyle for scoped font style changes.

## [0.20.0] - 2025-09-12

### Added

- LogDevMessage and LogDebug with lambda only that are only called when dev mode is enabled which is useful to avoid doing potentially expensive calculations for the sake of logging when it's not.

## [0.19.0] - 2025-08-29

### Added

- ValueRef fields on Boxed and AnyBoxed type for ref-based access.

## [0.18.0] - 2025-08-27

### Added

- Log\*Once utility logging methods on IlyvionMod that takes a ref bool to only log something once.

## [0.17.0] - 2025-08-19

### Added

- ConditionalWeakTable class that has the same API as 1.6 for use with older RimWorld versions.

## [0.16.0] - 2025-07-30

### Added

- CodeInstructionsExtensions.CallMatches for use with transpilers so you can do things like `i.CallMatches(m => m.Name == "SortBy")`.
- Custom ParentName Handler support, so you can set a Def's ParentName to `::<full path to type that implements ilyvion.Laboratory.ParentNameHandlers.ICustomParentNameHandler>:<the data to pass to the handler's GetBestParentFor's parentNameData parameter>`.
- Custom ParentName Handler that lets you select a parent using XPath; an example of use is `<ThingDef ParentName="::ilyvion.Laboratory.ParentNameHandlers.XPathParent:[defName='GrowthVat']">` which will select the match of `/Def/ThingDef[defName='GrowthVat']`. (This feature isn't well tested and might not yet be ready for production use; use with caution for anything but simple testing.)

## [0.15.2] 2025-07-20

### Changed

- Harmonize the category name used across the mod.

## [0.15.1] 2025-07-02

### Fixed

- Lock Harmony to correct versions for 1.3 and 1.4 and then fix code to be compatible.

## [0.15.0] 2025-06-28

### Added

- Rimworld 1.6 support.

## [0.14.0] 2024-09-12

### Added

- Import some enumerable utilities from https://github.com/LogosBible/Logos.Utility (mainly for the LazyOrderBy methods)

## [0.13.0] 2024-09-07

### Added

- Multi-tick version of the CacheValue class for caching values that take multiple ticks to calculate.

## [0.12.0] 2024-09-04

### Changed

- Multi-tick coroutines now immediately start coroutines that are added while coroutines are already being executed. This prevents an issue where a lot of calls to nested coroutines would postpone the execution of each coroutine by a tick, which unnecessarily paused coroutine execution when it wasn't necessary. If you need to pause execution immediately when a coroutine starts for some reason, you can immediately yield with e.g. ResumeImmediately.Singleton and it won't run proper until the next tick.

## [0.11.0] 2024-08-23

### Added

- Provide DrawIfUIHelpers to automate functionality. Now consumers only have to provide a closure that will get called at the right time, but also won't be called when the mod isn't compiled without the DEBUG symbol, so it becomes effectively free to pepper your code with it where you need it.

## [0.10.0] 2024-08-22

### Added

- Improved tab/tabrecords.
- Util type DoOnDispose.

## [0.9.0] 2024-08-21

### Added

- It is now possible to cancel multi-tick coroutines in the middle of execution.

### Fixed

- Only register required version request when mismatch

## [0.8.0] 2024-08-20

### Changed

- Change the version check mechanism from using a method call to using a VersionCheckDef declared in a Defs XML file. The failing assembly won't even get to load to call VersionCheck.ShowRequiresAtLeastVersionMessageFor if we need it, making it useless, and this also makes it so that mods that only need XML features can still specify a version requirement without having to add a whole assembly jus for that.

## [0.7.0] 2024-08-20

### Added

- PatchOperationFindModById. Does what it says. Alternative to vanilla's PatchOperationFindMod but relies on mod id rather than on mod name, which, at least in theory, is more stable/less likely to change.

## [0.6.0] 2024-08-18

### Added

- MultiTickCoroutineManager: a GameComponent that orchestrates the registration and execution of, as the name suggests, multi-tick coroutines, i.e. tasks that span multiple ticks. Heavily modeled (as a concept, all code original) after the Unity Coroutine type. Makes use of the fact that C# allows you to write IEnumerables using yield (return|break) keywords, allowing natural 'break points' in a task. Created mainly to alleviate per-tick strain in the Colony Manager Redux, but I can see myself making use of this in many other situations going forward where you have too much work to perform for a single tick to handle well.

## [0.5.0] 2024-08-15

### Added

- Version check mechanism. Something to make me more comfortable with releasing mods that depend on this mod; even if something goes wrong, at least the user will get an explanation.
- Import Widgets_Labels class' methods from Colony Manager Redux.
- Import CacheValue(s) classes from Colony Manager Redux.
- Utility methods/types for dealing with arrays and ArrayPools.
- CustomBackCompatibility utility class for doing custom type replacements on game load.
- EnumerableExtensions.MinAndMax for calculating both the min and the max value of an IEnumerable in a single pass.

## [0.4.0] 2024-08-10

### Added

- Extension for muting a color.
- Extension for inline dumping the value of any value during debugging.
- Scriber method for CircularBuffers.

## [0.3.0] 2024-08-04

### Added

- GraphRenderer for rendering graphs.
- GUIScope.Multiple, which serves as a drop-in for Verse.TextBlock, but keep the same API across all three supported RW versions.
- IlyvionDebugActionAttribute that works like the DebugActionAttribute, but has the same API across all three supported RW versions.
- A circular buffer.
- LogDebug method added to IlyvionMod; only logs when the DEBUG symbol is present.
- Various useful extension methods.

## [0.2.0] 2024-08-01

### Added

- Debug action for hot reloading language files.
- Add a "draw UI helpers" debug setting. Does nothing on its own, but is used by dependents to decide whether or not to draw extra UI bits for debugging purposes.
- Import Bradson's GUIScope utility class with adaptions to better fit my needs.

### Changed

- Make it so that the CustomFontManager only patches the font system if it's been enabled. This way it won't affect performance if it goes unused.

### Fixed

- The name ilyvion was misspelled in several places and file paths as 'ilvyion'.

## [0.1.0] 2024-07-25

### Added

- First implementation of the library.

[Unreleased]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.40.0...HEAD
[0.40.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.39.0..v0.40.0
[0.39.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.38.0..v0.39.0
[0.38.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.37.0..v0.38.0
[0.37.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.36.0..v0.37.0
[0.36.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.35.0..v0.36.0
[0.35.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.34.0..v0.35.0
[0.34.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.33.0..v0.34.0
[0.33.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.32.0..v0.33.0
[0.32.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.31.1..v0.32.0
[0.31.1]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.31.0..v0.31.1
[0.31.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.30.1..v0.31.0
[0.30.1]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.30.0..v0.30.1
[0.30.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.29.0..v0.30.0
[0.29.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.28.0..v0.29.0
[0.28.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.27.0..v0.28.0
[0.27.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.26.0..v0.27.0
[0.26.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.25.1..v0.26.0
[0.25.1]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.25.0..v0.25.1
[0.25.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.24.0..v0.25.0
[0.24.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.23.0..v0.24.0
[0.23.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.22.0..v0.23.0
[0.22.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.21.0..v0.22.0
[0.21.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.20.0..v0.21.0
[0.20.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.19.0..v0.20.0
[0.19.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.18.0..v0.19.0
[0.18.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.17.0..v0.18.0
[0.17.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.16.0..v0.17.0
[0.16.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.15.2..v0.16.0
[0.15.2]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.15.1...v0.15.2
[0.15.1]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.15.0...v0.15.1
[0.15.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.14.0...v0.15.0
[0.14.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.13.0...v0.14.0
[0.13.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.12.0...v0.13.0
[0.12.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.11.0...v0.12.0
[0.11.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.10.0...v0.11.0
[0.10.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.9.0...v0.10.0
[0.9.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.8.0...v0.9.0
[0.8.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.7.0...v0.8.0
[0.7.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.6.0...v0.7.0
[0.6.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.5.0...v0.6.0
[0.5.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.4.0...v0.5.0
[0.4.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/ilyvion/ilyvion-laboratory/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/ilyvion/ilyvion-laboratory/releases/tag/v0.1.0
