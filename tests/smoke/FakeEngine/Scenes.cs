using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace UnityEngine
{
    /// <summary>What the engine knows about one scene. A <see cref="SceneManagement.Scene"/> is only a handle to it.</summary>
    internal sealed class SceneRecord
    {
        public int Handle;
        public int BuildIndex;
        public string Name;
        public bool Loaded;
    }
}

namespace UnityEngine.Events
{
    public delegate void UnityAction<T0>(T0 first);
    public delegate void UnityAction<T0, T1>(T0 first, T1 second);
}

namespace UnityEngine.SceneManagement
{
    using UnityEngine.Events;

    public enum LoadSceneMode
    {
        Single = 0,
        Additive = 1,
    }

    public struct Scene
    {
        private readonly int m_Handle;

        internal Scene(int handle) => m_Handle = handle;

        private SceneRecord Record => SceneManager.Find(m_Handle);

        public int handle => m_Handle;
        public int buildIndex => Record?.BuildIndex ?? -1;
        public string name => Record?.Name;
        public bool isLoaded => Record?.Loaded ?? false;

        public bool IsValid() => Record != null;
    }

    public static class SceneManager
    {
        private static readonly List<SceneRecord> Known = new List<SceneRecord>();
        private static int s_nextHandle = 1;

        internal static SceneRecord Active { get; private set; }

        public static event UnityAction<Scene, LoadSceneMode> sceneLoaded;
        public static event UnityAction<Scene> sceneUnloaded;
        public static event UnityAction<Scene, Scene> activeSceneChanged;

        public static int sceneCount
        {
            get
            {
                var count = 0;
                foreach (var record in Known)
                    if (record.Loaded)
                        count++;
                return count;
            }
        }

        public static Scene GetActiveScene() => Active == null ? default(Scene) : new Scene(Active.Handle);

        internal static SceneRecord Find(int handle)
        {
            foreach (var record in Known)
                if (record.Handle == handle)
                    return record;
            return null;
        }

        /// <summary>
        /// Replaces whatever is loaded with one scene, in the order a single-mode load goes through: the old
        /// scene's objects go and its unload is announced, the new scene becomes the active one, its
        /// objects are created by <paramref name="populate"/>, and only then is the load announced.
        /// </summary>
        internal static void Open(int buildIndex, string name, Action populate)
        {
            var previous = Active;
            if (previous != null)
            {
                FakePlayer.DestroyObjectsOf(previous);
                previous.Loaded = false;
                Internal_SceneUnloaded(new Scene(previous.Handle));
            }

            var next = new SceneRecord { Handle = s_nextHandle++, BuildIndex = buildIndex, Name = name, Loaded = true };
            Known.Add(next);
            Active = next;

            Internal_ActiveSceneChanged(previous == null ? default(Scene) : new Scene(previous.Handle), new Scene(next.Handle));
            populate?.Invoke();
            Internal_SceneLoaded(new Scene(next.Handle), LoadSceneMode.Single);
        }

        // The three notifiers below are what Kiln intercepts. The real engine calls them from native
        // code; here the callers are managed, so they must never be inlined into them, or an
        // interception placed on the method itself would be bypassed.

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Internal_SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            var listeners = sceneLoaded;
            if (listeners != null)
                listeners(scene, mode);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Internal_SceneUnloaded(Scene scene)
        {
            var listeners = sceneUnloaded;
            if (listeners != null)
                listeners(scene);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Internal_ActiveSceneChanged(Scene previousActiveScene, Scene newActiveScene)
        {
            var listeners = activeSceneChanged;
            if (listeners != null)
                listeners(previousActiveScene, newActiveScene);
        }
    }
}
