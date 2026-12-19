using System;
using System.Collections.Generic;
using UnityEngine;

namespace Smile.API
{
    /// <summary>
    /// Modalità di gioco di una mod. Si appoggia a una modalità esistente e ne cambia regole e svolgimento.
    /// Si registra con <see cref="ModGameModes.Add"/> e compare nella schermata "Modalità di gioco".
    /// </summary>
    public abstract class GameMode
    {
        internal ModContext Owner;

        /// <summary>Nome mostrato (o chiave di traduzione).</summary>
        public abstract string Name { get; }
        public virtual string Description => "";
        /// <summary>Modalità del gioco su cui si basa.</summary>
        public virtual SettingsManager.MatchType BaseType => SettingsManager.MatchType.DeathMatch;
        public virtual bool Teams => false;

        /// <summary>
        /// Cambia le regole per questa partita. Quelle scelte dal giocatore tornano come prima all'uscita.
        /// </summary>
        public virtual void ConfigureRules(MatchSettings rules) { }

        public virtual void OnMatchStart() { }
        /// <summary>Via al round: i giocatori si possono muovere.</summary>
        public virtual void OnRoundStart() { }
        /// <summary>A ogni frame durante il round.</summary>
        public virtual void OnUpdate() { }
        public virtual void OnPlayerDied(PlayerDiedArgs death) { }
        public virtual void OnRoundEnd() { }
        public virtual void OnMatchEnd() { }
        /// <summary>Uscita dalla partita o mod disattivata: qui si ripristina ciò che è stato cambiato.</summary>
        public virtual void OnExit() { }

        /// <summary>Chiude subito il round in corso.</summary>
        protected void EndRound()
        {
            if (Game.IsPlaying) Game.Manager.EndRound();
        }
    }

    public sealed class ModGameModes
    {
        private readonly ModContext context;
        internal ModGameModes(ModContext context) { this.context = context; }

        /// <summary>Modalità della partita in corso, o null se è una di quelle del gioco.</summary>
        public static GameMode Current => GameModeSystem.Running;

        /// <summary>Aggiunge una modalità alla schermata "Modalità di gioco".</summary>
        public void Add(GameMode mode)
        {
            mode.Owner = context;
            GameModeSystem.Add(mode);
            context.OnUndo(() => GameModeSystem.Remove(mode));
        }
    }

    internal static class GameModeSystem
    {
        private static readonly List<GameMode> modes = new List<GameMode>();
        private static MatchSettings playerRules;

        public static IReadOnlyList<GameMode> Modes => modes;
        /// <summary>Scelta nel menu, in attesa che la partita cominci.</summary>
        public static GameMode Selected { get; private set; }
        public static GameMode Running { get; private set; }

        public static void Install()
        {
            foreach (var m in new[] { "UIResponse_DeathMatch", "UIResponse_TeamUp", "UIResponse_GoldenBoomerang", "UIResponse_HideAndSeek" })
                GameHooks.Before(typeof(UIMenuMatchSettings), m, typeof(GameModeSystem), nameof(BeforeVanillaChoice));
        }

        private static void BeforeVanillaChoice() => Selected = null;

        public static void Add(GameMode mode) => modes.Add(mode);

        public static void Remove(GameMode mode)
        {
            modes.Remove(mode);
            if (Selected == mode) Selected = null;
            if (Running == mode) Stop();
        }

        public static void Select(GameMode mode)
        {
            Selected = mode;
            Game.Settings.matchType = mode.BaseType;
            Game.Settings.teamMatch = mode.Teams;
        }

        private static void Call(string where, Action<GameMode> action)
        {
            var mode = Running;
            if (mode != null) mode.Owner.Run("modalità " + mode.Name + ", " + where, () => action(mode));
        }

        private static void Stop()
        {
            Call("uscita", m => m.OnExit());
            Running = null;
            if (playerRules != null) Game.Settings.MatchSettings = playerRules;
            playerRules = null;
        }

        public static void OnMatchStarting()
        {
            // In una rivincita la modalità è già in corso e le regole sono già cambiate.
            if (Running != null && Running != Selected) Stop();
            if (Selected == null) return;
            if (Running == null)
            {
                Running = Selected;
                // La modalità lavora su una copia: le regole salvate dal giocatore non vengono toccate.
                playerRules = Game.Settings.MatchSettings;
                var copy = JsonUtility.FromJson<MatchSettings>(JsonUtility.ToJson(playerRules));
                Game.Settings.MatchSettings = copy;
                Call("regole", m => m.ConfigureRules(copy));
            }
            Call("inizio partita", m => m.OnMatchStart());
        }

        public static void OnRoundStarted() => Call("inizio round", m => m.OnRoundStart());
        public static void OnPlayerDied(PlayerDiedArgs args) => Call("morte", m => m.OnPlayerDied(args));
        public static void OnRoundEnded() => Call("fine round", m => m.OnRoundEnd());
        public static void OnMatchEnded() => Call("fine partita", m => m.OnMatchEnd());
        public static void OnMatchExited() { if (Running != null) Stop(); Selected = null; }

        public static void Update()
        {
            if (Running == null || !Game.IsPlaying) return;
            try { Running.OnUpdate(); }
            catch (Exception e) { Running.Owner.Owner.ReportError("modalità " + Running.Name, e); }
        }
    }
}
