using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using AsmResolver.DotNet;
using AsmResolver.DotNet.Serialized;
using Il2CppInterop.Common;
using Il2CppInterop.Generator;
using Il2CppInterop.Generator.Runners;
using Kiln.Il2CppGenerator.Tools;
using Microsoft.Extensions.Logging;
using Logger = Kiln.Logging.Logger;

namespace Kiln.Il2CppGenerator.Pipeline;

/// <summary>
/// Runs Il2CppInterop's generator over the dummy assemblies. The result is a set of ordinary managed
/// assemblies whose methods call into the game's native code, which is what mods compile against.
/// The option names and the order of calls are Il2CppInterop's API.
/// </summary>
internal sealed class InteropStep : IGeneratorStep
{
    public string Name => "Il2CppInterop";

    /// <summary>The version of the Il2CppInterop generator loaded beside Kiln.</summary>
    public static string ToolVersion
        => typeof(Il2CppInteropGenerator).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
           ?? typeof(Il2CppInteropGenerator).Assembly.GetName().Version?.ToString();

    public void Run(GeneratorContext context)
    {
        var log = context.Log;
        var staging = context.Layout.StagingDirectory;
        Folders.Recreate(staging);

        var options = new GeneratorOptions
        {
            GameAssemblyPath = context.Game.GameAssembly,
            Source = ReadDump(context.DumpDirectory),
            OutputDir = staging,
            UnityBaseLibsDir = context.UnityLibrariesDirectory,
            ObfuscatedNamesRegex = context.Renames.CompilePattern(),
            Parallel = true,
            // Game namespaces get an "Il2Cpp" prefix unless listed otherwise, which keeps them from
            // colliding with the real .NET and Unity namespaces the mod itself uses.
            Il2CppPrefixMode = GeneratorOptions.PrefixMode.OptOut,
        };

        if (context.Renames.MapFile != null)
            options.ReadRenameMap(context.Renames.MapFile);

        log.Info("Generating interop assemblies from " + Describe.Count(options.Source.Count, "dumped assembly", "dumped assemblies") + " with Il2CppInterop " + context.InteropVersion + ".");
        var watch = Stopwatch.StartNew();
        try
        {
            Il2CppInteropGenerator.Create(options)
                .AddLogger(new InteropLogBridge(log))
                .AddInteropAssemblyGenerator()
                .Run();
        }
        catch (Exception problem)
        {
            // Unlike a failed download, this cannot be summed up in a sentence: the stack trace is the
            // only thing that tells anyone which type or method the generator choked on.
            log.Error("Il2CppInterop failed:", problem);
            throw new GeneratorFailure(
                "Il2CppInterop could not turn the dump into interop assemblies.",
                "If the game was updated recently, this version of " + KilnInfo.Name + " may not support it yet. Starting the game with --kiln.debug adds Il2CppInterop's detailed output to the log, which is worth attaching to a bug report.",
                problem);
        }

        log.Info("Il2CppInterop finished in " + Describe.Duration(watch.Elapsed) + ".");
    }

    private static List<AssemblyDefinition> ReadDump(string folder)
    {
        var files = Directory.GetFiles(folder, "*.dll");
        Array.Sort(files, StringComparer.Ordinal);

        // The dummy assemblies refer to one another, so each is registered with a lookup the
        // others' readers share.
        var lookup = new DumpModuleLookup();
        var assemblies = new List<AssemblyDefinition>(files.Length);
        foreach (var file in files)
        {
            var module = ModuleDefinition.FromFile(file, new ModuleReaderParameters { ModuleResolver = lookup });
            lookup.Register(module);
            assemblies.Add(module.Assembly);
        }

        return assemblies;
    }

    /// <summary>Hands AsmResolver the already-opened module when one dumped assembly names another.</summary>
    private sealed class DumpModuleLookup : INetModuleResolver
    {
        private readonly Dictionary<string, ModuleDefinition> _modules = new Dictionary<string, ModuleDefinition>(StringComparer.Ordinal);

        public void Register(ModuleDefinition module)
        {
            if (module.Name is { } name)
                _modules[name] = module;
        }

        public ModuleDefinition Resolve(string name)
            => _modules.TryGetValue(name, out var module) ? module : null;
    }

    /// <summary>Carries Il2CppInterop's messages into Kiln's log at the matching severity.</summary>
    private sealed class InteropLogBridge : ILogger
    {
        private readonly Logger _log;

        public InteropLogBridge(Logger log) => _log = log;

        public bool IsEnabled(LogLevel level)
            => level != LogLevel.None && (level > LogLevel.Debug || Kiln.Logging.Log.DebugEnabled);

        public void Log<TState>(LogLevel level, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            if (!IsEnabled(level))
                return;

            var text = formatter(state, exception);
            switch (level)
            {
                case LogLevel.Trace:
                case LogLevel.Debug:
                    _log.Debug(text);
                    break;
                case LogLevel.Warning:
                    _log.Warn(text);
                    break;
                case LogLevel.Error:
                case LogLevel.Critical:
                    _log.Error(text);
                    break;
                default:
                    _log.Info(text);
                    break;
            }
        }

        public IDisposable BeginScope<TState>(TState state) => NoScope.Instance;

        private sealed class NoScope : IDisposable
        {
            public static readonly NoScope Instance = new NoScope();

            public void Dispose()
            {
            }
        }
    }
}
