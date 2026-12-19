using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualBasic.FileIO;
using SearchOption = System.IO.SearchOption;

namespace SmileModManager.Core
{
    /// <summary>Folder operations used by the installer and the library.</summary>
    internal static class Files
    {
        /// <summary>Moves a folder, to another drive too.</summary>
        public static void MoveDirectory(string from, string to)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            if (string.Equals(Path.GetPathRoot(Path.GetFullPath(from)), Path.GetPathRoot(Path.GetFullPath(to)), StringComparison.OrdinalIgnoreCase))
            {
                Directory.Move(from, to);
                return;
            }
            // The original is deleted only once the copy is complete.
            CopyDirectory(from, to);
            DeleteDirectory(from);
        }

        private static void CopyDirectory(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
            foreach (var d in Directory.GetDirectories(from)) CopyDirectory(d, Path.Combine(to, Path.GetFileName(d)));
        }

        public static void DeleteDirectory(string path)
        {
            if (!Directory.Exists(path)) return;
            foreach (var f in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                if ((File.GetAttributes(f) & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, FileAttributes.Normal);
            Directory.Delete(path, true);
        }

        public static void DeleteFile(string path)
        {
            if (!File.Exists(path)) return;
            File.SetAttributes(path, FileAttributes.Normal);
            File.Delete(path);
        }

        public static void Recycle(string directory) =>
            FileSystem.DeleteDirectory(directory, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);

        public static bool IsEmpty(string directory) => !Directory.Exists(directory) || !Directory.EnumerateFileSystemEntries(directory).Any();

        public static string Size(long bytes) =>
            bytes < 1024 * 1024 ? Math.Max(1, bytes / 1024) + " KB" : (bytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
    }

    /// <summary>Problem to be shown to the user as it is.</summary>
    public sealed class SmileException : Exception
    {
        public SmileException(string message, Exception inner = null) : base(message, inner) { }
    }
}
