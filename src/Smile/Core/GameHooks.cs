using System;
using System.Collections;
using System.Collections.Generic;
using Smile.API;
using Smile.UI;
using HarmonyLib;
using I2.Loc;
using UnityEngine;

namespace Smile
{
    /// <summary>Patch di Smile: trasformano i punti chiave del gioco in eventi per le mod.</summary>
    internal static class GameHooks
    {
        private static Harmony harmony;
        private static ModLogger log;
        private static GameManager.GameState lastState = GameManager.GameState.Menu;
        private static bool roundPending;
        private static readonly Dictionary<Player, PowerupType> lastPowers = new Dictionary<Player, PowerupType>();

        public static void Install(ModLogger logger)
        {
            log = logger;
            harmony = new Harmony("boomerangfu.smile");
            After(typeof(UIManager), "Init", nameof(AfterUiInit));
            After(typeof(UIManager), "PushMenu", nameof(AfterPushMenu));
            Before(typeof(UIManager), "PopMenu", nameof(BeforePopMenu));
            After(typeof(UIManager), "PopMenu", nameof(AfterPopMenu));
            Before(typeof(GameManager), "StartMatch", nameof(BeforeStartMatch));
            After(typeof(GameManager), "CreatePlayer", nameof(AfterCreatePlayer));
            Before(typeof(LevelManager), "InitNewLevel", nameof(BeforeInitNewLevel));
            After(typeof(Player), "Init", nameof(AfterPlayerInit));
            Before(typeof(GameManager), "StartRound", nameof(BeforeStartRound));
            Before(typeof(GameManager), "EndRound", nameof(BeforeEndRound));
            Before(typeof(GameManager), "EndMatch", nameof(BeforeEndMatch));
            After(typeof(GameManager), "ExitMatch", nameof(AfterExitMatch));
            After(typeof(GameManager), "Pause", nameof(AfterPause));
            After(typeof(GameManager), "Unpause", nameof(AfterUnpause));
            Before(typeof(Player), "Die", nameof(BeforeDie));
            After(typeof(Player), "Die", nameof(AfterDie));
            After(typeof(Player), "ThrowDisc", nameof(AfterThrowDisc));
            After(typeof(Player), "Dash", nameof(AfterDash));
            Before(typeof(Player), "StartPowerup", nameof(BeforeStartPowerup));
            After(typeof(LocalizationManager), "TryGetTranslation", typeof(GameTexts), nameof(GameTexts.AfterGetTranslation));
            PowerupSystem.Install();
            GameModeSystem.Install();
            AudioSystem.Install();
        }

        /// <summary>Se un aggiornamento del gioco sposta un metodo, si perde solo quell'evento e non tutto Smile.</summary>
        internal static void Before(Type type, string method, Type handlerType, string handler, Type[] arguments = null) => Patch(type, method, handlerType, handler, true, arguments);
        internal static void After(Type type, string method, Type handlerType, string handler, Type[] arguments = null) => Patch(type, method, handlerType, handler, false, arguments);
        private static void Before(Type type, string method, string handler) => Patch(type, method, typeof(GameHooks), handler, true, null);
        private static void After(Type type, string method, string handler) => Patch(type, method, typeof(GameHooks), handler, false, null);

        private static void Patch(Type type, string method, Type handlerType, string handler, bool before, Type[] arguments)
        {
            try
            {
                var target = ModPatches.Find(type, method, arguments);
                var patch = new HarmonyMethod(AccessTools.DeclaredMethod(handlerType, handler));
                harmony.Patch(target, before ? patch : null, before ? null : patch);
            }
            catch (Exception e) { log.Error("Aggancio a " + type.Name + "." + method + " non riuscito: " + e.Message); }
        }

        // ---- Menu ----

        private static void AfterUiInit() => Plugin.Guard("avvio dell'interfaccia", () =>
        {
            MenuKit.Prepare();
            Toasts.Install();
            ModManager.MarkGameReady();
            ModsMenu.Install();
            GameModeMenu.Install();
            ModManager.NotifyGameReady();
        });

        private static void AfterPushMenu(UIMenuBase menu)
        {
            if (menu is UIMenuMatchSettings settings) Plugin.Guard("modalità delle mod", () => GameModeMenu.Update(settings));
            ModEvents.RaiseMenuOpened(menu);
        }

        private static void BeforePopMenu(UIManager __instance, out UIMenuBase __state) =>
            __state = __instance.menuStack.Count > 0 ? __instance.menuStack.Peek() : null;

        private static void AfterPopMenu(UIMenuBase __state) { if (__state != null) ModEvents.RaiseMenuClosed(__state); }

        // ---- Partita ----

        private static void BeforeStartMatch(bool rematch)
        {
            GameModeSystem.OnMatchStarting();
            ModEvents.RaiseMatchStarting(rematch);
        }

        private static void AfterCreatePlayer(GameManager __instance)
        {
            if (__instance.players.Count > 0) ModEvents.RaisePlayerCreated(__instance.players[__instance.players.Count - 1]);
        }

        private static void BeforeInitNewLevel(LevelManager __instance)
        {
            if (__instance.level != null) ModEvents.RaiseLevelLoaded(__instance.level);
        }

        private static void AfterPlayerInit(Player __instance)
        {
            if (__instance.gameObject.activeInHierarchy || Game.Manager.players.Contains(__instance)) ModEvents.RaisePlayerSpawned(__instance);
        }

        private static void BeforeStartRound() { roundPending = true; ModEvents.RaiseRoundStarting(); }
        private static void BeforeEndRound() { roundPending = false; GameModeSystem.OnRoundEnded(); ModEvents.RaiseRoundEnded(); }
        private static void BeforeEndMatch() { GameModeSystem.OnMatchEnded(); ModEvents.RaiseMatchEnded(); }

        private static void AfterExitMatch()
        {
            roundPending = false;
            lastPowers.Clear();
            // Il gioco chiama ExitMatch anche all'avvio, quando non c'è nessuna partita da cui uscire.
            if (Game.IsReady) { ModEvents.RaiseMatchExited(); GameModeSystem.OnMatchExited(); }
        }

        private static void AfterPause() => ModEvents.RaisePaused();
        private static void AfterUnpause() => ModEvents.RaiseResumed();

        // ---- Giocatori ----

        private static bool BeforeDie(Player __instance, Actor.DeathType deathType, out bool __state)
        {
            __state = __instance.actorState != Actor.ActorState.Dead;
            if (!__state) return true;
            var args = new PlayerDyingArgs { Victim = __instance, Killer = __instance.killer as Player, Type = deathType };
            ModEvents.RaisePlayerDying(args);
            if (args.Cancel) __state = false;
            return !args.Cancel;
        }

        private static void AfterDie(Player __instance, Actor.DeathType deathType, bool __state)
        {
            if (!__state || __instance.actorState != Actor.ActorState.Dead) return;
            var args = new PlayerDiedArgs { Victim = __instance, Killer = __instance.killer as Player, Type = deathType };
            GameModeSystem.OnPlayerDied(args);
            ModEvents.RaisePlayerDied(args);
        }

        private static void AfterThrowDisc(Player __instance, bool __result) { if (__result) ModEvents.RaiseDiscThrown(__instance); }
        private static void AfterDash(Player __instance, bool __result) { if (__result) ModEvents.RaisePlayerDashed(__instance); }

        private static bool BeforeStartPowerup(Player __instance, ref PowerupType newPowerup)
        {
            var args = new PowerupStartingArgs { Player = __instance, Type = newPowerup };
            ModEvents.RaisePowerupStarting(args);
            if (args.Cancel) return false;
            newPowerup = args.Type;
            // I power-up delle mod non sono nello switch del gioco: li attiva Smile.
            if (PowerupSystem.Start(__instance, newPowerup)) return false;
            return true;
        }

        // ---- Controlli a ogni frame ----

        public static void Update()
        {
            var manager = Game.Manager;
            if (!Game.IsReady || manager == null) return;

            var state = manager.gameState;
            if (state != lastState)
            {
                var previous = lastState;
                lastState = state;
                ModEvents.RaiseStateChanged(previous, state);
                if (state == GameManager.GameState.Playing && roundPending)
                {
                    roundPending = false;
                    GameModeSystem.OnRoundStarted();
                    ModEvents.RaiseRoundStarted();
                }
            }
            if (manager.players != null && manager.players.Count > 0) WatchPowers(manager.players);
        }

        /// <summary>
        /// Il gioco toglie i power-up in molti punti diversi (scadenza, morte, limite massimo...):
        /// confrontare lo stato a ogni frame è più affidabile che agganciarli tutti.
        /// </summary>
        private static void WatchPowers(List<Player> players)
        {
            for (int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (player == null) continue;
                lastPowers.TryGetValue(player, out var before);
                var now = player.activePowerup;
                if (now == before) continue;
                lastPowers[player] = now;
                foreach (var power in Split(before & ~now)) { PowerupSystem.OnEnded(player, power); ModEvents.RaisePowerupEnded(player, power); }
                foreach (var power in Split(now & ~before)) ModEvents.RaisePowerupStarted(player, power);
            }
        }

        internal static IEnumerable<PowerupType> Split(PowerupType flags)
        {
            for (int bit = 1; bit > 0; bit <<= 1)
                if (((int)flags & bit) != 0) yield return (PowerupType)bit;
        }
    }
}
