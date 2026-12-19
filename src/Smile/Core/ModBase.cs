using Smile.API;

namespace Smile
{
    /// <summary>
    /// Base class of every mod. Everything registered through the properties below
    /// (patches, events, buttons, power-ups, sounds...) belongs to the mod and is undone
    /// automatically when the mod is turned off.
    /// </summary>
    public abstract class ModBase
    {
        internal ModContext Context { get; set; }

        /// <summary>Data from <c>mod.json</c>.</summary>
        public ModManifest Manifest => Context.Manifest;
        /// <summary>The mod's folder.</summary>
        public string Folder => Context.Folder;
        /// <summary>True between OnEnable and OnDisable.</summary>
        public bool IsActive => Context.Active;

        public ModLogger Log => Context.Log;
        /// <summary>Settings saved in <c>config.json</c> and shown in the Mods menu.</summary>
        public ModConfig Config => Context.Config;
        /// <summary>The mod's keys, which players can change in the Mods menu.</summary>
        public ModKeys Keys => Context.Keys;
        /// <summary>Harmony patches on game methods.</summary>
        public ModPatches Patches => Context.Patches;
        /// <summary>Game events: matches, rounds, players, power-ups, menus.</summary>
        public ModEvents Events => Context.Events;
        /// <summary>Buttons, pages, on-screen messages.</summary>
        public ModUI UI => Context.UI;
        /// <summary>The mod's files, and replacement of textures, sprites and models.</summary>
        public ModAssets Assets => Context.Assets;
        /// <summary>3D models attached to characters and placed in the scene.</summary>
        public ModModels Models => Context.Models;
        /// <summary>Music and sound effects.</summary>
        public ModAudio Audio => Context.Audio;
        /// <summary>Custom power-ups, and how often the existing ones appear.</summary>
        public ModPowerups Powerups => Context.Powerups;
        /// <summary>Custom game modes.</summary>
        public ModGameModes GameModes => Context.GameModes;
        /// <summary>Translated text.</summary>
        public ModLang Lang => Context.Lang;

        /// <summary>Called only once, before the mod is first turned on. Define settings and keys here.</summary>
        protected internal virtual void OnLoad() { }
        /// <summary>Called every time the mod is turned on. Register patches, events and buttons here.</summary>
        protected internal virtual void OnEnable() { }
        /// <summary>Called when the game's systems are ready (right away, if the mod is turned on while the game is running).</summary>
        protected internal virtual void OnGameReady() { }
        /// <summary>Called when the mod is turned off, before Smile undoes what it registered.</summary>
        protected internal virtual void OnDisable() { }
        /// <summary>Every frame.</summary>
        protected internal virtual void OnUpdate() { }
        /// <summary>Every frame, after all Updates.</summary>
        protected internal virtual void OnLateUpdate() { }
        /// <summary>Every physics step.</summary>
        protected internal virtual void OnFixedUpdate() { }
    }

    /// <summary>Mod without a DLL: only applies the contents of <c>assets/replace</c>.</summary>
    internal sealed class ContentMod : ModBase { }
}
