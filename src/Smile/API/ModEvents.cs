using System;

namespace Smile.API
{
    /// <summary>Un giocatore sta per morire. Con <see cref="Cancel"/> la morte viene evitata.</summary>
    public sealed class PlayerDyingArgs
    {
        public Player Victim { get; internal set; }
        /// <summary>Chi ha ucciso, o null (caduta, ostacolo...).</summary>
        public Player Killer { get; internal set; }
        public Actor.DeathType Type { get; internal set; }
        public bool Cancel { get; set; }
    }

    /// <summary>Un giocatore è morto.</summary>
    public sealed class PlayerDiedArgs
    {
        public Player Victim { get; internal set; }
        public Player Killer { get; internal set; }
        public Actor.DeathType Type { get; internal set; }
    }

    /// <summary>Un giocatore sta per ricevere un power-up. <see cref="Type"/> si può cambiare.</summary>
    public sealed class PowerupStartingArgs
    {
        public Player Player { get; internal set; }
        public PowerupType Type { get; set; }
        public bool Cancel { get; set; }
    }

    /// <summary>
    /// Eventi del gioco. Ci si iscrive in <see cref="ModBase.OnEnable"/> con <c>+=</c>; alla disattivazione della mod
    /// le iscrizioni vengono tolte da sole. Le mod ricevono gli eventi nell'ordine di caricamento.
    /// </summary>
    public sealed class ModEvents
    {
        internal ModEvents(ModContext context) { }

        /// <summary>È cambiata la fase di gioco (precedente, nuova).</summary>
        public event Action<GameManager.GameState, GameManager.GameState> StateChanged;

        /// <summary>Si apre un menu del gioco o di una mod.</summary>
        public event Action<UIMenuBase> MenuOpened;
        public event Action<UIMenuBase> MenuClosed;

        /// <summary>Parte una partita; i giocatori non sono ancora stati creati. Vero se è una rivincita.</summary>
        public event Action<bool> MatchStarting;
        /// <summary>Un giocatore (o bot) è stato creato per la partita.</summary>
        public event Action<Player> PlayerCreated;
        /// <summary>La mappa è caricata; nemici, power-up e percorsi dei bot non sono ancora stati calcolati.</summary>
        public event Action<Level> LevelLoaded;
        /// <summary>Un giocatore viene messo in campo, a ogni round e a ogni rinascita.</summary>
        public event Action<Player> PlayerSpawned;
        /// <summary>Presentazione del round, prima del via.</summary>
        public event Action RoundStarting;
        /// <summary>Via! I giocatori si possono muovere.</summary>
        public event Action RoundStarted;
        public event Action RoundEnded;
        /// <summary>Qualcuno ha vinto la partita.</summary>
        public event Action MatchEnded;
        /// <summary>Si torna al menu principale.</summary>
        public event Action MatchExited;

        public event Action Paused;
        public event Action Resumed;

        /// <summary>Un giocatore sta per morire: si può annullare.</summary>
        public event Action<PlayerDyingArgs> PlayerDying;
        public event Action<PlayerDiedArgs> PlayerDied;
        /// <summary>Lancio del boomerang riuscito.</summary>
        public event Action<Player> DiscThrown;
        public event Action<Player> PlayerDashed;

        /// <summary>Un giocatore sta per ricevere un power-up: si può cambiare o annullare.</summary>
        public event Action<PowerupStartingArgs> PowerupStarting;
        public event Action<Player, PowerupType> PowerupStarted;
        /// <summary>Un power-up non è più attivo sul giocatore.</summary>
        public event Action<Player, PowerupType> PowerupEnded;

        internal void Clear()
        {
            StateChanged = null; MenuOpened = null; MenuClosed = null; MatchStarting = null; PlayerCreated = null;
            LevelLoaded = null; PlayerSpawned = null; RoundStarting = null; RoundStarted = null; RoundEnded = null;
            MatchEnded = null; MatchExited = null; Paused = null; Resumed = null; PlayerDying = null; PlayerDied = null;
            DiscThrown = null; PlayerDashed = null; PowerupStarting = null; PowerupStarted = null; PowerupEnded = null;
        }

        // ---- Invio: ogni gestore è isolato, un errore in una mod non ferma le altre ----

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
            // Copia: un gestore può attivare o disattivare mod.
            var mods = new ModContainer[ModManager.Active.Count];
            for (int i = 0; i < mods.Length; i++) mods[i] = ModManager.Active[i];
            foreach (var mod in mods)
            {
                var handlers = pick(mod.Context.Events);
                if (handlers == null) continue;
                foreach (var handler in handlers.GetInvocationList())
                {
                    try { call(handler); }
                    catch (Exception e) { mod.ReportError("evento " + name, e); }
                }
            }
        }

        private static void Send(string name, Func<ModEvents, Action> pick) => Each(name, pick, d => ((Action)d)());
        private static void Send<T>(string name, Func<ModEvents, Action<T>> pick, T a) => Each(name, pick, d => ((Action<T>)d)(a));
        private static void Send<T, U>(string name, Func<ModEvents, Action<T, U>> pick, T a, U b) => Each(name, pick, d => ((Action<T, U>)d)(a, b));
    }
}
