using System;
using System.IO;
using System.Threading;
using Kiln.Events;
using Kiln.Settings;

namespace Kiln.Tests;

internal static class SettingsTests
{
    private enum Mode { Slow, Fast }

    internal static void Run()
    {
        Check.Section("Settings");

        KilnSettings.Initialise();
        var file = KilnSettings.DefaultFilePath;

        var group = KilnSettings.Group("TestGroup", "Test Group");
        var speed = group.Add("Speed", 1.5f, description: "How fast.");
        var name = group.Add("Name", "kiln");
        var numbers = group.Add("Numbers", new[] { 1, 2, 3 });
        var mode = group.Add("Mode", Mode.Slow);
        var scratch = group.Add("Scratch", 5, transient: true);
        var clamped = group.Add("Clamped", 5, validator: value => Math.Min(10, Math.Max(0, value)));

        Check.That(ReferenceEquals(group, KilnSettings.Group("TestGroup")), "asking for a group twice returns the same one");
        Check.That(ReferenceEquals(speed, group.Add("Speed", 99f)), "adding an existing setting returns it unchanged");
        Check.Equal(1.5f, speed.Value, "and keeps its value");
        Check.Throws<InvalidOperationException>(() => group.Add("Speed", "text"), "re-adding with a different type is an error");

        clamped.Value = 500;
        Check.Equal(10, clamped.Value, "validators adjust incoming values");

        var changes = 0;
        float seenOld = 0, seenNew = 0;
        speed.ValueChanged += (before, after) => { changes++; seenOld = before; seenNew = after; };
        speed.Value = 1.5f;
        speed.Value = 3f;
        Check.That(changes == 1 && seenOld == 1.5f && seenNew == 3f, "ValueChanged fires once per real change, with old and new values");
        speed.Reset();
        Check.Equal(1.5f, speed.Value, "Reset restores the default");

        string savedPath = null;
        Action<string> onSaved = path => savedPath = path;
        KilnEvents.SettingsSaved.Subscribe(onSaved);
        mode.Value = Mode.Fast;
        KilnSettings.Save();
        KilnEvents.SettingsSaved.Unsubscribe(onSaved);

        var text = File.Exists(file) ? File.ReadAllText(file) : "";
        Check.Equal(file, savedPath, "saving announces the file that was written");
        Check.That(text.Contains("[TestGroup]"), "the group becomes a TOML section");
        Check.That(text.Contains("Speed = 1.5"), "values are written");
        Check.That(text.Contains("# How fast."), "descriptions become comments");
        Check.That(text.Contains("Mode = \"Fast\""), "enums are written by name");
        Check.That(text.Contains("Numbers = [") && text.Contains("1") && text.Contains("3"), "arrays are written");
        Check.That(!text.Contains("Scratch"), "transient settings stay out of the file");

        // Someone edits the file by hand, and another addon's section is present that we know nothing about.
        File.WriteAllText(file, text.Replace("Speed = 1.5", "Speed = 2.25") + "\n[SomeoneElse]\nKeep = 7\n\n[Late]\nValue = 9\n");
        string loadedPath = null;
        Action<string> onLoaded = path => loadedPath = path;
        KilnEvents.SettingsLoaded.Subscribe(onLoaded);
        KilnSettings.Load();
        KilnEvents.SettingsLoaded.Unsubscribe(onLoaded);

        Check.Equal(2.25f, speed.Value, "edited values are picked up on load");
        Check.Equal(file, loadedPath, "loading announces the file that was read");
        Check.Equal(5, scratch.Value, "transient settings are untouched by loading");
        Check.Equal(9, KilnSettings.Group("Late").Add("Value", 1).Value, "a group created after loading still receives its stored value");

        KilnSettings.Save();
        text = File.ReadAllText(file);
        Check.That(text.Contains("[SomeoneElse]") && text.Contains("Keep = 7"), "sections nobody claimed survive a save");

        // A wrong-typed value must not take the game down or wipe the user's file.
        File.WriteAllText(file, text.Replace("Name = \"kiln\"", "Name = [1, 2]"));
        KilnSettings.Load();
        Check.Equal("kiln", name.Value, "an unreadable value leaves the setting as it was");
        name.Value = "kiln";
        KilnSettings.Save();

        var own = KilnSettings.Group("Own");
        var a = own.Add("A", 1);
        own.UseFile("Own.cfg");
        a.Value = 4;
        own.Save();
        var ownFile = Path.Combine(Paths.UserDataDirectory, "Own.cfg");
        Check.That(File.Exists(ownFile) && File.ReadAllText(ownFile).Contains("A = 4"), "a group can live in its own file, relative to UserData");
        Check.Equal(ownFile, own.FilePath, "and reports that path");

        File.WriteAllText(ownFile, "this is [not toml");
        own.Load();
        Check.Equal(4, a.Value, "a file with a syntax error leaves values as they were");
        own.Save();
        Check.Equal("this is [not toml", File.ReadAllText(ownFile), "and is not overwritten, so the user can repair it");

        LiveReload(file, speed);
    }

    private static void LiveReload(string file, Setting<float> speed)
    {
        // Our own saves are ignored by the watcher for a moment; wait that out before "the user" edits.
        Thread.Sleep(1200);
        File.WriteAllText(file, File.ReadAllText(file).Replace("Speed = 2.25", "Speed = 7.5"));

        // The watcher only raises a flag; the reload happens on the next frame.
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (speed.Value != 7.5f && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(50);
            KilnEvents.Update.Raise();
        }

        Check.Equal(7.5f, speed.Value, "an edit made while running is applied on a later frame");
    }
}
