using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace Smile
{
    /// <summary>Contenuto di <c>mod.json</c>: descrive una mod e i suoi vincoli di caricamento.</summary>
    public sealed class ModManifest
    {
        /// <summary>Versione del formato di mod.json e dei pacchetti .smile che questo codice sa leggere.</summary>
        public const int CurrentFormat = 1;

        [JsonProperty("format")] public int Format { get; internal set; } = CurrentFormat;
        /// <summary>Identificatore unico, minuscolo, es. <c>pesco.sprint</c>. Non va mai cambiato dopo la pubblicazione.</summary>
        [JsonProperty("id")] public string Id { get; internal set; }
        /// <summary>Nome mostrato nel menu Mods.</summary>
        [JsonProperty("name")] public string Name { get; internal set; }
        [JsonProperty("version")] public string Version { get; internal set; } = "1.0.0";
        [JsonProperty("author")] public string Author { get; internal set; } = "";
        [JsonProperty("description")] public string Description { get; internal set; } = "";
        /// <summary>Pagina web della mod, mostrata da SmileModManager.</summary>
        [JsonProperty("website")] public string Website { get; internal set; }
        /// <summary>Parole chiave, es. "power-up", "modalità", "grafica".</summary>
        [JsonProperty("tags")] public string[] Tags { get; internal set; } = Array.Empty<string>();
        /// <summary>Versione del gioco con cui la mod è stata provata. Solo informativa.</summary>
        [JsonProperty("gameVersion")] public string GameVersion { get; internal set; }
        /// <summary>DLL da caricare. Se manca, la mod è di soli contenuti (cartella <c>assets/replace</c>).</summary>
        [JsonProperty("assembly")] public string Assembly { get; internal set; }
        /// <summary>Mod obbligatorie: <c>"id"</c> oppure <c>"id>=1.2.0"</c>. Vengono sempre caricate prima.</summary>
        [JsonProperty("dependencies")] public string[] Dependencies { get; internal set; } = Array.Empty<string>();
        /// <summary>Se quelle mod sono attive, questa viene caricata dopo di loro.</summary>
        [JsonProperty("loadAfter")] public string[] LoadAfter { get; internal set; } = Array.Empty<string>();
        /// <summary>Se quelle mod sono attive, questa viene caricata prima di loro.</summary>
        [JsonProperty("loadBefore")] public string[] LoadBefore { get; internal set; } = Array.Empty<string>();
        /// <summary>Mod che non possono essere attive insieme a questa.</summary>
        [JsonProperty("incompatible")] public string[] Incompatible { get; internal set; } = Array.Empty<string>();
        [JsonProperty("minSmileVersion")] public string MinSmileVersion { get; internal set; }
        /// <summary>Stato usato la prima volta che la mod viene trovata.</summary>
        [JsonProperty("enabledByDefault")] public bool EnabledByDefault { get; internal set; } = true;

        private static readonly Regex IdPattern = new Regex("^[a-z0-9][a-z0-9._-]{1,63}$");

        /// <summary>Legge e controlla un manifest. Lancia <see cref="InvalidDataException"/> con un messaggio leggibile.</summary>
        public static ModManifest Load(string path) => Parse(File.ReadAllText(path));

        /// <summary>Come <see cref="Load"/>, dal testo di mod.json.</summary>
        public static ModManifest Parse(string json)
        {
            ModManifest m;
            try { m = JsonConvert.DeserializeObject<ModManifest>(json); }
            catch (JsonException e) { throw new InvalidDataException("mod.json non è un JSON valido: " + e.Message); }
            if (m == null) throw new InvalidDataException("mod.json è vuoto");
            if (m.Format > CurrentFormat)
                throw new InvalidDataException("la mod usa un formato più recente (" + m.Format + "): aggiorna Smile");
            if (m.Id == null || !IdPattern.IsMatch(m.Id))
                throw new InvalidDataException("\"id\" mancante o non valido (usa solo minuscole, cifre, punto, trattino)");
            if (string.IsNullOrWhiteSpace(m.Name)) m.Name = m.Id;
            if (!TryParseVersion(m.Version, out _))
                throw new InvalidDataException("\"version\" non valida: " + m.Version);
            if (m.Assembly != null && Path.GetFileName(m.Assembly) != m.Assembly)
                throw new InvalidDataException("\"assembly\" deve essere un nome di file nella cartella della mod");
            m.Author = m.Author ?? "";
            m.Description = m.Description ?? "";
            m.Tags = m.Tags ?? Array.Empty<string>();
            m.Dependencies = m.Dependencies ?? Array.Empty<string>();
            m.LoadAfter = m.LoadAfter ?? Array.Empty<string>();
            m.LoadBefore = m.LoadBefore ?? Array.Empty<string>();
            m.Incompatible = m.Incompatible ?? Array.Empty<string>();
            return m;
        }

        internal IEnumerable<DependencySpec> ParsedDependencies => Dependencies.Select(DependencySpec.Parse);

        /// <summary>Accetta "1", "1.2", "1.2.3", "1.2.3-beta" (il suffisso viene ignorato).</summary>
        public static bool TryParseVersion(string text, out Version version)
        {
            version = null;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var parts = text.Split('-', '+')[0].Split('.');
            if (parts.Length == 0 || parts.Length > 4) return false;
            var n = new int[4];
            for (int i = 0; i < parts.Length; i++)
                if (!int.TryParse(parts[i], out n[i]) || n[i] < 0) return false;
            version = new Version(n[0], n[1], n[2], n[3]);
            return true;
        }
    }

    /// <summary>Dipendenza con versione minima facoltativa.</summary>
    internal readonly struct DependencySpec
    {
        public readonly string Id;
        public readonly string MinVersion;

        private DependencySpec(string id, string minVersion) { Id = id; MinVersion = minVersion; }

        public static DependencySpec Parse(string text)
        {
            int i = text.IndexOf(">=", StringComparison.Ordinal);
            return i < 0
                ? new DependencySpec(text.Trim(), null)
                : new DependencySpec(text.Substring(0, i).Trim(), text.Substring(i + 2).Trim());
        }

        public bool Accepts(string version)
        {
            if (MinVersion == null) return true;
            return ModManifest.TryParseVersion(version, out var have)
                && ModManifest.TryParseVersion(MinVersion, out var want) && have >= want;
        }
    }
}
