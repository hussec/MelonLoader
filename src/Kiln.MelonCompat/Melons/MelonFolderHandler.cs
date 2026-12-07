namespace MelonLoader.Melons;

/// <summary>
/// MelonLoader's hooks for keeping folders out of its Mods and Plugins scan.
/// </summary>
/// <remarks>
/// Exists for binary compatibility only and does nothing. Kiln scans those folders itself, and a mod is
/// only loaded after the scan of its own stage has finished, so an exclusion added by a mod could not
/// take effect anyway. Kiln already skips folders named "Disabled" and folders starting with a dot.
/// </remarks>
public static class MelonFolderHandler
{
    public enum eNameExclusionType
    {
        EXACT_MATCH,
        STARTS_WITH,
        ENDS_WITH,
    }

    /// <summary>Does nothing under Kiln; see the remarks on <see cref="MelonFolderHandler"/>.</summary>
    public static void AddNameExclusion(eNameExclusionType type, string param) { }

    /// <summary>Does nothing under Kiln; see the remarks on <see cref="MelonFolderHandler"/>.</summary>
    public static void AddFullPathExclusion(string path) { }
}
