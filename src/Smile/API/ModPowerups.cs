using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Smile.API
{
    /// <summary>Power-up creato da una mod.</summary>
    public sealed class CustomPowerup
    {
        internal ModContext Owner;

        /// <summary>Nome interno, unico nella mod.</summary>
        public string Id { get; internal set; }
        /// <summary>Nome mostrato quando si raccoglie (o chiave di traduzione).</summary>
        public string Name { get; internal set; }
        /// <summary>Valore assegnato da Smile: si usa con <c>player.Has(...)</c> e <c>player.StartPowerup(...)</c>.</summary>
        public PowerupType Type { get; internal set; }

        public Sprite Icon { get; set; }
        public Color Color { get; set; } = Color.white;
        /// <summary>Quante volte compare nel sorteggio. Quelli del gioco valgono 1; 0 = mai.</summary>
        public int Weight { get; set; } = 1;
        /// <summary>Secondi di durata; 0 = fino alla fine del round o alla morte, come quelli del gioco.</summary>
        public float Duration { get; set; }

        /// <summary>Raccolto.</summary>
        public Action<Player> OnStart { get; set; }
        /// <summary>A ogni frame, per ogni giocatore vivo che lo possiede.</summary>
        public Action<Player> OnUpdate { get; set; }
        /// <summary>Finito: scaduto, perso con la morte o scalzato da un altro.</summary>
        public Action<Player> OnEnd { get; set; }
    }

    /// <summary>Power-up personalizzati e sorteggio di quelli esistenti.</summary>
    public sealed class ModPowerups
    {
        private readonly ModContext context;
        internal ModPowerups(ModContext context) { this.context = context; }

        /// <summary>Crea un power-up e lo aggiunge al sorteggio delle partite.</summary>
        /// <example><code>
        /// var p = Powerups.Add("gigante", "Gigante!", Assets.LoadSprite("gigante.png"), Color.magenta);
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

        /// <summary>Cambia la frequenza di un power-up del gioco: 0 = escluso, 1 = normale, 3 = tre volte più frequente.</summary>
        public void SetWeight(PowerupType type, int weight)
        {
            PowerupSystem.SetWeight(context, type, weight);
            context.OnUndo(() => PowerupSystem.SetWeight(context, type, -1));
        }

        /// <summary>Dà subito un power-up, con icona e suono come se fosse stato raccolto.</summary>
        public void Give(Player player, PowerupType type)
        {
            if (player.alertBar != null) player.alertBar.ShowPowerup(type);
            Game.Sound.PlayOneShotAttached("event:/powerups/collect_power", player.gameObject);
            player.StartPowerup(type);
        }

        /// <summary>Toglie un power-up.</summary>
        public void Remove(Player player, PowerupType type)
        {
            player.activePowerup &= ~type;
            player.powerupHistory.Remove(type);
        }

        /// <summary>Fa comparire un power-up in campo. Con <see cref="PowerupType.None"/> è a sorpresa, come quelli normali.</summary>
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
        // I bit fino a 0x10000 sono del gioco; il bit del segno resta fuori.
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
            if (all.Any(p => p.Owner == owner && p.Id == id)) throw new ArgumentException("Power-up già aggiunto: " + id);
            var power = new CustomPowerup { Owner = owner, Id = id, Name = name, Type = PickBit(owner.Manifest.Id + "/" + id) };
            all.Add(power);
            return power;
        }

        /// <summary>Chi viene riattivato ritrova lo stesso bit; quelli di mod spente si riusano solo quando gli altri finiscono.</summary>
        private static PowerupType PickBit(string key)
        {
            var bits = Enumerable.Range(FirstBit, LastBit - FirstBit + 1).Select(b => (PowerupType)(1 << b))
                .Where(t => all.All(p => p.Type != t)).ToList();
            if (bits.Count == 0) throw new InvalidOperationException("Troppi power-up di mod attivi insieme (massimo 14)");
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
            if (power.OnEnd != null) power.Owner.Run("fine di " + power.Id, () => power.OnEnd(player));
        }

        /// <returns>Vero se il power-up è di una mod, e quindi è già stato avviato qui.</returns>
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
                // Stesso limite dei power-up del gioco: il più vecchio lascia il posto.
                if (player.powerupHistory.Count > player.maxActivePowerups)
                {
                    player.activePowerup &= ~player.powerupHistory[0];
                    player.powerupHistory.RemoveAt(0);
                }
            }
            timers.RemoveAll(t => t.Player == player && t.Power == power);
            if (power.Duration > 0) timers.Add(new Timer { Player = player, Power = power, End = Time.time + power.Duration });
            if (!had && power.OnStart != null) power.Owner.Run("avvio di " + power.Id, () => power.OnStart(player));
            return true;
        }

        /// <summary>Chiamato da GameHooks quando il bit sparisce dal giocatore.</summary>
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
                    catch (Exception e) { power.Owner.Owner.ReportError("aggiornamento di " + power.Id, e); }
                }
            }
        }

        // ---- Agganci al gioco ----

        private static void AfterBuildPossible(LevelManager __instance)
        {
            var pool = __instance.possiblePowerups;
            // Elenco vuoto = power-up disattivati nelle regole della partita: si rispetta la scelta.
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
            // Il gioco non regge un sorteggio senza elementi.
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
