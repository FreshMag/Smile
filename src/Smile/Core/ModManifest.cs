using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace Smile
{
    /// <summary>Contents of <c>mod.json</c>: describes a mod and its loading constraints.</summary>
    public sealed class ModManifest
    {
        /// <summary>Version of the mod.json and .smile package format this code can read.</summary>
        public const int CurrentFormat = 1;

        [JsonProperty("format")] public int Format { get; internal set; } = CurrentFormat;
        /// <summary>Unique lowercase identifier, e.g. <c>pesco.sprint</c>. Never change it once the mod is published.</summary>
        [JsonProperty("id")] public string Id { get; internal set; }
        /// <summary>Name shown in the Mods menu.</summary>
        [JsonProperty("name")] public string Name { get; internal set; }
        [JsonProperty("version")] public string Version { get; internal set; } = "1.0.0";
        [JsonProperty("author")] public string Author { get; internal set; } = "";
        [JsonProperty("description")] public string Description { get; internal set; } = "";
        /// <summary>The mod's web page, shown by SmileModManager.</summary>
        [JsonProperty("website")] public string Website { get; internal set; }
        /// <summary>Keywords, e.g. "power-up", "game mode", "graphics".</summary>
        [JsonProperty("tags")] public string[] Tags { get; internal set; } = Array.Empty<string>();
        /// <summary>Game version the mod was tested with. For information only.</summary>
        [JsonProperty("gameVersion")] public string GameVersion { get; internal set; }
        /// <summary>DLL to load. Without it, the mod only has content (the <c>assets/replace</c> folder).</summary>
        [JsonProperty("assembly")] public string Assembly { get; internal set; }
        /// <summary>Required mods: <c>"id"</c> or <c>"id>=1.2.0"</c>. They are always loaded first.</summary>
        [JsonProperty("dependencies")] public string[] Dependencies { get; internal set; } = Array.Empty<string>();
        /// <summary>If those mods are active, this one is loaded after them.</summary>
        [JsonProperty("loadAfter")] public string[] LoadAfter { get; internal set; } = Array.Empty<string>();
        /// <summary>If those mods are active, this one is loaded before them.</summary>
        [JsonProperty("loadBefore")] public string[] LoadBefore { get; internal set; } = Array.Empty<string>();
        /// <summary>Mods that can't be active together with this one.</summary>
        [JsonProperty("incompatible")] public string[] Incompatible { get; internal set; } = Array.Empty<string>();
        [JsonProperty("minSmileVersion")] public string MinSmileVersion { get; internal set; }
        /// <summary>State used the first time the mod is found.</summary>
        [JsonProperty("enabledByDefault")] public bool EnabledByDefault { get; internal set; } = true;

        private static readonly Regex IdPattern = new Regex("^[a-z0-9][a-z0-9._-]{1,63}$");

        /// <summary>Reads and checks a manifest. Throws <see cref="InvalidDataException"/> with a readable message.</summary>
        public static ModManifest Load(string path) => Parse(File.ReadAllText(path));

        /// <summary>Same as <see cref="Load"/>, from the text of mod.json.</summary>
        public static ModManifest Parse(string json)
        {
            ModManifest m;
            try { m = JsonConvert.DeserializeObject<ModManifest>(json); }
            catch (JsonException e) { throw new InvalidDataException("mod.json is not valid JSON: " + e.Message); }
            if (m == null) throw new InvalidDataException("mod.json is empty");
            if (m.Format > CurrentFormat)
                throw new InvalidDataException("the mod uses a newer format (" + m.Format + "): update Smile");
            if (m.Id == null || !IdPattern.IsMatch(m.Id))
                throw new InvalidDataException("\"id\" is missing or invalid (use only lowercase letters, digits, dots and dashes)");
            if (string.IsNullOrWhiteSpace(m.Name)) m.Name = m.Id;
            if (!TryParseVersion(m.Version, out _))
                throw new InvalidDataException("invalid \"version\":" + m.Version);
            if (m.Assembly != null && Path.GetFileName(m.Assembly) != m.Assembly)
                throw new InvalidDataException("\"assembly\" must be the name of a file in the mod's folder");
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

        /// <summary>Accepts "1", "1.2", "1.2.3", "1.2.3-beta" (the suffix is ignored).</summary>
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

    /// <summary>Dependency with an optional minimum version.</summary>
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
