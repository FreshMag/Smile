using System.Linq;
using Smile;
using Smile.API;
using UnityEngine;

namespace Esempi
{
    /// <summary>Raccolta di esempi: ogni metodo mostra una parte dell'API e si può copiare da solo.</summary>
    public sealed class EsempiMod : ModBase
    {
        private ConfigEntry<int> giantTime;
        private ConfigEntry<float> giantSize;
        internal CrownSettings Crown;

        /// <summary>Impostazioni divise in menu: compaiono da sole in Mods, nella pagina di questa mod.</summary>
        protected override void OnLoad()
        {
            var giant = Config.Menu("giant", "giant.help");
            giantTime = giant.Number("giantTime", 8, 4, 20, "giantTime", "giantTime.help");
            giantSize = giant.Slider("giantSize", 1.6f, 1.2f, 2f, 0.1f, "giantSize", null, "'x'0.0");

            Crown = new CrownSettings(Config.Menu("crown.name", "crown.info"));

            Config.Button("page.say", "page.show", () => UI.ShowMessage("page.hello"));
        }

        protected override void OnEnable()
        {
            AddPowerup();
            GameModes.Add(new CrownMode(this));
            AddPage();
        }

        /// <summary>Power-up che ingrandisce il personaggio per qualche secondo.</summary>
        private void AddPowerup()
        {
            var giant = Powerups.Add("gigante", "giant", Assets.LoadSprite("gigante.png"), new Color32(0xFF, 0x8A, 0x3D, 0xFF));
            giant.Duration = giantTime;
            giantTime.Changed += seconds => giant.Duration = seconds;
            giant.OnStart = player => Models.SetScale(player, giantSize);
            giant.OnEnd = player => Models.SetScale(player, 1f);
        }

        /// <summary>Pagina raggiungibile dal menu principale e dal menu di pausa.</summary>
        private void AddPage() => UI.AddPage("page", page =>
        {
            page.Header("page");
            page.Text("page.text");
            page.Button("page.say", "page.show", () => UI.ShowMessage("page.hello"));
            page.Setting(giantTime);
        }, inMainMenu: true, inPauseMenu: true);
    }

    internal enum CrownColor { Gold, Silver, Pink }

    /// <summary>Impostazioni della modalità: un menu con dentro un sotto-menù.</summary>
    internal sealed class CrownSettings
    {
        public readonly ConfigEntry<float> Size, Volume;
        public readonly ConfigEntry<bool> Fast, Sound, Announce;
        public readonly ConfigEntry<CrownColor> Color;

        public CrownSettings(ConfigMenu menu)
        {
            Fast = menu.Toggle("crown.fast", true, "crown.fast", "crown.fast.help");
            Size = menu.Slider("crown.size", 1.25f, 1f, 1.75f, 0.05f, "crown.size", "crown.size.help", "'x'0.00");

            var look = menu.Menu("crown.look", "crown.look.help");
            Color = look.Choice("crown.color", CrownColor.Gold, "crown.color", null, "crown.gold", "crown.silver", "crown.pink");
            Announce = look.Toggle("crown.announce", true, "crown.announce", "crown.announce.help");
            look.Section("crown.audio");
            Sound = look.Toggle("crown.sound", true, "crown.sound");
            // Compare solo se il suono è acceso.
            Volume = look.Slider("crown.volume", 1f, 0.1f, 1f, 0.1f, "crown.volume", null, "0%").ShowIf(() => Sound);
        }

        public Color32 Tint => Color.Value == CrownColor.Silver ? new Color32(0xD5, 0xDC, 0xE4, 0xFF)
            : Color.Value == CrownColor.Pink ? new Color32(0xFF, 0x7A, 0xB8, 0xFF) : new Color32(0xFF, 0xC8, 0x2E, 0xFF);
    }

    /// <summary>Modalità "Caccia alla corona": la corona passa a chi elimina il suo proprietario.</summary>
    internal sealed class CrownMode : GameMode
    {
        private readonly EsempiMod mod;
        private Player king;
        private GameObject crownModel, crown;
        private Color32 crownTint;
        private bool gaveSpeed;

        public CrownMode(EsempiMod mod) { this.mod = mod; }

        public override string Name => "crown.name";
        public override string Description => "crown.info";

        public override void ConfigureRules(MatchSettings rules)
        {
            // Il primo round è subito una partita vera.
            rules.includeTutorial = false;
        }

        public override void OnRoundStart()
        {
            var players = Game.Alive.ToList();
            if (players.Count > 0) Crown(players[Random.Range(0, players.Count)]);
        }

        public override void OnPlayerDied(PlayerDiedArgs death)
        {
            if (death.Victim != king) return;
            var next = death.Killer;
            Uncrown();
            if (next != null && next != death.Victim && next.IsAlive()) Crown(next);
        }

        public override void OnRoundEnd() => Uncrown();
        public override void OnExit() => Uncrown();

        private void Crown(Player player)
        {
            var settings = mod.Crown;
            if (crownModel == null || !crownTint.Equals(settings.Tint))
            {
                // Modello creato con Blender: vedi sorgenti/corona.py.
                if (crownModel != null) Object.Destroy(crownModel);
                crownTint = settings.Tint;
                crownModel = mod.Models.Create(mod.Assets.LoadMesh("corona.obj"), null, crownTint);
                crownModel.SetActive(false);
            }
            king = player;
            crown = mod.Models.Attach(player, crownModel, BodyPart.Head);
            mod.Models.SetScale(player, settings.Size);
            gaveSpeed = settings.Fast;
            if (gaveSpeed) mod.Powerups.Give(player, PowerupType.MoveFaster);
            if (settings.Sound) mod.Audio.Play("corona.wav", settings.Volume);
            if (settings.Announce) player.Say(mod.Lang["crown.taken"], 1.5f);
        }

        private void Uncrown()
        {
            if (crown != null) Object.Destroy(crown);
            if (king != null)
            {
                mod.Models.SetScale(king, 1f);
                if (gaveSpeed) mod.Powerups.Remove(king, PowerupType.MoveFaster);
            }
            king = null;
        }
    }
}
