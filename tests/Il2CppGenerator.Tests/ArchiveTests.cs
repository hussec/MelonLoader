using System.IO;
using Kiln.Il2CppGenerator.Tools;

namespace Kiln.Il2CppGenerator.Tests;

internal static class ArchiveTests
{
    internal static void Run()
    {
        Check.Section("Archives");

        var folder = Path.Combine(Program.Sandbox, "archives");
        Directory.CreateDirectory(folder);

        var tool = Path.Combine(folder, "tool.zip");
        Fixture.WriteZip(tool, ("Cpp2IL.exe", "exe"), ("LibCpp2IL.dll", "lib"), ("sub/data.bin", "data"));
        var toolFolder = Path.Combine(folder, "tool");
        Directory.CreateDirectory(toolFolder);
        File.WriteAllText(Path.Combine(toolFolder, "left-over.txt"), "from an earlier attempt");
        Archive.Unpack(tool, toolFolder);
        Check.That(File.Exists(Path.Combine(toolFolder, "Cpp2IL.exe")) && File.Exists(Path.Combine(toolFolder, "sub", "data.bin")), "a full unpack keeps the archive's layout");
        Check.That(!File.Exists(Path.Combine(toolFolder, "left-over.txt")), "...and replaces whatever was in the folder before");
        Check.That(!Directory.Exists(toolFolder + ".unpacking"), "...leaving no work folder behind");

        var hostile = Path.Combine(folder, "hostile.zip");
        Fixture.WriteZip(hostile, ("../../escaped.dll", "x"), ("deep/inside/Real.dll", "y"), ("notes.txt", "z"));
        var libraries = Path.Combine(folder, "libraries");
        Check.Equal(2, Archive.UnpackLibraries(hostile, libraries), "a library unpack takes only the .dll entries");
        Check.That(File.Exists(Path.Combine(libraries, "escaped.dll")) && File.Exists(Path.Combine(libraries, "Real.dll")), "...and puts them all directly in the folder");
        Check.That(!File.Exists(Path.Combine(folder, "escaped.dll")) && !File.Exists(Path.Combine(Program.Sandbox, "escaped.dll")), "...so an entry with ../ in its path cannot land outside it");

        var broken = Path.Combine(folder, "broken.zip");
        File.WriteAllText(broken, "half a download");
        var target = Path.Combine(folder, "broken");
        var failure = Check.Fails(() => Archive.UnpackLibraries(broken, target), "a file that is not a zip archive is reported");
        Check.Contains(failure.Message, broken, "...naming the file");
        Check.That(!Directory.Exists(target) && !Directory.Exists(target + ".unpacking"), "...and no folder is left to be mistaken for a finished unpack");
    }
}
