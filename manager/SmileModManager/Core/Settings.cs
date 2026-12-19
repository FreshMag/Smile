using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SmileModManager.Core
{
    /// <summary>The program's preferences, in %LOCALAPPDATA%\SmileModManager.</summary>
    public sealed class Settings
    {
        [JsonProperty("game")] public string GamePath;

        public static string Folder { get; set; } =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SmileModManager");
        public static string SavedMods => Path.Combine(Folder, "Saved mods");
        private static string FilePath => Path.Combine(Folder, "settings.json");

        public static Settings Load()
        {
            Upgrade();
            try { return JsonConvert.DeserializeObject<Settings>(File.ReadAllText(FilePath)) ?? new Settings(); }
            catch (Exception e) when (e is IOException || e is JsonException || e is UnauthorizedAccessException) { return new Settings(); }
        }

        /// <summary>Converts what version 1.1.0 left in the folder, when its names were in Italian.</summary>
        private static void Upgrade()
        {
            string file = Path.Combine(Folder, "preferenze.json"), mods = Path.Combine(Folder, "Mod conservate");
            try
            {
                if (Directory.Exists(mods) && !Directory.Exists(SavedMods)) Directory.Move(mods, SavedMods);
                if (!File.Exists(file)) return;
                if (!File.Exists(FilePath)) new Settings { GamePath = (string)JObject.Parse(File.ReadAllText(file))["gioco"] }.Save();
                File.Delete(file);
            }
            catch (Exception e) when (e is IOException || e is JsonException || e is UnauthorizedAccessException || e is ArgumentException) { }
        }

        public void Save()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonConvert.SerializeObject(this, Formatting.Indented));
        }
    }

    /// <summary>Opens .smile files with a double click, for the current user only.</summary>
    public static class FileAssociation
    {
        private const string Classes = @"Software\Classes\", Kind = "SmileModManager.Package";
        // Name used up to version 1.1.0.
        private const string OldKind = "SmileModManager.Pacchetto";

        private static string Program => Assembly.GetExecutingAssembly().Location;
        private static string Command => "\"" + Program + "\" \"%1\"";

        /// <summary>Renews the association made by version 1.1.0 for this same program.</summary>
        public static void Upgrade()
        {
            using (var ext = Registry.CurrentUser.OpenSubKey(Classes + SmilePackage.Extension))
            using (var cmd = Registry.CurrentUser.OpenSubKey(Classes + OldKind + @"\shell\open\command"))
                if (ext?.GetValue(null) as string != OldKind || cmd?.GetValue(null) as string != Command) return;
            Set(true);
            Registry.CurrentUser.DeleteSubKeyTree(Classes + OldKind, false);
        }

        public static bool IsActive
        {
            get
            {
                using (var ext = Registry.CurrentUser.OpenSubKey(Classes + SmilePackage.Extension))
                using (var cmd = Registry.CurrentUser.OpenSubKey(Classes + Kind + @"\shell\open\command"))
                    return ext?.GetValue(null) as string == Kind && cmd?.GetValue(null) as string == Command;
            }
        }

        public static void Set(bool active)
        {
            if (active)
            {
                Write(SmilePackage.Extension, Kind);
                Write(Kind, "Smile mod for Boomerang Fu");
                Write(Kind + @"\DefaultIcon", Program + ",0");
                Write(Kind + @"\shell\open\command", Command);
            }
            else
            {
                Registry.CurrentUser.DeleteSubKeyTree(Classes + Kind, false);
                // The extension is only touched if it still belongs to this program.
                using (var ext = Registry.CurrentUser.OpenSubKey(Classes + SmilePackage.Extension, true))
                    if (ext?.GetValue(null) as string == Kind) ext.DeleteValue("");
            }
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }

        private static void Write(string key, string value)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Classes + key)) k.SetValue(null, value);
        }

        [DllImport("shell32.dll")] private static extern void SHChangeNotify(int eventId, uint flags, IntPtr a, IntPtr b);
    }
}
