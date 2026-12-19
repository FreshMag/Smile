using Smile;
using Smile.API;
using UnityEngine;

namespace __CLASSE__
{
    public sealed class __CLASSE__Mod : ModBase
    {
        private ConfigEntry<bool> greet;
        private ConfigEntry<float> seconds;

        // Una volta sola: impostazioni e tasti, che compaiono da soli nel menu Mods.
        protected override void OnLoad()
        {
            greet = Config.Toggle("greet", true, "Saluta a ogni round");

            // Un sotto-menù: si apre dalla pagina della mod e può contenerne altri.
            var details = Config.Menu("Dettagli del saluto").ShowIf(() => greet);
            seconds = details.Slider("seconds", 1.5f, 0.5f, 5f, 0.5f, "Durata in secondi");
        }

        // A ogni attivazione: tutto ciò che si registra qui viene annullato da solo alla disattivazione.
        protected override void OnEnable()
        {
            Events.RoundStarted += () =>
            {
                if (!greet) return;
                foreach (var player in Game.Humans) player.Say("Ciao!", seconds);
            };
        }
    }
}
