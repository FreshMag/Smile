using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace SmileModManager.Core
{
    /// <summary>
    /// .smile package: a zip with mod.json, images and the mod's files. The format is described in docs\SMILE_FORMAT.md.
    /// It can come from anyone, so paths and sizes are checked before writing to disk.
    /// </summary>
    public sealed class SmilePackage : IModFiles, IDisposable
    {
        public const string Extension = ".smile";
        private const int MaxFiles = 10000;
        private const long MaxTotal = 1L << 30;
        private const string Settings = "config.json";

        private static readonly HashSet<string> Reserved = new HashSet<string>(new[] { "con", "prn", "aux", "nul" }
            .Concat(Enumerable.Range(1, 9).SelectMany(i => new[] { "com" + i, "lpt" + i })), StringComparer.OrdinalIgnoreCase);

        private readonly ZipArchive zip;
        private readonly Dictionary<string, ZipArchiveEntry> entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, long> sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

        public string FileName { get; }
        public ModInfo Info { get; }
        public IReadOnlyDictionary<string, long> Sizes => sizes;

        private SmilePackage(string path)
        {
            FileName = Path.GetFileName(path);
            var file = File.OpenRead(path);
            try
            {
                zip = new ZipArchive(file, ZipArchiveMode.Read);
                Index();
                Info = ModInfo.Read(this);
                string dll = Info.Manifest.Assembly;
                if (dll != null && !sizes.ContainsKey(dll)) throw new InvalidDataException("the file " + dll + " named in mod.json is missing");
            }
            catch { file.Dispose(); throw; }
        }

        public static SmilePackage Open(string path)
        {
            try { return new SmilePackage(path); }
            catch (InvalidDataException e) { throw new SmileException(Path.GetFileName(path) + " can't be imported: " + e.Message, e); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                throw new SmileException(Path.GetFileName(path) + " can't be opened: " + e.Message, e);
            }
        }

        private void Index()
        {
            var all = zip.Entries.Select(e => (Path: e.FullName.Replace('\\', '/'), Entry: e))
                .Where(f => !f.Path.EndsWith("/") && !f.Path.StartsWith("__MACOSX/")).ToList();
            if (all.Count > MaxFiles) throw new InvalidDataException("it contains too many files");
            foreach (var f in all) CheckPath(f.Path);

            // Everything inside a single folder is fine too: it easily happens when making the zip by hand.
            string prefix = "";
            if (all.All(f => f.Path != "mod.json"))
            {
                var inside = all.Where(f => f.Path.EndsWith("/mod.json") && f.Path.Count(c => c == '/') == 1).ToList();
                if (inside.Count > 1) throw new InvalidDataException("it contains several mods, import them one at a time");
                if (inside.Count == 0) throw new InvalidDataException("mod.json is missing, so this isn't a Smile mod");
                prefix = inside[0].Path.Substring(0, inside[0].Path.Length - "mod.json".Length);
            }

            long total = 0;
            foreach (var f in all.Where(f => f.Path.StartsWith(prefix, StringComparison.Ordinal)))
            {
                string name = f.Path.Substring(prefix.Length);
                if (entries.ContainsKey(name)) throw new InvalidDataException("it contains " + name + " twice");
                entries[name] = f.Entry;
                sizes[name] = f.Entry.Length;
                total += f.Entry.Length;
                if (total > MaxTotal) throw new InvalidDataException("it is larger than 1 GB");
            }
        }

        private static void CheckPath(string path)
        {
            foreach (var part in path.Split('/'))
                if (!IsSafeName(part)) throw new InvalidDataException("it contains an invalid path (" + path + ")");
        }

        /// <summary>True if Windows takes the name as it is, without reading it in some other way.</summary>
        internal static bool IsSafeName(string name) => name.Length > 0 && !name.EndsWith(".") && !name.EndsWith(" ")
            && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !Reserved.Contains(name.Split('.')[0].TrimEnd(' '));

        public byte[] Read(string path)
        {
            using (var memory = new MemoryStream())
            {
                long budget = sizes[path];
                Copy(entries[path], memory, ref budget);
                return memory.ToArray();
            }
        }

        /// <summary>Copies while counting the real bytes: the size declared in a zip can be false.</summary>
        private static void Copy(ZipArchiveEntry entry, Stream target, ref long budget)
        {
            using (var source = entry.Open())
            {
                var buffer = new byte[81920];
                int n;
                while ((n = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    budget -= n;
                    if (budget < 0) throw new InvalidDataException("the declared sizes don't match");
                    target.Write(buffer, 0, n);
                }
            }
        }

        public void ExtractTo(string folder)
        {
            long budget = MaxTotal;
            // Settings belong to the player, not to the package.
            foreach (var f in entries.Where(f => !f.Key.Equals(Settings, StringComparison.OrdinalIgnoreCase)))
            {
                string target = Path.Combine(folder, f.Key.Replace('/', '\\'));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                using (var stream = File.Create(target)) Copy(f.Value, stream, ref budget);
            }
        }

        /// <summary>Creates a package from a mod's folder, without personal settings.</summary>
        public static void Create(string folder, string target)
        {
            var files = new FolderFiles(folder);
            ModInfo.Read(files);
            string tmp = target + ".tmp";
            try
            {
                using (var zip = new ZipArchive(File.Create(tmp), ZipArchiveMode.Create))
                    foreach (var path in files.Sizes.Keys.Where(p => !p.Equals(Settings, StringComparison.OrdinalIgnoreCase)).OrderBy(p => p, StringComparer.Ordinal))
                        using (var s = zip.CreateEntry(path, CompressionLevel.Optimal).Open())
                        {
                            var bytes = files.Read(path);
                            s.Write(bytes, 0, bytes.Length);
                        }
                if (File.Exists(target)) File.Delete(target);
                File.Move(tmp, target);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }

        public void Dispose() => zip.Dispose();
    }
}
