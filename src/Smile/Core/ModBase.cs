using Smile.API;

namespace Smile
{
    /// <summary>
    /// Classe base di ogni mod. Tutto ciò che viene registrato tramite le proprietà qui sotto
    /// (patch, eventi, pulsanti, power-up, suoni...) appartiene alla mod e viene annullato
    /// automaticamente quando la mod viene disattivata.
    /// </summary>
    public abstract class ModBase
    {
        internal ModContext Context { get; set; }

        /// <summary>Dati di <c>mod.json</c>.</summary>
        public ModManifest Manifest => Context.Manifest;
        /// <summary>Cartella della mod.</summary>
        public string Folder => Context.Folder;
        /// <summary>Vero tra OnEnable e OnDisable.</summary>
        public bool IsActive => Context.Active;

        public ModLogger Log => Context.Log;
        /// <summary>Impostazioni salvate in <c>config.json</c> e mostrate nel menu Mods.</summary>
        public ModConfig Config => Context.Config;
        /// <summary>Tasti della mod, personalizzabili dal menu Mods.</summary>
        public ModKeys Keys => Context.Keys;
        /// <summary>Patch Harmony ai metodi del gioco.</summary>
        public ModPatches Patches => Context.Patches;
        /// <summary>Eventi del gioco: partite, round, giocatori, power-up, menu.</summary>
        public ModEvents Events => Context.Events;
        /// <summary>Pulsanti, pagine, messaggi a schermo.</summary>
        public ModUI UI => Context.UI;
        /// <summary>File della mod e sostituzione di texture, sprite, modelli.</summary>
        public ModAssets Assets => Context.Assets;
        /// <summary>Modelli 3D applicati a personaggi e scena.</summary>
        public ModModels Models => Context.Models;
        /// <summary>Musica ed effetti sonori.</summary>
        public ModAudio Audio => Context.Audio;
        /// <summary>Power-up personalizzati e probabilità di quelli esistenti.</summary>
        public ModPowerups Powerups => Context.Powerups;
        /// <summary>Modalità di gioco personalizzate.</summary>
        public ModGameModes GameModes => Context.GameModes;
        /// <summary>Testi tradotti.</summary>
        public ModLang Lang => Context.Lang;

        /// <summary>Chiamato una sola volta, prima della prima attivazione. Qui si definiscono impostazioni e tasti.</summary>
        protected internal virtual void OnLoad() { }
        /// <summary>Chiamato a ogni attivazione. Qui si registrano patch, eventi, pulsanti.</summary>
        protected internal virtual void OnEnable() { }
        /// <summary>Chiamato quando i sistemi del gioco sono pronti (subito, se la mod viene attivata a gioco avviato).</summary>
        protected internal virtual void OnGameReady() { }
        /// <summary>Chiamato alla disattivazione, prima che Smile annulli le registrazioni.</summary>
        protected internal virtual void OnDisable() { }
        /// <summary>Ogni frame.</summary>
        protected internal virtual void OnUpdate() { }
        /// <summary>Ogni frame, dopo tutti gli Update.</summary>
        protected internal virtual void OnLateUpdate() { }
        /// <summary>A ogni passo della fisica.</summary>
        protected internal virtual void OnFixedUpdate() { }
    }

    /// <summary>Mod senza DLL: applica solo i contenuti di <c>assets/replace</c>.</summary>
    internal sealed class ContentMod : ModBase { }
}
