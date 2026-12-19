using System.Linq;
using Smile;
using Smile.API;
using UnityEngine;

namespace Examples
{
    /// <summary>A collection of examples: each method shows one part of the API and can be copied on its own.</summary>
    public sealed class ExamplesMod : ModBase
    {
        private ConfigEntry<int> giantTime;
        private ConfigEntry<float> giantSize;
        internal CrownSettings Crown;

        /// <summary>Settings split into menus: they appear by themselves in Mods, on this mod's page.</summary>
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

        /// <summary>Power-up that makes the character bigger for a few seconds.</summary>
        private void AddPowerup()
        {
            var giant = Powerups.Add("giant", "giant", Assets.LoadSprite("giant.png"), new Color32(0xFF, 0x8A, 0x3D, 0xFF));
            giant.Duration = giantTime;
            giantTime.Changed += seconds => giant.Duration = seconds;
            giant.OnStart = player => Models.SetScale(player, giantSize);
            giant.OnEnd = player => Models.SetScale(player, 1f);
        }

        /// <summary>Page that can be opened from the main menu and from the pause menu.</summary>
        private void AddPage() => UI.AddPage("page", page =>
        {
            page.Header("page");
            page.Text("page.text");
            page.Button("page.say", "page.show", () => UI.ShowMessage("page.hello"));
            page.Setting(giantTime);
        }, inMainMenu: true, inPauseMenu: true);
    }

    internal enum CrownColor { Gold, Silver, Pink }

    /// <summary>The mode's settings: a menu with a sub-menu inside.</summary>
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
            // Shown only if the sound is on.
            Volume = look.Slider("crown.volume", 1f, 0.1f, 1f, 0.1f, "crown.volume", null, "0%").ShowIf(() => Sound);
        }

        public Color32 Tint => Color.Value == CrownColor.Silver ? new Color32(0xD5, 0xDC, 0xE4, 0xFF)
            : Color.Value == CrownColor.Pink ? new Color32(0xFF, 0x7A, 0xB8, 0xFF) : new Color32(0xFF, 0xC8, 0x2E, 0xFF);
    }

    /// <summary>"Crown hunt" mode: the crown goes to whoever takes out its owner.</summary>
    internal sealed class CrownMode : GameMode
    {
        private readonly ExamplesMod mod;
        private Player king;
        private GameObject crownModel, crown;
        private Color32 crownTint;
        private bool gaveSpeed;

        public CrownMode(ExamplesMod mod) { this.mod = mod; }

        public override string Name => "crown.name";
        public override string Description => "crown.info";

        public override void ConfigureRules(MatchSettings rules)
        {
            // The first round is a real one right away.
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
                // Model made with Blender: see sources/crown.py.
                if (crownModel != null) Object.Destroy(crownModel);
                crownTint = settings.Tint;
                crownModel = mod.Models.Create(mod.Assets.LoadMesh("crown.obj"), null, crownTint);
                crownModel.SetActive(false);
            }
            king = player;
            crown = mod.Models.Attach(player, crownModel, BodyPart.Head);
            mod.Models.SetScale(player, settings.Size);
            gaveSpeed = settings.Fast;
            if (gaveSpeed) mod.Powerups.Give(player, PowerupType.MoveFaster);
            if (settings.Sound) mod.Audio.Play("crown.wav", settings.Volume);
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
