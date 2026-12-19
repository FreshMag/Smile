using System;

namespace Smile.API
{
    /// <summary>A player is about to die. <see cref="Cancel"/> prevents the death.</summary>
    public sealed class PlayerDyingArgs
    {
        public Player Victim { get; internal set; }
        /// <summary>Who made the kill, or null (fall, hazard...).</summary>
        public Player Killer { get; internal set; }
        public Actor.DeathType Type { get; internal set; }
        public bool Cancel { get; set; }
    }

    /// <summary>A player has died.</summary>
    public sealed class PlayerDiedArgs
    {
        public Player Victim { get; internal set; }
        public Player Killer { get; internal set; }
        public Actor.DeathType Type { get; internal set; }
    }

    /// <summary>A player is about to receive a power-up. <see cref="Type"/> can be changed.</summary>
    public sealed class PowerupStartingArgs
    {
        public Player Player { get; internal set; }
        public PowerupType Type { get; set; }
        public bool Cancel { get; set; }
    }

    /// <summary>
    /// Game events. Subscribe in <see cref="ModBase.OnEnable"/> with <c>+=</c>; when the mod is turned off,
    /// subscriptions are removed by themselves. Mods receive events in load order.
    /// </summary>
    public sealed class ModEvents
    {
        internal ModEvents(ModContext context) { }

        /// <summary>The game phase changed (previous, new).</summary>
        public event Action<GameManager.GameState, GameManager.GameState> StateChanged;

        /// <summary>A menu of the game or of a mod opens.</summary>
        public event Action<UIMenuBase> MenuOpened;
        public event Action<UIMenuBase> MenuClosed;

        /// <summary>A match starts; players haven't been created yet. True if it is a rematch.</summary>
        public event Action<bool> MatchStarting;
        /// <summary>A player (or bot) was created for the match.</summary>
        public event Action<Player> PlayerCreated;
        /// <summary>The map is loaded; enemies, power-ups and bot paths haven't been worked out yet.</summary>
        public event Action<Level> LevelLoaded;
        /// <summary>A player is placed on the map, on every round and every respawn.</summary>
        public event Action<Player> PlayerSpawned;
        /// <summary>Round introduction, before the start.</summary>
        public event Action RoundStarting;
        /// <summary>Go! Players can move.</summary>
        public event Action RoundStarted;
        public event Action RoundEnded;
        /// <summary>Someone won the match.</summary>
        public event Action MatchEnded;
        /// <summary>Back to the main menu.</summary>
        public event Action MatchExited;

        public event Action Paused;
        public event Action Resumed;

        /// <summary>A player is about to die: this can be canceled.</summary>
        public event Action<PlayerDyingArgs> PlayerDying;
        public event Action<PlayerDiedArgs> PlayerDied;
        /// <summary>A boomerang was thrown.</summary>
        public event Action<Player> DiscThrown;
        public event Action<Player> PlayerDashed;

        /// <summary>A player is about to receive a power-up: it can be changed or canceled.</summary>
        public event Action<PowerupStartingArgs> PowerupStarting;
        public event Action<Player, PowerupType> PowerupStarted;
        /// <summary>A power-up is no longer active on the player.</summary>
        public event Action<Player, PowerupType> PowerupEnded;

        internal void Clear()
        {
            StateChanged = null; MenuOpened = null; MenuClosed = null; MatchStarting = null; PlayerCreated = null;
            LevelLoaded = null; PlayerSpawned = null; RoundStarting = null; RoundStarted = null; RoundEnded = null;
            MatchEnded = null; MatchExited = null; Paused = null; Resumed = null; PlayerDying = null; PlayerDied = null;
            DiscThrown = null; PlayerDashed = null; PowerupStarting = null; PowerupStarted = null; PowerupEnded = null;
        }

        // ---- Sending: every handler is isolated, an error in one mod doesn't stop the others ----

        internal static void RaiseStateChanged(GameManager.GameState a, GameManager.GameState b) => Send("StateChanged", e => e.StateChanged, a, b);
        internal static void RaiseMenuOpened(UIMenuBase m) => Send("MenuOpened", e => e.MenuOpened, m);
        internal static void RaiseMenuClosed(UIMenuBase m) => Send("MenuClosed", e => e.MenuClosed, m);
        internal static void RaiseMatchStarting(bool rematch) => Send("MatchStarting", e => e.MatchStarting, rematch);
        internal static void RaisePlayerCreated(Player p) => Send("PlayerCreated", e => e.PlayerCreated, p);
        internal static void RaiseLevelLoaded(Level l) => Send("LevelLoaded", e => e.LevelLoaded, l);
        internal static void RaisePlayerSpawned(Player p) => Send("PlayerSpawned", e => e.PlayerSpawned, p);
        internal static void RaiseRoundStarting() => Send("RoundStarting", e => e.RoundStarting);
        internal static void RaiseRoundStarted() => Send("RoundStarted", e => e.RoundStarted);
        internal static void RaiseRoundEnded() => Send("RoundEnded", e => e.RoundEnded);
        internal static void RaiseMatchEnded() => Send("MatchEnded", e => e.MatchEnded);
        internal static void RaiseMatchExited() => Send("MatchExited", e => e.MatchExited);
        internal static void RaisePaused() => Send("Paused", e => e.Paused);
        internal static void RaiseResumed() => Send("Resumed", e => e.Resumed);
        internal static void RaisePlayerDying(PlayerDyingArgs a) => Send("PlayerDying", e => e.PlayerDying, a);
        internal static void RaisePlayerDied(PlayerDiedArgs a) => Send("PlayerDied", e => e.PlayerDied, a);
        internal static void RaiseDiscThrown(Player p) => Send("DiscThrown", e => e.DiscThrown, p);
        internal static void RaisePlayerDashed(Player p) => Send("PlayerDashed", e => e.PlayerDashed, p);
        internal static void RaisePowerupStarting(PowerupStartingArgs a) => Send("PowerupStarting", e => e.PowerupStarting, a);
        internal static void RaisePowerupStarted(Player p, PowerupType t) => Send("PowerupStarted", e => e.PowerupStarted, p, t);
        internal static void RaisePowerupEnded(Player p, PowerupType t) => Send("PowerupEnded", e => e.PowerupEnded, p, t);

        private static void Each(string name, Func<ModEvents, Delegate> pick, Action<Delegate> call)
        {
            // A copy: a handler may turn mods on or off.
            var mods = new ModContainer[ModManager.Active.Count];
            for (int i = 0; i < mods.Length; i++) mods[i] = ModManager.Active[i];
            foreach (var mod in mods)
            {
                var handlers = pick(mod.Context.Events);
                if (handlers == null) continue;
                foreach (var handler in handlers.GetInvocationList())
                {
                    try { call(handler); }
                    catch (Exception e) { mod.ReportError("event " + name, e); }
                }
            }
        }

        private static void Send(string name, Func<ModEvents, Action> pick) => Each(name, pick, d => ((Action)d)());
        private static void Send<T>(string name, Func<ModEvents, Action<T>> pick, T a) => Each(name, pick, d => ((Action<T>)d)(a));
        private static void Send<T, U>(string name, Func<ModEvents, Action<T, U>> pick, T a, U b) => Each(name, pick, d => ((Action<T, U>)d)(a, b));
    }
}
