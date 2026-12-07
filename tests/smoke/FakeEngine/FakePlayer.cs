using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine.SceneManagement;

namespace UnityEngine
{
    /// <summary>
    /// The player loop of the test double, and the short session the smoke test plays through it.
    /// UnityPlayer.c calls <see cref="Run"/> through the Mono embedding interface once the scripting
    /// runtime is up, which is where the real player would start loading the first scene.
    /// </summary>
    public static class FakePlayer
    {
        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>Every living object, in the order their behaviours are served each frame.</summary>
        internal static readonly List<GameObject> Roots = new List<GameObject>();

        private static readonly List<Object> Condemned = new List<Object>();
        private static readonly Dictionary<Type, Dictionary<string, MethodInfo>> Messages = new Dictionary<Type, Dictionary<string, MethodInfo>>();

        /// <summary>A script of the "game" itself, so Kiln's behaviour is never the only one being served.</summary>
        private sealed class SceneScript : MonoBehaviour
        {
            internal static int Updates;

            private void Update() => Updates++;
        }

        public static void Run()
        {
            Console.WriteLine("UnityPlayer: managed session starting");

            SceneManager.Open(0, "Boot", () => new GameObject("BootLogo").AddComponent<SceneScript>());
            Play(3);

            if (!Application.QuitRequested)
            {
                SceneManager.Open(1, "Menu", () => new GameObject("MenuCanvas").AddComponent<SceneScript>());
                Play(4);
            }

            // What a reader of the transcript, or the test script, can hold the session against.
            var survivors = new List<string>();
            foreach (var root in Roots)
                survivors.Add(root.name);
            Console.WriteLine("UnityPlayer: " + Time.frameCount + " frames played, " + SceneScript.Updates + " updates of the game's own scripts");
            Console.WriteLine("UnityPlayer: objects alive at quit, in serving order: " + string.Join(", ", survivors.ToArray()));

            Quit();
            Console.WriteLine("UnityPlayer: managed session over");
        }

        private static void Play(int frames)
        {
            for (var i = 0; i < frames && !Application.QuitRequested; i++)
                Frame();
        }

        private static void Frame()
        {
            Time.frameCount++;
            Time.time += Time.Step;

            foreach (var behaviour in Behaviours())
            {
                if (behaviour.Started)
                    continue;
                behaviour.Started = true;
                Send(behaviour, "Start");
            }

            Broadcast("FixedUpdate");
            Broadcast("Update");

            foreach (var behaviour in Behaviours())
                foreach (var coroutine in behaviour.Running.ToArray())
                {
                    coroutine.Step();
                    if (coroutine.Finished)
                        behaviour.Running.Remove(coroutine);
                }

            Broadcast("LateUpdate");

            // Immediate-mode GUI is asked to lay itself out and then to draw, so the message comes twice.
            Broadcast("OnGUI");
            Broadcast("OnGUI");

            Sweep();
        }

        private static void Quit()
        {
            Broadcast("OnApplicationQuit");

            foreach (var root in Roots.ToArray())
                Remove(root);
        }

        // ---- objects ---------------------------------------------------------------------------

        internal static void QueueDestroy(Object target)
        {
            if (target != null && !Condemned.Contains(target))
                Condemned.Add(target);
        }

        private static void Sweep()
        {
            var due = Condemned.ToArray();
            Condemned.Clear();

            foreach (var target in due)
            {
                if (target is GameObject gameObject)
                    Remove(gameObject);
                else if (target is Component component && !component.Destroyed)
                    Remove(component);
            }
        }

        internal static void DestroyObjectsOf(SceneRecord scene)
        {
            foreach (var root in Roots.ToArray())
                if (root.Home == scene)
                    Remove(root);
        }

        private static void Remove(GameObject gameObject)
        {
            if (gameObject.Destroyed)
                return;

            foreach (var component in gameObject.Components.ToArray())
                Remove(component);

            gameObject.transform.Destroyed = true;
            gameObject.Destroyed = true;
            Roots.Remove(gameObject);
        }

        private static void Remove(Component component)
        {
            // The component still counts as alive while it is being told, exactly the situation a
            // behaviour that wants to replace itself has to cope with in a real game.
            Send(component, "OnDestroy");
            component.Destroyed = true;
            (component as MonoBehaviour)?.StopAllCoroutines();
            component.Owner.Components.Remove(component);
        }

        // ---- messages --------------------------------------------------------------------------

        private static List<MonoBehaviour> Behaviours()
        {
            var found = new List<MonoBehaviour>();
            foreach (var root in Roots)
                foreach (var component in root.Components)
                    if (component is MonoBehaviour behaviour && !behaviour.Destroyed)
                        found.Add(behaviour);
            return found;
        }

        private static void Broadcast(string message)
        {
            foreach (var behaviour in Behaviours())
                if (!behaviour.Destroyed && behaviour.enabled)
                    Send(behaviour, message);
        }

        /// <summary>Calls the method named <paramref name="message"/> on <paramref name="target"/>, if its class declares one.</summary>
        internal static void Send(Component target, string message)
        {
            var method = Lookup(target.GetType(), message);
            if (method == null)
                return;

            try
            {
                method.Invoke(target, null);
            }
            catch (TargetInvocationException failure)
            {
                // A script that throws does not stop the frame; the engine notes it and moves on.
                Debug.LogException(failure.InnerException ?? failure);
            }
        }

        private static MethodInfo Lookup(Type type, string message)
        {
            if (!Messages.TryGetValue(type, out var known))
                Messages[type] = known = new Dictionary<string, MethodInfo>();

            if (!known.TryGetValue(message, out var method))
            {
                // Private messages on a base class count too, so walk up by hand.
                for (var current = type; method == null && current != null && current != typeof(MonoBehaviour); current = current.BaseType)
                    method = current.GetMethod(message, AnyInstance | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                known[message] = method;
            }

            return method;
        }
    }
}
