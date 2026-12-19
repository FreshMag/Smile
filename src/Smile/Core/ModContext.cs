using System;
using System.Collections.Generic;
using Smile.API;

namespace Smile
{
    /// <summary>Tutto ciò che appartiene a una singola mod. Disattivare la mod significa svuotare questo oggetto.</summary>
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

        /// <summary>Registra un'azione da eseguire alla disattivazione (in ordine inverso).</summary>
        public void OnUndo(Action action)
        {
            if (!Active) throw new InvalidOperationException(
                "Le registrazioni vanno fatte in OnEnable (o dopo), non in OnLoad o dopo OnDisable.");
            undo.Add(action);
        }

        /// <summary>
        /// Esegue subito, oppure appena il gioco ha creato i menu. Permette di aggiungere pulsanti e pagine già in OnEnable,
        /// che all'avvio viene chiamato prima che il gioco esista.
        /// </summary>
        public void WhenReady(Action action)
        {
            if (!Active) throw new InvalidOperationException("Le registrazioni vanno fatte in OnEnable (o dopo), non in OnLoad.");
            if (ModManager.IsGameReady) action(); else whenReady.Add(action);
        }

        public void NotifyReady()
        {
            foreach (var action in whenReady.ToArray()) Run("preparazione dell'interfaccia", action);
            whenReady.Clear();
        }

        public void UndoAll()
        {
            whenReady.Clear();
            for (int i = undo.Count - 1; i >= 0; i--)
            {
                try { undo[i](); }
                catch (Exception e) { Log.Exception("pulizia alla disattivazione", e); }
            }
            undo.Clear();
        }

        /// <summary>Esegue codice della mod: un'eccezione viene registrata e non raggiunge il gioco né le altre mod.</summary>
        public bool Run(string where, Action action)
        {
            try { action(); return true; }
            catch (Exception e) { Owner.ReportError(where, e); return false; }
        }
    }
}
