using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Smile
{
    /// <summary>
    /// Replaces Smile's files while the game is using them. Windows doesn't allow overwriting a loaded DLL,
    /// but it allows moving it: the old files are set aside and deleted the next time the game starts.
    /// </summary>
    internal static class UpdateFiles
    {
        private const string Work = @"BepInEx\cache\Smile update", Main = @"BepInEx\plugins\Smile\Smile.dll";

        /// <summary>Installs the contents of <c>Smile-….zip</c>. If something goes wrong, everything stays as it was.</summary>
        public static void Apply(byte[] zip, string root)
        {
            root = Path.GetFullPath(root).TrimEnd('\\');
            string work = Path.Combine(root, Work, Guid.NewGuid().ToString("N"));
            var changed = new List<string>();
            using (var archive = new ZipArchive(new MemoryStream(zip)))
            {
                var files = archive.Entries.Where(e => e.Name.Length > 0).ToDictionary(e => e.FullName.Replace('/', '\\'));
                if (!files.ContainsKey(Main)) throw new InvalidDataException("The downloaded file doesn't contain Smile.");
                foreach (var file in files)
                {
                    string target = Path.GetFullPath(Path.Combine(root, file.Key));
                    if (!target.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Invalid path: " + file.Key);
                    // The configuration of a BepInEx also used by other plugins belongs to the user.
                    if (file.Key == "doorstop_config.ini" && File.Exists(target) && HasOtherPlugins(root)) continue;
                    byte[] data;
                    using (var s = file.Value.Open()) using (var m = new MemoryStream()) { s.CopyTo(m); data = m.ToArray(); }
                    if (File.Exists(target) && File.ReadAllBytes(target).SequenceEqual(data)) continue;
                    string fresh = Path.Combine(work, "new", file.Key);
                    Directory.CreateDirectory(Path.GetDirectoryName(fresh));
                    File.WriteAllBytes(fresh, data);
                    changed.Add(file.Key);
                }
            }

            var done = new List<string>();
            try
            {
                foreach (var path in changed)
                {
                    done.Add(path);
                    string target = Path.Combine(root, path), old = Path.Combine(work, "old", path);
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    Directory.CreateDirectory(Path.GetDirectoryName(old));
                    if (File.Exists(target)) File.Move(target, old);
                    File.Move(Path.Combine(work, "new", path), target);
                }
            }
            catch
            {
                foreach (var path in done)
                {
                    string target = Path.Combine(root, path), old = Path.Combine(work, "old", path);
                    bool placed = !File.Exists(Path.Combine(work, "new", path));
                    if (placed) File.Delete(target);
                    if (File.Exists(old)) File.Move(old, target);
                }
                Clean(root);
                throw;
            }
        }

        /// <summary>Deletes the files replaced by the last update.</summary>
        public static void Clean(string root)
        {
            try { if (Directory.Exists(Path.Combine(root, Work))) Directory.Delete(Path.Combine(root, Work), true); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        private static bool HasOtherPlugins(string root) =>
            new[] { @"BepInEx\plugins", @"BepInEx\patchers" }.Select(p => Path.Combine(root, p)).Where(Directory.Exists)
                .SelectMany(Directory.GetFileSystemEntries).Any(p => !Path.GetFileName(p).Equals("Smile", StringComparison.OrdinalIgnoreCase));
    }
}
