using System;
using BepInEx.Logging;

namespace Smile
{
    /// <summary>A mod's log. It goes to <c>BepInEx\LogOutput.log</c>, prefixed with the mod's name.</summary>
    public sealed class ModLogger
    {
        private readonly ManualLogSource source;

        internal ModLogger(string name) { source = Logger.CreateLogSource(name); }

        public void Info(object message) => source.LogInfo(message);
        public void Warn(object message) => source.LogWarning(message);
        public void Error(object message) => source.LogError(message);
        /// <summary>Only visible when the Debug level is enabled in <c>BepInEx\config\BepInEx.cfg</c>.</summary>
        public void Debug(object message) => source.LogDebug(message);
        public void Exception(string where, Exception e) => source.LogError(where + ": " + e);

        internal void Close() => Logger.Sources.Remove(source);
    }
}
