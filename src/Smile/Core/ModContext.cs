using System;
using System.Collections.Generic;
using Smile.API;

namespace Smile
{
    /// <summary>Everything that belongs to a single mod. Turning the mod off means emptying this object.</summary>
    internal sealed class ModContext
    {
        public readonly ModContainer Owner;
        public readonly ModManifest Manifest;
        public readonly string Folder;
        public readonly ModLogger Log;
        public readonly ModConfig Config;
        public readonly ModKeys Keys;
        public readonly ModPatches Patches;
        public readonly ModEvents Events;
        public readonly ModUI UI;
        public readonly ModAssets Assets;
        public readonly ModModels Models;
        public readonly ModAudio Audio;
        public readonly ModPowerups Powerups;
        public readonly ModGameModes GameModes;
        public readonly ModLang Lang;
        public bool Active;

        private readonly List<Action> undo = new List<Action>();
        private readonly List<Action> whenReady = new List<Action>();

        public ModContext(ModContainer owner)
        {
            Owner = owner;
            Manifest = owner.Manifest;
            Folder = owner.Folder;
            Log = new ModLogger(Manifest.Name);
            Config = new ModConfig(this);
            Keys = new ModKeys(this);
            Patches = new ModPatches(this);
            Events = new ModEvents(this);
            UI = new ModUI(this);
            Assets = new ModAssets(this);
            Models = new ModModels(this);
            Audio = new ModAudio(this);
            Powerups = new ModPowerups(this);
            GameModes = new ModGameModes(this);
            Lang = new ModLang(this);
        }

        /// <summary>Registers an action to run when the mod is turned off (in reverse order).</summary>
        public void OnUndo(Action action)
        {
            if (!Active) throw new InvalidOperationException(
                "Register things in OnEnable (or later), not in OnLoad or after OnDisable.");
            undo.Add(action);
        }

        /// <summary>
        /// Runs right away, or as soon as the game has created its menus. It lets mods add buttons and pages as early as OnEnable,
        /// which at startup is called before the game exists.
        /// </summary>
        public void WhenReady(Action action)
        {
            if (!Active) throw new InvalidOperationException("Register things in OnEnable (or later), not in OnLoad.");
            if (ModManager.IsGameReady) action(); else whenReady.Add(action);
        }

        public void NotifyReady()
        {
            foreach (var action in whenReady.ToArray()) Run("interface setup", action);
            whenReady.Clear();
        }

        public void UndoAll()
        {
            whenReady.Clear();
            for (int i = undo.Count - 1; i >= 0; i--)
            {
                try { undo[i](); }
                catch (Exception e) { Log.Exception("cleanup while turning off", e); }
            }
            undo.Clear();
        }

        /// <summary>Runs mod code: an exception is logged and reaches neither the game nor the other mods.</summary>
        public bool Run(string where, Action action)
        {
            try { action(); return true; }
            catch (Exception e) { Owner.ReportError(where, e); return false; }
        }
    }
}
