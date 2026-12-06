# Writing mods for Kiln

A Kiln addon is a .NET class library with one class that derives from `KilnMod` or `KilnPlugin`,
and one assembly attribute that tells Kiln where to find it.

- **Mods** go in the game's `Mods` folder and load once the engine is running. Nearly everything
  should be a mod.
- **Plugins** go in `Plugins` and load before the game starts. Use one only when something has to
  be in place ahead of the engine or ahead of every mod.

Mods written for MelonLoader already work through the compatibility layer; see
[melonloader-compat.md](melonloader-compat.md). This page is about Kiln's own API.

## Project set-up

Reference `Kiln.dll` (and `0Harmony.dll` if you patch methods) from the game's own Kiln folder, and
do not copy either into your output:

| Game type | Target framework | Reference from |
|-----------|------------------|----------------|
| Mono      | `net35` (or `netstandard2.0` / `net472` when the game ships those libraries) | `Kiln/net35` |
| Il2Cpp    | `net6.0` | `Kiln/net6`, plus the generated assemblies in `Kiln/Il2CppAssemblies` |

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net6.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="Kiln" HintPath="$(GameDir)/Kiln/net6/Kiln.dll" Private="false" />
    <Reference Include="0Harmony" HintPath="$(GameDir)/Kiln/net6/0Harmony.dll" Private="false" />
  </ItemGroup>
</Project>
```

## A first mod

```csharp
using Kiln.Modding;

[assembly: Addon(typeof(MyMod.Main), "My Mod", "1.0.0", "Your name")]

namespace MyMod
{
    public sealed class Main : KilnMod
    {
        public override void OnLoad() => Log.Info("Hello from My Mod.");

        public override void OnSceneLoaded(int buildIndex, string sceneName)
            => Log.Info("Entered " + sceneName + ".");
    }
}
```

`examples/ExampleMod` and `examples/ExamplePlugin` in this repository are longer, working versions.

## Life cycle

Override only what you need: Kiln subscribes an addon to an event only when it overrides the
matching method, so an empty mod costs nothing per frame.

| Method | Called |
|--------|--------|
| `OnLoad()` | When the addon is loaded. Other addons may not be loaded yet. |
| `OnReady()` | Once every mod is loaded and the engine can be reached. Start coroutines here. |
| `OnUpdate()`, `OnFixedUpdate()`, `OnLateUpdate()`, `OnGui()` | Every frame, physics step, late update and GUI pass. |
| `OnSettingsSaved(path)`, `OnSettingsLoaded(path)` | After a settings file is written or re-read. |
| `OnQuit()` | When the game is closing. |
| `OnUnload()` | When the addon is unloaded, at shutdown or because it failed. |

Mods also have `OnSceneLoaded`, `OnSceneReady` and `OnSceneUnloaded`, each with the scene's build
index and name. Plugins have the start-up stages instead: `OnPreInitialise`, `OnGameStarting`,
`OnModsLoading` and `OnEngineConnecting`.

An exception thrown from any of these is logged against the addon and does not reach the game or
other addons. An addon that throws from `OnLoad` is disabled.

## Describing the addon

All of these are assembly attributes from `Kiln.Modding`.

| Attribute | Purpose |
|-----------|---------|
| `Addon(type, name, version, author)` | Required. Optional `Link` and `Id`. One per addon class. |
| `ForGame(developer, name)` | Only load in this game. Repeatable. Without it the addon loads everywhere. |
| `ForProcess(executableName)` | Only load when the game's executable has this name. |
| `ForGameVersion(version)` | Only load for this version of the game. Repeatable. |
| `ForOs(...)`, `ForBackend(...)` | Only load on these operating systems, or only on Mono or Il2Cpp. |
| `RequiresKiln(minimumVersion)` | Refuse to load on an older Kiln. |
| `LoadPriority(n)` | Lower numbers load first. The default is 0. |
| `DependsOn(names...)` | Assemblies that must be present; they are loaded first. |
| `OptionalDependency(names...)` | Loaded first when present, not required. |
| `ConflictsWith(names...)` | Refuse to load alongside these assemblies. |
| `AddonColour("#RRGGBB")` | Colour of the addon's name in the console. `Author` colours the author's name. |
| `ManualPatching` | Do not apply the assembly's Harmony patch classes automatically. |

When a requirement is not met, Kiln skips the addon and says why in the log.

## Logging

Every addon has a `Log` that writes to the console and to `Kiln/Logs` under the addon's name:

```csharp
Log.Info("Loaded.");
Log.Warn("That file is missing; using defaults.");
Log.Error("Could not connect:", exception);
Log.Debug("Only shown with --kiln.debug.");
```

From static code, `Kiln.Logging.Log.Info(...)` works out which addon is calling.

## Settings

Settings are stored as TOML in `UserData/KilnSettings.cfg`, one section per group. Edits made to
the file while the game is running are picked up without a restart.

```csharp
var settings = KilnSettings.Group("MyMod", "My Mod");
var speed = settings.Add("Speed", 1.5f, description: "Multiplier applied to movement.",
    validator: value => value < 0f ? 0f : value);

speed.ValueChanged += (before, after) => Log.Info("Speed is now " + after + ".");
float current = speed.Value;
```

Any type Tomlet can serialise is accepted: numbers, text, booleans, enums, arrays, lists and plain
classes. `group.UseFile("MyMod.cfg")` moves a group into a file of its own.

## Events

Everything the overrides offer is also available as an event in `Kiln.Events.KilnEvents`, for code
that is not an addon class or that cares about ordering:

```csharp
KilnEvents.SceneLoaded.Subscribe((index, name) => Refresh(), priority: -10);
KilnEvents.Update.Unsubscribe(handler);
```

Lower priorities run first. One-off events such as `Started` and `FirstFrame` are raised a single
time; a handler added afterwards is never called, so check `HasFired` when you might be late.

## Coroutines

`Kiln.Engine.Coroutines.Start(routine)` runs an `IEnumerator` on the game's main loop and returns a
token for `Coroutines.Stop`. Routines started before the engine is connected are queued.

## Patching game code

Each addon has its own `Harmony` instance. Classes marked `[HarmonyPatch]` in the addon's assembly
are applied automatically after `OnLoad`; add `[assembly: ManualPatching]` to do it yourself.

```csharp
[HarmonyPatch(typeof(Player), nameof(Player.TakeDamage))]
static class NoDamage
{
    static bool Prefix() => false;
}
```

For functions that are not managed code, `Kiln.Native.NativeHook<T>` detours a native function
pointer to a delegate.

## Il2Cpp games

Game types come from the generated assemblies in `Kiln/Il2CppAssemblies`. Classes of your own that
the engine has to know about (anything deriving from `MonoBehaviour`, for example) need registering
first: mark them `[RegisterInIl2Cpp]`, or call `Kiln.Interop.Il2Cpp.RegisterType<T>()`.

## Useful statics

| Type | What it offers |
|------|----------------|
| `Kiln.Paths` | The game, `Mods`, `Plugins`, `UserData` and `UserLibs` folders. |
| `Kiln.Game.GameInfo` | The game's name, developer, version and engine version. |
| `Kiln.Platform` | Operating system, scripting backend, architecture. |
| `Kiln.LaunchArgs` | The game's command line, with `--name=value` parsing. |
| `Kiln.Modding.AddonRegistry` | Every loaded mod and plugin. |
| `Kiln.Resolving.AssemblyProbe` | Extra folders or callbacks for finding assemblies. |
