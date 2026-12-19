using System;
using BepInEx.Logging;

namespace Smile
{
    /// <summary>Log di una mod. Finisce in <c>BepInEx\LogOutput.log</c> con il nome della mod davanti.</summary>
    public sealed class ModLogger
    {
        private readonly ManualLogSource source;

        internal ModLogger(string name) { source = Logger.CreateLogSource(name); }

        public void Info(object message) => source.LogInfo(message);
        public void Warn(object message) => source.LogWarning(message);
        public void Error(object message) => source.LogError(message);
        /// <summary>Visibile solo attivando il livello Debug in <c>BepInEx\config\BepInEx.cfg</c>.</summary>
        public void Debug(object message) => source.LogDebug(message);
        public void Exception(string where, Exception e) => source.LogError(where + ": " + e);

        internal void Close() => Logger.Sources.Remove(source);
    }
}
