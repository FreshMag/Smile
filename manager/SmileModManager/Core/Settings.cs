using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Newtonsoft.Json;

namespace SmileModManager.Core
{
    /// <summary>Preferenze del programma, in %LOCALAPPDATA%\SmileModManager.</summary>
    public sealed class Settings
    {
        [JsonProperty("gioco")] public string GamePath;

        public static string Folder { get; set; } =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SmileModManager");
        public static string SavedMods => Path.Combine(Folder, "Mod conservate");
        private static string FilePath => Path.Combine(Folder, "preferenze.json");

        public static Settings Load()
        {
            try { return JsonConvert.DeserializeObject<Settings>(File.ReadAllText(FilePath)) ?? new Settings(); }
            catch (Exception e) when (e is IOException || e is JsonException || e is UnauthorizedAccessException) { return new Settings(); }
        }

        public void Save()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonConvert.SerializeObject(this, Formatting.Indented));
        }
    }

    /// <summary>Apertura dei file .smile con un doppio clic, solo per l'utente corrente.</summary>
    public static class FileAssociation
    {
        private const string Classes = @"Software\Classes\", Kind = "SmileModManager.Pacchetto";

        private static string Program => Assembly.GetExecutingAssembly().Location;
        private static string Command => "\"" + Program + "\" \"%1\"";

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
                Write(Kind, "Mod Smile per Boomerang Fu");
                Write(Kind + @"\DefaultIcon", Program + ",0");
                Write(Kind + @"\shell\open\command", Command);
            }
            else
            {
                Registry.CurrentUser.DeleteSubKeyTree(Classes + Kind, false);
                // L'estensione si tocca solo se è ancora assegnata a questo programma.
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
