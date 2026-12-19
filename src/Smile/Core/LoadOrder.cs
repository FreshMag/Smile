using System;
using System.Collections.Generic;
using System.Linq;

namespace Smile
{
    /// <summary>
    /// Works out which mods can start and in what order. It doesn't depend on Unity, so it can be tested on its own.
    /// The order chosen by the user always applies, except where a dependency, "loadAfter" or "loadBefore"
    /// forces a mod to move.
    /// </summary>
    internal static class LoadOrder
    {
        internal sealed class Result
        {
            /// <summary>Mods to start, already in load order.</summary>
            public readonly List<ModManifest> Order = new List<ModManifest>();
            /// <summary>Mods the user enabled that can't start, with the reason.</summary>
            public readonly Dictionary<string, string> Blocked = new Dictionary<string, string>();
            public readonly List<string> Warnings = new List<string>();
        }

        /// <param name="enabled">Enabled mods, in the order chosen by the user.</param>
        /// <param name="installed">Every installed mod (tells "missing" from "turned off").</param>
        /// <param name="loaderVersion">Smile version.</param>
        public static Result Resolve(IReadOnlyList<ModManifest> enabled, IReadOnlyList<ModManifest> installed, string loaderVersion)
        {
            var result = new Result();
            var alive = new List<ModManifest>();

            foreach (var m in enabled)
            {
                if (m.MinSmileVersion != null && !DependencySpec.Parse("loader>=" + m.MinSmileVersion).Accepts(loaderVersion))
                    result.Blocked[m.Id] = "requires Smile " + m.MinSmileVersion;
                else alive.Add(m);
            }

            // Incompatibilities: when two mods clash, the one higher in the list stays on.
            for (int i = 0; i < alive.Count; i++)
            {
                for (int j = i + 1; j < alive.Count;)
                {
                    if (alive[i].Incompatible.Contains(alive[j].Id) || alive[j].Incompatible.Contains(alive[i].Id))
                    {
                        result.Blocked[alive[j].Id] = "incompatible with " + alive[i].Name;
                        alive.RemoveAt(j);
                    }
                    else j++;
                }
            }

            // Dependencies: repeat until nothing changes, because blocking one mod can block others.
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
                result.Warnings.Add("loadAfter/loadBefore form a cycle: ignoring them");
                result.Order.Clear();
                if (!TrySort(alive, false, result.Order, out var stuck))
                    foreach (var m in stuck) result.Blocked[m.Id] = "circular dependencies";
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
                    if (!dep.Accepts(found.Version)) return "requires " + found.Name + " " + dep.MinVersion + " or later";
                    continue;
                }
                var present = installed.FirstOrDefault(m => m.Id == dep.Id);
                if (present == null) return "missing mod " + dep.Id;
                return blocked.ContainsKey(dep.Id) ? present.Name + " is blocked" : "turn on first: " + present.Name;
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
