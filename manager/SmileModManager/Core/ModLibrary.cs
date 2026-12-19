using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Smile;

namespace SmileModManager.Core
{
    public enum ModState { On, Off, Blocked, Broken }

    /// <summary>A mod installed in the game.</summary>
    public sealed class InstalledMod
    {
        public string Folder { get; internal set; }
        /// <summary>Null if mod.json can't be read.</summary>
        public ModInfo Info { get; internal set; }
        public bool Enabled { get; internal set; }
        public ModState State { get; internal set; }
        /// <summary>Why the mod can't start.</summary>
        public string Problem { get; internal set; } = "";

        public string Id => Info?.Manifest.Id;
        public string Name => Info?.Manifest.Name ?? Path.GetFileName(Folder);
        public bool HasSettings => File.Exists(Path.Combine(Folder, "config.json"));
    }

    /// <summary>The mods in the game's Mods folder, with the same rules Smile uses inside the game.</summary>
    public sealed class ModLibrary
    {
        private readonly GameFolder game;
        private readonly string engineVersion;
        private List<InstalledMod> mods = new List<InstalledMod>();

        public ModLibrary(GameFolder game, string engineVersion) { this.game = game; this.engineVersion = engineVersion; }

        private string ListPath => Path.Combine(game.Mods, "mods.json");
        /// <summary>In load order; unreadable ones at the end.</summary>
        public IReadOnlyList<InstalledMod> Mods => mods;

        public InstalledMod Find(string id) => mods.FirstOrDefault(m => m.Info != null && m.Id == id);

        public void Reload()
        {
            var found = new List<InstalledMod>();
            var broken = new List<InstalledMod>();
            if (Directory.Exists(game.Mods))
                foreach (var dir in Directory.GetDirectories(game.Mods).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
                {
                    if (!File.Exists(Path.Combine(dir, "mod.json"))) continue;
                    var mod = new InstalledMod { Folder = dir };
                    try
                    {
                        var info = ModInfo.Read(new FolderFiles(dir));
                        var twin = found.FirstOrDefault(m => m.Id == info.Manifest.Id);
                        if (twin != null) throw new InvalidDataException("It is a copy of " + twin.Name + ", already in the folder " + Path.GetFileName(twin.Folder));
                        mod.Info = info;
                        mod.Enabled = info.Manifest.EnabledByDefault;
                        found.Add(mod);
                    }
                    catch (Exception e) when (e is InvalidDataException || e is IOException || e is UnauthorizedAccessException)
                    {
                        mod.State = ModState.Broken;
                        mod.Problem = e.Message;
                        broken.Add(mod);
                    }
                }

            var ordered = new List<InstalledMod>();
            foreach (var entry in ModListFile.Load(ListPath, _ => { }).Mods)
            {
                var mod = found.FirstOrDefault(m => m.Id == entry.Id);
                if (mod == null || ordered.Contains(mod)) continue;
                mod.Enabled = entry.Enabled;
                ordered.Add(mod);
            }
            ordered.AddRange(found.Except(ordered).ToList());
            mods = ordered.Concat(broken).ToList();
            Resolve();
        }

        private void Resolve()
        {
            var valid = mods.Where(m => m.Info != null).ToList();
            foreach (var m in valid)
            {
                m.Problem = "";
                m.State = m.Enabled ? ModState.On : ModState.Off;
                string dll = m.Info.Manifest.Assembly;
                if (dll == null || m.Info.Files.Sizes.ContainsKey(dll)) continue;
                m.State = ModState.Broken;
                m.Problem = "Missing file: " + dll;
            }
            var plan = LoadOrder.Resolve(valid.Where(m => m.State == ModState.On).Select(m => m.Info.Manifest).ToList(),
                valid.Select(m => m.Info.Manifest).ToList(), engineVersion);
            foreach (var b in plan.Blocked)
            {
                var mod = valid.First(m => m.Id == b.Key);
                mod.State = ModState.Blocked;
                mod.Problem = char.ToUpper(b.Value[0]) + b.Value.Substring(1);
            }
        }

        private void RequireClosed()
        {
            if (game.IsRunning) throw new SmileException("The game is running. Use its Mods menu, or close it.");
        }

        private static void Explain(Action action)
        {
            try { action(); }
            catch (UnauthorizedAccessException e)
            {
                throw new SmileException("Windows doesn't allow writing to the mods folder. Close SmileModManager and open it again as administrator.", e);
            }
            catch (IOException e) { throw new SmileException("A mod file can't be accessed: " + e.Message, e); }
            catch (OperationCanceledException e) { throw new SmileException("Operation canceled.", e); }
        }

        private void Save()
        {
            // Entries of removed mods stay at the end: putting a mod back restores the earlier choice.
            var file = new ModListFile();
            var here = mods.Where(m => m.Info != null).ToList();
            file.Mods.AddRange(here.Select(m => new ModListFile.Entry { Id = m.Id, Enabled = m.Enabled }));
            file.Mods.AddRange(ModListFile.Load(ListPath, _ => { }).Mods.Where(e => here.All(m => m.Id != e.Id)));
            Explain(() => file.Save(ListPath));
        }

        // ---- Actions ----

        public void SetEnabled(InstalledMod mod, bool enabled)
        {
            RequireClosed();
            if (mod.Info == null) throw new SmileException(mod.Name + " can't be turned on: its mod.json is unreadable.");
            mod.Enabled = enabled;
            Save();
            Resolve();
        }

        /// <summary>Moves a mod to the given position, counting from 0.</summary>
        public void Move(InstalledMod mod, int index)
        {
            RequireClosed();
            if (mod.Info == null) return;
            int last = mods.Count(m => m.Info != null) - 1;
            mods.Remove(mod);
            mods.Insert(Math.Max(0, Math.Min(index, last)), mod);
            Save();
            Resolve();
        }

        /// <summary>Installs or replaces a mod. The position, state and settings of the existing one stay.</summary>
        public InstalledMod Import(SmilePackage package)
        {
            RequireClosed();
            string id = package.Info.Manifest.Id;
            var old = Find(id);
            Explain(() =>
            {
                // Inside Mods, so that the folder can be swapped with a single move.
                string work = Path.Combine(game.Mods, ".importing"), fresh = Path.Combine(work, "new"), aside = Path.Combine(work, "previous");
                Files.DeleteDirectory(work);
                try
                {
                    try { package.ExtractTo(fresh); }
                    catch (InvalidDataException e) { throw new SmileException(package.FileName + " is damaged: " + e.Message, e); }
                    if (old == null)
                    {
                        Directory.Move(fresh, FreeFolder(id));
                        return;
                    }
                    if (old.HasSettings) File.Copy(Path.Combine(old.Folder, "config.json"), Path.Combine(fresh, "config.json"));
                    Directory.Move(old.Folder, aside);
                    try { Directory.Move(fresh, old.Folder); }
                    catch { Directory.Move(aside, old.Folder); throw; }
                }
                finally { Files.DeleteDirectory(work); }
            });
            Reload();
            Save();
            return Find(id);
        }

        private string FreeFolder(string id)
        {
            // Windows ignores trailing dots in names and reserves names such as "con" and "nul".
            string name = id.TrimEnd('.');
            if (!SmilePackage.IsSafeName(name)) name = "mod-" + name;
            string path = Path.Combine(game.Mods, name), free = path;
            for (int i = 2; Directory.Exists(free); i++) free = path + "-" + i;
            return free;
        }

        /// <summary>Moves the mod to the Recycle Bin.</summary>
        public void Delete(InstalledMod mod)
        {
            RequireClosed();
            Explain(() => Files.Recycle(mod.Folder));
            Reload();
        }

        /// <summary>The next time the game starts, the mod goes back to its default settings.</summary>
        public void ResetSettings(InstalledMod mod)
        {
            RequireClosed();
            Explain(() => Files.DeleteFile(Path.Combine(mod.Folder, "config.json")));
        }

        /// <summary>Enabled mods that need the given one.</summary>
        public IReadOnlyList<InstalledMod> Dependents(InstalledMod mod) => mods
            .Where(m => m != mod && m.Enabled && m.Info != null && m.Info.Manifest.ParsedDependencies.Any(d => d.Id == mod.Id)).ToList();
    }
}
