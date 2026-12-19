using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using SmileModManager.Core;

/// <summary>Prove del programma su una finta cartella del gioco: nessun file vero viene toccato.</summary>
internal static class Program
{
    private static int ok, failed;
    private static string root;

    private static void Check(string name, bool condition, string detail = "")
    {
        if (condition) ok++; else { failed++; Console.WriteLine("FALLITO  " + name + "  " + detail); }
    }

    private static string Fails(Action action)
    {
        try { action(); return null; }
        catch (SmileException e) { return e.Message; }
    }

    private static string Put(string path, string text = "x")
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);
        return path;
    }

    private static GameFolder FakeGame(string name)
    {
        string g = Path.Combine(root, name);
        foreach (var f in new[] { GameFolder.Exe, "UnityPlayer.dll", "UnityCrashHandler64.exe", @"MonoBleedingEdge\a.dll", @"Boomerang Fu_Data\Managed\Assembly-CSharp.dll" })
            Put(Path.Combine(g, f), "originale " + f);
        return new GameFolder(g);
    }

    /// <summary>Elenco di tutti i file con la loro impronta.</summary>
    private static string Snapshot(string folder)
    {
        using (var sha = SHA256.Create())
            return string.Join("\n", Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal)
                .Select(p => p.Substring(folder.Length) + (File.Exists(p) ? " " + BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(p))) : "")));
    }

    private static string Zip(string name, params (string Path, string Text)[] files)
    {
        string path = Path.Combine(root, name);
        using (var zip = new ZipArchive(File.Create(path), ZipArchiveMode.Create))
            foreach (var f in files)
                using (var w = new StreamWriter(zip.CreateEntry(f.Path).Open())) w.Write(f.Text);
        return path;
    }

    private static string Json(string id, string version = "1.0.0", string extra = "") =>
        "{\"id\":\"" + id + "\",\"name\":\"Mod " + id + "\",\"version\":\"" + version + "\"" + extra + "}";

    private static int Main()
    {
        root = Path.Combine(Path.GetTempPath(), "smile-prove-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try { EngineTests(); PackageTests(); LibraryTests(); SteamTests(); }
        finally { Directory.Delete(root, true); }
        Console.WriteLine(ok + " riusciti, " + failed + " falliti");
        return failed == 0 ? 0 : 1;
    }

    private static void EngineTests()
    {
        var game = FakeGame("gioco");
        string clean = Snapshot(game.Root), saved = Path.Combine(root, "conservate");
        var engine = new Engine(game, saved);
        Check("gioco riconosciuto", GameFolder.IsValid(game.Root));
        Check("cartella qualsiasi rifiutata", !GameFolder.IsValid(root) && !GameFolder.IsValid(null) && !GameFolder.IsValid("a|b"));
        Check("all'inizio non installato", engine.State == EngineState.NotInstalled);

        engine.Install();
        Check("installato", engine.State == EngineState.Installed, engine.State.ToString());
        Check("versione", engine.InstalledVersion == Engine.BundledVersion);
        Check("avvio presente", File.Exists(Path.Combine(game.Root, "winhttp.dll")) && File.Exists(Path.Combine(game.Root, @"BepInEx\core\BepInEx.dll")));

        engine.SetPaused(true);
        Check("in pausa", engine.State == EngineState.Paused && !File.Exists(Path.Combine(game.Root, "winhttp.dll")));
        engine.SetPaused(false);
        Check("ripreso", engine.State == EngineState.Installed);

        File.Delete(Path.Combine(game.Root, @"BepInEx\core\0Harmony.dll"));
        Check("danno visto", engine.State == EngineState.Damaged);
        engine.Install();
        Check("riparato", engine.State == EngineState.Installed);

        // File creati dal gioco in funzione e mod con impostazioni.
        Put(Path.Combine(game.Root, @"BepInEx\LogOutput.log"));
        Put(Path.Combine(game.Root, @"BepInEx\cache\c.dat"));
        File.SetAttributes(Put(Path.Combine(game.Root, @"BepInEx\config\BepInEx.cfg")), FileAttributes.ReadOnly);
        Put(Path.Combine(game.Mods, @"prova\mod.json"), Json("a.prova"));
        Put(Path.Combine(game.Mods, @"prova\config.json"), "mie");
        Put(Path.Combine(game.Mods, "mods.json"), "{\"mods\":[]}");
        var report = engine.Uninstall(true, false);
        Check("gioco identico all'originale", Snapshot(game.Root) == clean);
        Check("rapporto pulito", report.IsClean && report.KeptMods == saved);
        Check("mod conservate", File.ReadAllText(Path.Combine(saved, @"prova\config.json")) == "mie");

        engine.Install();
        Check("mod rimesse", File.Exists(Path.Combine(game.Mods, @"prova\config.json")) && !Directory.Exists(saved));

        // Plugin di altri: restano, insieme a BepInEx.
        Put(Path.Combine(game.Root, @"BepInEx\plugins\Altro.dll"));
        report = engine.Uninstall(true, false);
        Check("altri plugin rispettati", File.Exists(Path.Combine(game.Root, @"BepInEx\plugins\Altro.dll")) && File.Exists(Path.Combine(game.Root, "winhttp.dll")));
        Check("avanzi segnalati", report.Leftovers.Contains("BepInEx") && !report.IsClean);
        Check("Smile tolto", engine.State == EngineState.NotInstalled && report.KeptPlugins.SequenceEqual(new[] { "Altro.dll" }));
        Check("resti ancora rimovibili", engine.HasTraces);
        File.Delete(Path.Combine(game.Root, @"BepInEx\plugins\Altro.dll"));
        engine.Uninstall(true, false);
        Check("resti tolti", Snapshot(game.Root) == clean && !engine.HasTraces);

        // File dell'utente nella cartella del gioco: mai cancellati, ma segnalati.
        var other = FakeGame("gioco2");
        Put(Path.Combine(other.Root, "changelog.txt"), "note mie");
        var second = new Engine(other, Path.Combine(root, "conservate2"));
        second.Install();
        report = second.Uninstall(false, false);
        Check("file estraneo intatto", File.ReadAllText(Path.Combine(other.Root, "changelog.txt")) == "note mie" && report.Leftovers.SequenceEqual(new[] { "changelog.txt" }));

        // Vecchio nome del motore.
        var old = FakeGame("gioco3");
        Put(Path.Combine(old.Root, @"BepInEx\core\BepInEx.dll"));
        Put(Path.Combine(old.Root, @"BepInEx\plugins\FuModLoader\FuModLoader.dll"));
        var third = new Engine(old, Path.Combine(root, "conservate3"));
        Check("vecchio motore da aggiornare", third.State == EngineState.Outdated);
        third.Install();
        Check("vecchio motore sostituito", third.State == EngineState.Installed && !Directory.Exists(Path.Combine(old.Root, @"BepInEx\plugins\FuModLoader")));

        var foreign = FakeGame("gioco4");
        Put(Path.Combine(foreign.Root, "winhttp.dll"), "altro programma");
        Check("winhttp altrui non sovrascritto", Fails(() => new Engine(foreign, saved).Install()) != null
            && File.ReadAllText(Path.Combine(foreign.Root, "winhttp.dll")) == "altro programma");
        new Engine(foreign, saved).Uninstall(true, false);
        Check("winhttp altrui non rimosso", File.Exists(Path.Combine(foreign.Root, "winhttp.dll")));
    }

    private static void PackageTests()
    {
        string good = Zip("buona.smile", ("mod.json", Json("a.buona", "1.2.0", ",\"tags\":[\"prova\"],\"website\":\"https://example.com\"")), ("preview.png", "img"),
            ("README.md", "# Ciao"), ("screenshots/1.png", "img"), ("assets/replace/textures/a.png", "img"), ("assets/suono.wav", "w"), ("assets/lang/it.json", "{}"), ("config.json", "altrui"));
        using (var p = SmilePackage.Open(good))
        {
            Check("informazioni lette", p.Info.Manifest.Version == "1.2.0" && p.Info.Manifest.Tags.Single() == "prova" && p.Info.Readme == "# Ciao");
            Check("immagini trovate", p.Info.Preview == "preview.png" && p.Info.Screenshots.Count == 1 && p.Info.Artwork.Count == 1);
            Check("contenuto descritto", string.Join(", ", p.Info.Contents) == "1 immagine, 1 suono, 1 lingua", string.Join(", ", p.Info.Contents));
            string target = Path.Combine(root, "estratta");
            p.ExtractTo(target);
            Check("estrazione", File.Exists(Path.Combine(target, @"assets\replace\textures\a.png")) && !File.Exists(Path.Combine(target, "config.json")));
            string again = Path.Combine(root, "rifatta.smile");
            SmilePackage.Create(target, again);
            using (var q = SmilePackage.Open(again)) Check("andata e ritorno", q.Sizes.Keys.OrderBy(k => k).SequenceEqual(p.Sizes.Keys.Where(k => k != "config.json").OrderBy(k => k)));
        }
        using (var p = SmilePackage.Open(Zip("cartella.zip", ("Mia/mod.json", Json("a.mia")), ("Mia/assets/x.png", "i"))))
            Check("zip con una cartella", p.Sizes.ContainsKey("assets/x.png"));

        foreach (var bad in new[] { "../fuori.txt", "a/../../fuori.txt", "/assoluto.txt", "C:/fuori.txt", "a\\..\\..\\fuori.txt", "assets/nul.txt", "assets/punto.", "flusso.txt:nascosto" })
            Check("percorso rifiutato " + bad, Fails(() => SmilePackage.Open(Zip("cattiva.smile", ("mod.json", Json("a.cattiva")), (bad, "x"))).Dispose()) != null);
        Check("senza mod.json", Fails(() => SmilePackage.Open(Zip("vuota.smile", ("a.txt", "x")))).Contains("mod.json"));
        Check("due mod", Fails(() => SmilePackage.Open(Zip("due.smile", ("a/mod.json", Json("a.a")), ("b/mod.json", Json("b.b"))))).Contains("più mod"));
        Check("doppione", Fails(() => SmilePackage.Open(Zip("doppia.smile", ("mod.json", Json("a.a")), ("A.txt", "1"), ("a.txt", "2")))).Contains("due volte"));
        Check("dll mancante", Fails(() => SmilePackage.Open(Zip("dll.smile", ("mod.json", Json("a.a", "1.0", ",\"assembly\":\"No.dll\""))))).Contains("No.dll"));
        Check("formato futuro", Fails(() => SmilePackage.Open(Zip("futura.smile", ("mod.json", Json("a.a", "1.0", ",\"format\":9"))))).Contains("aggiorna Smile"));
        Check("non è uno zip", Fails(() => SmilePackage.Open(Put(Path.Combine(root, "finta.smile"), "ciao"))) != null);

        // Dimensione dichiarata falsa: si riscrive la lunghezza nell'indice dello zip.
        string lying = Zip("bugiarda.smile", ("mod.json", Json("a.bugiarda")), ("assets/grande.txt", new string('a', 50000)));
        var bytes = File.ReadAllBytes(lying);
        for (int i = 0; i + 46 < bytes.Length; i++)
            if (bytes[i] == 0x50 && bytes[i + 1] == 0x4b && bytes[i + 2] == 1 && bytes[i + 3] == 2 && Encoding.ASCII.GetString(bytes, i + 46, 6) == "assets")
                BitConverter.GetBytes(10).CopyTo(bytes, i + 24);
        File.WriteAllBytes(lying, bytes);
        using (var p = SmilePackage.Open(lying))
        {
            bool caught = false;
            try { caught = p.Read("assets/grande.txt").Length <= 10; } catch (InvalidDataException) { caught = true; }
            Check("dimensione falsa", caught);
        }
    }

    private static void LibraryTests()
    {
        var game = FakeGame("libreria");
        new Engine(game, Path.Combine(root, "c")).Install();
        var lib = new ModLibrary(game, Engine.BundledVersion);
        InstalledMod Import(string file, params (string, string)[] files) { using (var p = SmilePackage.Open(Zip(file, files))) return lib.Import(p); }

        Import("1.smile", ("mod.json", Json("a.uno")), ("vecchio.txt", "1"));
        Import("2.smile", ("mod.json", Json("a.due", "1.0", ",\"dependencies\":[\"a.uno>=1.0\"]")));
        Import("3.smile", ("mod.json", Json("con")));
        Check("tre mod in ordine", string.Join(",", lib.Mods.Select(m => m.Id)) == "a.uno,a.due,con", string.Join(",", lib.Mods.Select(m => m.Id)));
        Check("nome riservato evitato", Path.GetFileName(lib.Find("con").Folder) != "con");

        lib.SetEnabled(lib.Find("a.uno"), false);
        Check("dipendenza spenta", lib.Find("a.due").State == ModState.Blocked && lib.Find("a.due").Problem.Length > 0);
        Check("chi dipende", lib.Dependents(lib.Find("a.uno")).Single().Id == "a.due");
        lib.SetEnabled(lib.Find("a.uno"), true);
        Check("dipendenza riaccesa", lib.Find("a.due").State == ModState.On);

        lib.Move(lib.Find("con"), 0);
        lib.SetEnabled(lib.Find("con"), false);
        Put(Path.Combine(lib.Find("con").Folder, "config.json"), "mie");
        var updated = Import("3b.smile", ("mod.json", Json("con", "2.0")), ("config.json", "altrui"));
        Check("aggiornamento conserva tutto", updated.Info.Manifest.Version == "2.0" && lib.Mods[0].Id == "con" && !updated.Enabled
            && File.ReadAllText(Path.Combine(updated.Folder, "config.json")) == "mie");
        Import("1b.smile", ("mod.json", Json("a.uno", "1.1")));
        Check("file vecchi tolti", !File.Exists(Path.Combine(lib.Find("a.uno").Folder, "vecchio.txt")));
        Check("nessun residuo", !Directory.Exists(Path.Combine(game.Mods, ".importazione")));

        Put(Path.Combine(game.Mods, @"rotta\mod.json"), "{ non json");
        Put(Path.Combine(game.Mods, @"zcopia\mod.json"), Json("a.uno"));
        Put(Path.Combine(game.Mods, @"senzadll\mod.json"), Json("a.senzadll", "1.0", ",\"assembly\":\"X.dll\""));
        var fresh = new ModLibrary(game, Engine.BundledVersion);
        fresh.Reload();
        Check("stato riletto", fresh.Mods[0].Id == "con" && !fresh.Mods[0].Enabled);
        Check("mod rotte elencate", fresh.Mods.Count(m => m.State == ModState.Broken) == 3, string.Join(" | ", fresh.Mods.Select(m => m.Name + ":" + m.State)));
        fresh.ResetSettings(fresh.Find("con"));
        Check("impostazioni azzerate", !fresh.Find("con").HasSettings);
        Check("versione motore", new Func<bool>(() => { var l = new ModLibrary(game, Engine.BundledVersion);
            Put(Path.Combine(game.Mods, @"nuovissima\mod.json"), Json("a.nuovissima", "1.0", ",\"minSmileVersion\":\"99.0\"")); l.Reload(); return l.Find("a.nuovissima").State == ModState.Blocked; })());
    }

    private static void SteamTests()
    {
        var found = GameFolder.Libraries("\"libraryfolders\"{\"0\"{\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"}\"1\"{\"path\" \"D:\\\\Giochi\"}}").ToList();
        Check("librerie di Steam", found.SequenceEqual(new[] { @"C:\Program Files (x86)\Steam", @"D:\Giochi" }), string.Join("|", found));
    }
}
