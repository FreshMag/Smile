using Smile;
using Smile.API;
using UnityEngine;

namespace __CLASS__
{
    public sealed class __CLASS__Mod : ModBase
    {
        private ConfigEntry<bool> greet;
        private ConfigEntry<float> seconds;

        // Once only: settings and keys, which appear by themselves in the Mods menu.
        protected override void OnLoad()
        {
            greet = Config.Toggle("greet", true, "Say hello every round");

            // A sub-menu: it opens from the mod's page and can contain others.
            var details = Config.Menu("Greeting details").ShowIf(() => greet);
            seconds = details.Slider("seconds", 1.5f, 0.5f, 5f, 0.5f, "Duration in seconds");
        }

        // Every time the mod is turned on: everything registered here is undone by itself when it is turned off.
        protected override void OnEnable()
        {
            Events.RoundStarted += () =>
            {
                if (!greet) return;
                foreach (var player in Game.Humans) player.Say("Hello!", seconds);
            };
        }
    }
}
