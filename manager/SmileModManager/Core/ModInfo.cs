using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Smile;

namespace SmileModManager.Core
{
    /// <summary>A mod's files, in a folder or in a package. Paths are relative and use "/".</summary>
    public interface IModFiles
    {
        IReadOnlyDictionary<string, long> Sizes { get; }
        byte[] Read(string path);
    }

    public sealed class FolderFiles : IModFiles
    {
        private readonly string root;
        public IReadOnlyDictionary<string, long> Sizes { get; }

        public FolderFiles(string root)
        {
            this.root = Path.GetFullPath(root).TrimEnd('\\');
            Sizes = new DirectoryInfo(this.root).EnumerateFiles("*", SearchOption.AllDirectories)
                .ToDictionary(f => f.FullName.Substring(this.root.Length + 1).Replace('\\', '/'), f => f.Length, StringComparer.OrdinalIgnoreCase);
        }

        public byte[] Read(string path) => File.ReadAllBytes(Path.Combine(root, path.Replace('/', '\\')));
    }

    /// <summary>
    /// Everything that can be known about a mod without running it: mod.json, images, long description, contents.
    /// None of the mod's code is loaded.
    /// </summary>
    public sealed class ModInfo
    {
        private const int MaxImage = 20 * 1024 * 1024, MaxText = 512 * 1024;
        private static readonly string[] ImageTypes = { ".png", ".jpg", ".jpeg" };

        private ModInfo(IModFiles files) { Files = files; }

        public IModFiles Files { get; }
        public ModManifest Manifest { get; private set; }
        public long TotalSize => Files.Sizes.Values.Sum();

        /// <summary>Cover image, or null.</summary>
        public string Preview { get; private set; }
        public IReadOnlyList<string> Screenshots { get; private set; }
        /// <summary>Images the mod brings into the game.</summary>
        public IReadOnlyList<string> Artwork { get; private set; }
        /// <summary>Entries such as "Code", "2 images", "1 sound".</summary>
        public IReadOnlyList<string> Contents { get; private set; }
        public bool HasCode { get; private set; }

        /// <summary>Long description and changelog in Markdown, or null.</summary>
        public string Readme => Optional("README.md");
        public string Changelog => Optional("CHANGELOG.md");

        /// <summary>Throws <see cref="InvalidDataException"/> if mod.json is missing or invalid.</summary>
        public static ModInfo Read(IModFiles files)
        {
            if (!files.Sizes.ContainsKey("mod.json")) throw new InvalidDataException("mod.json is missing");
            var info = new ModInfo(files);
            info.Manifest = ModManifest.Parse(info.ReadText("mod.json"));

            var paths = files.Sizes.Keys.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
            bool In(string p, string folder) => p.StartsWith(folder, StringComparison.OrdinalIgnoreCase);
            bool Is(string p, params string[] types) => types.Contains(Path.GetExtension(p).ToLowerInvariant());
            bool IsImage(string p) => Is(p, ImageTypes) && files.Sizes[p] <= MaxImage;

            info.Preview = ImageTypes.Select(t => "preview" + t).FirstOrDefault(p => files.Sizes.ContainsKey(p) && IsImage(p));
            info.Screenshots = paths.Where(p => In(p, "screenshots/") && IsImage(p)).ToList();
            info.Artwork = paths.Where(p => In(p, "assets/") && IsImage(p)).ToList();
            info.HasCode = paths.Any(p => Is(p, ".dll"));

            var contents = new List<string>();
            void Add(string one, string many, string folder, params string[] types)
            {
                int n = paths.Count(p => In(p, folder) && Is(p, types));
                if (n > 0) contents.Add(n + " " + (n == 1 ? one : many));
            }
            if (info.HasCode) contents.Add("Code");
            Add("image", "images", "assets/", ImageTypes);
            Add("3D model", "3D models", "assets/", ".obj");
            Add("sound", "sounds", "assets/", ".wav", ".ogg", ".mp3", ".flac");
            Add("language", "languages", "assets/lang/", ".json");
            info.Contents = contents;
            return info;
        }

        private string ReadText(string path)
        {
            if (Files.Sizes[path] > MaxText) throw new InvalidDataException(path + " is too large");
            // StreamReader recognizes the BOM some editors add.
            using (var r = new StreamReader(new MemoryStream(Files.Read(path)), Encoding.UTF8)) return r.ReadToEnd();
        }

        private string Optional(string path) => Files.Sizes.TryGetValue(path, out long size) && size <= MaxText ? ReadText(path) : null;
    }
}
