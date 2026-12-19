using System.Collections.Generic;
using Smile;
using Smile.API;
using UnityEngine;

namespace Sprint
{
    /// <summary>Tenendo premuto il tasto, il personaggio corre.</summary>
    public sealed class SprintMod : ModBase
    {
        private static SprintMod mod;

        private KeyBind run;
        private ConfigEntry<float> speed;
        private ConfigEntry<bool> trail;
        private readonly Dictionary<Player, ParticleSystem> trails = new Dictionary<Player, ParticleSystem>();

        protected override void OnLoad()
        {
            mod = this;
            speed = Config.Slider("speed", 1.5f, 1.1f, 2f, 0.1f, "speed", "speed.help", "'x'0.0");
            trail = Config.Toggle("trail", true, "trail", "trail.help");
            run = Keys.Add("run", "run", KeyCode.Space, KeyCode.LeftShift, PadButton.LeftStick);
        }

        protected override void OnEnable() =>
            Patches.Postfix(typeof(Player), "GetMoveSpeed", nameof(AfterGetMoveSpeed));

        /// <summary>Il gioco chiede la velocità del giocatore a ogni passo della fisica: qui la si aumenta mentre corre.</summary>
        private static void AfterGetMoveSpeed(Player __instance, ref float __result)
        {
            if (mod.IsRunning(__instance)) __result *= mod.speed;
        }

        private bool IsRunning(Player player) =>
            // Mirare e richiamare il boomerang rallentano apposta: correre non deve annullarlo.
            !player.IsAiming && player.retrieveCharge <= 0f && run.IsHeld(player);

        protected override void OnUpdate()
        {
            foreach (var player in Game.Players)
            {
                if (player == null || !player.IsHuman()) continue;
                bool visible = trail && Game.IsPlaying && player.IsAlive() && !player.IsDisguised && !player.IsInManhole
                               && player.inputMove.sqrMagnitude > 0.01f && IsRunning(player);
                ShowTrail(player, visible);
            }
        }

        /// <summary>Riusa la scia del power-up della velocità, già colorata come il personaggio.</summary>
        private void ShowTrail(Player player, bool visible)
        {
            if (!trails.TryGetValue(player, out var effect) || effect == null)
            {
                if (!visible) return;
                effect = Object.Instantiate(player.moveFasterPFX, player.moveFasterPFX.transform.parent);
                effect.gameObject.SetActive(true);
                effect.Clear();
                trails[player] = Assets.Own(effect.gameObject).GetComponent<ParticleSystem>();
            }
            if (visible && !effect.isEmitting) effect.Play();
            else if (!visible && effect.isEmitting) effect.Stop();
        }

        protected override void OnDisable() => trails.Clear();
    }
}
