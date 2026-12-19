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
    /// <summary>Punto di ingresso: BepInEx carica questa classe, che avvia il gestore delle mod.</summary>
    [BepInPlugin("boomerangfu.smile", "Smile", Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        /// <summary>Versione di Smile, confrontata con <c>minSmileVersion</c> in mod.json.</summary>
        public const string Version = BuildInfo.Version;

        internal static ModLogger Log { get; private set; }

        private void Awake()
        {
            Log = new ModLogger("Smile");
            Application.logMessageReceived += ErrorWatcher.OnLog;
            GameHooks.Install(Log);
            SceneManager.sceneLoaded += (scene, mode) => AssetSwap.MarkAllDirty();

            // Il gioco distrugge gli oggetti sconosciuti cambiando scena: il motore delle mod vive su un oggetto nascosto.
            var driver = new GameObject("Smile") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(driver);
            driver.AddComponent<Driver>();

            ModManager.Initialize(Path.Combine(Paths.GameRootPath, "Mods"), Log);
        }

        /// <summary>Esegue codice di Smile senza far arrivare eccezioni al gioco.</summary>
        internal static void Guard(string where, Action action)
        {
            try { action(); }
            catch (Exception e) { Log.Exception(where, e); }
        }

        private sealed class Driver : MonoBehaviour
        {
            private void Update()
            {
                Guard("eventi", GameHooks.Update);
                ModManager.Update();
                Guard("power-up", PowerupSystem.Update);
                Guard("modalità", GameModeSystem.Update);
                Guard("audio", AudioSystem.Update);
                Guard("grafica", AssetSwap.Flush);
                Guard("messaggi", Toasts.Update);
                Guard("strumenti", DevTools.Update);
            }

            private void LateUpdate() => ModManager.LateUpdate();
            private void FixedUpdate() => ModManager.FixedUpdate();
        }
    }

    /// <summary>
    /// Gli errori nelle patch e nelle coroutine delle mod arrivano a Unity senza passare da Smile:
    /// dalla traccia si risale alla mod responsabile, così vale anche per loro il limite di errori.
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
                    mod.ReportError("patch o coroutine", new Exception(message + "\n" + stack));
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
