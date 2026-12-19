using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace SmileModManager.Core
{
    /// <summary>Folder where Boomerang Fu is installed.</summary>
    public sealed class GameFolder
    {
        public const string Exe = "Boomerang Fu.exe";
        private const string SteamId = "965680";

        public string Root { get; }
        public string Mods => Path.Combine(Root, "Mods");

        public GameFolder(string path) { Root = Path.GetFullPath(path).TrimEnd('\\'); }

        public static bool IsValid(string path)
        {
            try
            {
                return !string.IsNullOrWhiteSpace(path) && File.Exists(Path.Combine(path, Exe))
                    && File.Exists(Path.Combine(path, @"Boomerang Fu_Data\Managed\Assembly-CSharp.dll"));
            }
            catch (ArgumentException) { return false; }
        }

        /// <summary>Looks for the game in the Steam libraries.</summary>
        public static string Find()
        {
            var roots = new List<string>();
            foreach (var (key, value) in new[]
            {
                (@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath"),
                (@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"),
            })
                if (Registry.GetValue(key, value, null) is string steam) roots.Add(steam.Replace('/', '\\'));

            foreach (var steam in roots.ToList())
            {
                string vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
                if (File.Exists(vdf)) roots.AddRange(Libraries(File.ReadAllText(vdf)));
            }
            return roots.Select(r => Path.Combine(r, @"steamapps\common\Boomerang Fu")).FirstOrDefault(IsValid);
        }

        public static IEnumerable<string> Libraries(string vdf) =>
            Regex.Matches(vdf, "\"path\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"").Cast<Match>().Select(m => m.Groups[1].Value.Replace(@"\\", @"\"));

        /// <summary>True if the game in this folder is running (not a copy of it elsewhere).</summary>
        public bool IsRunning
        {
            get
            {
                bool running = false;
                foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Exe)))
                    using (p)
                        try { running |= string.Equals(Path.GetDirectoryName(p.MainModule.FileName), Root, StringComparison.OrdinalIgnoreCase); }
                        // Unreadable path: when in doubt, it is ours.
                        catch (System.ComponentModel.Win32Exception) { running = true; }
                        catch (InvalidOperationException) { }
                return running;
            }
        }

        public bool IsSteamCopy => Root.IndexOf(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase) >= 0;

        public void Launch()
        {
            if (IsSteamCopy) Process.Start("steam://rungameid/" + SteamId);
            else Process.Start(new ProcessStartInfo(Path.Combine(Root, Exe)) { WorkingDirectory = Root });
        }

        /// <summary>Steam checks the original files and downloads them again if needed.</summary>
        public static void VerifyWithSteam() => Process.Start("steam://validate/" + SteamId);
    }
}
