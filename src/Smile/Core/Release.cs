using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Smile
{
    /// <summary>A version of Smile published on GitHub. Used by the game's Mods menu and by SmileModManager.</summary>
    internal sealed class Release
    {
        internal sealed class Asset { public string Name, Url, Sha256; }

        private const string Downloads = "https://github.com/FreshMag/Smile/releases/download/";

        /// <summary>For tests: a local folder with <c>latest.json</c> and the files to download, used instead of GitHub.</summary>
        private static string TestFolder => Environment.GetEnvironmentVariable("SMILE_RELEASES");

        /// <summary>Where the latest version is described.</summary>
        public static string LatestUrl => string.IsNullOrEmpty(TestFolder)
            ? "https://api.github.com/repos/FreshMag/Smile/releases/latest"
            : new Uri(Path.Combine(TestFolder, "latest.json")).AbsoluteUri;

        public string Version { get; private set; }
        /// <summary>What's new, one line for each change.</summary>
        public IReadOnlyList<string> Changes { get; private set; }
        public string Page => "https://github.com/FreshMag/Smile/releases/tag/v" + Version;
        /// <summary>The engine alone, installed by the game's menu.</summary>
        public Asset Engine => Find("Smile-" + Version + ".zip");
        public Asset Manager => Find("SmileModManager.exe");

        private List<Asset> assets;

        /// <summary>Reads GitHub's answer. Throws <see cref="InvalidDataException"/> if it isn't a Smile release.</summary>
        public static Release Parse(string json)
        {
            try
            {
                var o = JObject.Parse(json);
                string version = ((string)o["tag_name"] ?? "").TrimStart('v');
                if (!ModManifest.TryParseVersion(version, out _)) throw new InvalidDataException("GitHub's answer has no version.");
                return new Release
                {
                    Version = version,
                    Changes = ReadChanges((string)o["body"] ?? ""),
                    assets = ((JArray)o["assets"] ?? new JArray()).Select(a => new Asset
                    {
                        Name = (string)a["name"],
                        Url = string.IsNullOrEmpty(TestFolder) ? (string)a["browser_download_url"] : new Uri(Path.Combine(TestFolder, (string)a["name"])).AbsoluteUri,
                        Sha256 = ((string)a["digest"] ?? "").Replace("sha256:", "")
                    }).ToList()
                };
            }
            catch (Exception e) when (e is JsonException || e is InvalidCastException || e is ArgumentException)
            {
                throw new InvalidDataException("GitHub's answer can't be read: " + e.Message, e);
            }
        }

        private static List<string> ReadChanges(string notes) => notes.Split('\n').Where(l => l.StartsWith("* "))
            // Without the links to the commits.
            .Select(l => Regex.Replace(l.Substring(2), @",? ?\(?(closes )?\[[^\]]*\]\([^)]*\)\)?", "").Replace("**", "").Trim())
            .Where(l => l.Length > 0).ToList();

        public bool IsNewerThan(string version) =>
            ModManifest.TryParseVersion(Version, out var mine) && ModManifest.TryParseVersion(version, out var other) && mine > other;

        private Asset Find(string name)
        {
            var asset = assets.FirstOrDefault(a => a.Name == name);
            if (asset == null || asset.Sha256.Length != 64 || string.IsNullOrEmpty(TestFolder) && !asset.Url.StartsWith(Downloads, StringComparison.Ordinal))
                throw new InvalidDataException("Version " + Version + " doesn't have the file " + name + ".");
            return asset;
        }

        /// <summary>Makes sure the downloaded file is the published one.</summary>
        public static void Verify(byte[] data, Asset asset)
        {
            using (var sha = SHA256.Create())
                if (!string.Equals(BitConverter.ToString(sha.ComputeHash(data)).Replace("-", ""), asset.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The downloaded file is damaged. Try again.");
        }
    }
}
