#if OSX
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Kiln.Runtime;

/// <summary>
/// Replaces <see cref="Process.Modules"/> and <see cref="Process.MainModule"/> for the current process
/// on macOS, where no runtime gets them right. CoreCLR reports the main executable and nothing else;
/// newer Mono lists every image but with wrong addresses and sizes; old Mono returns the main module
/// over and over and takes seconds doing it. Kiln and Il2CppInterop both need to find the game's
/// libraries in memory, so the list is rebuilt here from what the dynamic linker itself reports.
/// </summary>
internal static class ProcessModulesFix
{
    // Mach-O (64-bit) layout, from <mach-o/loader.h>.
    private const int HeaderSize = 32;
    private const int HeaderCommandCount = 16;
    private const uint SegmentCommand = 0x19;
    private const uint MainCommand = 0x80000028;
    private const int CommandSizeField = 4;
    private const int SegmentAddress = 24;
    private const int SegmentSize = 32;
    private const int SegmentInitialProtection = 60;
    private const int MainEntryOffset = 8;

    private static readonly object Gate = new object();
    private static readonly int OwnProcessId = Process.GetCurrentProcess().Id;
    private static ProcessModule[] _modules;

    internal static void Install()
    {
        var harmony = Loader.Harmony;
        harmony.Patch(Lookup.Getter(typeof(Process), nameof(Process.Modules)),
            prefix: Lookup.Patch(typeof(ProcessModulesFix), nameof(AnswerModules)));
        harmony.Patch(Lookup.Getter(typeof(Process), nameof(Process.MainModule)),
            prefix: Lookup.Patch(typeof(ProcessModulesFix), nameof(AnswerMainModule)));
        harmony.Patch(Lookup.Method(typeof(Process), nameof(Process.Refresh)),
            prefix: Lookup.Patch(typeof(ProcessModulesFix), nameof(OnRefresh)));
    }

    private static bool AnswerModules(Process __instance, ref ProcessModuleCollection __result)
    {
        if (!IsOwnProcess(__instance))
            return true;

        __result = new ProcessModuleCollection(Snapshot());
        return false;
    }

    private static bool AnswerMainModule(Process __instance, ref ProcessModule __result)
    {
        if (!IsOwnProcess(__instance))
            return true;

        // The dynamic linker always lists the executable first.
        var modules = Snapshot();
        if (modules.Length == 0)
            return true;

        __result = modules[0];
        return false;
    }

    private static bool OnRefresh(Process __instance)
    {
        if (!IsOwnProcess(__instance))
            return true;

        lock (Gate)
            _modules = null;
        return false;
    }

    private static bool IsOwnProcess(Process process)
    {
        try
        {
            return process.Id == OwnProcessId;
        }
        catch (InvalidOperationException)
        {
            // A Process object that was never attached to anything.
            return false;
        }
    }

    private static ProcessModule[] Snapshot()
    {
        lock (Gate)
        {
            _modules ??= ReadImages();
            return (ProcessModule[])_modules.Clone();
        }
    }

    private static ProcessModule[] ReadImages()
    {
        var count = _dyld_image_count();
        var modules = new List<ProcessModule>((int)count);

        for (uint index = 0; index < count; index++)
        {
            var header = _dyld_get_image_header(index);
            if (header == IntPtr.Zero)
                continue;

            var path = Marshal.PtrToStringAnsi(_dyld_get_image_name(index)) ?? "";
            Measure(header, out var size, out var entryPoint);
            modules.Add(Describe(header, entryPoint, size, path));
        }

        return modules.ToArray();
    }

    /// <summary>Walks an image's load commands for its extent in memory and, for an executable, its entry point.</summary>
    private static void Measure(IntPtr header, out int size, out IntPtr entryPoint)
    {
        long lowest = long.MaxValue, highest = 0, entryOffset = -1;

        var commands = Marshal.ReadInt32(header, HeaderCommandCount);
        var command = Offset(header, HeaderSize);

        for (var i = 0; i < commands; i++)
        {
            var kind = (uint)Marshal.ReadInt32(command);
            if (kind == SegmentCommand)
            {
                // __PAGEZERO reserves the low 4 GB without mapping anything; it grants no access at all.
                if (Marshal.ReadInt32(command, SegmentInitialProtection) != 0)
                {
                    var start = Marshal.ReadInt64(command, SegmentAddress);
                    var end = start + Marshal.ReadInt64(command, SegmentSize);
                    lowest = Math.Min(lowest, start);
                    highest = Math.Max(highest, end);
                }
            }
            else if (kind == MainCommand)
            {
                entryOffset = Marshal.ReadInt64(command, MainEntryOffset);
            }

            command = Offset(command, (uint)Marshal.ReadInt32(command, CommandSizeField));
        }

        size = highest > lowest ? (int)Math.Min(highest - lowest, int.MaxValue) : 0;
        entryPoint = entryOffset < 0 ? IntPtr.Zero : Offset(header, entryOffset);
    }

    private static IntPtr Offset(IntPtr address, long by) => new IntPtr(address.ToInt64() + by);

    private static ProcessModule Describe(IntPtr baseAddress, IntPtr entryPoint, int size, string path)
    {
#if NET6_0_OR_GREATER
        // Il2CppInterop looks the game library up by a hard-coded list of file names that has no
        // macOS spelling, so that one image is reported under the Windows name it does recognise.
        var name = path.EndsWith("GameAssembly.dylib", StringComparison.Ordinal)
            ? "GameAssembly.dll"
            : Path.GetFileNameWithoutExtension(path);

        var module = (ProcessModule)Activator.CreateInstance(typeof(ProcessModule), true);
        Set(module, nameof(ProcessModule.BaseAddress), baseAddress);
        Set(module, nameof(ProcessModule.EntryPointAddress), entryPoint);
        Set(module, nameof(ProcessModule.ModuleMemorySize), size);
        Set(module, nameof(ProcessModule.FileName), path);
        Set(module, nameof(ProcessModule.ModuleName), name);
        return module;

        static void Set(ProcessModule target, string property, object value)
            => Lookup.Field(typeof(ProcessModule), "<" + property + ">k__BackingField").SetValue(target, value);
#else
        // Mono builds a module in one go through an internal constructor.
        var constructor = typeof(ProcessModule).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null,
            new[] { typeof(IntPtr), typeof(IntPtr), typeof(string), typeof(FileVersionInfo), typeof(int), typeof(string) },
            null);
        if (constructor == null)
            throw new MissingMemberException("This Mono has no ProcessModule constructor of the expected shape.");

        return (ProcessModule)constructor.Invoke(new object[]
        {
            baseAddress, entryPoint, path, null, size, Path.GetFileNameWithoutExtension(path),
        });
#endif
    }

    [DllImport("libSystem.B.dylib")]
    private static extern uint _dyld_image_count();

    [DllImport("libSystem.B.dylib")]
    private static extern IntPtr _dyld_get_image_header(uint index);

    [DllImport("libSystem.B.dylib")]
    private static extern IntPtr _dyld_get_image_name(uint index);
}
#endif
