using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;

namespace SmileModManager.Core
{
    public enum EngineState { NotInstalled, Installed, Paused, Outdated, Damaged }

    /// <summary>Outcome of a removal.</summary>
    public sealed class RemovalReport
    {
        /// <summary>Files and folders left in the main folder that aren't part of the original game.</summary>
        public List<string> Leftovers = new List<string>();
        /// <summary>Where the kept mods were put, or null.</summary>
        public string KeptMods;
        /// <summary>Plugins that aren't Smile's, left in the game together with BepInEx.</summary>
        public IReadOnlyList<string> KeptPlugins = new string[0];
        public bool IsClean => Leftovers.Count == 0;
    }

    /// <summary>
    /// Installs, pauses and removes Smile. The game's original files are never touched:
    /// everything needed lives in added files, so removing them is enough to get the clean game back.
    /// </summary>
    public sealed class Engine
    {
        private const string Proxy = "winhttp.dll";
        private const string PausedProxy = "winhttp.dll.off";
        // Name used up to version 1.1.0.
        private const string OldPausedProxy = "winhttp.dll.spento";
        // FuModLoader is what the engine was called before it became Smile.
        private static readonly string[] OurPlugins = { "Smile", "FuModLoader" };
        private static readonly string[] OriginalEntries =
            { GameFolder.Exe, "Boomerang Fu_Data", "MonoBleedingEdge", "UnityCrashHandler64.exe", "UnityPlayer.dll" };

        private readonly GameFolder game;

        /// <param name="savedMods">Folder where mods are kept when Smile is removed.</param>
        public Engine(GameFolder game, string savedMods) { this.game = game; SavedModsFolder = savedMods; }

        private string At(string relative) => Path.Combine(game.Root, relative);

        // ---- Contents to install ----

        private static ZipArchive OpenPayload() => new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"));

        /// <summary>Smile version included in this program.</summary>
        public static string BundledVersion { get; } = ReadBundledVersion();

        private static string ReadBundledVersion()
        {
            using (var zip = OpenPayload())
            using (var r = new StreamReader(zip.GetEntry("version.txt").Open()))
                return new Version(r.ReadToEnd().Trim()).ToString(3);
        }

        private static IEnumerable<(string Path, ZipArchiveEntry Entry)> PayloadFiles(ZipArchive zip) =>
            zip.Entries.Where(e => e.Name.Length > 0 && e.FullName != "version.txt").Select(e => (e.FullName.Replace('/', '\\'), e));

        // ---- State ----

        public string InstalledVersion
        {
            get
            {
                string dll = At(@"BepInEx\plugins\Smile\Smile.dll");
                try { return File.Exists(dll) ? AssemblyName.GetAssemblyName(dll).Version.ToString(3) : null; }
                catch (BadImageFormatException) { return null; }
            }
        }

        private bool IsPaused => (File.Exists(At(PausedProxy)) || File.Exists(At(OldPausedProxy))) && !File.Exists(At(Proxy));

        /// <summary>The game's menu can update Smile on its own: then this program would only put an older version back.</summary>
        public bool IsNewerThanBundled => InstalledVersion is string v && new Version(v) > new Version(BundledVersion);

        public EngineState State
        {
            get
            {
                bool paused = IsPaused;
                string version = InstalledVersion;
                if (version == null)
                    return Directory.Exists(At(@"BepInEx\plugins\FuModLoader")) ? EngineState.Outdated : EngineState.NotInstalled;
                using (var zip = OpenPayload())
                    if (PayloadFiles(zip).Any(f => Path.GetExtension(f.Path) == ".dll" && !File.Exists(At(f.Path)) && !(paused && f.Path == Proxy)))
                        return EngineState.Damaged;
                if (new Version(version) < new Version(BundledVersion)) return EngineState.Outdated;
                return paused ? EngineState.Paused : EngineState.Installed;
            }
        }

        /// <summary>True if the game has something <see cref="Uninstall"/> can remove, even without Smile.</summary>
        public bool HasTraces => HasBepInEx || !Files.IsEmpty(game.Mods);
        // A winhttp.dll on its own may belong to another program: it is only touched together with BepInEx.
        private bool HasBepInEx => Directory.Exists(At("BepInEx")) || File.Exists(At("doorstop_config.ini"));

        /// <summary>BepInEx plugins and patchers that aren't part of Smile.</summary>
        public IReadOnlyList<string> ForeignPlugins =>
            new[] { @"BepInEx\plugins", @"BepInEx\patchers" }.Select(At).Where(Directory.Exists)
                .SelectMany(Directory.GetFileSystemEntries).Select(Path.GetFileName)
                .Where(n => !OurPlugins.Contains(n, StringComparer.OrdinalIgnoreCase)).ToList();

        public string SavedModsFolder { get; }
        public bool HasSavedMods => !Files.IsEmpty(SavedModsFolder);

        private void RequireClosed()
        {
            if (game.IsRunning) throw new SmileException("The game is running. Close it and try again.");
        }

        private static void Explain(Action action)
        {
            try { action(); }
            catch (UnauthorizedAccessException e)
            {
                throw new SmileException("Windows doesn't allow writing to the game folder. Close SmileModManager and open it again as administrator.", e);
            }
            catch (IOException e) { throw new SmileException("A game file can't be accessed: " + e.Message, e); }
            catch (OperationCanceledException e) { throw new SmileException("Operation canceled.", e); }
        }

        // ---- Installation ----

        /// <summary>Installs, updates or repairs Smile. Mods and their settings stay where they are.</summary>
        public void Install()
        {
            RequireClosed();
            bool hasBepInEx = Directory.Exists(At(@"BepInEx\core"));
            if (hasBepInEx && File.Exists(At(@"BepInEx\core\BepInEx.Core.dll")))
                throw new SmileException("The game has BepInEx 6, which isn't compatible with Smile. Remove it and try again.");
            if (!hasBepInEx && File.Exists(At(Proxy)))
                throw new SmileException("The game folder already has a winhttp.dll from another program. Remove it and try again.");

            Explain(() =>
            {
                using (var zip = OpenPayload())
                    foreach (var (path, entry) in PayloadFiles(zip))
                    {
                        // The configuration of a BepInEx also used by other plugins belongs to the user.
                        if (path == "doorstop_config.ini" && File.Exists(At(path)) && ForeignPlugins.Count > 0) continue;
                        Directory.CreateDirectory(Path.GetDirectoryName(At(path)));
                        Files.DeleteFile(At(path));
                        entry.ExtractToFile(At(path));
                    }
                Files.DeleteFile(At(PausedProxy));
                Files.DeleteFile(At(OldPausedProxy));
                Files.DeleteDirectory(At(@"BepInEx\plugins\FuModLoader"));
                // Version 1.1.0 called it LICENZE.txt.
                Files.DeleteFile(At(@"BepInEx\plugins\Smile\LICENZE.txt"));
                Directory.CreateDirectory(game.Mods);
                RestoreMods();
            });
        }

        /// <summary>Like <see cref="Install"/>, but paused mods stay paused.</summary>
        public void Update()
        {
            bool paused = IsPaused;
            Install();
            if (paused) SetPaused(true);
        }

        private void RestoreMods()
        {
            if (!HasSavedMods) return;
            foreach (var dir in Directory.GetDirectories(SavedModsFolder))
            {
                string target = Path.Combine(game.Mods, Path.GetFileName(dir));
                if (!Directory.Exists(target)) Files.MoveDirectory(dir, target);
            }
            foreach (var file in Directory.GetFiles(SavedModsFolder))
            {
                string target = Path.Combine(game.Mods, Path.GetFileName(file));
                if (File.Exists(target)) continue;
                File.Copy(file, target);
                File.Delete(file);
            }
            if (Files.IsEmpty(SavedModsFolder)) Directory.Delete(SavedModsFolder);
        }

        // ---- Pause ----

        /// <summary>While paused, the game starts as the original, without removing anything.</summary>
        public void SetPaused(bool paused)
        {
            RequireClosed();
            Explain(() =>
            {
                string off = !paused && !File.Exists(At(PausedProxy)) ? OldPausedProxy : PausedProxy;
                string from = At(paused ? Proxy : off), to = At(paused ? off : Proxy);
                if (!File.Exists(from)) return;
                Files.DeleteFile(to);
                File.Move(from, to);
            });
        }

        // ---- Removal ----

        /// <param name="keepMods">Keeps the mods outside the game; otherwise they go to the Recycle Bin.</param>
        /// <param name="removeForeign">Also removes BepInEx when other plugins use it.</param>
        public RemovalReport Uninstall(bool keepMods, bool removeForeign)
        {
            RequireClosed();
            var report = new RemovalReport();
            Explain(() =>
            {
                var foreign = ForeignPlugins;
                bool bepInEx = HasBepInEx;

                // Mods first: if moving them fails, Smile is still whole.
                if (Files.IsEmpty(game.Mods)) Files.DeleteDirectory(game.Mods);
                else if (keepMods)
                {
                    // Copies from an earlier removal: they must be neither mixed up nor lost.
                    if (HasSavedMods) Files.MoveDirectory(SavedModsFolder, SavedModsFolder + DateTime.Now.ToString(" yyyy-MM-dd HH.mm.ss"));
                    else Files.DeleteDirectory(SavedModsFolder);
                    Files.MoveDirectory(game.Mods, SavedModsFolder);
                    report.KeptMods = SavedModsFolder;
                }
                else Files.Recycle(game.Mods);

                foreach (var name in OurPlugins) Files.DeleteDirectory(At(@"BepInEx\plugins\" + name));
                report.KeptPlugins = removeForeign ? new string[0] : foreign;
                if (bepInEx && report.KeptPlugins.Count == 0)
                {
                    // Other people's plugins go to the Recycle Bin, so they can be recovered.
                    if (foreign.Count > 0) Files.Recycle(At("BepInEx"));
                    else Files.DeleteDirectory(At("BepInEx"));
                    foreach (var name in new[] { Proxy, PausedProxy, OldPausedProxy, "doorstop_config.ini", ".doorstop_version" }) Files.DeleteFile(At(name));
                    foreach (var logFile in Directory.GetFiles(game.Root, "doorstop_*.log")) Files.DeleteFile(logFile);
                    if (IsBepInExChangelog(At("changelog.txt"))) Files.DeleteFile(At("changelog.txt"));
                }
                report.Leftovers = Directory.GetFileSystemEntries(game.Root).Select(Path.GetFileName)
                    .Where(n => !OriginalEntries.Contains(n, StringComparer.OrdinalIgnoreCase)).OrderBy(n => n).ToList();
            });
            return report;
        }

        private static bool IsBepInExChangelog(string path) =>
            File.Exists(path) && File.ReadAllText(path).IndexOf("Doorstop", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
