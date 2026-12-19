using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;

namespace SmileModManager.Core
{
    public enum EngineState { NotInstalled, Installed, Paused, Outdated, Damaged }

    /// <summary>Esito di una rimozione.</summary>
    public sealed class RemovalReport
    {
        /// <summary>File e cartelle estranei al gioco originale rimasti nella cartella principale.</summary>
        public List<string> Leftovers = new List<string>();
        /// <summary>Dove sono state messe le mod conservate, o null.</summary>
        public string KeptMods;
        /// <summary>Plugin non di Smile lasciati nel gioco insieme a BepInEx.</summary>
        public IReadOnlyList<string> KeptPlugins = new string[0];
        public bool IsClean => Leftovers.Count == 0;
    }

    /// <summary>
    /// Installa, mette in pausa e rimuove Smile. I file originali del gioco non vengono mai toccati:
    /// tutto ciò che serve sta in file aggiunti, quindi per tornare al gioco pulito basta toglierli.
    /// </summary>
    public sealed class Engine
    {
        private const string Proxy = "winhttp.dll";
        private const string PausedProxy = "winhttp.dll.spento";
        // FuModLoader è il nome che il motore aveva prima di chiamarsi Smile.
        private static readonly string[] OurPlugins = { "Smile", "FuModLoader" };
        private static readonly string[] OriginalEntries =
            { GameFolder.Exe, "Boomerang Fu_Data", "MonoBleedingEdge", "UnityCrashHandler64.exe", "UnityPlayer.dll" };

        private readonly GameFolder game;

        /// <param name="savedMods">Cartella in cui conservare le mod quando Smile viene rimosso.</param>
        public Engine(GameFolder game, string savedMods) { this.game = game; SavedModsFolder = savedMods; }

        private string At(string relative) => Path.Combine(game.Root, relative);

        // ---- Contenuto da installare ----

        private static ZipArchive OpenPayload() => new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"));

        /// <summary>Versione di Smile inclusa in questo programma.</summary>
        public static string BundledVersion { get; } = ReadBundledVersion();

        private static string ReadBundledVersion()
        {
            using (var zip = OpenPayload())
            using (var r = new StreamReader(zip.GetEntry("versione.txt").Open()))
                return new Version(r.ReadToEnd().Trim()).ToString(3);
        }

        private static IEnumerable<(string Path, ZipArchiveEntry Entry)> PayloadFiles(ZipArchive zip) =>
            zip.Entries.Where(e => e.Name.Length > 0 && e.FullName != "versione.txt").Select(e => (e.FullName.Replace('/', '\\'), e));

        // ---- Stato ----

        public string InstalledVersion
        {
            get
            {
                string dll = At(@"BepInEx\plugins\Smile\Smile.dll");
                try { return File.Exists(dll) ? AssemblyName.GetAssemblyName(dll).Version.ToString(3) : null; }
                catch (BadImageFormatException) { return null; }
            }
        }

        public EngineState State
        {
            get
            {
                bool paused = File.Exists(At(PausedProxy)) && !File.Exists(At(Proxy));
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

        /// <summary>Vero se nel gioco c'è qualcosa che <see cref="Uninstall"/> può togliere, anche senza Smile.</summary>
        public bool HasTraces => HasBepInEx || !Files.IsEmpty(game.Mods);
        // Un winhttp.dll da solo può appartenere a un altro programma: si tocca solo insieme a BepInEx.
        private bool HasBepInEx => Directory.Exists(At("BepInEx")) || File.Exists(At("doorstop_config.ini"));

        /// <summary>Plugin e patcher di BepInEx che non fanno parte di Smile.</summary>
        public IReadOnlyList<string> ForeignPlugins =>
            new[] { @"BepInEx\plugins", @"BepInEx\patchers" }.Select(At).Where(Directory.Exists)
                .SelectMany(Directory.GetFileSystemEntries).Select(Path.GetFileName)
                .Where(n => !OurPlugins.Contains(n, StringComparer.OrdinalIgnoreCase)).ToList();

        public string SavedModsFolder { get; }
        public bool HasSavedMods => !Files.IsEmpty(SavedModsFolder);

        private void RequireClosed()
        {
            if (game.IsRunning) throw new SmileException("Il gioco è aperto. Chiudilo e riprova.");
        }

        private static void Explain(Action action)
        {
            try { action(); }
            catch (UnauthorizedAccessException e)
            {
                throw new SmileException("Windows non permette di scrivere nella cartella del gioco. Chiudi SmileModManager e riaprilo come amministratore.", e);
            }
            catch (IOException e) { throw new SmileException("Un file del gioco non è accessibile: " + e.Message, e); }
            catch (OperationCanceledException e) { throw new SmileException("Operazione annullata.", e); }
        }

        // ---- Installazione ----

        /// <summary>Installa, aggiorna o ripara Smile. Le mod e le loro impostazioni restano dove sono.</summary>
        public void Install()
        {
            RequireClosed();
            bool hasBepInEx = Directory.Exists(At(@"BepInEx\core"));
            if (hasBepInEx && File.Exists(At(@"BepInEx\core\BepInEx.Core.dll")))
                throw new SmileException("Nel gioco c'è BepInEx 6, che non è compatibile con Smile. Rimuovilo e riprova.");
            if (!hasBepInEx && File.Exists(At(Proxy)))
                throw new SmileException("Nella cartella del gioco c'è già un winhttp.dll di un altro programma. Toglilo e riprova.");

            Explain(() =>
            {
                using (var zip = OpenPayload())
                    foreach (var (path, entry) in PayloadFiles(zip))
                    {
                        // La configurazione di un BepInEx usato anche da altri plugin appartiene all'utente.
                        if (path == "doorstop_config.ini" && File.Exists(At(path)) && ForeignPlugins.Count > 0) continue;
                        Directory.CreateDirectory(Path.GetDirectoryName(At(path)));
                        Files.DeleteFile(At(path));
                        entry.ExtractToFile(At(path));
                    }
                Files.DeleteFile(At(PausedProxy));
                Files.DeleteDirectory(At(@"BepInEx\plugins\FuModLoader"));
                Directory.CreateDirectory(game.Mods);
                RestoreMods();
            });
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

        // ---- Pausa ----

        /// <summary>In pausa il gioco parte come l'originale, senza togliere niente.</summary>
        public void SetPaused(bool paused)
        {
            RequireClosed();
            Explain(() =>
            {
                string from = At(paused ? Proxy : PausedProxy), to = At(paused ? PausedProxy : Proxy);
                if (!File.Exists(from)) return;
                Files.DeleteFile(to);
                File.Move(from, to);
            });
        }

        // ---- Rimozione ----

        /// <param name="keepMods">Conserva le mod fuori dal gioco; altrimenti vanno nel Cestino.</param>
        /// <param name="removeForeign">Toglie anche BepInEx quando lo usano altri plugin.</param>
        public RemovalReport Uninstall(bool keepMods, bool removeForeign)
        {
            RequireClosed();
            var report = new RemovalReport();
            Explain(() =>
            {
                var foreign = ForeignPlugins;
                bool bepInEx = HasBepInEx;

                // Prima le mod: se lo spostamento non riesce, Smile è ancora intero.
                if (Files.IsEmpty(game.Mods)) Files.DeleteDirectory(game.Mods);
                else if (keepMods)
                {
                    // Copie di una rimozione precedente: non vanno mescolate né perse.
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
                    // I plugin di altri vanno nel Cestino, così si possono recuperare.
                    if (foreign.Count > 0) Files.Recycle(At("BepInEx"));
                    else Files.DeleteDirectory(At("BepInEx"));
                    foreach (var name in new[] { Proxy, PausedProxy, "doorstop_config.ini", ".doorstop_version" }) Files.DeleteFile(At(name));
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
