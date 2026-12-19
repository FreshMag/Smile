using System;
using System.IO;
using BepInEx;
using Smile.API;
using Smile.Dev;
using Smile.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Smile
{
    /// <summary>Entry point: BepInEx loads this class, which starts the mod manager.</summary>
    [BepInPlugin("boomerangfu.smile", "Smile", Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        /// <summary>Smile version, compared with <c>minSmileVersion</c> in mod.json.</summary>
        public const string Version = BuildInfo.Version;

        internal static ModLogger Log { get; private set; }

        private void Awake()
        {
            Log = new ModLogger("Smile");
            Application.logMessageReceived += ErrorWatcher.OnLog;
            UpdateFiles.Clean(Paths.GameRootPath);
            GameHooks.Install(Log);
            SceneManager.sceneLoaded += (scene, mode) => AssetSwap.MarkAllDirty();

            // The game destroys objects it doesn't know when the scene changes: the mod engine lives on a hidden one.
            var driver = new GameObject("Smile") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(driver);
            driver.AddComponent<Driver>();

            ModManager.Initialize(Path.Combine(Paths.GameRootPath, "Mods"), Log);
        }

        /// <summary>Runs Smile code without letting exceptions reach the game.</summary>
        internal static void Guard(string where, Action action)
        {
            try { action(); }
            catch (Exception e) { Log.Exception(where, e); }
        }

        private sealed class Driver : MonoBehaviour
        {
            private void Update()
            {
                Guard("events", GameHooks.Update);
                ModManager.Update();
                Guard("power-ups", PowerupSystem.Update);
                Guard("game modes", GameModeSystem.Update);
                Guard("audio", AudioSystem.Update);
                Guard("graphics", AssetSwap.Flush);
                Guard("messages", Toasts.Update);
                Guard("tools", DevTools.Update);
            }

            private void LateUpdate() => ModManager.LateUpdate();
            private void FixedUpdate() => ModManager.FixedUpdate();
        }
    }

    /// <summary>
    /// Errors in mod patches and coroutines reach Unity without going through Smile:
    /// the trace tells which mod is responsible, so the error limit applies to them too.
    /// </summary>
    internal static class ErrorWatcher
    {
        private static bool inside;

        public static void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Exception || inside) return;
            inside = true;
            try
            {
                foreach (var mod in ModManager.Active)
                {
                    if (mod.Assembly == null || !Mentions(mod, stack)) continue;
                    mod.ReportError("patch or coroutine", new Exception(message + "\n" + stack));
                    break;
                }
            }
            finally { inside = false; }
        }

        private static bool Mentions(ModContainer mod, string stack)
        {
            foreach (var t in mod.TypeNames)
                if (stack.Contains(t + ".") || stack.Contains(t + ":") || stack.Contains(t + "+") || stack.Contains(t + "/")) return true;
            return false;
        }
    }
}
