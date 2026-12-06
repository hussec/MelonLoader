using System;
using System.Collections.Generic;
using System.IO;
using Kiln.Game;
using Kiln.Resolving;

namespace Kiln.Modding;

/// <summary>Decides whether an addon's stated requirements hold here, and says why when they do not.</summary>
internal static class RequirementCheck
{
    /// <summary>Returns null when the addon may run; otherwise the reason it may not, phrased for the log.</summary>
    internal static string Failure(AddonRequirements needs)
    {
        if (needs.Backend.HasValue && needs.Backend.Value != Platform.Backend)
            return "it is built for " + needs.Backend.Value + " games and this is " + Article(Platform.Backend.ToString()) + " game";

        if (needs.OperatingSystems.Count > 0 && !needs.OperatingSystems.Contains(Platform.Os))
            return "it does not support " + Platform.Os;

        if (needs.MinimumLoader != null && KilnInfo.Version < needs.MinimumLoader)
            return "it needs " + KilnInfo.Name + " " + needs.MinimumLoader + " or newer (this is " + KilnInfo.VersionText + ")";

        if (needs.Games.Count > 0 && !MatchesAnyGame(needs.Games))
            return "it is made for " + Describe(needs.Games) + ", not " + GameInfo.Developer + " / " + GameInfo.Name;

        if (needs.Processes.Count > 0 && !MatchesProcess(needs.Processes))
            return "it only runs in " + string.Join(", ", needs.Processes.ToArray());

        if (needs.GameVersions.Count > 0 && !ContainsIgnoreCase(needs.GameVersions, GameInfo.Version))
            return "it supports game version " + string.Join(", ", needs.GameVersions.ToArray()) + " and this is " + GameInfo.Version;

        foreach (var rival in needs.Conflicts)
            if (AddonRegistry.FindAssembly(rival) != null)
                return "it conflicts with " + rival;

        return null;
    }

    /// <summary>The required assemblies that are neither loaded nor findable. Checked once a whole batch is known.</summary>
    internal static List<string> MissingDependencies(AddonRequirements needs)
    {
        var missing = new List<string>();
        foreach (var dependency in needs.Dependencies)
            if (!string.IsNullOrEmpty(dependency) && !AssemblyProbe.IsAvailable(dependency))
                missing.Add(dependency);
        return missing;
    }

    private static bool MatchesAnyGame(List<GameTarget> games)
    {
        foreach (var game in games)
        {
            if (game.IsUniversal)
                return true;

            var developerMatches = game.Developer == null
                || string.Equals(game.Developer, GameInfo.Developer, StringComparison.OrdinalIgnoreCase);
            var nameMatches = game.Name == null
                || string.Equals(game.Name, GameInfo.Name, StringComparison.OrdinalIgnoreCase);
            if (developerMatches && nameMatches)
                return true;
        }
        return false;
    }

    private static bool MatchesProcess(List<string> names)
    {
        var full = Path.GetFileName(Paths.GameExecutable);
        var bare = Paths.GameExecutableName;
        foreach (var name in names)
            if (string.Equals(name, full, StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, bare, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    private static bool ContainsIgnoreCase(List<string> values, string wanted)
    {
        foreach (var value in values)
            if (string.Equals(value, wanted, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    private static string Describe(List<GameTarget> games)
    {
        var names = new string[games.Count];
        for (var i = 0; i < games.Count; i++)
            names[i] = games[i].ToString();
        return string.Join(" or ", names);
    }

    private static string Article(string noun)
        => "AEIOUaeiou".IndexOf(noun[0]) >= 0 ? "an " + noun : "a " + noun;
}
