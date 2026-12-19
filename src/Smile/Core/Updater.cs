using System;
using System.IO;
using BepInEx;
using UnityEngine.Networking;

namespace Smile
{
    internal enum UpdateState { Unknown, Checking, UpToDate, Available, Downloading, Installed, Failed }

    /// <summary>Updates Smile from the Mods menu. GitHub is asked only when the menu is opened.</summary>
    internal static class Updater
    {
        public static UpdateState State { get; private set; }
        public static Release Latest { get; private set; }
        /// <summary>Why the update failed.</summary>
        public static string Problem { get; private set; }
        public static event Action Changed;

        private static UnityWebRequest download;

        /// <summary>Percentage downloaded.</summary>
        public static int Progress => download == null ? 0 : (int)(Math.Max(0f, download.downloadProgress) * 100);
        /// <summary>True if the Mods menu has something to say about a new version.</summary>
        public static bool HasNews => State >= UpdateState.Available;

        private static void Set(UpdateState state, string problem = null)
        {
            State = state;
            Problem = problem;
            if (problem != null) Plugin.Log.Warn("Update: " + problem);
            Changed?.Invoke();
        }

        /// <summary>Looks for a new version, once per game session. Without a connection it tries again the next time.</summary>
        public static void Check()
        {
            if (State != UpdateState.Unknown) return;
            Set(UpdateState.Checking);
            Get(Release.LatestUrl, 15, request =>
            {
                try
                {
                    if (request.result != UnityWebRequest.Result.Success) throw new IOException(request.error);
                    Latest = Release.Parse(request.downloadHandler.text);
                    Set(Latest.IsNewerThan(Plugin.Version) ? UpdateState.Available : UpdateState.UpToDate);
                }
                catch (Exception e) when (e is IOException || e is InvalidDataException)
                {
                    Plugin.Log.Info("New versions not checked: " + e.Message);
                    Set(UpdateState.Unknown);
                }
            });
        }

        /// <summary>Downloads the new version and puts it in place: it starts with the game, the next time.</summary>
        public static void Install()
        {
            if (State != UpdateState.Available && State != UpdateState.Failed) return;
            try
            {
                var asset = Latest.Engine;
                download = Get(asset.Url, 300, request =>
                {
                    download = null;
                    try
                    {
                        if (request.result != UnityWebRequest.Result.Success) { Set(UpdateState.Failed, Texts.NoConnection); return; }
                        byte[] data = request.downloadHandler.data;
                        Release.Verify(data, asset);
                        UpdateFiles.Apply(data, Paths.GameRootPath);
                        Plugin.Log.Info("Smile " + Latest.Version + " installed: it starts the next time the game is opened");
                        Set(UpdateState.Installed);
                    }
                    catch (UnauthorizedAccessException) { Set(UpdateState.Failed, Texts.NotAllowed); }
                    catch (Exception e) when (e is IOException || e is InvalidDataException) { Set(UpdateState.Failed, e.Message); }
                });
                Set(UpdateState.Downloading);
            }
            catch (InvalidDataException e) { Set(UpdateState.Failed, e.Message); }
        }

        private static UnityWebRequest Get(string url, int timeout, Action<UnityWebRequest> done)
        {
            var request = UnityWebRequest.Get(url);
            request.timeout = timeout;
            request.SendWebRequest().completed += _ => { using (request) Plugin.Guard("update", () => done(request)); };
            return request;
        }
    }
}
