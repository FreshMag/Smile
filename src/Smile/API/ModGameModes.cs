using System;
using System.Collections.Generic;
using UnityEngine;

namespace Smile.API
{
    /// <summary>
    /// A mod's game mode. It builds on an existing mode and changes its rules and flow.
    /// Register it with <see cref="ModGameModes.Add"/> and it appears on the "Game mode" screen.
    /// </summary>
    public abstract class GameMode
    {
        internal ModContext Owner;

        /// <summary>Name shown (or translation key).</summary>
        public abstract string Name { get; }
        public virtual string Description => "";
        /// <summary>The game's mode it is based on.</summary>
        public virtual SettingsManager.MatchType BaseType => SettingsManager.MatchType.DeathMatch;
        public virtual bool Teams => false;

        /// <summary>
        /// Changes the rules for this match. The player's own rules come back when the match is left.
        /// </summary>
        public virtual void ConfigureRules(MatchSettings rules) { }

        public virtual void OnMatchStart() { }
        /// <summary>The round starts: players can move.</summary>
        public virtual void OnRoundStart() { }
        /// <summary>Every frame during the round.</summary>
        public virtual void OnUpdate() { }
        public virtual void OnPlayerDied(PlayerDiedArgs death) { }
        public virtual void OnRoundEnd() { }
        public virtual void OnMatchEnd() { }
        /// <summary>The match was left or the mod was turned off: restore here whatever was changed.</summary>
        public virtual void OnExit() { }

        /// <summary>Ends the current round right away.</summary>
        protected void EndRound()
        {
            if (Game.IsPlaying) Game.Manager.EndRound();
        }
    }

    public sealed class ModGameModes
    {
        private readonly ModContext context;
        internal ModGameModes(ModContext context) { this.context = context; }

        /// <summary>Mode of the match in progress, or null if it is one of the game's own.</summary>
        public static GameMode Current => GameModeSystem.Running;

        /// <summary>Adds a mode to the "Game mode" screen.</summary>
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
        /// <summary>Chosen in the menu, waiting for the match to begin.</summary>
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
            if (mode != null) mode.Owner.Run("mode " + mode.Name + ", " + where, () => action(mode));
        }

        private static void Stop()
        {
            Call("exit", m => m.OnExit());
            Running = null;
            if (playerRules != null) Game.Settings.MatchSettings = playerRules;
            playerRules = null;
        }

        public static void OnMatchStarting()
        {
            // In a rematch the mode is already running and the rules have already been changed.
            if (Running != null && Running != Selected) Stop();
            if (Selected == null) return;
            if (Running == null)
            {
                Running = Selected;
                // The mode works on a copy: the rules saved by the player are left alone.
                playerRules = Game.Settings.MatchSettings;
                var copy = JsonUtility.FromJson<MatchSettings>(JsonUtility.ToJson(playerRules));
                Game.Settings.MatchSettings = copy;
                Call("rules", m => m.ConfigureRules(copy));
            }
            Call("match start", m => m.OnMatchStart());
        }

        public static void OnRoundStarted() => Call("round start", m => m.OnRoundStart());
        public static void OnPlayerDied(PlayerDiedArgs args) => Call("death", m => m.OnPlayerDied(args));
        public static void OnRoundEnded() => Call("round end", m => m.OnRoundEnd());
        public static void OnMatchEnded() => Call("match end", m => m.OnMatchEnd());
        public static void OnMatchExited() { if (Running != null) Stop(); Selected = null; }

        public static void Update()
        {
            if (Running == null || !Game.IsPlaying) return;
            try { Running.OnUpdate(); }
            catch (Exception e) { Running.Owner.Owner.ReportError("mode " + Running.Name, e); }
        }
    }
}
