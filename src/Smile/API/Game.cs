using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Smile.API
{
    /// <summary>
    /// Accesso rapido ai sistemi del gioco. Le proprietà restituiscono <c>null</c> finché il gioco non è pronto
    /// (vedi <see cref="ModBase.OnGameReady"/>).
    /// </summary>
    public static class Game
    {
        /// <summary>Partite, round, giocatori, personaggi, cappelli.</summary>
        public static GameManager Manager => Get<GameManager>();
        /// <summary>Mappe, playlist, power-up in campo, confini.</summary>
        public static LevelManager Levels => Get<LevelManager>();
        /// <summary>Menu e canvas.</summary>
        public static UIManager Menus => Get<UIManager>();
        /// <summary>Musica ed effetti FMOD.</summary>
        public static AudioManager Sound => Get<AudioManager>();
        /// <summary>Opzioni, regole della partita, tasti.</summary>
        public static SettingsManager Settings => Get<SettingsManager>();
        /// <summary>Salvataggi.</summary>
        public static DataManager Data => Get<DataManager>();
        /// <summary>Effetti particellari.</summary>
        public static ParticleManager Particles => Get<ParticleManager>();
        /// <summary>Colori di interfaccia e giocatori.</summary>
        public static ColorManager Colors => Get<ColorManager>();
        /// <summary>Rallentatore, pause, tempo di gioco.</summary>
        public static TimeKeeper Clock => Get<TimeKeeper>();
        /// <summary>Telecamera.</summary>
        public static Camera3D View => Get<Camera3D>();

        /// <summary>Vero da quando il gioco ha creato i suoi sistemi.</summary>
        public static bool IsReady => ModManager.IsGameReady;
        /// <summary>Fase corrente.</summary>
        public static GameManager.GameState State => Manager != null ? Manager.gameState : GameManager.GameState.Menu;
        /// <summary>Vero durante il round, quando i giocatori si possono muovere.</summary>
        public static bool IsPlaying => State == GameManager.GameState.Playing;
        /// <summary>Mappa corrente, o null.</summary>
        public static Level CurrentLevel => Levels != null ? Levels.level : null;
        /// <summary>Modalità base della partita corrente.</summary>
        public static SettingsManager.MatchType MatchType => Settings.matchType;
        public static bool IsTeamMatch => Settings != null && Settings.teamMatch;

        private static readonly List<Player> none = new List<Player>();
        /// <summary>Tutti i giocatori della partita, bot compresi.</summary>
        public static IReadOnlyList<Player> Players => Manager != null && Manager.players != null ? Manager.players : none;
        public static IEnumerable<Player> Humans => Players.Where(p => p != null && p.IsHuman());
        public static IEnumerable<Player> Bots => Players.Where(p => p != null && !p.IsHuman());
        public static IEnumerable<Player> Alive => Players.Where(p => p != null && p.IsAlive());

        private static T Get<T>() where T : MonoBehaviour
        {
            if (Singleton<T>.InstanceExists) return Singleton<T>.Instance;
            return IsReady ? Singleton<T>.Instance : null;
        }
    }

    /// <summary>Metodi comodi sui tipi del gioco.</summary>
    public static class GameExtensions
    {
        /// <summary>Vero per i giocatori comandati da una persona. I bot e chi è stato sostituito dalla CPU danno falso.</summary>
        public static bool IsHuman(this Player player) =>
            player.playerType == PlayerType.Human && player.playerInput != null && player.playerInput.rewiredController != null;

        public static bool IsAlive(this Player player) => player.actorState == Actor.ActorState.Alive;

        /// <summary>Vero se il giocatore ha il power-up.</summary>
        public static bool Has(this Player player, PowerupType power) => (player.activePowerup & power) == power;

        /// <summary>Colore del personaggio.</summary>
        public static Color GetColor(this Player player) => player.character != null ? player.character.Color : Color.white;

        /// <summary>Mostra un messaggio sopra la testa del giocatore, con la grafica degli avvisi del gioco.</summary>
        public static void Say(this Player player, string text, float duration = 1.5f)
        {
            var bar = player.alertBar;
            if (bar == null || !player.IsAlive()) return;
            bar.icon.gameObject.SetActive(false);
            bar.SetBackgroundToPlayerColor();
            bar.StopAllCoroutines();
            bar.FollowPlayer();
            bar.text.color = Color.black;
            bar.text.text = text;
            bar.currentAlert = AlertBar.AlertType.PlayerID;
            bar.anim.ResetTrigger("Hide");
            bar.anim.SetTrigger("Show");
            bar.HideAlert(duration);
        }
    }
}
