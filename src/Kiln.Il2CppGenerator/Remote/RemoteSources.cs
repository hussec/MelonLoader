using System;

namespace Kiln.Il2CppGenerator.Remote;

/// <summary>The download addresses in force for this run, after <c>Generator.cfg</c> has had its say.</summary>
internal sealed class RemoteSources
{
    private readonly string _dumperTemplate;
    private readonly string _unityLibrariesTemplate;
    private readonly string _configFile;

    public RemoteSources(string dumperTemplate, string unityLibrariesTemplate, string configFile)
    {
        _dumperTemplate = dumperTemplate;
        _unityLibrariesTemplate = unityLibrariesTemplate;
        _configFile = configFile;
    }

    /// <summary>The file the addresses came from, for messages that tell the user where to change them.</summary>
    public string ConfigFile => _configFile;

    /// <summary>Address of one file belonging to a Cpp2IL release.</summary>
    public string DumperAsset(string release, string asset)
        => Expand(_dumperTemplate, "sources.cpp2il_release", release, asset);

    /// <summary>Address of the Unity base library archive for an engine version such as 2021.3.16.</summary>
    public string UnityLibraries(string engineVersion)
        => Expand(_unityLibrariesTemplate, "sources.unity_libraries", engineVersion, null);

    private string Expand(string template, string key, string version, string asset)
    {
        var address = template.Replace(Endpoints.VersionToken, Uri.EscapeDataString(version));
        if (asset != null)
            address = address.Replace(Endpoints.AssetToken, Uri.EscapeDataString(asset));

        // Anything other than a web address here is a typo in the settings file; say so before it turns
        // into a baffling network error.
        if (!Uri.TryCreate(address, UriKind.Absolute, out var parsed)
            || (parsed.Scheme != Uri.UriSchemeHttps && parsed.Scheme != Uri.UriSchemeHttp))
        {
            throw new GeneratorFailure(
                "The address '" + address + "' built from " + key + " is not a usable http or https address.",
                "Correct " + key + " in " + _configFile + ", or delete that file to go back to the defaults.");
        }

        return parsed.AbsoluteUri;
    }
}
