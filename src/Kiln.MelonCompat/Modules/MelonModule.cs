using System;
using System.IO;
using System.Reflection;
using MelonLoader.Logging;

namespace MelonLoader.Modules
{
    /// <summary>
    /// The base class of MelonLoader's own plug-in components (support modules, compatibility layers).
    /// </summary>
    /// <remarks>
    /// Kiln never discovers or loads MelonLoader modules; its extensions are <c>IKilnExtension</c>s.
    /// The class exists so that code referring to it resolves. A module somebody constructs by hand
    /// behaves sensibly (its name, assembly and logger come from the class's own assembly) but
    /// <see cref="OnInitialize"/> is never called by Kiln.
    /// </remarks>
    public abstract class MelonModule
    {
        private MelonLogger.Instance _logger;
        private Info _info;

        public string Name => Assembly.GetName().Name;
        public Assembly Assembly => GetType().Assembly;
        public Info ModuleInfo => _info ??= new Info(Assembly.Location);
        protected MelonLogger.Instance LoggerInstance => _logger ??= new MelonLogger.Instance(Name, ColorARGB.Magenta);

        protected MelonModule() { }

        /// <summary>Never called by Kiln; see the remarks on the class.</summary>
        public virtual void OnInitialize() { }

        /// <summary>Calls a method of the module by name, or returns null if it has none by that name.</summary>
        public object SendMessage(string name, params object[] arguments)
        {
            MethodInfo method = GetType().GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            return method?.Invoke(method.IsStatic ? null : this, arguments);
        }

        public class Info
        {
            public readonly string fullPath;

            internal Info(string path)
            {
                fullPath = string.IsNullOrEmpty(path) ? path : Path.GetFullPath(path);
            }
        }
    }
}

namespace MelonLoader
{
    /// <summary>
    /// What MelonLoader's engine support module calls back into. Kiln's engine modules use Kiln's own
    /// contract, so nothing implements or calls this interface here; it exists so that references resolve.
    /// </summary>
    public interface ISupportModule_From
    {
        void OnApplicationLateStart();
        void OnSceneWasLoaded(int buildIndex, string sceneName);
        void OnSceneWasInitialized(int buildIndex, string sceneName);
        void OnSceneWasUnloaded(int buildIndex, string sceneName);
        void Update();
        void FixedUpdate();
        void LateUpdate();
        void OnGUI();
        void Quit();
        void DefiniteQuit();
        void SetInteropSupportInterface(InteropSupport.Interface interop);
    }

    /// <summary>
    /// What MelonLoader's engine support module offers the loader. Nothing implements or calls this
    /// interface under Kiln; it exists so that references resolve.
    /// </summary>
    public interface ISupportModule_To
    {
        object StartCoroutine(System.Collections.IEnumerator coroutine);
        void StopCoroutine(object coroutineToken);
        void UnityDebugLog(string msg);
    }
}
