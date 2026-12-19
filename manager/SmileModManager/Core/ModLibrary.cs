using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Smile;

namespace SmileModManager.Core
{
    public enum ModState { On, Off, Blocked, Broken }

    /// <summary>Una mod installata nel gioco.</summary>
    public sealed class InstalledMod
    {
        public string Folder { get; internal set; }
        /// <summary>Null se mod.json non si legge.</summary>
        public ModInfo Info { get; internal set; }
        public bool Enabled { get; internal set; }
        public ModState State { get; internal set; }
        /// <summary>Motivo per cui la mod non può partire.</summary>
        public string Problem { get; internal set; } = "";

        public string Id => Info?.Manifest.Id;
        public string Name => Info?.Manifest.Name ?? Path.GetFileName(Folder);
        public bool HasSettings => File.Exists(Path.Combine(Folder, "config.json"));
    }

    /// <summary>Mod nella cartella Mods del gioco, con le stesse regole che Smile usa dentro il gioco.</summary>
    public sealed class ModLibrary
    {
        private readonly GameFolder game;
        private readonly string engineVersion;
        private List<InstalledMod> mods = new List<InstalledMod>();

        public ModLibrary(GameFolder game, string engineVersion) { this.game = game; this.engineVersion = engineVersion; }

        private string ListPath => Path.Combine(game.Mods, "mods.json");
        /// <summary>Nell'ordine di caricamento; in fondo quelle illeggibili.</summary>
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
                        if (twin != null) throw new InvalidDataException("È una copia di " + twin.Name + ", già presente nella cartella " + Path.GetFileName(twin.Folder));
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
                m.Problem = "Manca il file " + dll;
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
            if (game.IsRunning) throw new SmileException("Il gioco è aperto. Usa il suo menu Mods, oppure chiudilo.");
        }

        private static void Explain(Action action)
        {
            try { action(); }
            catch (UnauthorizedAccessException e)
            {
                throw new SmileException("Windows non permette di scrivere nella cartella delle mod. Chiudi SmileModManager e riaprilo come amministratore.", e);
            }
            catch (IOException e) { throw new SmileException("Un file della mod non è accessibile: " + e.Message, e); }
            catch (OperationCanceledException e) { throw new SmileException("Operazione annullata.", e); }
        }

        private void Save()
        {
            // Le voci di mod tolte restano in coda: rimettendole si ritrova la propria scelta.
            var file = new ModListFile();
            var here = mods.Where(m => m.Info != null).ToList();
            file.Mods.AddRange(here.Select(m => new ModListFile.Entry { Id = m.Id, Enabled = m.Enabled }));
            file.Mods.AddRange(ModListFile.Load(ListPath, _ => { }).Mods.Where(e => here.All(m => m.Id != e.Id)));
            Explain(() => file.Save(ListPath));
        }

        // ---- Azioni ----

        public void SetEnabled(InstalledMod mod, bool enabled)
        {
            RequireClosed();
            if (mod.Info == null) throw new SmileException(mod.Name + " non si può accendere: mod.json non è leggibile.");
            mod.Enabled = enabled;
            Save();
            Resolve();
        }

        /// <summary>Porta una mod alla posizione indicata, contando da 0.</summary>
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

        /// <summary>Installa o sostituisce una mod. Posizione, stato e impostazioni di quella esistente restano.</summary>
        public InstalledMod Import(SmilePackage package)
        {
            RequireClosed();
            string id = package.Info.Manifest.Id;
            var old = Find(id);
            Explain(() =>
            {
                // Dentro Mods, per poter sostituire la cartella con un solo spostamento.
                string work = Path.Combine(game.Mods, ".importazione"), fresh = Path.Combine(work, "nuova"), aside = Path.Combine(work, "precedente");
                Files.DeleteDirectory(work);
                try
                {
                    try { package.ExtractTo(fresh); }
                    catch (InvalidDataException e) { throw new SmileException(package.FileName + " è danneggiato: " + e.Message, e); }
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
            // Windows ignora i punti finali nei nomi e riserva nomi come "con" e "nul".
            string name = id.TrimEnd('.');
            if (!SmilePackage.IsSafeName(name)) name = "mod-" + name;
            string path = Path.Combine(game.Mods, name), free = path;
            for (int i = 2; Directory.Exists(free); i++) free = path + "-" + i;
            return free;
        }

        /// <summary>Sposta la mod nel Cestino.</summary>
        public void Delete(InstalledMod mod)
        {
            RequireClosed();
            Explain(() => Files.Recycle(mod.Folder));
            Reload();
        }

        /// <summary>Alla prossima partita la mod riparte dalle impostazioni iniziali.</summary>
        public void ResetSettings(InstalledMod mod)
        {
            RequireClosed();
            Explain(() => Files.DeleteFile(Path.Combine(mod.Folder, "config.json")));
        }

        /// <summary>Mod accese che hanno bisogno di quella indicata.</summary>
        public IReadOnlyList<InstalledMod> Dependents(InstalledMod mod) => mods
            .Where(m => m != mod && m.Enabled && m.Info != null && m.Info.Manifest.ParsedDependencies.Any(d => d.Id == mod.Id)).ToList();
    }
}
