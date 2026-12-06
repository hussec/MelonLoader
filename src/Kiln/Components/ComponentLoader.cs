using System;
using System.IO;
using System.Reflection;
using Kiln.Logging;
#if NET6_0_OR_GREATER
using System.Runtime.Loader;
#endif

namespace Kiln.Components;

/// <summary>Loads one of Kiln's own component assemblies and returns the object it exposes.</summary>
internal static class ComponentLoader
{
    /// <summary>
    /// Loads <paramref name="path"/> and instantiates the class named by its <see cref="KilnComponentAttribute"/>.
    /// Returns null, having logged why, when anything about that fails.
    /// </summary>
    internal static T Load<T>(string path) where T : class
    {
        var file = Path.GetFileName(path);
        if (!File.Exists(path))
        {
            Log.Core.Error(file + " is missing from " + Path.GetDirectoryName(path) + ". Reinstalling " + KilnInfo.Name + " should restore it.");
            return null;
        }

        try
        {
#if NET6_0_OR_GREATER
            var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
#else
            var assembly = Assembly.LoadFrom(path);
#endif
            var marker = (KilnComponentAttribute[])assembly.GetCustomAttributes(typeof(KilnComponentAttribute), false);
            if (marker.Length == 0 || marker[0].Type == null)
                throw new InvalidOperationException("The assembly does not declare a component.");

            var instance = Activator.CreateInstance(marker[0].Type, true) as T;
            if (instance == null)
                throw new InvalidOperationException(marker[0].Type.FullName + " does not implement " + typeof(T).Name + ".");

            return instance;
        }
        catch (Exception failure)
        {
            while (failure is TargetInvocationException && failure.InnerException != null)
                failure = failure.InnerException;
            Log.Core.Error("Could not load " + file + ":", failure);
            return null;
        }
    }
}
