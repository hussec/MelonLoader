using System;

namespace UnityEngine
{
    /// <summary>The engine's log. The fake player has no log file of its own to offer managed code, so lines go to its console.</summary>
    public static class Debug
    {
        public static void Log(object message) => Console.WriteLine("UnityPlayer: [log] " + message);
        public static void LogWarning(object message) => Console.WriteLine("UnityPlayer: [warning] " + message);
        public static void LogError(object message) => Console.WriteLine("UnityPlayer: [error] " + message);
        public static void LogException(Exception exception) => Console.WriteLine("UnityPlayer: [error] " + exception);
    }

    public static class Application
    {
        internal static bool QuitRequested;

        public static string unityVersion => "2022.3.0f1";
        public static bool isPlaying => true;

        /// <summary>Ends the session after the current frame.</summary>
        public static void Quit() => QuitRequested = true;
    }

    /// <summary>A clock that advances by a fixed step per frame, so a session plays the same way every time.</summary>
    public static class Time
    {
        public const float Step = 0.02f;

        public static int frameCount { get; internal set; }
        public static float time { get; internal set; }
        public static float deltaTime => Step;
    }
}
