namespace Smile
{
    /// <summary>Text shown by Smile's own interface. Mods translate theirs with <see cref="API.ModLang"/>.</summary>
    internal static class Texts
    {
        public const string Yes = "Yes";
        public const string No = "No";
        public const string NoKey = "None";
        public const string LeftShift = "Left Shift";
        public const string RightShift = "Right Shift";
        public const string LeftCtrl = "Left Ctrl";
        public const string RightCtrl = "Right Ctrl";
        public const string Space = "Space";
        public const string LeftStick = "Left stick (L3)";
        public const string RightStick = "Right stick (R3)";

        public const string Mods = "Mods";
        public const string NoMods = "No mods installed. Copy mods to:";
        public const string On = "On";
        public const string Off = "Off";
        public const string Blocked = "Blocked";
        public const string Error = "Error";
        public const string Back = "Back";
        public const string Details = "Settings and order";
        public const string LoadPosition = "Load order";
        public const string LoadPositionHelp = "If two mods change the same thing, the one loaded later wins.";
        public const string General = "General";
        public const string Open = "Open";
        public const string Settings = "Settings";
        public const string Keys = "Keys";
        public const string KeyboardOne = "keyboard 1";
        public const string KeyboardTwo = "keyboard 2";
        public const string Gamepad = "gamepad";
        public const string PressKey = "Press a key...";
        public const string Hold = "Hold";
        public const string HoldToRestore = "to restore defaults";
        public const string OnOff = "Turn on or off";
        public const string State = "State";
        public const string EnableToConfigure = "Turn the mod on to see its settings.";
        public const string ModModes = "Mod modes";
        public const string ModModesHelp = "Rules added by mods";
        public const string Play = "Play";
        public const string UpdateTitle = "Update Smile";
        public const string Update = "Update";
        public const string UpdateHelp = "Your mods and their settings stay in place.";
        public const string WhatsNew = "What's new";
        public const string TryAgain = "Try again";
        public const string CloseGame = "Close the game";
        public const string Close = "Close";
        public const string NoConnection = "GitHub can't be reached. Check your connection and try again.";
        public const string NotAllowed = "Windows doesn't allow writing to the game folder. Update Smile with SmileModManager.";

        public static string ModCount(int active, int total) => "Active: " + active + " of " + total;
        public static string Position(int i, int n) => i + " of " + n;
        public static string Version(ModManifest m) => "Version " + m.Version + (string.IsNullOrEmpty(m.Author) ? "" : ", by " + m.Author);
        public static string UpdateAvailable(string version) => "Smile " + version + " is available";
        public static string UpdateReady(string version) => "Smile " + version + " is ready";
        public static string UpdateVersions(string now, string next) => "Smile " + next + " is available. You have version " + now + ".";
        public static string Downloading(int percent) => "Downloading... " + percent + "%";
        public static string UpdateDone(string version) => "Smile " + version + " is ready. Close the game and open it again to use it.";
        public static string ModStopped(string name) => name + ": mod stopped after errors";
    }
}
