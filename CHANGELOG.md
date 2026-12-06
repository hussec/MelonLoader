# Changelog

## 0.1.0 (unreleased)

First version of Kiln: a rewrite of MelonLoader under a new name, with its own API.

- Native bootstrap for Windows, Linux and macOS that starts the loader inside Mono and Il2Cpp
  Unity games.
- Managed core: mods and plugins, load ordering and requirements, logging, settings, events,
  coroutines, assembly resolution and Harmony patching.
- Il2Cpp interop assembly generation with Cpp2IL and Il2CppInterop.
- Compatibility layer that runs mods and plugins written for MelonLoader.

Left out on purpose, compared with MelonLoader: the start screen, the game-specific compatibility
layers, bHaptics, the pre-0.5 legacy API surface and the .NET Framework 4.7.2 build.
