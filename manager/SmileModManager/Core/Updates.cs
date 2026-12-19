using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using Smile;

namespace SmileModManager.Core
{
    /// <summary>Finds new versions on GitHub and replaces this program with them.</summary>
    internal static class Updates
    {
        /// <summary>Argument given to the new program: it waits for the old one to close, then updates the game.</summary>
        public const string Argument = "--updated";

        /// <summary>The latest published version, newer or not.</summary>
        public static Task<Release> Latest() => Explain(async () =>
        {
            using (var web = Client()) return Release.Parse(Encoding.UTF8.GetString(await web.DownloadDataTaskAsync(Release.LatestUrl)));
        });

        /// <param name="progress">Receives the percentage downloaded.</param>
        public static Task<byte[]> Download(Release release, Action<int> progress) => Explain(async () =>
        {
            var asset = release.Manager;
            using (var web = Client())
            {
                web.DownloadProgressChanged += (_, e) => progress(e.ProgressPercentage);
                byte[] data = await web.DownloadDataTaskAsync(asset.Url);
                Release.Verify(data, asset);
                return data;
            }
        });

        private static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var web = new WebClient();
            // GitHub refuses requests that don't say which program they come from.
            web.Headers[HttpRequestHeader.UserAgent] = "SmileModManager";
            return web;
        }

        private static async Task<T> Explain<T>(Func<Task<T>> action)
        {
            try { return await action(); }
            catch (WebException e) { throw new SmileException("GitHub can't be reached. Check your connection and try again.", e); }
            catch (InvalidDataException e) { throw new SmileException(e.Message, e); }
        }

        /// <summary>Puts the new program in place of the running one, which Windows allows to move but not to overwrite.</summary>
        public static void Replace(string program, byte[] data)
        {
            string fresh = program + ".new", old = program + ".old";
            try
            {
                File.WriteAllBytes(fresh, data);
                Files.DeleteFile(old);
                File.Move(program, old);
                try { File.Move(fresh, program); }
                catch { File.Move(old, program); throw; }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                try { Files.DeleteFile(fresh); } catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { }
                throw new SmileException("The program can't be replaced in " + Path.GetDirectoryName(program) + ": " + e.Message
                    + " Move SmileModManager to a folder of yours, such as Documents, and try again.", e);
            }
        }

        public static void Restart(string program) =>
            Process.Start(new ProcessStartInfo(program, Argument + " " + Process.GetCurrentProcess().Id) { UseShellExecute = false });

        /// <summary>In the new program: waits for the old one to close and deletes it.</summary>
        public static void Finish(string program, string oldProcess)
        {
            try { if (int.TryParse(oldProcess, out int id)) using (var p = Process.GetProcessById(id)) p.WaitForExit(15000); }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is Win32Exception) { }
            try { Files.DeleteFile(program + ".old"); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }
    }
}
