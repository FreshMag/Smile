using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Smile.API
{
    /// <summary>
    /// Quick access to the game's systems. Properties return <c>null</c> until the game is ready
    /// (see <see cref="ModBase.OnGameReady"/>).
    /// </summary>
    public static class Game
    {
        /// <summary>Matches, rounds, players, characters, hats.</summary>
        public static GameManager Manager => Get<GameManager>();
        /// <summary>Maps, playlists, power-ups on the map, boundaries.</summary>
        public static LevelManager Levels => Get<LevelManager>();
        /// <summary>Menus and canvases.</summary>
        public static UIManager Menus => Get<UIManager>();
        /// <summary>FMOD music and effects.</summary>
        public static AudioManager Sound => Get<AudioManager>();
        /// <summary>Options, match rules, keys.</summary>
        public static SettingsManager Settings => Get<SettingsManager>();
        /// <summary>Saved data.</summary>
        public static DataManager Data => Get<DataManager>();
        /// <summary>Particle effects.</summary>
        public static ParticleManager Particles => Get<ParticleManager>();
        /// <summary>Interface and player colors.</summary>
        public static ColorManager Colors => Get<ColorManager>();
        /// <summary>Slow motion, pauses, game time.</summary>
        public static TimeKeeper Clock => Get<TimeKeeper>();
        /// <summary>Camera.</summary>
        public static Camera3D View => Get<Camera3D>();

        /// <summary>True once the game has created its systems.</summary>
        public static bool IsReady => ModManager.IsGameReady;
        /// <summary>Current phase.</summary>
        public static GameManager.GameState State => Manager != null ? Manager.gameState : GameManager.GameState.Menu;
        /// <summary>True during a round, while players can move.</summary>
        public static bool IsPlaying => State == GameManager.GameState.Playing;
        /// <summary>Current map, or null.</summary>
        public static Level CurrentLevel => Levels != null ? Levels.level : null;
        /// <summary>Base mode of the current match.</summary>
        public static SettingsManager.MatchType MatchType => Settings.matchType;
        public static bool IsTeamMatch => Settings != null && Settings.teamMatch;

        private static readonly List<Player> none = new List<Player>();
        /// <summary>Every player in the match, bots included.</summary>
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

    /// <summary>Handy methods on the game's types.</summary>
    public static class GameExtensions
    {
        /// <summary>True for players controlled by a person. False for bots and for anyone replaced by the CPU.</summary>
        public static bool IsHuman(this Player player) =>
            player.playerType == PlayerType.Human && player.playerInput != null && player.playerInput.rewiredController != null;

        public static bool IsAlive(this Player player) => player.actorState == Actor.ActorState.Alive;

        /// <summary>True if the player has the power-up.</summary>
        public static bool Has(this Player player, PowerupType power) => (player.activePowerup & power) == power;

        /// <summary>The character's color.</summary>
        public static Color GetColor(this Player player) => player.character != null ? player.character.Color : Color.white;

        /// <summary>Shows a message above the player's head, in the style of the game's own alerts.</summary>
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
