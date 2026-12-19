using System;
using System.Collections.Generic;
using System.Linq;

namespace Smile
{
    /// <summary>
    /// Calcola quali mod possono partire e in che ordine. Non dipende da Unity, quindi è verificabile con i test.
    /// Regole: l'ordine scelto dall'utente vale sempre, tranne dove una dipendenza, "loadAfter" o "loadBefore"
    /// obbliga a spostare una mod.
    /// </summary>
    internal static class LoadOrder
    {
        internal sealed class Result
        {
            /// <summary>Mod da attivare, già nell'ordine di caricamento.</summary>
            public readonly List<ModManifest> Order = new List<ModManifest>();
            /// <summary>Mod abilitate dall'utente che non possono partire, con il motivo.</summary>
            public readonly Dictionary<string, string> Blocked = new Dictionary<string, string>();
            public readonly List<string> Warnings = new List<string>();
        }

        /// <param name="enabled">Mod abilitate, nell'ordine scelto dall'utente.</param>
        /// <param name="installed">Tutte le mod installate (serve a distinguere "assente" da "disattivata").</param>
        /// <param name="loaderVersion">Versione di Smile.</param>
        public static Result Resolve(IReadOnlyList<ModManifest> enabled, IReadOnlyList<ModManifest> installed, string loaderVersion)
        {
            var result = new Result();
            var alive = new List<ModManifest>();

            foreach (var m in enabled)
            {
                if (m.MinSmileVersion != null && !DependencySpec.Parse("loader>=" + m.MinSmileVersion).Accepts(loaderVersion))
                    result.Blocked[m.Id] = "richiede Smile " + m.MinSmileVersion;
                else alive.Add(m);
            }

            // Incompatibilità: tra due mod in conflitto resta attiva quella più in alto nella lista.
            for (int i = 0; i < alive.Count; i++)
            {
                for (int j = i + 1; j < alive.Count;)
                {
                    if (alive[i].Incompatible.Contains(alive[j].Id) || alive[j].Incompatible.Contains(alive[i].Id))
                    {
                        result.Blocked[alive[j].Id] = "incompatibile con " + alive[i].Name;
                        alive.RemoveAt(j);
                    }
                    else j++;
                }
            }

            // Dipendenze: si ripete finché non cambia nulla, perché bloccare una mod può bloccarne altre.
            bool changed;
            do
            {
                changed = false;
                for (int i = 0; i < alive.Count; i++)
                {
                    string why = MissingDependency(alive[i], alive, installed, result.Blocked);
                    if (why == null) continue;
                    result.Blocked[alive[i].Id] = why;
                    alive.RemoveAt(i--);
                    changed = true;
                }
            } while (changed);

            if (!TrySort(alive, true, result.Order, out _))
            {
                result.Warnings.Add("loadAfter/loadBefore formano un ciclo: vengono ignorati");
                result.Order.Clear();
                if (!TrySort(alive, false, result.Order, out var stuck))
                    foreach (var m in stuck) result.Blocked[m.Id] = "dipendenze circolari";
            }
            return result;
        }

        private static string MissingDependency(ModManifest mod, List<ModManifest> alive,
            IReadOnlyList<ModManifest> installed, Dictionary<string, string> blocked)
        {
            foreach (var dep in mod.ParsedDependencies)
            {
                var found = alive.FirstOrDefault(m => m.Id == dep.Id);
                if (found != null)
                {
                    if (!dep.Accepts(found.Version)) return "richiede " + found.Name + " " + dep.MinVersion + " o successiva";
                    continue;
                }
                var present = installed.FirstOrDefault(m => m.Id == dep.Id);
                if (present == null) return "manca la mod " + dep.Id;
                return blocked.ContainsKey(dep.Id) ? present.Name + " è bloccata" : "attiva prima " + present.Name;
            }
            return null;
        }

        private static bool TrySort(List<ModManifest> mods, bool soft, List<ModManifest> order, out List<ModManifest> stuck)
        {
            var before = mods.ToDictionary(m => m.Id, m => new HashSet<string>());
            foreach (var m in mods)
            {
                foreach (var d in m.ParsedDependencies) before[m.Id].Add(d.Id);
                if (!soft) continue;
                foreach (var id in m.LoadAfter) if (id != m.Id && before.ContainsKey(id)) before[m.Id].Add(id);
                foreach (var id in m.LoadBefore) if (id != m.Id && before.ContainsKey(id)) before[id].Add(m.Id);
            }
            var waiting = new List<ModManifest>(mods);
            var done = new HashSet<string>();
            while (waiting.Count > 0)
            {
                int next = waiting.FindIndex(m => before[m.Id].All(done.Contains));
                if (next < 0) { stuck = waiting; return false; }
                order.Add(waiting[next]);
                done.Add(waiting[next].Id);
                waiting.RemoveAt(next);
            }
            stuck = waiting;
            return true;
        }
    }
}
