// Kiln - MelonLoader compatibility layer.
//
// This assembly is named "MelonLoader" so that mods and plugins compiled against MelonLoader bind to
// it without being rebuilt. Every public type here mirrors the name and signature of its MelonLoader
// counterpart, because that is what binary compatibility requires; the code behind those signatures is
// Kiln's own and simply forwards to Kiln's logging, settings, events and addon loader.
//
// It is not MelonLoader, it is not maintained by MelonLoader's authors, and problems with a mod
// running through it should be reported to Kiln.
//
// Anything that is not part of the reproduced API lives in the Kiln.MelonCompat namespace and is internal.

using System.Runtime.CompilerServices;
using Kiln.Components;
using Kiln.MelonCompat;
using Kiln.Modding.Formats;
using MelonLoader;

[assembly: KilnComponent(typeof(CompatExtension))]

// Semver.SemVersion appears in this API's signatures and in Kiln's. Both must mean the same type, so
// Kiln.dll owns it and references to "MelonLoader's" copy are sent there.
[assembly: TypeForwardedTo(typeof(Semver.SemVersion))]

namespace Kiln.MelonCompat;

/// <summary>
/// The extension Kiln loads from its Extensions folder. Teaches the addon loader to recognise
/// MelonLoader-format assemblies and connects the reproduced static APIs to their Kiln counterparts.
/// </summary>
internal sealed class CompatExtension : IKilnExtension
{
    private static bool _attached;

    public void Attach()
    {
        if (_attached)
            return;
        _attached = true;

        EventBridge.Connect();
        LogBridge.Connect();
        PreferenceStore.Connect();
        PatchShield.Install();
        ResolverBridge.Connect();
        AddonFormats.Register(new MelonFormat());

        Kiln.Logging.Log.For(typeof(CompatExtension).Assembly)
            .Debug("MelonLoader compatibility layer attached, reproducing the " + CompatInfo.ApiVersionText + " API.");
    }
}
