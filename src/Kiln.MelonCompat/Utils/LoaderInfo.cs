using System;
using System.Collections;
using AssetRipper.Primitives;
using Kiln.Engine;
using Kiln.Game;
using Kiln.MelonCompat;
using Semver;

namespace MelonLoader.Properties
{
    /// <summary>
    /// What a mod sees when it asks which loader it is running on.
    /// </summary>
    /// <remarks>
    /// <see cref="Name"/> stays "MelonLoader" because mods compare against it. The version is the
    /// MelonLoader API level this layer reproduces, not Kiln's own version (see <c>Kiln.KilnInfo</c> for
    /// that): mods use it to decide which MelonLoader features they may call. The remaining texts
    /// describe what the assembly really is.
    /// </remarks>
    public static class BuildInfo
    {
        public const string Name = "MelonLoader";
        public const string Description = "MelonLoader API compatibility layer for Kiln.";
        public const string Author = "Kiln contributors";
        public const string Company = "Kiln";

        public static SemVersion VersionNumber => CompatInfo.ApiVersion;
        public static string Version => CompatInfo.ApiVersionText;
    }
}

namespace MelonLoader.InternalUtils
{
    /// <summary>What Kiln found out about the game, under MelonLoader's names.</summary>
    public static class UnityInformationHandler
    {
        public static string GameName => GameInfo.Name;
        public static string GameDeveloper => GameInfo.Developer;
        public static string GameVersion => GameInfo.Version;
        public static UnityVersion EngineVersion => GameInfo.EngineVersion;
    }
}

namespace MelonLoader
{
    /// <summary>Runs coroutines on the engine through <c>Kiln.Engine.Coroutines</c>.</summary>
    public class MelonCoroutines
    {
        /// <summary>
        /// Starts a coroutine and returns a token for <see cref="Stop"/>. Before the engine is connected
        /// the coroutine is queued and starts as soon as it is, where MelonLoader would throw.
        /// </summary>
        public static object Start(IEnumerator routine) => Coroutines.Start(routine);

        public static void Stop(object coroutineToken) => Coroutines.Stop(coroutineToken);
    }

    /// <summary>
    /// MelonLoader's switchboard for alternative mod formats.
    /// </summary>
    /// <remarks>
    /// Empty in the MelonLoader API as well: every member is internal there. It exists so the type
    /// resolves. Under Kiln this whole assembly is the compatibility layer.
    /// </remarks>
    public static class MelonCompatibilityLayer
    {
    }
}
