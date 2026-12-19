using System;
using System.Reflection;
using UnityEngine;

namespace Smile
{
    /// <summary>State of a mod in the current session.</summary>
    public enum ModStatus
    {
        /// <summary>Turned off by the user.</summary>
        Disabled,
        /// <summary>Loaded and working.</summary>
        Active,
        /// <summary>Enabled but unable to start (missing dependency, conflict...).</summary>
        Blocked,
        /// <summary>Stopped because of an error.</summary>
        Error,
    }

    /// <summary>An installed mod.</summary>
    public sealed class ModContainer
    {
        private const int MaxErrors = 5;
        private const float ErrorWindow = 10f;

        public ModManifest Manifest { get; internal set; }
        public string Folder { get; internal set; }
        /// <summary>The user's choice: should the mod be on?</summary>
        public bool Enabled { get; internal set; }
        public ModStatus Status { get; internal set; }
        /// <summary>Readable reason for <see cref="ModStatus.Blocked"/> or <see cref="ModStatus.Error"/>.</summary>
        public string StatusDetail { get; internal set; } = "";
        /// <summary>The mod's instance, if it has been loaded at least once.</summary>
        public ModBase Instance { get; internal set; }

        internal ModContext Context;
        internal Assembly Assembly;
        /// <summary>Names of the mod's classes, used to recognize it in error traces.</summary>
        internal string[] TypeNames = new string[0];
        internal bool Loaded;
        internal bool QuarantineRequested;
        private int errorCount;
        private float errorWindowStart;

        /// <summary>
        /// Records an error in the mod. On the fifth error within 10 seconds the mod is stopped:
        /// a single error must not take the mod away, a repeated one must not ruin the match.
        /// </summary>
        internal void ReportError(string where, Exception e)
        {
            if (e is TargetInvocationException && e.InnerException != null) e = e.InnerException;
            Context?.Log.Exception("error in " + where, e);
            StatusDetail = where + ": " + e.Message.Split('\n')[0].Trim();
            float now = Time.realtimeSinceStartup;
            if (now - errorWindowStart > ErrorWindow) { errorWindowStart = now; errorCount = 0; }
            if (++errorCount >= MaxErrors) QuarantineRequested = true;
        }

        internal void ResetErrors() { errorCount = 0; QuarantineRequested = false; StatusDetail = ""; }
    }
}
