using System;
using System.Collections.Generic;
using System.Reflection;

namespace MelonLoader.InternalUtils;

/// <summary>
/// Recognises the methods Unity calls by name on scripts (Awake, Update, OnTriggerEnter and so on).
/// The engine finds those by reflection, so nothing in the game's code refers to them, which matters
/// when judging whether a method is ever called.
/// </summary>
public static class UnityMagicMethods
{
    private const string None = "";

    // Message name -> the parameter types Unity passes, as comma-separated full type names.
    private static readonly Dictionary<string, string> ScriptableObjectMessages = new Dictionary<string, string>
    {
        { "Awake", None }, { "OnDestroy", None }, { "OnDisable", None }, { "OnEnable", None },
    };

    private static readonly Dictionary<string, string> MonoBehaviourMessages = BuildBehaviourMessages();

    private static Dictionary<string, string> BuildBehaviourMessages()
    {
        var messages = new Dictionary<string, string>();

        foreach (string name in new[]
        {
            "Awake", "Start", "Update", "FixedUpdate", "LateUpdate", "OnEnable", "OnDisable", "OnDestroy",
            "OnGUI", "OnApplicationQuit", "OnAnimatorMove", "OnBecameInvisible", "OnBecameVisible",
            "OnConnectedToServer", "OnServerInitialized", "OnMouseDown", "OnMouseDrag", "OnMouseEnter",
            "OnMouseExit", "OnMouseOver", "OnMouseUp", "OnMouseUpAsButton", "OnParticleSystemStopped",
            "OnParticleTrigger", "OnParticleUpdateJobScheduled", "OnPostRender", "OnPreCull", "OnPreRender",
            "OnRenderObject", "OnTransformChildrenChanged", "OnTransformParentChanged", "OnWillRenderObject",
        })
            messages[name] = None;

        messages["OnAnimatorIK"] = "System.Int32";
        messages["OnApplicationFocus"] = "System.Boolean";
        messages["OnApplicationPause"] = "System.Boolean";
        messages["OnAudioFilterRead"] = "System.Single[],System.Int32";
        messages["OnJointBreak"] = "System.Single";
        messages["OnJointBreak2D"] = "UnityEngine.Joint2D";
        messages["OnControllerColliderHit"] = "UnityEngine.ControllerColliderHit";
        messages["OnParticleCollision"] = "UnityEngine.GameObject";
        messages["OnRenderImage"] = "UnityEngine.RenderTexture,UnityEngine.RenderTexture";

        foreach (string phase in new[] { "Enter", "Exit", "Stay" })
        {
            messages["OnCollision" + phase] = "UnityEngine.Collision";
            messages["OnCollision" + phase + "2D"] = "UnityEngine.Collision2D";
            messages["OnTrigger" + phase] = "UnityEngine.Collider";
            messages["OnTrigger" + phase + "2D"] = "UnityEngine.Collider2D";
        }

        // The legacy networking messages, still present in old engine versions.
        messages["OnDisconnectedFromServer"] = "UnityEngine.NetworkDisconnection";
        messages["OnFailedToConnect"] = "UnityEngine.NetworkConnectionError";
        messages["OnFailedToConnectToMasterServer"] = "UnityEngine.NetworkConnectionError";
        messages["OnMasterServerEvent"] = "UnityEngine.MasterServerEvent";
        messages["OnNetworkInstantiate"] = "UnityEngine.NetworkMessageInfo";
        messages["OnPlayerConnected"] = "UnityEngine.NetworkPlayer";
        messages["OnPlayerDisconnected"] = "UnityEngine.NetworkPlayer";
        messages["OnSerializeNetworkView"] = "UnityEngine.BitStream,UnityEngine.NetworkMessageInfo";

        return messages;
    }

    /// <summary>
    /// True for an instance method on a MonoBehaviour or ScriptableObject subclass whose name is one
    /// of Unity's messages and whose parameters are either none or exactly those Unity passes.
    /// </summary>
    public static bool IsUnityMagicMethod(MethodBase method)
    {
        if (method == null || method.IsStatic || method.IsAbstract || method.IsGenericMethod || method.IsConstructor)
            return false;

        Dictionary<string, string> messages = null;
        for (Type parent = method.DeclaringType?.BaseType; parent != null && messages == null; parent = parent.BaseType)
        {
            if (parent.FullName == "UnityEngine.MonoBehaviour")
                messages = MonoBehaviourMessages;
            else if (parent.FullName == "UnityEngine.ScriptableObject")
                messages = ScriptableObjectMessages;
        }

        if (messages == null || !messages.TryGetValue(method.Name, out string expected))
            return false;

        ParameterInfo[] parameters = method.GetParameters();
        if (parameters.Length == 0)
            return true;

        string[] expectedTypes = expected.Length == 0 ? new string[0] : expected.Split(',');
        if (parameters.Length != expectedTypes.Length)
            return false;

        for (int i = 0; i < parameters.Length; i++)
            if (parameters[i].ParameterType.FullName != expectedTypes[i])
                return false;
        return true;
    }
}
