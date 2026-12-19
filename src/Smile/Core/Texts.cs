using System.Collections.Generic;
using Smile.API;

namespace Smile
{
    /// <summary>Testi dell'interfaccia di Smile: italiano se il gioco è in italiano, altrimenti inglese.</summary>
    internal static class Texts
    {
        private static string Pick(string it, string en) => ModLang.Current == "it" ? it : en;

        public static string Yes => Pick("Sì", "Yes");
        public static string No => Pick("No", "No");
        public static string NoKey => Pick("Nessuno", "None");
        public static string LeftShift => Pick("Shift sinistro", "Left Shift");
        public static string RightShift => Pick("Shift destro", "Right Shift");
        public static string LeftCtrl => Pick("Ctrl sinistro", "Left Ctrl");
        public static string RightCtrl => Pick("Ctrl destro", "Right Ctrl");
        public static string Space => Pick("Spazio", "Space");
        public static string LeftStick => Pick("Levetta sinistra (L3)", "Left stick (L3)");
        public static string RightStick => Pick("Levetta destra (R3)", "Right stick (R3)");

        public static string Mods => "Mods";
        public static string ModCount(int active, int total) => Pick("Attive: " + active + " su " + total, "Active: " + active + " of " + total);
        public static string NoMods => Pick("Nessuna mod installata. Copia le mod in:", "No mods installed. Copy mods to:");
        public static string On => Pick("Attiva", "On");
        public static string Off => Pick("Spenta", "Off");
        public static string Blocked => Pick("Bloccata", "Blocked");
        public static string Error => Pick("Errore", "Error");
        public static string Back => Pick("Indietro", "Back");
        public static string Details => Pick("Impostazioni e ordine", "Settings and order");
        public static string LoadPosition => Pick("Ordine di caricamento", "Load order");
        public static string Position(int i, int n) => Pick(i + " di " + n, i + " of " + n);
        public static string General => Pick("Generale", "General");
        public static string Open => Pick("Apri", "Open");
        public static string Settings => Pick("Impostazioni", "Settings");
        public static string Keys => Pick("Tasti", "Keys");
        public static string KeyboardOne => Pick("tastiera 1", "keyboard 1");
        public static string KeyboardTwo => Pick("tastiera 2", "keyboard 2");
        public static string Gamepad => "gamepad";
        public static string PressKey => Pick("Premi un tasto...", "Press a key...");
        public static string Hold => Pick("Tieni premuto", "Hold");
        public static string HoldToRestore => Pick("per ripristinare i valori iniziali", "to restore defaults");
        public static string Version(ModManifest m) =>
            Pick("Versione ", "Version ") + m.Version + (string.IsNullOrEmpty(m.Author) ? "" : Pick(", di ", ", by ") + m.Author);
        public static string OnOff => Pick("Attiva o spegni", "Turn on or off");
        public static string State => Pick("Stato", "State");
        public static string LoadPositionHelp => Pick(
            "Se due mod cambiano la stessa cosa, vince quella caricata dopo.",
            "If two mods change the same thing, the one loaded later wins.");
        public static string EnableToConfigure => Pick("Attiva la mod per vedere le sue impostazioni.", "Turn the mod on to see its settings.");
        public static string ModModes => Pick("Modalità mod", "Mod modes");
        public static string ModModesHelp => Pick("Regole aggiunte dalle mod", "Rules added by mods");
        public static string Play => Pick("Gioca", "Play");
        public static string ModStopped(string name) => Pick(name + ": mod fermata per errori", name + ": mod stopped after errors");
    }
}
