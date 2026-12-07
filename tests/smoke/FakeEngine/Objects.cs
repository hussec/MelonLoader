using System;
using System.Collections;
using System.Collections.Generic;

namespace UnityEngine
{
    [Flags]
    public enum HideFlags
    {
        None = 0,
        HideInHierarchy = 1,
        HideInInspector = 2,
        DontSaveInEditor = 4,
        NotEditable = 8,
        DontSaveInBuild = 16,
        DontUnloadUnusedAsset = 32,
        DontSave = DontSaveInEditor | DontSaveInBuild | DontUnloadUnusedAsset,
        HideAndDontSave = DontSave | HideInHierarchy | NotEditable,
    }

    /// <summary>Base of everything the engine owns. A destroyed object compares equal to null, as mods expect.</summary>
    public class Object
    {
        internal bool Destroyed;

        public string name { get; set; }
        public HideFlags hideFlags { get; set; }

        /// <summary>Asks for the object to be removed at the end of the current frame.</summary>
        public static void Destroy(Object target) => FakePlayer.QueueDestroy(target);

        public static void DontDestroyOnLoad(Object target)
        {
            var gameObject = target as GameObject ?? (target as Component)?.gameObject;
            if (gameObject != null)
                gameObject.Home = null;
        }

        private static bool IsGone(Object candidate) => ReferenceEquals(candidate, null) || candidate.Destroyed;

        public static bool operator ==(Object left, Object right)
            => IsGone(left) || IsGone(right) ? IsGone(left) && IsGone(right) : ReferenceEquals(left, right);

        public static bool operator !=(Object left, Object right) => !(left == right);

        public static implicit operator bool(Object target) => !IsGone(target);

        public override bool Equals(object other) => ReferenceEquals(this, other);
        public override int GetHashCode() => base.GetHashCode();
        public override string ToString() => name + " (" + GetType().Name + ")";
    }

    public sealed class GameObject : Object
    {
        internal readonly List<Component> Components = new List<Component>();

        /// <summary>The scene the object is unloaded with; null once it has been told to outlive scenes.</summary>
        internal SceneRecord Home;

        public GameObject() : this("New Game Object") { }

        public GameObject(string name)
        {
            this.name = name;
            transform = new Transform { Owner = this, name = name };
            Home = SceneManagement.SceneManager.Active;
            FakePlayer.Roots.Add(this);
        }

        public Transform transform { get; }

        public Component AddComponent(Type type)
        {
            if (type == null || !typeof(Component).IsAssignableFrom(type) || type.IsAbstract)
                throw new ArgumentException("AddComponent needs a concrete component type.");

            // Non-public constructors too: mods routinely keep their behaviours internal.
            var component = (Component)Activator.CreateInstance(type, true);
            component.Owner = this;
            component.name = name;
            Components.Add(component);

            FakePlayer.Send(component, "Awake");
            return component;
        }

        public T AddComponent<T>() where T : Component => (T)AddComponent(typeof(T));

        public Component GetComponent(Type type)
        {
            foreach (var component in Components)
                if (!component.Destroyed && type.IsInstanceOfType(component))
                    return component;
            return null;
        }

        public T GetComponent<T>() where T : Component => (T)GetComponent(typeof(T));
    }

    public class Component : Object
    {
        internal GameObject Owner;

        public GameObject gameObject => Owner;
        public Transform transform => Owner.transform;
    }

    public class Transform : Component
    {
        /// <summary>Every object in this engine is a root object, so this decides who is served last each frame.</summary>
        public void SetAsLastSibling()
        {
            if (FakePlayer.Roots.Remove(Owner))
                FakePlayer.Roots.Add(Owner);
        }

        public int GetSiblingIndex() => FakePlayer.Roots.IndexOf(Owner);
    }

    public class Behaviour : Component
    {
        public bool enabled { get; set; } = true;
    }

    public class MonoBehaviour : Behaviour
    {
        internal readonly List<Coroutine> Running = new List<Coroutine>();
        internal bool Started;

        public Coroutine StartCoroutine(IEnumerator routine)
        {
            if (routine == null)
                throw new NullReferenceException("routine is null");

            // As in the engine, the routine runs up to its first yield before this returns.
            var coroutine = new Coroutine(routine);
            Running.Add(coroutine);
            coroutine.Step();
            return coroutine;
        }

        public void StopCoroutine(Coroutine routine)
        {
            if (routine != null && Running.Remove(routine))
                routine.Finished = true;
        }

        public void StopAllCoroutines()
        {
            foreach (var coroutine in Running)
                coroutine.Finished = true;
            Running.Clear();
        }
    }

    public class YieldInstruction { }

    public sealed class WaitForSeconds : YieldInstruction
    {
        internal readonly float Seconds;

        public WaitForSeconds(float seconds) => Seconds = seconds;
    }

    public sealed class WaitForEndOfFrame : YieldInstruction { }

    /// <summary>
    /// A running coroutine. Stepped once per frame, after every Update. Understands the yields a short
    /// session needs: another enumerator (run to its end first), another coroutine (wait for it),
    /// WaitForSeconds on the fake clock, and anything else as "next frame".
    /// </summary>
    public sealed class Coroutine : YieldInstruction
    {
        private readonly Stack<IEnumerator> _nesting = new Stack<IEnumerator>();
        private Coroutine _awaited;
        private float _resumeAt;

        internal bool Finished;

        internal Coroutine(IEnumerator routine) => _nesting.Push(routine);

        internal void Step()
        {
            if (Finished)
                return;

            if (_awaited != null)
            {
                if (!_awaited.Finished)
                    return;
                _awaited = null;
            }

            if (Time.time < _resumeAt)
                return;

            while (_nesting.Count > 0)
            {
                var current = _nesting.Peek();

                bool more;
                try
                {
                    more = current.MoveNext();
                }
                catch (Exception failure)
                {
                    // The engine's way: report it in its own log and drop the coroutine.
                    Debug.LogException(failure);
                    Finished = true;
                    return;
                }

                if (!more)
                {
                    _nesting.Pop();
                    continue;
                }

                switch (current.Current)
                {
                    case IEnumerator nested:
                        _nesting.Push(nested);
                        continue;
                    case Coroutine other:
                        _awaited = other;
                        return;
                    case WaitForSeconds wait:
                        _resumeAt = Time.time + wait.Seconds;
                        return;
                    default:
                        return;
                }
            }

            Finished = true;
        }
    }
}
