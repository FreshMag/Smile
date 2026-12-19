using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Smile;

namespace SmileModManager.Core
{
    /// <summary>File di una mod, in una cartella o in un pacchetto. I percorsi sono relativi e usano "/".</summary>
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
    /// Tutto ciò che si può sapere di una mod senza eseguirla: mod.json, immagini, descrizione lunga, contenuto.
    /// Nessuna parte del codice della mod viene caricata.
    /// </summary>
    public sealed class ModInfo
    {
        private const int MaxImage = 20 * 1024 * 1024, MaxText = 512 * 1024;
        private static readonly string[] ImageTypes = { ".png", ".jpg", ".jpeg" };

        private ModInfo(IModFiles files) { Files = files; }

        public IModFiles Files { get; }
        public ModManifest Manifest { get; private set; }
        public long TotalSize => Files.Sizes.Values.Sum();

        /// <summary>Immagine di copertina, o null.</summary>
        public string Preview { get; private set; }
        public IReadOnlyList<string> Screenshots { get; private set; }
        /// <summary>Immagini che la mod porta nel gioco.</summary>
        public IReadOnlyList<string> Artwork { get; private set; }
        /// <summary>Voci come "Codice", "2 immagini", "1 suono".</summary>
        public IReadOnlyList<string> Contents { get; private set; }
        public bool HasCode { get; private set; }

        /// <summary>Descrizione lunga e novità in Markdown, o null.</summary>
        public string Readme => Optional("README.md");
        public string Changelog => Optional("CHANGELOG.md");

        /// <summary>Lancia <see cref="InvalidDataException"/> se mod.json manca o non è valido.</summary>
        public static ModInfo Read(IModFiles files)
        {
            if (!files.Sizes.ContainsKey("mod.json")) throw new InvalidDataException("manca mod.json");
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
            if (info.HasCode) contents.Add("Codice");
            Add("immagine", "immagini", "assets/", ImageTypes);
            Add("modello 3D", "modelli 3D", "assets/", ".obj");
            Add("suono", "suoni", "assets/", ".wav", ".ogg", ".mp3", ".flac");
            Add("lingua", "lingue", "assets/lang/", ".json");
            info.Contents = contents;
            return info;
        }

        private string ReadText(string path)
        {
            if (Files.Sizes[path] > MaxText) throw new InvalidDataException(path + " è troppo grande");
            // StreamReader riconosce il BOM che alcuni editor aggiungono.
            using (var r = new StreamReader(new MemoryStream(Files.Read(path)), Encoding.UTF8)) return r.ReadToEnd();
        }

        private string Optional(string path) => Files.Sizes.TryGetValue(path, out long size) && size <= MaxText ? ReadText(path) : null;
    }
}
