# Running MelonLoader mods on Kiln

Mods and plugins that were built for MelonLoader load on Kiln without being rebuilt. Drop them
into `Mods` and `Plugins` as before; their settings stay in `UserData/MelonPreferences.cfg`.

This page says how that works, what is covered, what is deliberately not, and where behaviour
differs from MelonLoader. For Kiln's own API see [writing-mods.md](writing-mods.md).

## How it works

Kiln ships an assembly that is *named* `MelonLoader` (`Kiln/net35/Extensions/MelonLoader.dll` for
Mono games, `Kiln/net6/Extensions/MelonLoader.dll` for Il2Cpp games). It is not MelonLoader. It
declares the same public types, with the same names and signatures, so that a mod's compiled
references bind to it, and it implements them on top of Kiln: `MelonLogger` writes to Kiln's log,
`MelonPreferences` categories are Kiln settings groups, `MelonEvents` are raised from Kiln's
signals, and every melon runs as an ordinary Kiln addon.

The assembly is a Kiln extension (`[assembly: KilnComponent]`). Kiln attaches it before the Plugins
folder is scanned, and it registers an addon format. From then on, whenever Kiln's addon loader
meets an assembly carrying `[MelonInfo]`, the format describes the melon to Kiln (name, version,
author, priority, colours, requirements) and supplies a small Kiln addon that forwards Kiln's
moments to the melon's callbacks. Kiln then treats it like any other addon: it appears in the same
start-up list, in `AddonRegistry`, and in load ordering next to native Kiln addons.

The source is `src/Kiln.MelonCompat`. Removing the two `MelonLoader.dll` files (and the
`Newtonsoft.Json.dll` beside them, which is there because many mods expect the loader to provide
Json.NET) removes the feature; nothing else in Kiln depends on it.

## Which MelonLoader it claims to be

The layer reproduces the API of **MelonLoader 0.7.4**, and says so:

- its assembly version is `0.7.4.0`;
- `MelonLoader.Properties.BuildInfo.Version` is `"0.7.4"` and `VersionNumber` the matching
  `SemVersion`, because mods read these to decide which MelonLoader features they may use;
- `BuildInfo.Name` is still `"MelonLoader"`, because mods compare against it. `Author`, `Company`
  and `Description` describe what the assembly really is (Kiln's compatibility layer);
- `[VerifyLoaderVersion]` is checked against 0.7.4. A mod asking for a newer MelonLoader, or for
  another exact version, is skipped with a message saying so;
- `[VerifyLoaderBuild]` pins a mod to the hash of one MelonLoader build. Kiln can never be that
  build, so such a mod is always skipped. (`MelonUtils.HashCode` is the hash of the layer's own file.)

Kiln's own version is `Kiln.KilnInfo.Version`, and also the part after `+kiln.` in the layer's
informational version.

## What is covered

| Area | Types |
|---|---|
| Mod and plugin classes | `MelonBase`, `MelonMod`, `MelonPlugin`, `MelonTypeBase<T>`, `Melon<T>`, `MelonAssembly`, `RottenMelon`, `ResolvedMelons`, `MelonHandler` |
| Attributes | `MelonInfo`, `MelonGame`, `MelonGameVersion`, `MelonProcess`, `MelonPlatform`, `MelonPlatformDomain`, `MelonID`, `MelonColor`, `MelonAuthorColor`, `MelonPriority`, `MelonAdditionalCredits`, `MelonOptionalDependencies`, `MelonAdditionalDependencies`, `MelonIncompatibleAssemblies`, `VerifyLoaderVersion`, `VerifyLoaderBuild`, `HarmonyDontPatchAll`, `PatchShield`, `RegisterTypeInIl2Cpp`, `RegisterTypeInIl2CppWithInterfaces` |
| Logging | `MelonLogger` and `MelonLogger.Instance` with every colour overload (`ColorARGB`, `ConsoleColor`), `MelonDebug`, `Logging.ColorARGB`, `Pastel.ConsoleExtensions` |
| Settings | `MelonPreferences`, `MelonPreferences_Category`, `MelonPreferences_Entry` and `<T>`, `Preferences.MelonPreferences_ReflectiveCategory`, `Preferences.ValueValidator`, `ValueRange<T>`, `IValueRange`, `TomlMapper`, `IniFile` |
| Events and coroutines | `MelonEvents`, `MelonEvent` and its generic forms, `MelonEventBase<T>`, `MelonCoroutines` |
| Environment | `Utils.MelonEnvironment`, `MelonUtils`, `MelonLaunchOptions`, `LoaderConfig`, `InternalUtils.UnityInformationHandler`, `Properties.BuildInfo`, `Utils.SteamManifestReader`, `InternalUtils.UnityMagicMethods` |
| Native code | `NativeUtils.NativeHook<T>`, `NativeLibrary`, `NativeLibrary<T>`, `NativeUtils.CppUtils`, the pre-0.6 `MelonUtils.NativeHookAttach` / `NativeHookDetach` |
| Il2Cpp | `InteropSupport` (on Il2Cpp games; it throws on Mono games, as in MelonLoader) |
| Assembly resolution | `Resolver.MelonAssemblyResolver`, `Resolver.AssemblyResolveInfo` |
| Small helpers | the `Lemon*` types (`LemonAction`, `LemonFunc`, `LemonTuple`, `LemonEnumerator`, `LemonArraySegment`, the hash classes), `Assertions.LemonAssert`, `EnumExtensions` |
| Shared libraries | `Semver.SemVersion` is forwarded to Kiln.dll, so both APIs use one type. The Harmony, Mono.Cecil, MonoMod and Tomlet types that MelonLoader.dll forwards (for mods built when those were merged into it) are forwarded to the copies Kiln ships. |

The exact comparison against the real MelonLoader.dll is in [API coverage](#api-coverage) below.

## When a melon's callbacks run

| Kiln moment | Melon callbacks |
|---|---|
| The addon is loaded (`OnLoad`) | `OnEarlyInitializeMelon`; for mods also `OnPreSupportModule`, which MelonLoader likewise calls at registration |
| `KilnEvents.PreInitialise` (plugins) | `OnPreInitialization` |
| `KilnEvents.GameStarting` (plugins) | `OnApplicationEarlyStart` |
| `KilnEvents.ModsLoading` (plugins) | `OnPreModsLoaded`, then the obsolete `OnApplicationStart` |
| `KilnEvents.EngineConnecting` (plugins) | `OnPreSupportModule` |
| Automatic patching | every `[HarmonyPatch]` class in the assembly, unless `[HarmonyDontPatchAll]` |
| The addon is ready (`OnReady`) | plugins: `OnApplicationStarted`; mods: the obsolete `OnApplicationStart`; then `OnInitializeMelon` |
| `KilnEvents.FirstFrame` | the obsolete `OnApplicationLateStart`, then `OnLateInitializeMelon` |
| `OnUpdate`, `OnFixedUpdate`, `OnLateUpdate`, `OnGui` | `OnUpdate`, `OnFixedUpdate`, `OnLateUpdate`, `OnGUI` |
| Scene loaded, ready, unloaded (mods) | `OnSceneWasLoaded`, `OnSceneWasInitialized`, `OnSceneWasUnloaded` (and the obsolete `OnLevelWas...` pair) |
| Settings saved, loaded | both overloads of `OnPreferencesSaved`, `OnPreferencesLoaded` (and the obsolete `OnModSettingsApplied`) |
| `KilnEvents.Quitting` | `OnApplicationQuit` |
| `OnQuit`, or the addon is unloaded | `OnDeinitializeMelon`, once, then the `OnUnregister` events |

Two of these have no exact counterpart among Kiln's addon methods. Kiln addons have no "first
frame" and no "quit requested" method, so each melon's adapter subscribes to the
`KilnEvents.FirstFrame` and `KilnEvents.Quitting` signals itself, at the melon's priority. A melon
loaded after the first frame gets `OnLateInitializeMelon` straight after `OnInitializeMelon`, as
in MelonLoader.

Handlers that a mod subscribes by hand on `MelonEvents` (or `MelonPreferences.OnPreferencesSaved`
and so on) are raised from the matching Kiln signal.

## Requirements

Kiln checks requirements itself; the layer only translates them.

| Declared with | Becomes |
|---|---|
| `[MelonGame]` | Kiln's game requirement. A melon for another game is skipped with a message naming both games. |
| `[MelonProcess]`, `[MelonGameVersion]` | Kiln's process and game-version requirements |
| `[MelonPlatformDomain]` | Kiln's scripting-backend requirement (Mono or Il2Cpp) |
| `[MelonPlatform]` | Kiln's operating-system requirement. A list that excludes the game's bitness, or names only platforms Kiln does not run on, is refused by the layer. |
| `[MelonIncompatibleAssemblies]` | Kiln's conflicts |
| `[MelonPriority]`, `[MelonColor]`, `[MelonAuthorColor]`, `[MelonID]` | the addon's priority, log colours and id |
| Referenced assemblies, `[MelonAdditionalDependencies]`, `[MelonOptionalDependencies]` | load ordering only: the melon loads after those that are present |
| `[VerifyLoaderVersion]`, `[VerifyLoaderBuild]` | checked by the layer, see above |

## Settings

A category made with `MelonPreferences.CreateCategory` *is* a Kiln settings group with the same
identifier, stored in `UserData/MelonPreferences.cfg` rather than in Kiln's own settings file. The
file keeps the form MelonLoader gives it, so a game can go back and forth between the two loaders:

```toml
[SampleMod]
# How many things to spawn.
SpawnCount = 12
Greeting = "hello"
"Key With Spaces" = 7
```

Each entry is a Kiln setting, so a change made through either API is seen by the other, validators
(`ValueRange<T>` and custom `ValueValidator`s) are applied by Kiln, and edits made to the file
while the game runs are picked up the way Kiln picks up any settings file. `SetFilePath` moves a
category to a file of its own. Reflective categories (`CreateCategory<T>`) are written into the same
files.

## Behavioural differences

Things a mod author could notice:

- **Log format and colours.** Lines are written by Kiln's logger, in Kiln's format, to Kiln's log
  file. A melon without `[MelonColor]` gets Kiln's default colours. The `MelonLogger` callback
  events (`MsgDrawingCallbackHandler`, `WarningCallbackHandler`, `ErrorCallbackHandler`) fire for
  every line Kiln logs, including Kiln's own and native addons'.
- **Log tags.** A melon's lines are tagged with its name as written (`[Sample Mod]`). MelonLoader
  replaces spaces with underscores (`[Sample_Mod]`) and puts a `[MelonID]` in front of the name.
  A `MelonLogger.Instance` a mod constructs itself still has its spaces replaced, as before.
- **Which mod a static log call belongs to** is decided from the calling assembly. A call made
  through a helper library is tagged with nothing rather than with a guess from the call stack.
- **Order of hand-subscribed event handlers.** MelonLoader keeps a melon's virtual callbacks and
  hand-subscribed `MelonEvents` handlers in one list sorted by priority. Here the virtual callbacks
  take part in Kiln's ordering at the melon's priority, while all hand-subscribed handlers of one
  event run together (sorted among themselves by the priority given to `Subscribe`) at Kiln
  priority 0.
- **A melon is unloaded on its own.** `MelonBase.Unregister` and `MelonAssembly.UnregisterMelons`
  unload the melons through Kiln, which always logs it; the `silent` argument has no effect.
- **Unknown game.** When Kiln could not identify the game, `[MelonGame]` lists are not enforced
  (MelonLoader behaves the same way).
- **Missing dependencies are not fatal.** As in MelonLoader, a melon whose
  `[MelonAdditionalDependencies]` are absent is still loaded.
- **Settings.** `MelonPreferences_Entry.Comment` (the inline comment after a value) is kept in
  memory but not written; the `Description` is written as the comment above the value.
  `MelonPreferences_Category.IsInlined` is remembered but categories are always written as
  `[Section]` tables. An entry's `EditedValue` becomes its value when settings are saved through
  the MelonPreferences API and at shutdown. The pre-0.3 `modprefs.ini` is not imported.
- **Coroutines before the engine is up.** `MelonCoroutines.Start` queues the coroutine and starts
  it once the engine is connected; MelonLoader throws at that point.
- **Assembly resolution.** `MelonAssemblyResolver`'s search directories, events and
  `AssemblyResolveInfo` are consulted by Kiln's resolver *after* assemblies that are already
  loaded, so an `Override` chooses which file is loaded for a name but cannot replace a copy that
  is already in the process.
- **`PatchShield`** is enforced for everything patched through the Harmony and MonoMod that Kiln
  ships, Kiln addons included.
- **Il2Cpp type registration** (`[RegisterTypeInIl2Cpp]`, `InteropSupport.RegisterTypeInIl2CppDomain`)
  goes through Kiln's interop layer, which reports successes in its debug log only; the
  `logSuccess` arguments have no effect.
- **`NativeLibrary.dlopen` / `dlsym`** (protected, for subclasses) are ordinary methods here, not
  P/Invokes; the `flags` argument is ignored.
- **`IniFile`** is a managed reader and writer following the Windows profile-file rules, so it
  works on every operating system. MelonLoader's calls the Windows API and only works there.
- **`MelonUtils.SetConsoleTitle`** only renames a console window that Kiln opened itself, and not
  when the user asked for the title to be left alone.
- **`MelonLaunchOptions.InternalArguments`** holds the arguments addressed to Kiln (`--kiln.*`),
  since those are the loader's arguments here; everything else is in `ExternalArguments` as before.
- **`MelonEnvironment`** points at Kiln's folders: `MelonLoaderDirectory` is the `Kiln` folder,
  `MelonLoaderLogsDirectory` is Kiln's log folder, and so on. Mods that build paths from these
  keep working; mods that hard-code `"MelonLoader/..."` do not find anything there.

Members that exist so that references resolve, and do nothing or only part of what they do in
MelonLoader:

| Member | Under Kiln |
|---|---|
| `MelonFolderHandler` (all members) | Does nothing. Kiln scans the folders itself. |
| `Modules.MelonModule` | Never discovered or initialised by Kiln, whose extensions are `IKilnExtension`s. A module constructed by hand has a working name, assembly and logger. |
| `ISupportModule_From`, `ISupportModule_To`, `InteropSupport.Interface` | Declared only. Kiln's engine modules use Kiln's own contract. |
| `MelonCompatibilityLayer` | Empty, as its public surface is in MelonLoader. |
| `MelonHandler.LoadFromFile(path, symbolsPath)` | Loads through Kiln's addon loader; the symbols path is not used. |
| `MelonPreferences.CreateCategory(..., should_save)` | The flag is unused (in MelonLoader as well). |
| `LoaderConfig` | A read-only picture of Kiln's configuration. Options Kiln does not have report what Kiln does: `DisableStartScreen` is true, `Theme` is `Normal`, the sub-folder manifest option is off. |
| `MelonLaunchOptions.Core` / `Console` / `Cpp2IL` / `Il2CppAssemblyGenerator` / `Logger` (obsolete) | Answer from the same picture; load modes are always `NORMAL`. |
| `MelonAdditionalCreditsAttribute` | Readable through `MelonBase.AdditionalCredits`; Kiln does not print credits. |
| `MelonUtils.SetCurrentDomainBaseDirectory` | Changes the current directory; the application base only on Mono. |

## API coverage

The numbers below are produced by `tools/ApiDiff`, which reads the real MelonLoader.dll and the
layer with Mono.Cecil and compares every public and protected type and member: name, signature,
accessibility, static, virtual, abstract and sealed modifiers, constant values, base types and
generic constraints. "Unexplained" must be zero; everything omitted is listed with its reason in
`src/Kiln.MelonCompat/ApiOmissions.txt`, which is where the tables' last columns come from.

To regenerate after changing the layer (shown for the Mono build; the Il2Cpp build is the same
with `net6` and the .NET 6 reference assemblies):

```
dotnet build tools/ApiDiff/ApiDiff.csproj -c Release
dotnet artifacts/tools/ApiDiff/ApiDiff.dll surface \
    --original <MelonLoader 0.7.4>/net35/MelonLoader.dll \
    --shim artifacts/Release/<rid>/Kiln/net35/Extensions/MelonLoader.dll \
    --search-original <.NET Framework 3.5 reference assemblies> --search-original <MelonLoader 0.7.4>/net35 \
    --search-shim <.NET Framework 3.5 reference assemblies> --search-shim artifacts/Release/<rid>/Kiln/net35 \
    --omissions src/Kiln.MelonCompat/ApiOmissions.txt \
    --label net35 --update docs/melonloader-compat.md
```

### Mono build (.NET Framework 3.5)

<!-- apidiff:net35 -->
| | In the original | Matched exactly | Deliberately omitted | Unexplained |
|---|---:|---:|---:|---:|
| Types | 863 | 645 | 218 | 0 |
| Members | 10234 | 8152 | 2082 | 0 |

Of the original's surface, 508 types and 6621 members are library types that MelonLoader.dll forwards to Harmony, Cecil, MonoMod and Tomlet. The layer forwards the same names to the copies Kiln ships, and they are compared member by member like everything else.

| Omitted (pattern) | Types | Members | Why |
|---|---:|---:|---|
| `MelonLoader.ICSharpCode.*` | 116 | 1507 | Vendored SharpZipLib under MelonLoader's namespace. A private copy of a library, not loader API; mods that need zip support should ship their own. |
| `MelonLoader.TinyJSON.*` | 20 | 114 | Vendored TinyJSON under MelonLoader's namespace. Json.NET ships beside the layer for mods that need JSON. |
| `Harmony.*` | 38 | 171 | Source-compatibility shims for Harmony 1 (the old "Harmony" namespace). Mods written for Harmony 2 (HarmonyLib) are unaffected. |
| `MelonLoader.MelonBase::*Harmony.HarmonyInstance` | 0 | 4 | Typed with the Harmony 1 shim above. MelonBase.HarmonyInstance (Harmony 2) is provided. |
| `MelonLoader.bHaptics` | 8 | 70 | bHaptics haptic-suit integration. Out of scope for a mod loader; the vendor's own SDK serves mods that want it. |
| `MelonLoader.MelonModInfoAttribute` | 1 | 11 | Pre-0.3 alias of MelonInfoAttribute. Mods carrying only this attribute are not recognised. |
| `MelonLoader.MelonPluginInfoAttribute` | 1 | 11 | Pre-0.3 alias of MelonInfoAttribute. |
| `MelonLoader.MelonModGameAttribute` | 1 | 5 | Pre-0.3 alias of MelonGameAttribute. |
| `MelonLoader.MelonPluginGameAttribute` | 1 | 5 | Pre-0.3 alias of MelonGameAttribute. |
| `MelonLoader.MelonGameAttribute::*MelonModGameAttribute*` | 0 | 2 | Overload taking the pre-0.3 attribute type. |
| `MelonLoader.MelonGameAttribute::*MelonPluginGameAttribute*` | 0 | 2 | Overload taking the pre-0.3 attribute type. |
| `MelonLoader.MelonMod::*InfoAttribute*` | 0 | 2 | Typed with the pre-0.3 attribute; MelonBase.Info is provided. |
| `MelonLoader.MelonMod::*GameAttributes*` | 0 | 2 | Typed with the pre-0.3 attribute; MelonBase.Games is provided. |
| `MelonLoader.MelonPlugin::*InfoAttribute*` | 0 | 2 | Typed with the pre-0.3 attribute; MelonBase.Info is provided. |
| `MelonLoader.MelonPlugin::*GameAttributes*` | 0 | 2 | Typed with the pre-0.3 attribute; MelonBase.Games is provided. |
| `MelonLoader.MelonPrefs` | 3 | 34 | Pre-0.3 settings API, superseded by MelonPreferences. |
| `MelonLoader.ModPrefs` | 3 | 14 | Pre-0.2 settings API, superseded by MelonPreferences. |
| `MelonLoader.MelonModLogger` | 1 | 1 | Pre-0.3 logging API, superseded by MelonLogger. |
| `MelonLoader.MelonConsole` | 1 | 2 | Pre-0.3 console API; every member is a stub in MelonLoader itself. |
| `MelonLoader.MelonLoaderBase` | 1 | 4 | Pre-0.3 static facade over MelonHandler and MelonUtils. |
| `MelonLoader.Main` | 1 | 5 | Pre-0.3 static facade over the mod lists. |
| `MelonLoader.Imports` | 1 | 9 | Pre-0.3 facade over the native bootstrap. |
| `MelonLoader.BuildInfo` | 1 | 12 | Pre-0.3 location of the loader's name and version; MelonLoader.Properties.BuildInfo is provided. |
| `MelonLoader.MonoInternals.*` | 5 | 20 | Pre-0.6 names for the assembly resolver and Mono runtime bindings; MelonLoader.Resolver is provided. |
| `MelonLoader.InternalUtils.MonoCoreEntrypoint` | 1 | 0 | The entry point MelonLoader's native bootstrap calls. Kiln has its own bootstrap contract. |
| `MelonLoader.Utils.MonoLibrary` | 3 | 14 | Raw bindings to Mono's embedding API for MelonLoader's own start-up. |
| `MelonLoader.NativeUtils.PEParser.*` | 11 | 54 | Windows PE header structures and export lookup used by MelonLoader's own fixes. NativeLibrary.GetExport covers looking up exports of a loaded module. |
| `MelonLoader.Properties.BuildInfo::F:Author*` | 0 | 1 | The constant names the loader's real author, which here is the Kiln project. |
| `MelonLoader.Properties.BuildInfo::F:Company*` | 0 | 1 | The constant holds the original project's community link; here it names Kiln. |
| `MelonLoader.Properties.BuildInfo::F:Description*` | 0 | 1 | The constant describes this assembly: a compatibility layer, not the original loader. |
<!-- /apidiff:net35 -->

### Il2Cpp build (.NET 6)

<!-- apidiff:net6 -->
| | In the original | Matched exactly | Deliberately omitted | Unexplained |
|---|---:|---:|---:|---:|
| Types | 853 | 638 | 215 | 0 |
| Members | 10243 | 8165 | 2078 | 0 |

Of the original's surface, 501 types and 6634 members are library types that MelonLoader.dll forwards to Harmony, Cecil, MonoMod and Tomlet. The layer forwards the same names to the copies Kiln ships, and they are compared member by member like everything else.

| Omitted (pattern) | Types | Members | Why |
|---|---:|---:|---|
| `MelonLoader.ICSharpCode.*` | 116 | 1507 | Vendored SharpZipLib under MelonLoader's namespace. A private copy of a library, not loader API; mods that need zip support should ship their own. |
| `MelonLoader.TinyJSON.*` | 20 | 114 | Vendored TinyJSON under MelonLoader's namespace. Json.NET ships beside the layer for mods that need JSON. |
| `Harmony.*` | 38 | 171 | Source-compatibility shims for Harmony 1 (the old "Harmony" namespace). Mods written for Harmony 2 (HarmonyLib) are unaffected. |
| `MelonLoader.MelonBase::*Harmony.HarmonyInstance` | 0 | 4 | Typed with the Harmony 1 shim above. MelonBase.HarmonyInstance (Harmony 2) is provided. |
| `MelonLoader.bHaptics` | 8 | 70 | bHaptics haptic-suit integration. Out of scope for a mod loader; the vendor's own SDK serves mods that want it. |
| `MelonLoader.MelonModInfoAttribute` | 1 | 11 | Pre-0.3 alias of MelonInfoAttribute. Mods carrying only this attribute are not recognised. |
| `MelonLoader.MelonPluginInfoAttribute` | 1 | 11 | Pre-0.3 alias of MelonInfoAttribute. |
| `MelonLoader.MelonModGameAttribute` | 1 | 5 | Pre-0.3 alias of MelonGameAttribute. |
| `MelonLoader.MelonPluginGameAttribute` | 1 | 5 | Pre-0.3 alias of MelonGameAttribute. |
| `MelonLoader.MelonGameAttribute::*MelonModGameAttribute*` | 0 | 2 | Overload taking the pre-0.3 attribute type. |
| `MelonLoader.MelonGameAttribute::*MelonPluginGameAttribute*` | 0 | 2 | Overload taking the pre-0.3 attribute type. |
| `MelonLoader.MelonMod::*InfoAttribute*` | 0 | 2 | Typed with the pre-0.3 attribute; MelonBase.Info is provided. |
| `MelonLoader.MelonMod::*GameAttributes*` | 0 | 2 | Typed with the pre-0.3 attribute; MelonBase.Games is provided. |
| `MelonLoader.MelonPlugin::*InfoAttribute*` | 0 | 2 | Typed with the pre-0.3 attribute; MelonBase.Info is provided. |
| `MelonLoader.MelonPlugin::*GameAttributes*` | 0 | 2 | Typed with the pre-0.3 attribute; MelonBase.Games is provided. |
| `MelonLoader.MelonPrefs` | 3 | 34 | Pre-0.3 settings API, superseded by MelonPreferences. |
| `MelonLoader.ModPrefs` | 3 | 14 | Pre-0.2 settings API, superseded by MelonPreferences. |
| `MelonLoader.MelonModLogger` | 1 | 1 | Pre-0.3 logging API, superseded by MelonLogger. |
| `MelonLoader.MelonConsole` | 1 | 2 | Pre-0.3 console API; every member is a stub in MelonLoader itself. |
| `MelonLoader.MelonLoaderBase` | 1 | 4 | Pre-0.3 static facade over MelonHandler and MelonUtils. |
| `MelonLoader.Main` | 1 | 5 | Pre-0.3 static facade over the mod lists. |
| `MelonLoader.Imports` | 1 | 9 | Pre-0.3 facade over the native bootstrap. |
| `MelonLoader.BuildInfo` | 1 | 12 | Pre-0.3 location of the loader's name and version; MelonLoader.Properties.BuildInfo is provided. |
| `MelonLoader.MonoInternals.*` | 4 | 19 | Pre-0.6 names for the assembly resolver and Mono runtime bindings; MelonLoader.Resolver is provided. |
| `MelonLoader.CoreClrUtils.*` | 2 | 11 | Native stack walker tied to MelonLoader's bootstrap. Kiln has its own diagnostics. |
| `MelonLoader.NativeUtils.PEParser.*` | 11 | 54 | Windows PE header structures and export lookup used by MelonLoader's own fixes. NativeLibrary.GetExport covers looking up exports of a loaded module. |
| `MelonLoader.Properties.BuildInfo::F:Author*` | 0 | 1 | The constant names the loader's real author, which here is the Kiln project. |
| `MelonLoader.Properties.BuildInfo::F:Company*` | 0 | 1 | The constant holds the original project's community link; here it names Kiln. |
| `MelonLoader.Properties.BuildInfo::F:Description*` | 0 | 1 | The constant describes this assembly: a compatibility layer, not the original loader. |
<!-- /apidiff:net6 -->

The layer also has seven members MelonLoader 0.7.4 does not: `MelonLogger.Msg` and
`MelonLogger.Instance.Msg` overloads, and an `Instance` constructor, taking `System.Drawing.Color`.
MelonLoader 0.6 had them, and mods built against it still call them.

## What old mods will not load

Everything in the omission tables comes down to three cases:

- **Mods built for MelonLoader 0.2 or earlier** that still use `MelonModInfo`, `MelonModGame`,
  `MelonPrefs`, `ModPrefs`, `MelonModLogger` or the `Harmony` (version 1) namespace. MelonLoader
  itself has marked these obsolete-as-error for years, and they cannot be compiled against any
  more. Such a mod fails to load with a missing-type error naming the type.
- **Mods that use the libraries MelonLoader happens to carry** under its own namespace
  (`MelonLoader.ICSharpCode.SharpZipLib`, `MelonLoader.TinyJSON`) or its bHaptics integration.
- **Mods that reach into the loader's own machinery**: `MonoInternals`, `MonoLibrary`,
  `CoreClrUtils.NativeStackWalk`, the `NativeUtils.PEParser` structures.

## Testing

`tests/MelonCompat/run.sh` runs the whole check:

1. It builds the sample melons in `tests/MelonCompat` (`SampleMod`, `SamplePlugin`, `ToolkitMod`,
   `OtherGameMod`) against a **real MelonLoader build**, for .NET Framework 3.5 and .NET 6. They
   never reference Kiln or the layer.
2. **Binary compatibility.** `ApiDiff refs` takes each compiled melon and binds every type
   reference, member reference and override it makes into `MelonLoader.dll` against the layer.
   `LegacyMod`, which uses omitted API, is the control: the check has to fail on it.
3. **Behaviour.** The harness (`tests/MelonCompat/Harness`) creates a throwaway game folder,
   installs the built Kiln folder into it, and plays the two parts that cannot exist without a
   game: the native bootstrap (it tells Kiln where the game folder is and what the game is called)
   and the engine (it produces frames, scene changes and coroutine steps). Everything between is
   real. Kiln finds and attaches the layer from its Extensions folder, loads the plugin from
   `Plugins`, turns away the mod made for another game, loads the mods with
   `AddonLoader.LoadFile`, and the harness checks what the melons experienced: callback order, log
   tags, Harmony patches, settings read from and written to `MelonPreferences.cfg`, events,
   coroutines, manual registration, unloading and shutdown. It runs on .NET 6 against the Il2Cpp
   build and, where a Mono runtime is installed, on Mono against the .NET Framework 3.5 build.

What the harness cannot cover, because it needs a running game: native hooks (`NativeHook<T>`
needs Kiln's bootstrap in the process), Il2Cpp type registration and `InteropSupport` (they need an
Il2Cpp runtime), and real engine behaviour behind coroutines and scene events (the harness's engine
is a stand-in that advances coroutines one step per frame).
