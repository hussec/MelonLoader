using Kiln.Events;
using MelonLoader;

namespace Kiln.MelonCompat;

/// <summary>
/// Raises the MelonLoader-style static events from Kiln's signals.
/// </summary>
/// <remarks>
/// Only handlers that mods subscribe by hand travel through here. The virtual methods on a mod class
/// (OnUpdate and friends) are called by the mod's Kiln adapter instead, so they take part in Kiln's own
/// priority ordering alongside native Kiln addons.
/// </remarks>
internal static class EventBridge
{
    internal static void Connect()
    {
        KilnEvents.PreInitialise.Subscribe(MelonEvents.OnPreInitialization.Invoke);
        KilnEvents.GameStarting.Subscribe(MelonEvents.OnApplicationEarlyStart.Invoke);
        KilnEvents.ModsLoading.Subscribe(MelonEvents.OnPreModsLoaded.Invoke);
        KilnEvents.EngineConnecting.Subscribe(MelonEvents.OnPreSupportModule.Invoke);
        KilnEvents.Started.Subscribe(MelonEvents.OnApplicationStart.Invoke);
        KilnEvents.FirstFrame.Subscribe(MelonEvents.OnApplicationLateStart.Invoke);

        KilnEvents.Update.Subscribe(MelonEvents.OnUpdate.Invoke);
        KilnEvents.FixedUpdate.Subscribe(MelonEvents.OnFixedUpdate.Invoke);
        KilnEvents.LateUpdate.Subscribe(MelonEvents.OnLateUpdate.Invoke);
        KilnEvents.Gui.Subscribe(MelonEvents.OnGUI.Invoke);

        KilnEvents.SceneLoaded.Subscribe(MelonEvents.OnSceneWasLoaded.Invoke);
        KilnEvents.SceneReady.Subscribe(MelonEvents.OnSceneWasInitialized.Invoke);
        KilnEvents.SceneUnloaded.Subscribe(MelonEvents.OnSceneWasUnloaded.Invoke);

        KilnEvents.Quitting.Subscribe(MelonEvents.OnApplicationQuit.Invoke);
        KilnEvents.Quit.Subscribe(MelonEvents.OnApplicationDefiniteQuit.Invoke);

        KilnEvents.SettingsSaved.Subscribe(MelonPreferences.OnPreferencesSaved.Invoke);
        KilnEvents.SettingsLoaded.Subscribe(MelonPreferences.OnPreferencesLoaded.Invoke);
    }
}
