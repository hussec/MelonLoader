namespace Kiln.Il2CppGenerator.Remote;

/// <summary>
/// Every address the generator may contact, in one place. These are only the defaults: each can be
/// replaced in <c>Generator.cfg</c> (see <see cref="GeneratorConfig"/>), for example to use a private mirror.
/// Nothing here belongs to another mod loader's infrastructure; both are the upstream homes of the tools involved.
/// </summary>
internal static class Endpoints
{
    /// <summary>Stands for a release or engine version inside an address.</summary>
    public const string VersionToken = "{version}";

    /// <summary>Stands for a release file name inside an address.</summary>
    public const string AssetToken = "{asset}";

    /// <summary>
    /// Cpp2IL's own release downloads, published by its author on GitHub. This is the canonical source
    /// of the dumper and of its plugins.
    /// </summary>
    public const string Cpp2IlRelease = "https://github.com/SamboyCoding/Cpp2IL/releases/download/" + VersionToken + "/" + AssetToken;

    /// <summary>
    /// The BepInEx project's public mirror of stripped Unity base libraries, one archive per engine
    /// version. The BepInEx team maintains Il2CppInterop and publishes this mirror for its generator,
    /// which is exactly what the archives are used for here.
    /// </summary>
    public const string UnityLibraries = "https://unity.bepinex.dev/libraries/" + VersionToken + ".zip";
}
