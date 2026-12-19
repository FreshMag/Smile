using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace Smile
{
    /// <summary><c>Mods\mods.json</c>: ordine di caricamento e stato attiva/disattiva di ogni mod.</summary>
    internal sealed class ModListFile
    {
        internal sealed class Entry
        {
            [JsonProperty("id")] public string Id;
            [JsonProperty("enabled")] public bool Enabled;
        }

        [JsonProperty("mods")] public List<Entry> Mods = new List<Entry>();

        public static ModListFile Load(string path, Action<string> warn)
        {
            if (!File.Exists(path)) return new ModListFile();
            try
            {
                var f = JsonConvert.DeserializeObject<ModListFile>(File.ReadAllText(path)) ?? new ModListFile();
                f.Mods = f.Mods ?? new List<Entry>();
                f.Mods.RemoveAll(e => e == null || string.IsNullOrEmpty(e.Id));
                return f;
            }
            catch (Exception e)
            {
                // Il file illeggibile viene conservato: contiene le scelte dell'utente.
                string copy = path + ".rotto";
                try { File.Copy(path, copy, true); } catch (IOException) { }
                warn("mods.json illeggibile (" + e.Message + "): riparto da zero, copia in " + copy);
                return new ModListFile();
            }
        }

        public void Save(string path) => SafeFile.WriteAllText(path, JsonConvert.SerializeObject(this, Formatting.Indented));
    }

    internal static class SafeFile
    {
        /// <summary>Scrive su un file temporaneo e poi sostituisce, così un'interruzione non lascia file a metà.</summary>
        public static void WriteAllText(string path, string text)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, text);
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
    }
}
