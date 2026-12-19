using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Smile.API;
using Smile.UI;

namespace Smile
{
    /// <summary>Trova, ordina, attiva e disattiva le mod.</summary>
    public static class ModManager
    {
        private static readonly List<ModContainer> all = new List<ModContainer>();
        private static readonly List<ModContainer> active = new List<ModContainer>();
        private static bool gameReady;
        private static bool applying;
        private static ModLogger log;

        /// <summary>Cartella <c>Mods</c> dentro la cartella del gioco.</summary>
        public static string ModsFolder { get; private set; }
        /// <summary>Tutte le mod installate, nell'ordine di caricamento scelto.</summary>
        public static IReadOnlyList<ModContainer> All => all;
        /// <summary>Mod attive, nell'ordine in cui sono state caricate.</summary>
        public static IReadOnlyList<ModContainer> Active => active;
        /// <summary>Cambiata una qualsiasi attivazione o l'ordine.</summary>
        public static event Action Changed;

        private static string ListPath => Path.Combine(ModsFolder, "mods.json");

        public static ModContainer Find(string id) => all.FirstOrDefault(m => m.Manifest.Id == id);
        /// <summary>Vero se la mod indicata è attiva: utile per integrazioni facoltative tra mod.</summary>
        public static bool IsActive(string id) => active.Any(m => m.Manifest.Id == id);

        internal static void Initialize(string modsFolder, ModLogger logger)
        {
            log = logger;
            ModsFolder = modsFolder;
            Directory.CreateDirectory(modsFolder);
            AppDomain.CurrentDomain.AssemblyResolve += ResolveAssembly;
            Discover();
            Apply();
        }

        /// <summary>Rilegge la cartella Mods: aggiunge le nuove, toglie quelle cancellate.</summary>
        public static void Refresh()
        {
            foreach (var gone in all.Where(m => !File.Exists(Path.Combine(m.Folder, "mod.json"))).ToList())
            {
                Stop(gone);
                all.Remove(gone);
            }
            Discover();
            Apply();
        }

        private static void Discover()
        {
            var list = ModListFile.Load(ListPath, log.Warn);
            var found = new List<ModContainer>();
            foreach (var dir in Directory.GetDirectories(ModsFolder).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
            {
                string path = Path.Combine(dir, "mod.json");
                if (!File.Exists(path)) continue;
                try
                {
                    var manifest = ModManifest.Load(path);
                    var twin = found.FirstOrDefault(m => m.Manifest.Id == manifest.Id);
                    if (twin != null)
                    {
                        log.Error("id duplicato \"" + manifest.Id + "\": ignoro " + dir + ", uso " + twin.Folder);
                        continue;
                    }
                    var known = Find(manifest.Id);
                    if (known == null) known = new ModContainer { Manifest = manifest, Folder = dir, Enabled = manifest.EnabledByDefault };
                    else if (!known.Loaded) { known.Manifest = manifest; known.Folder = dir; }
                    found.Add(known);
                }
                catch (Exception e) { log.Error("Mod ignorata in " + dir + ": " + e.Message); }
            }

            // Prima le mod elencate in mods.json, nel loro ordine; poi le nuove in ordine alfabetico.
            all.Clear();
            foreach (var entry in list.Mods)
            {
                var m = found.FirstOrDefault(x => x.Manifest.Id == entry.Id);
                if (m == null || all.Contains(m)) continue;
                m.Enabled = entry.Enabled;
                all.Add(m);
            }
            all.AddRange(found.Where(m => !all.Contains(m)));
        }

        // ---- Azioni dell'utente ----

        /// <summary>Attiva o disattiva una mod, con effetto immediato, e salva la scelta.</summary>
        public static void SetEnabled(ModContainer mod, bool enabled)
        {
            if (mod.Enabled == enabled && mod.Status != ModStatus.Error) return;
            mod.Enabled = enabled;
            mod.ResetErrors();
            if (mod.Status == ModStatus.Error) mod.Status = ModStatus.Disabled;
            Save();
            Apply();
        }

        /// <summary>Sposta una mod nell'ordine di caricamento (<paramref name="delta"/> negativo = prima).</summary>
        public static bool Move(ModContainer mod, int delta)
        {
            int from = all.IndexOf(mod), to = from + delta;
            if (from < 0 || to < 0 || to >= all.Count) return false;
            all.RemoveAt(from);
            all.Insert(to, mod);
            Save();
            Apply();
            return true;
        }

        private static void Save()
        {
            var f = new ModListFile();
            // Le voci di mod non più installate restano in coda: se l'utente le rimette, ritrova la sua scelta.
            var old = ModListFile.Load(ListPath, log.Warn);
            f.Mods.AddRange(all.Select(m => new ModListFile.Entry { Id = m.Manifest.Id, Enabled = m.Enabled }));
            f.Mods.AddRange(old.Mods.Where(e => Find(e.Id) == null));
            try { f.Save(ListPath); }
            catch (Exception e) { log.Error("Impossibile salvare mods.json: " + e.Message); }
        }

        // ---- Attivazione ----

        /// <summary>
        /// Porta le mod attive allo stato richiesto. Vengono riavviate solo le mod che seguono il primo punto
        /// in cui il nuovo ordine è diverso da quello attuale.
        /// </summary>
        private static void Apply()
        {
            if (applying) return;
            applying = true;
            bool retry;
            do { retry = !ApplyOnce(); } while (retry);
            applying = false;
            Changed?.Invoke();
        }

        /// <returns>Falso se una mod non è partita: quelle che dipendono da lei vanno ricalcolate.</returns>
        private static bool ApplyOnce()
        {
            var wanted = all.Where(m => m.Enabled && m.Status != ModStatus.Error).Select(m => m.Manifest).ToList();
            var plan = LoadOrder.Resolve(wanted, all.Select(m => m.Manifest).ToList(), Plugin.Version);
            foreach (var w in plan.Warnings) log.Warn(w);

            int same = 0;
            while (same < active.Count && same < plan.Order.Count && active[same].Manifest.Id == plan.Order[same].Id) same++;
            for (int i = active.Count - 1; i >= same; i--) Stop(active[i]);

            foreach (var m in all)
            {
                if (m.Status == ModStatus.Error) continue;
                if (plan.Blocked.TryGetValue(m.Manifest.Id, out var why))
                {
                    if (m.StatusDetail != why) log.Warn(m.Manifest.Name + " non attiva: " + why);
                    m.Status = ModStatus.Blocked;
                    m.StatusDetail = why;
                }
                else if (!m.Enabled) { m.Status = ModStatus.Disabled; m.StatusDetail = ""; }
            }

            for (int i = same; i < plan.Order.Count; i++)
                if (!Start(Find(plan.Order[i].Id))) return false;
            return true;
        }

        private static bool Start(ModContainer mod)
        {
            mod.ResetErrors();
            try
            {
                if (!mod.Loaded) LoadInstance(mod, null);
                mod.Context.Active = true;
                mod.Context.Assets.ApplyReplaceFolder();
                mod.Instance.OnEnable();
                active.Add(mod);
                mod.Status = ModStatus.Active;
                if (gameReady) mod.Context.Run("OnGameReady", mod.Instance.OnGameReady);
                log.Info("Attivata: " + mod.Manifest.Name + " " + mod.Manifest.Version);
                return true;
            }
            catch (Exception e)
            {
                if (e is TargetInvocationException && e.InnerException != null) e = e.InnerException;
                log.Error(mod.Manifest.Name + " non si avvia: " + e);
                if (mod.Context != null)
                {
                    mod.Context.UndoAll();
                    mod.Context.Events.Clear();
                    mod.Context.Active = false;
                }
                active.Remove(mod);
                mod.Status = ModStatus.Error;
                mod.StatusDetail = e.Message;
                return false;
            }
        }

        private static void Stop(ModContainer mod)
        {
            if (!active.Remove(mod)) return;
            mod.Context.Run("OnDisable", mod.Instance.OnDisable);
            mod.Context.UndoAll();
            mod.Context.Events.Clear();
            mod.Context.Active = false;
            mod.Status = ModStatus.Disabled;
            log.Info("Disattivata: " + mod.Manifest.Name);
        }

        private static void LoadInstance(ModContainer mod, string renameAssemblyTo)
        {
            ModBase instance;
            if (mod.Manifest.Assembly == null) instance = new ContentMod();
            else
            {
                string dll = Path.Combine(mod.Folder, mod.Manifest.Assembly);
                if (!File.Exists(dll)) throw new FileNotFoundException("File mancante: " + mod.Manifest.Assembly);
                mod.Assembly = AssemblyLoader.Load(dll, renameAssemblyTo);
                mod.TypeNames = mod.Assembly.GetTypes().Where(t => !t.IsNested && !t.Name.StartsWith("<")).Select(t => t.FullName).ToArray();
                var types = mod.Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(ModBase).IsAssignableFrom(t)).ToList();
                if (types.Count != 1)
                    throw new InvalidDataException(mod.Manifest.Assembly
                        + " deve contenere una sola classe che eredita da ModBase (trovate: " + types.Count + ")");
                instance = (ModBase)Activator.CreateInstance(types[0], true);
            }
            mod.Context?.Log.Close();
            mod.Context = new ModContext(mod);
            instance.Context = mod.Context;
            mod.Instance = instance;
            instance.OnLoad();
            mod.Loaded = true;
        }

        /// <summary>
        /// Ricarica la DLL di una mod senza riavviare il gioco. Pensato per lo sviluppo:
        /// la vecchia DLL resta in memoria fino alla chiusura.
        /// </summary>
        public static void Reload(ModContainer mod)
        {
            int at = active.IndexOf(mod);
            for (int i = active.Count - 1; at >= 0 && i >= at; i--) Stop(active[i]);
            mod.ResetErrors();
            mod.Loaded = false;
            mod.Status = ModStatus.Disabled;
            try
            {
                mod.Manifest = ModManifest.Load(Path.Combine(mod.Folder, "mod.json"));
                LoadInstance(mod, mod.Manifest.Id + "." + DateTime.Now.Ticks);
            }
            catch (Exception e)
            {
                log.Error("Ricarica di " + mod.Manifest.Name + " non riuscita: " + e);
                mod.Status = ModStatus.Error;
                mod.StatusDetail = e.Message;
            }
            Apply();
        }

        private static Assembly ResolveAssembly(object sender, ResolveEventArgs args)
        {
            var name = new AssemblyName(args.Name).Name;
            var loaded = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name);
            if (loaded != null) return loaded;
            foreach (var m in all)
            {
                string dll = Path.Combine(m.Folder, name + ".dll");
                if (File.Exists(dll)) return AssemblyLoader.Load(dll, null);
            }
            return null;
        }

        // ---- Chiamate del motore ----

        internal static bool IsGameReady => gameReady;

        internal static void MarkGameReady() => gameReady = true;

        internal static void NotifyGameReady()
        {
            foreach (var m in active.ToArray())
            {
                m.Context.NotifyReady();
                m.Context.Run("OnGameReady", m.Instance.OnGameReady);
            }
        }

        internal static void Update()
        {
            for (int i = 0; i < active.Count; i++)
            {
                var m = active[i];
                try { m.Instance.OnUpdate(); } catch (Exception e) { m.ReportError("OnUpdate", e); }
            }
            StopFaulty();
        }

        internal static void LateUpdate()
        {
            for (int i = 0; i < active.Count; i++)
            {
                var m = active[i];
                try { m.Instance.OnLateUpdate(); } catch (Exception e) { m.ReportError("OnLateUpdate", e); }
            }
        }

        internal static void FixedUpdate()
        {
            for (int i = 0; i < active.Count; i++)
            {
                var m = active[i];
                try { m.Instance.OnFixedUpdate(); } catch (Exception e) { m.ReportError("OnFixedUpdate", e); }
            }
        }

        private static void StopFaulty()
        {
            var m = active.Find(x => x.QuarantineRequested);
            if (m == null) return;
            string detail = m.StatusDetail;
            log.Error(m.Manifest.Name + " fermata: troppi errori ravvicinati");
            Stop(m);
            m.Status = ModStatus.Error;
            m.StatusDetail = detail;
            m.QuarantineRequested = false;
            Toasts.Show(Texts.ModStopped(m.Manifest.Name), 5f);
            Apply();
        }
    }
}
