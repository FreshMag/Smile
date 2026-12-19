using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Smile.API
{
    /// <summary>Power-up created by a mod.</summary>
    public sealed class CustomPowerup
    {
        internal ModContext Owner;

        /// <summary>Internal name, unique within the mod.</summary>
        public string Id { get; internal set; }
        /// <summary>Name shown when it is picked up (or translation key).</summary>
        public string Name { get; internal set; }
        /// <summary>Value assigned by Smile: use it with <c>player.Has(...)</c> and <c>player.StartPowerup(...)</c>.</summary>
        public PowerupType Type { get; internal set; }

        public Sprite Icon { get; set; }
        public Color Color { get; set; } = Color.white;
        /// <summary>How often it is drawn. The game's own power-ups weigh 1; 0 = never.</summary>
        public int Weight { get; set; } = 1;
        /// <summary>Duration in seconds; 0 = until the round ends or the player dies, like the game's own.</summary>
        public float Duration { get; set; }

        /// <summary>Picked up.</summary>
        public Action<Player> OnStart { get; set; }
        /// <summary>Every frame, for each living player who has it.</summary>
        public Action<Player> OnUpdate { get; set; }
        /// <summary>Over: expired, lost on death or pushed out by another one.</summary>
        public Action<Player> OnEnd { get; set; }
    }

    /// <summary>Custom power-ups, and how often the existing ones are drawn.</summary>
    public sealed class ModPowerups
    {
        private readonly ModContext context;
        internal ModPowerups(ModContext context) { this.context = context; }

        /// <summary>Creates a power-up and adds it to the ones drawn during matches.</summary>
        /// <example><code>
        /// var p = Powerups.Add("giant", "Giant!", Assets.LoadSprite("giant.png"), Color.magenta);
        /// p.OnStart = player => Models.SetScale(player, 1.5f);
        /// p.OnEnd = player => Models.SetScale(player, 1f);
        /// </code></example>
        public CustomPowerup Add(string id, string name, Sprite icon, Color color)
        {
            var power = PowerupSystem.Register(context, id, name);
            power.Icon = icon;
            power.Color = color;
            context.OnUndo(() => PowerupSystem.Unregister(power));
            return power;
        }

        /// <summary>Changes how often one of the game's power-ups appears: 0 = never, 1 = normal, 3 = three times as often.</summary>
        public void SetWeight(PowerupType type, int weight)
        {
            PowerupSystem.SetWeight(context, type, weight);
            context.OnUndo(() => PowerupSystem.SetWeight(context, type, -1));
        }

        /// <summary>Gives a power-up right away, with icon and sound, as if it had been picked up.</summary>
        public void Give(Player player, PowerupType type)
        {
            if (player.alertBar != null) player.alertBar.ShowPowerup(type);
            Game.Sound.PlayOneShotAttached("event:/powerups/collect_power", player.gameObject);
            player.StartPowerup(type);
        }

        /// <summary>Removes a power-up.</summary>
        public void Remove(Player player, PowerupType type)
        {
            player.activePowerup &= ~type;
            player.powerupHistory.Remove(type);
        }

        /// <summary>Spawns a power-up on the map. With <see cref="PowerupType.None"/> it is a surprise, like the normal ones.</summary>
        public Powerup Spawn(Vector2 position, PowerupType type = PowerupType.None)
        {
            var go = UnityEngine.Object.Instantiate(Game.Manager.powerupPrefab, position, Quaternion.identity);
            Game.Manager.spawnedPowerups.Add(go);
            var powerup = go.GetComponent<Powerup>();
            powerup.power = type;
            return powerup;
        }
    }

    internal static class PowerupSystem
    {
        // Bits up to 0x10000 belong to the game; the sign bit is left out.
        private const int FirstBit = 17, LastBit = 30;

        private sealed class WeightChange { public ModContext Owner; public PowerupType Type; public int Weight; }
        private sealed class Timer { public Player Player; public CustomPowerup Power; public float End; }

        private static readonly List<CustomPowerup> all = new List<CustomPowerup>();
        private static readonly List<WeightChange> weights = new List<WeightChange>();
        private static readonly Dictionary<PowerupType, string> reserved = new Dictionary<PowerupType, string>();
        private static readonly List<Timer> timers = new List<Timer>();

        public static void Install()
        {
            GameHooks.After(typeof(LevelManager), "BuildPossiblePowerups", typeof(PowerupSystem), nameof(AfterBuildPossible));
            GameHooks.After(typeof(Powerup), "GetPowerupNameString", typeof(PowerupSystem), nameof(AfterGetName));
            GameHooks.Before(typeof(AlertBar), "ShowPowerup", typeof(PowerupSystem), nameof(BeforeAlert));
            GameHooks.Before(typeof(AlertBar), "GetPowerupColor", typeof(PowerupSystem), nameof(BeforeAlert));
            GameHooks.Before(typeof(PowerupBar), "Init", typeof(PowerupSystem), nameof(BeforeBar));
            GameHooks.Before(typeof(PowerupBar), "GetNumIcons", typeof(PowerupSystem), nameof(BeforeBar));
        }

        public static CustomPowerup Register(ModContext owner, string id, string name)
        {
            if (all.Any(p => p.Owner == owner && p.Id == id)) throw new ArgumentException("Power-up already added: " + id);
            var power = new CustomPowerup { Owner = owner, Id = id, Name = name, Type = PickBit(owner.Manifest.Id + "/" + id) };
            all.Add(power);
            return power;
        }

        /// <summary>A power-up that is turned back on gets the same bit; bits of disabled mods are reused only once the others run out.</summary>
        private static PowerupType PickBit(string key)
        {
            var bits = Enumerable.Range(FirstBit, LastBit - FirstBit + 1).Select(b => (PowerupType)(1 << b))
                .Where(t => all.All(p => p.Type != t)).ToList();
            if (bits.Count == 0) throw new InvalidOperationException("Too many mod power-ups active at once (14 at most)");
            var pick = bits.FirstOrDefault(t => reserved.TryGetValue(t, out var k) && k == key);
            if (pick == PowerupType.None) pick = bits.FirstOrDefault(t => !reserved.ContainsKey(t));
            if (pick == PowerupType.None) pick = bits[0];
            reserved[pick] = key;
            return pick;
        }

        public static void Unregister(CustomPowerup power)
        {
            foreach (var player in Game.Players)
            {
                if (player == null || !player.Has(power.Type)) continue;
                player.activePowerup &= ~power.Type;
                player.powerupHistory.Remove(power.Type);
                End(power, player);
            }
            timers.RemoveAll(t => t.Power == power);
            all.Remove(power);
            var levels = Game.Levels;
            if (levels != null && levels.possiblePowerups != null) levels.possiblePowerups.RemoveAll(p => p == power.Type);
        }

        public static void SetWeight(ModContext owner, PowerupType type, int weight)
        {
            weights.RemoveAll(w => w.Owner == owner && w.Type == type);
            if (weight >= 0) weights.Add(new WeightChange { Owner = owner, Type = type, Weight = weight });
        }

        private static CustomPowerup Find(PowerupType type)
        {
            for (int i = 0; i < all.Count; i++) if (all[i].Type == type) return all[i];
            return null;
        }

        private static void End(CustomPowerup power, Player player)
        {
            if (power.OnEnd != null) power.Owner.Run("end of " + power.Id, () => power.OnEnd(player));
        }

        /// <returns>True if the power-up belongs to a mod, and has therefore been started here.</returns>
        public static bool Start(Player player, PowerupType type)
        {
            var power = Find(type);
            if (power == null) return false;
            player.playerInput.StartVibration(0.2f, 0.1f);
            bool had = player.Has(type);
            if (!had)
            {
                player.activePowerup |= type;
                player.powerupHistory.Add(type);
                // Same limit as the game's power-ups: the oldest one makes room.
                if (player.powerupHistory.Count > player.maxActivePowerups)
                {
                    player.activePowerup &= ~player.powerupHistory[0];
                    player.powerupHistory.RemoveAt(0);
                }
            }
            timers.RemoveAll(t => t.Player == player && t.Power == power);
            if (power.Duration > 0) timers.Add(new Timer { Player = player, Power = power, End = Time.time + power.Duration });
            if (!had && power.OnStart != null) power.Owner.Run("start of " + power.Id, () => power.OnStart(player));
            return true;
        }

        /// <summary>Called by GameHooks when the bit disappears from the player.</summary>
        public static void OnEnded(Player player, PowerupType type)
        {
            var power = Find(type);
            if (power == null) return;
            timers.RemoveAll(t => t.Player == player && t.Power == power);
            End(power, player);
        }

        public static void Update()
        {
            if (all.Count == 0 || !Game.IsPlaying) return;
            for (int i = timers.Count - 1; i >= 0; i--)
            {
                var t = timers[i];
                if (t.Player != null && Time.time < t.End) continue;
                timers.RemoveAt(i);
                if (t.Player == null) continue;
                t.Player.activePowerup &= ~t.Power.Type;
                t.Player.powerupHistory.Remove(t.Power.Type);
            }
            for (int p = 0; p < all.Count; p++)
            {
                var power = all[p];
                if (power.OnUpdate == null) continue;
                foreach (var player in Game.Players)
                {
                    if (player == null || !player.IsAlive() || !player.Has(power.Type)) continue;
                    try { power.OnUpdate(player); }
                    catch (Exception e) { power.Owner.Owner.ReportError("update of " + power.Id, e); }
                }
            }
        }

        // ---- Hooks into the game ----

        private static void AfterBuildPossible(LevelManager __instance)
        {
            var pool = __instance.possiblePowerups;
            // Empty list = power-ups turned off in the match rules: that choice is respected.
            if (pool.Count == 0) return;
            var original = new List<PowerupType>(pool);
            foreach (var w in weights)
            {
                if (!original.Contains(w.Type)) continue;
                pool.RemoveAll(p => p == w.Type);
                for (int i = 0; i < w.Weight; i++) pool.Add(w.Type);
            }
            foreach (var power in all)
                for (int i = 0; i < power.Weight; i++) pool.Add(power.Type);
            // The game can't handle a draw with no candidates.
            if (pool.Count == 0) pool.AddRange(original);
        }

        private static void AfterGetName(PowerupType powerupType, ref string __result)
        {
            var power = Find(powerupType);
            if (power != null) __result = power.Owner.Lang[power.Name];
        }

        private static void BeforeAlert(AlertBar __instance)
        {
            foreach (var power in all)
            {
                var entry = __instance.powerupColors.Find(c => c.powerupType == power.Type);
                if (entry == null) __instance.powerupColors.Add(entry = new AlertBar.PowerupColor { powerupType = power.Type });
                entry.color = power.Color;
                entry.sprite = power.Icon;
            }
        }

        private static void BeforeBar(PowerupBar __instance)
        {
            foreach (var power in all)
            {
                var icon = __instance.powerupIcons.FirstOrDefault(i => i.powerupType == power.Type);
                if (icon == null)
                {
                    var template = __instance.powerupIcons[0];
                    icon = UnityEngine.Object.Instantiate(template, template.transform.parent);
                    icon.name = "Mod_" + power.Id;
                    icon.powerupType = power.Type;
                    __instance.powerupIcons = __instance.powerupIcons.Append(icon).ToArray();
                }
                var image = icon.GetComponentsInChildren<Image>(true).LastOrDefault();
                if (image != null && power.Icon != null) image.sprite = power.Icon;
            }
        }
    }
}
