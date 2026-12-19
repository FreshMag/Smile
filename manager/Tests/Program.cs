using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using SmileModManager.Core;

/// <summary>Tests of the program on a fake game folder: no real file is touched.</summary>
internal static class Program
{
    private static int ok, failed;
    private static string root;

    private static void Check(string name, bool condition, string detail = "")
    {
        if (condition) ok++; else { failed++; Console.WriteLine("FAILED  " + name + "  " + detail); }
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
            Put(Path.Combine(g, f), "original " + f);
        return new GameFolder(g);
    }

    /// <summary>Lists every file with its hash.</summary>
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
        root = Path.Combine(Path.GetTempPath(), "smile-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try { EngineTests(); PackageTests(); LibraryTests(); SteamTests(); UpgradeTests(); ReleaseTests(); UpdateTests(); }
        finally { Directory.Delete(root, true); }
        Console.WriteLine(ok + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }

    private static void EngineTests()
    {
        var game = FakeGame("game");
        string clean = Snapshot(game.Root), saved = Path.Combine(root, "kept");
        var engine = new Engine(game, saved);
        Check("game recognized", GameFolder.IsValid(game.Root));
        Check("any other folder rejected", !GameFolder.IsValid(root) && !GameFolder.IsValid(null) && !GameFolder.IsValid("a|b"));
        Check("not installed at first", engine.State == EngineState.NotInstalled);

        engine.Install();
        Check("installed", engine.State == EngineState.Installed, engine.State.ToString());
        Check("version", engine.InstalledVersion == Engine.BundledVersion);
        Check("loader present", File.Exists(Path.Combine(game.Root, "winhttp.dll")) && File.Exists(Path.Combine(game.Root, @"BepInEx\core\BepInEx.dll")));

        engine.SetPaused(true);
        Check("paused", engine.State == EngineState.Paused && !File.Exists(Path.Combine(game.Root, "winhttp.dll")));
        engine.SetPaused(false);
        Check("resumed", engine.State == EngineState.Installed);

        File.Delete(Path.Combine(game.Root, @"BepInEx\core\0Harmony.dll"));
        Check("damage noticed", engine.State == EngineState.Damaged);
        engine.Install();
        Check("repaired", engine.State == EngineState.Installed);

        // Files created by the running game, and a mod with settings.
        Put(Path.Combine(game.Root, @"BepInEx\LogOutput.log"));
        Put(Path.Combine(game.Root, @"BepInEx\cache\c.dat"));
        File.SetAttributes(Put(Path.Combine(game.Root, @"BepInEx\config\BepInEx.cfg")), FileAttributes.ReadOnly);
        Put(Path.Combine(game.Mods, @"trial\mod.json"), Json("a.trial"));
        Put(Path.Combine(game.Mods, @"trial\config.json"), "mine");
        Put(Path.Combine(game.Mods, "mods.json"), "{\"mods\":[]}");
        var report = engine.Uninstall(true, false);
        Check("game identical to the original", Snapshot(game.Root) == clean);
        Check("clean report", report.IsClean && report.KeptMods == saved);
        Check("mods kept", File.ReadAllText(Path.Combine(saved, @"trial\config.json")) == "mine");

        engine.Install();
        Check("mods put back", File.Exists(Path.Combine(game.Mods, @"trial\config.json")) && !Directory.Exists(saved));

        // Other people's plugins: they stay, together with BepInEx.
        Put(Path.Combine(game.Root, @"BepInEx\plugins\Other.dll"));
        report = engine.Uninstall(true, false);
        Check("other plugins left alone", File.Exists(Path.Combine(game.Root, @"BepInEx\plugins\Other.dll")) && File.Exists(Path.Combine(game.Root, "winhttp.dll")));
        Check("leftovers reported", report.Leftovers.Contains("BepInEx") && !report.IsClean);
        Check("Smile removed", engine.State == EngineState.NotInstalled && report.KeptPlugins.SequenceEqual(new[] { "Other.dll" }));
        Check("leftovers still removable", engine.HasTraces);
        File.Delete(Path.Combine(game.Root, @"BepInEx\plugins\Other.dll"));
        engine.Uninstall(true, false);
        Check("leftovers removed", Snapshot(game.Root) == clean && !engine.HasTraces);

        // The user's own files in the game folder: never deleted, but reported.
        var other = FakeGame("game2");
        Put(Path.Combine(other.Root, "changelog.txt"), "my notes");
        var second = new Engine(other, Path.Combine(root, "kept2"));
        second.Install();
        report = second.Uninstall(false, false);
        Check("unrelated file untouched", File.ReadAllText(Path.Combine(other.Root, "changelog.txt")) == "my notes" && report.Leftovers.SequenceEqual(new[] { "changelog.txt" }));

        // The engine's old name.
        var old = FakeGame("game3");
        Put(Path.Combine(old.Root, @"BepInEx\core\BepInEx.dll"));
        Put(Path.Combine(old.Root, @"BepInEx\plugins\FuModLoader\FuModLoader.dll"));
        var third = new Engine(old, Path.Combine(root, "kept3"));
        Check("old engine to be updated", third.State == EngineState.Outdated);
        third.Install();
        Check("old engine replaced", third.State == EngineState.Installed && !Directory.Exists(Path.Combine(old.Root, @"BepInEx\plugins\FuModLoader")));

        var foreign = FakeGame("game4");
        Put(Path.Combine(foreign.Root, "winhttp.dll"), "another program");
        Check("someone else's winhttp not overwritten", Fails(() => new Engine(foreign, saved).Install()) != null
            && File.ReadAllText(Path.Combine(foreign.Root, "winhttp.dll")) == "another program");
        new Engine(foreign, saved).Uninstall(true, false);
        Check("someone else's winhttp not removed", File.Exists(Path.Combine(foreign.Root, "winhttp.dll")));
    }

    private static void PackageTests()
    {
        string good = Zip("good.smile", ("mod.json", Json("a.good", "1.2.0", ",\"tags\":[\"trial\"],\"website\":\"https://example.com\"")), ("preview.png", "img"),
            ("README.md", "# Hello"), ("screenshots/1.png", "img"), ("assets/replace/textures/a.png", "img"), ("assets/sound.wav", "w"), ("assets/lang/en.json", "{}"), ("config.json", "theirs"));
        using (var p = SmilePackage.Open(good))
        {
            Check("information read", p.Info.Manifest.Version == "1.2.0" && p.Info.Manifest.Tags.Single() == "trial" && p.Info.Readme == "# Hello");
            Check("images found", p.Info.Preview == "preview.png" && p.Info.Screenshots.Count == 1 && p.Info.Artwork.Count == 1);
            Check("contents described", string.Join(", ", p.Info.Contents) == "1 image, 1 sound, 1 language", string.Join(", ", p.Info.Contents));
            string target = Path.Combine(root, "extracted");
            p.ExtractTo(target);
            Check("extraction", File.Exists(Path.Combine(target, @"assets\replace\textures\a.png")) && !File.Exists(Path.Combine(target, "config.json")));
            string again = Path.Combine(root, "remade.smile");
            SmilePackage.Create(target, again);
            using (var q = SmilePackage.Open(again)) Check("round trip", q.Sizes.Keys.OrderBy(k => k).SequenceEqual(p.Sizes.Keys.Where(k => k != "config.json").OrderBy(k => k)));
        }
        using (var p = SmilePackage.Open(Zip("folder.zip", ("Mine/mod.json", Json("a.mine")), ("Mine/assets/x.png", "i"))))
            Check("zip with a single folder", p.Sizes.ContainsKey("assets/x.png"));

        foreach (var bad in new[] { "../outside.txt", "a/../../outside.txt", "/absolute.txt", "C:/outside.txt", "a\\..\\..\\outside.txt", "assets/nul.txt", "assets/dot.", "stream.txt:hidden" })
            Check("path rejected " + bad, Fails(() => SmilePackage.Open(Zip("bad.smile", ("mod.json", Json("a.bad")), (bad, "x"))).Dispose()) != null);
        Check("no mod.json", Fails(() => SmilePackage.Open(Zip("empty.smile", ("a.txt", "x")))).Contains("mod.json"));
        Check("two mods", Fails(() => SmilePackage.Open(Zip("two.smile", ("a/mod.json", Json("a.a")), ("b/mod.json", Json("b.b"))))).Contains("several mods"));
        Check("duplicate", Fails(() => SmilePackage.Open(Zip("double.smile", ("mod.json", Json("a.a")), ("A.txt", "1"), ("a.txt", "2")))).Contains("twice"));
        Check("missing dll", Fails(() => SmilePackage.Open(Zip("dll.smile", ("mod.json", Json("a.a", "1.0", ",\"assembly\":\"No.dll\""))))).Contains("No.dll"));
        Check("future format", Fails(() => SmilePackage.Open(Zip("future.smile", ("mod.json", Json("a.a", "1.0", ",\"format\":9"))))).Contains("update Smile"));
        Check("not a zip", Fails(() => SmilePackage.Open(Put(Path.Combine(root, "fake.smile"), "hello"))) != null);

        // False declared size: the length in the zip's index is rewritten.
        string lying = Zip("lying.smile", ("mod.json", Json("a.lying")), ("assets/large.txt", new string('a', 50000)));
        var bytes = File.ReadAllBytes(lying);
        for (int i = 0; i + 46 < bytes.Length; i++)
            if (bytes[i] == 0x50 && bytes[i + 1] == 0x4b && bytes[i + 2] == 1 && bytes[i + 3] == 2 && Encoding.ASCII.GetString(bytes, i + 46, 6) == "assets")
                BitConverter.GetBytes(10).CopyTo(bytes, i + 24);
        File.WriteAllBytes(lying, bytes);
        using (var p = SmilePackage.Open(lying))
        {
            bool caught = false;
            try { caught = p.Read("assets/large.txt").Length <= 10; } catch (InvalidDataException) { caught = true; }
            Check("false size", caught);
        }
    }

    private static void LibraryTests()
    {
        var game = FakeGame("library");
        new Engine(game, Path.Combine(root, "c")).Install();
        var lib = new ModLibrary(game, Engine.BundledVersion);
        InstalledMod Import(string file, params (string, string)[] files) { using (var p = SmilePackage.Open(Zip(file, files))) return lib.Import(p); }

        Import("1.smile", ("mod.json", Json("a.one")), ("old.txt", "1"));
        Import("2.smile", ("mod.json", Json("a.two", "1.0", ",\"dependencies\":[\"a.one>=1.0\"]")));
        Import("3.smile", ("mod.json", Json("con")));
        Check("three mods in order", string.Join(",", lib.Mods.Select(m => m.Id)) == "a.one,a.two,con", string.Join(",", lib.Mods.Select(m => m.Id)));
        Check("reserved name avoided", Path.GetFileName(lib.Find("con").Folder) != "con");

        lib.SetEnabled(lib.Find("a.one"), false);
        Check("dependency turned off", lib.Find("a.two").State == ModState.Blocked && lib.Find("a.two").Problem.Length > 0);
        Check("dependents", lib.Dependents(lib.Find("a.one")).Single().Id == "a.two");
        lib.SetEnabled(lib.Find("a.one"), true);
        Check("dependency turned back on", lib.Find("a.two").State == ModState.On);

        lib.Move(lib.Find("con"), 0);
        lib.SetEnabled(lib.Find("con"), false);
        Put(Path.Combine(lib.Find("con").Folder, "config.json"), "mine");
        var updated = Import("3b.smile", ("mod.json", Json("con", "2.0")), ("config.json", "theirs"));
        Check("update keeps everything", updated.Info.Manifest.Version == "2.0" && lib.Mods[0].Id == "con" && !updated.Enabled
            && File.ReadAllText(Path.Combine(updated.Folder, "config.json")) == "mine");
        Import("1b.smile", ("mod.json", Json("a.one", "1.1")));
        Check("old files removed", !File.Exists(Path.Combine(lib.Find("a.one").Folder, "old.txt")));
        Check("nothing left behind", !Directory.Exists(Path.Combine(game.Mods, ".importing")));

        Put(Path.Combine(game.Mods, @"broken\mod.json"), "{ not json");
        Put(Path.Combine(game.Mods, @"zcopy\mod.json"), Json("a.one"));
        Put(Path.Combine(game.Mods, @"nodll\mod.json"), Json("a.nodll", "1.0", ",\"assembly\":\"X.dll\""));
        var fresh = new ModLibrary(game, Engine.BundledVersion);
        fresh.Reload();
        Check("state read again", fresh.Mods[0].Id == "con" && !fresh.Mods[0].Enabled);
        Check("broken mods listed", fresh.Mods.Count(m => m.State == ModState.Broken) == 3, string.Join(" | ", fresh.Mods.Select(m => m.Name + ":" + m.State)));
        fresh.ResetSettings(fresh.Find("con"));
        Check("settings reset", !fresh.Find("con").HasSettings);
        Check("engine version", new Func<bool>(() => { var l = new ModLibrary(game, Engine.BundledVersion);
            Put(Path.Combine(game.Mods, @"brandnew\mod.json"), Json("a.brandnew", "1.0", ",\"minSmileVersion\":\"99.0\"")); l.Reload(); return l.Find("a.brandnew").State == ModState.Blocked; })());
    }

    /// <summary>Names written to disk by version 1.1.0 are still understood.</summary>
    private static void UpgradeTests()
    {
        var game = FakeGame("upgrade");
        var engine = new Engine(game, Path.Combine(root, "kept5"));
        engine.Install();
        string on = Path.Combine(game.Root, "winhttp.dll"), off = on + ".spento";
        File.Move(on, off);
        Check("old pause recognized", engine.State == EngineState.Paused);
        engine.SetPaused(false);
        Check("old pause resumed", engine.State == EngineState.Installed && !File.Exists(off));
        File.Move(on, off);
        engine.Install();
        Check("old pause file removed by installing", engine.State == EngineState.Installed && !File.Exists(off));

        Settings.Folder = Path.Combine(root, "data");
        Put(Path.Combine(Settings.Folder, "preferenze.json"), "{\"gioco\":\"D:\\\\Games\\\\Fu\"}");
        Put(Path.Combine(Settings.Folder, @"Mod conservate\trial\mod.json"));
        Check("old settings read", Settings.Load().GamePath == @"D:\Games\Fu" && Settings.Load().GamePath == @"D:\Games\Fu");
        Check("old settings converted", Directory.GetFileSystemEntries(Settings.Folder).Select(Path.GetFileName).OrderBy(n => n).SequenceEqual(new[] { "Saved mods", "settings.json" }));
        Check("old kept mods found", File.Exists(Path.Combine(Settings.SavedMods, @"trial\mod.json")));
    }

    private static string ReleaseJson(string version, string digest, string url = "https://github.com/FreshMag/Smile/releases/download/v1.3.0/") =>
        "{\"tag_name\":\"v" + version + "\",\"body\":\"## [1.3.0](x)\\n\\n### Features\\n\\n* **manager:** updates itself ([abc1234](https://github.com/a/b)), closes [#3](https://github.com/a/3)\\n\\n### Which file to download\\n\\n- **SmileModManager.exe**: the program\","
        + "\"assets\":[" + string.Join(",", new[] { "SmileModManager.exe", "Smile-" + version + ".zip" }.Select(n =>
            "{\"name\":\"" + n + "\",\"digest\":\"" + digest + "\",\"browser_download_url\":\"" + url + n + "\"}")) + "]}";

    private static string Refused(Action action)
    {
        try { action(); return null; }
        catch (InvalidDataException e) { return e.Message; }
    }

    private static string Hash(byte[] data)
    {
        using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
    }

    /// <summary>What GitHub says about a release.</summary>
    private static void ReleaseTests()
    {
        byte[] file = Encoding.UTF8.GetBytes("program");
        var r = Smile.Release.Parse(ReleaseJson("1.3.0", "sha256:" + Hash(file)));
        Check("release version", r.Version == "1.3.0" && r.IsNewerThan("1.2.9") && !r.IsNewerThan("1.3.0") && !r.IsNewerThan("1.10.0"));
        Check("release files", r.Manager.Name == "SmileModManager.exe" && r.Engine.Url.EndsWith("/Smile-1.3.0.zip"));
        Check("release changes", r.Changes.SequenceEqual(new[] { "manager: updates itself" }), string.Join("|", r.Changes));
        Check("right file accepted", Refused(() => Smile.Release.Verify(file, r.Manager)) == null);
        Check("damaged file refused", Refused(() => Smile.Release.Verify(Encoding.UTF8.GetBytes("Program"), r.Manager)) != null);
        Check("file without a hash refused", Refused(() => { var _ = Smile.Release.Parse(ReleaseJson("1.3.0", "")).Manager; }) != null);
        Check("file from elsewhere refused", Refused(() => { var _ = Smile.Release.Parse(ReleaseJson("1.3.0", "sha256:" + Hash(file), "https://example.com/")).Manager; }) != null);
        Check("wrong answers refused", new[] { "", "[]", "<html>", "{}", "{\"tag_name\":\"latest\"}", "{\"tag_name\":\"v1.0\",\"assets\":3}" }.All(t => Refused(() => Smile.Release.Parse(t)) != null));
    }

    private static void UpdateTests()
    {
        // The program replaces itself.
        string program = Put(Path.Combine(root, @"app\My Manager.exe"), "one");
        Updates.Replace(program, Encoding.UTF8.GetBytes("two"));
        Check("program replaced", File.ReadAllText(program) == "two" && File.ReadAllText(program + ".old") == "one" && !File.Exists(program + ".new"));
        Updates.Replace(program, Encoding.UTF8.GetBytes("three"));
        Updates.Finish(program, "0");
        Check("old program deleted", Directory.GetFiles(Path.GetDirectoryName(program)).Length == 1 && File.ReadAllText(program) == "three");
        using (new FileStream(program, FileMode.Open, FileAccess.Read, FileShare.Read))
            Check("program in use elsewhere", Fails(() => Updates.Replace(program, new byte[1])) != null);
        Check("program untouched after a failure", File.ReadAllText(program) == "three" && Directory.GetFiles(Path.GetDirectoryName(program)).Length == 1);

        // Paused mods stay paused.
        var game = FakeGame("update");
        var engine = new Engine(game, Path.Combine(root, "kept6"));
        engine.Install();
        engine.SetPaused(true);
        engine.Update();
        Check("update keeps the pause", engine.State == EngineState.Paused);
        engine.SetPaused(false);
        Check("same version", !engine.IsNewerThanBundled);

        // The game's menu replaces the files it is using.
        string dll = Path.Combine(game.Root, @"BepInEx\plugins\Smile\Smile.dll"), core = Path.Combine(game.Root, @"BepInEx\core\BepInEx.dll"), extra = Path.Combine(game.Root, @"BepInEx\plugins\Smile\New.dll");
        string before = Snapshot(game.Root);
        byte[] Bytes(params (string, string)[] files) => File.ReadAllBytes(Zip("update.zip", files));
        var good = Bytes(("BepInEx/plugins/Smile/Smile.dll", "new smile"), ("BepInEx/plugins/Smile/New.dll", "added"), ("BepInEx/core/BepInEx.dll", "new core"), ("doorstop_config.ini", "new config"));

        Check("foreign zip refused", Refused(() => Smile.UpdateFiles.Apply(Bytes(("readme.txt", "x")), game.Root)) != null);
        Check("path outside the game refused", Refused(() => Smile.UpdateFiles.Apply(Bytes(("BepInEx/plugins/Smile/Smile.dll", "x"), ("../out.txt", "x")), game.Root)) != null && !File.Exists(Path.Combine(root, "out.txt")));
        Smile.UpdateFiles.Clean(game.Root);
        using (new FileStream(core, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            bool failed = false;
            try { Smile.UpdateFiles.Apply(good, game.Root); } catch (IOException) { failed = true; }
            Check("locked file stops the update", failed);
        }
        Directory.Delete(Path.Combine(game.Root, @"BepInEx\cache"), true);
        Check("everything back after a failure", Snapshot(game.Root) == before);

        Smile.UpdateFiles.Apply(good, game.Root);
        Check("files replaced", File.ReadAllText(dll) == "new smile" && File.ReadAllText(core) == "new core" && File.ReadAllText(extra) == "added" && File.ReadAllText(Path.Combine(game.Root, "doorstop_config.ini")) == "new config");
        Smile.UpdateFiles.Clean(game.Root);
        Check("old files deleted", !Directory.Exists(Path.Combine(game.Root, @"BepInEx\cache\Smile update")));
        Put(Path.Combine(game.Root, @"BepInEx\plugins\Other\Other.dll"));
        Put(Path.Combine(game.Root, "doorstop_config.ini"), "mine");
        Smile.UpdateFiles.Apply(good, game.Root);
        Check("shared configuration kept", File.ReadAllText(Path.Combine(game.Root, "doorstop_config.ini")) == "mine");
    }

    private static void SteamTests()
    {
        var found = GameFolder.Libraries("\"libraryfolders\"{\"0\"{\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"}\"1\"{\"path\" \"D:\\\\Games\"}}").ToList();
        Check("Steam libraries", found.SequenceEqual(new[] { @"C:\Program Files (x86)\Steam", @"D:\Games" }), string.Join("|", found));
    }
}
