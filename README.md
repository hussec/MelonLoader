# Kiln

Kiln is a mod loader for games made with Unity. It works with both of Unity's scripting backends,
Mono and Il2Cpp, on Windows, Linux and macOS.

It loads two kinds of addon into a game: **mods**, which run once the engine is up, and
**plugins**, which run before it. Addons get logging, settings, events, coroutines and
[Harmony](https://github.com/BepInEx/HarmonyX) patching, and on Il2Cpp games a generated set of
assemblies that makes the game's own code callable from C#.

Kiln is a rewrite of [MelonLoader](https://github.com/LavaGang/MelonLoader) with its own API. Mods
and plugins built for MelonLoader still load through a compatibility layer.

> **Status: 0.1.0, not yet released.** Kiln builds and passes its tests on Linux. It has not been
> run against a wide range of real games yet. See [What has been tested](#what-has-been-tested).

## Installing into a game

Build Kiln (below) or take a build for your system, then copy the contents of
`artifacts/Release/<system>/` into the folder that holds the game's executable.

| System  | Files | How it starts |
|---------|-------|---------------|
| Windows | `version.dll`, `Kiln/` | Automatically: the game loads `version.dll` from its own folder. |
| Linux   | `Kiln.Bootstrap.so`, `Kiln/` | Launch with `LD_PRELOAD=./Kiln.Bootstrap.so`. In Steam: `LD_PRELOAD=./Kiln.Bootstrap.so %command%` |
| macOS   | `Kiln.Bootstrap.dylib`, `kiln-launch.sh`, `Kiln/` | Launch the game through `kiln-launch.sh`. |

Windows games running under Proton or Wine use the Windows build, with `version` set to
"native, builtin" in `winecfg` or `WINEDLLOVERRIDES="version=n,b"`.

If a game already uses `version.dll` for something else, the same file works under another name:
`winhttp.dll`, `winmm.dll`, `dinput8.dll`, `dinput.dll`, `dsound.dll`, `msacm32.dll`, `ddraw.dll`
or `d3d8.dll` to `d3d12.dll`. On macOS, Steam needs the full path to `kiln-launch.sh` in the
launch options, followed by `%command%`.

Il2Cpp games also need the **.NET 6 runtime** installed. Newer .NET versions do not work in its
place: the patching libraries Kiln depends on are tied to .NET 6.

The first launch creates these folders next to the game:

| Folder | Contents |
|--------|----------|
| `Mods/` | Mods. Put `.dll` files here. |
| `Plugins/` | Plugins. |
| `UserLibs/` | Libraries that addons depend on. |
| `UserData/` | Settings: `Kiln.cfg` for the loader, `KilnSettings.cfg` for addons. |
| `Kiln/Logs/` | One log file per launch. |

To remove Kiln, delete the bootstrap file and the `Kiln` folder.

On Il2Cpp games Kiln refuses to load mods that have been obfuscated, and says so in the log. A mod
runs with full access to your machine, and being able to read what it does is the only check there
is. This rule is carried over from MelonLoader.

## Options

Every option can be set in `UserData/Kiln.cfg` or on the game's command line. The file is created
on first launch and describes each option. The ones most often needed:

| Launch option | Effect |
|---------------|--------|
| `--no-mods` | Start the game without Kiln. |
| `--kiln.debug` | Verbose logging, and a debugger server on Mono games. |
| `--kiln.hideconsole` | Do not open a console window. |
| `--kiln.hidewarnings` | Keep warnings out of the console. They still go to the log. |
| `--kiln.maxlogs=<count>` | How many log files to keep. |
| `--kiln.nosubfolders` | Do not look inside subfolders of `Mods` and `Plugins`. |
| `--kiln.unityversion=<version>` | Use this engine version when detection gets it wrong. |
| `--kiln.hostfxr=<path>` | Il2Cpp games: use this .NET installation. |
| `--kiln.il2cpp.regenerate` | Il2Cpp games: rebuild the interop assemblies. |
| `--kiln.il2cpp.offline` | Il2Cpp games: never download anything while generating. |
| `--kiln.waitfordebugger` | Il2Cpp games: wait for a .NET debugger before starting. |

## Writing mods

See [docs/writing-mods.md](docs/writing-mods.md), and the working examples in
[examples/](examples). In short:

```csharp
using Kiln.Modding;

[assembly: Addon(typeof(MyMod.Main), "My Mod", "1.0.0", "Your name")]

namespace MyMod
{
    public sealed class Main : KilnMod
    {
        public override void OnLoad() => Log.Info("Hello from My Mod.");
    }
}
```

## MelonLoader mods

Mods and plugins built against MelonLoader's API (`MelonMod`, `MelonPlugin`, `MelonLogger`,
`MelonPreferences` and the rest) load unchanged. Kiln ships a stand-in `MelonLoader.dll` that maps
those types onto its own. [docs/melonloader-compat.md](docs/melonloader-compat.md) lists what is
covered and what is not.

## Building

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and, for the native bootstrap, a
C/C++ toolchain (`clang` on Linux and macOS, the Visual Studio C++ build tools on Windows).

```bash
./build.sh
```

That builds everything for the machine you are on and leaves a ready-to-copy layout in
`artifacts/Release/<system>/`. `./build.sh --help` lists the options for other configurations,
systems and for running the tests. On Windows, run it from Git Bash.

The native bootstrap is linked on the system it is for. `./build.sh -r win-x64` on Linux or macOS
builds the managed parts and only compiles the bootstrap; add `--link
-p:AcceptVSBuildToolsLicense=true` to link it there as well, which downloads the Windows SDK and
means accepting Microsoft's licence for it.

`Kiln.sln` is there for opening the code in an IDE; the script is what produces the layout and
runs the tests.

The tests run on .NET 6. Where only a newer runtime is installed, `./build.sh --test` assembles a
private copy from NuGet with `tools/net6-runtime.sh`.

## How it is put together

| Part | Folder | Role |
|------|--------|------|
| Bootstrap | `src/Kiln.Bootstrap` | Native library injected into the game. Finds the Mono or Il2Cpp runtime as it starts and brings up the managed core inside it. |
| Core | `src/Kiln` | The loader proper and the API addons use. Built for `net35` (Mono games) and `net6.0` (Il2Cpp games). |
| Native host | `src/Kiln.NativeHost` | Entry point the bootstrap calls when hosting .NET for an Il2Cpp game. |
| Engine modules | `src/Kiln.Engine.*` | The only code that touches `UnityEngine`: frame and scene events, coroutines. |
| Interop generator | `src/Kiln.Il2CppGenerator` | Produces the Il2Cpp interop assemblies with Cpp2IL and Il2CppInterop. |
| MelonLoader compatibility | `src/Kiln.MelonCompat` | The stand-in `MelonLoader.dll`. |
| Shared contract | `src/Shared` | Source compiled into both the bootstrap and the core, so the two halves cannot drift apart. |

## What has been tested

Kiln is developed on Linux, and that is where it has been exercised. `./build.sh --test --smoke`
there runs:

- the unit tests of the core and of the interop generator;
- sample mods compiled against real MelonLoader 0.7.4 and loaded through the compatibility layer,
  on .NET 6 and on Mono;
- a smoke test that starts a stand-in game process with a real Mono runtime and the bootstrap
  injected, and plays a whole session: plugins and mods load (one of them a MelonLoader mod), the
  engine module connects to a stand-in `UnityEngine`, and frames, scenes, coroutines, settings and
  quitting are checked from the log. A second stand-in game checks that the bootstrap finds and
  hosts .NET 6 the way an Il2Cpp game needs.

Not yet verified, and to be treated as untested until someone has tried them:

- **Real Unity games**, on either backend. Everything above runs against stand-ins.
- **Windows and macOS.** All of the code compiles for both, but the native bootstrap has never
  been linked or run there.
- **Il2Cpp games end to end.** Generating the interop assemblies (the Cpp2IL and Il2CppInterop
  runs and their downloads) and starting the interop runtime both need a real game.

## Licence

Kiln is licensed under the [Apache License 2.0](LICENSE.md). It is derived from MelonLoader,
copyright Lava Gang, which is under the same licence; see [NOTICE.txt](NOTICE.txt) for attribution
and for the third-party software Kiln uses.

Kiln is not affiliated with Lava Gang or with Unity Technologies. Modding may be against the terms
of some games and can get accounts banned in online ones: use it where it is welcome.
