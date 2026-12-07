# MelonLoader reference build

`MelonLoader.dll` and `0Harmony.dll` as built from MelonLoader 0.7.4, for .NET Framework 3.5 and
.NET 6. They are here for one purpose: the compatibility tests in `tests/MelonCompat` compile
their sample mods against the real thing, never against Kiln's stand-in, so that loading them
through Kiln is a true test of binary compatibility. `tools/ApiDiff` also compares the stand-in's
public API with these files.

Nothing in this folder is shipped with Kiln or loaded by it.

MelonLoader is copyright Lava Gang and licensed under the Apache License 2.0 (see `LICENSE.md` at
the root of this repository, which is the same licence). HarmonyX is MIT licensed.
