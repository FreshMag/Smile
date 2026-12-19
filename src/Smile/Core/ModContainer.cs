using System;
using System.Reflection;
using UnityEngine;

namespace Smile
{
    /// <summary>Stato di una mod nella sessione corrente.</summary>
    public enum ModStatus
    {
        /// <summary>Disattivata dall'utente.</summary>
        Disabled,
        /// <summary>Caricata e funzionante.</summary>
        Active,
        /// <summary>Abilitata ma non avviabile (dipendenza mancante, conflitto...).</summary>
        Blocked,
        /// <summary>Fermata per un errore.</summary>
        Error,
    }

    /// <summary>Una mod installata.</summary>
    public sealed class ModContainer
    {
        private const int MaxErrors = 5;
        private const float ErrorWindow = 10f;

        public ModManifest Manifest { get; internal set; }
        public string Folder { get; internal set; }
        /// <summary>Scelta dell'utente: la mod deve essere attiva?</summary>
        public bool Enabled { get; internal set; }
        public ModStatus Status { get; internal set; }
        /// <summary>Motivo leggibile di <see cref="ModStatus.Blocked"/> o <see cref="ModStatus.Error"/>.</summary>
        public string StatusDetail { get; internal set; } = "";
        /// <summary>Istanza della mod, se è già stata caricata almeno una volta.</summary>
        public ModBase Instance { get; internal set; }

        internal ModContext Context;
        internal Assembly Assembly;
        /// <summary>Nomi delle classi della mod, per riconoscerla nelle tracce degli errori.</summary>
        internal string[] TypeNames = new string[0];
        internal bool Loaded;
        internal bool QuarantineRequested;
        private int errorCount;
        private float errorWindowStart;

        /// <summary>
        /// Registra un errore della mod. Al quinto errore in 10 secondi la mod viene fermata:
        /// un errore isolato non deve togliere la mod, uno ripetuto non deve rovinare la partita.
        /// </summary>
        internal void ReportError(string where, Exception e)
        {
            if (e is TargetInvocationException && e.InnerException != null) e = e.InnerException;
            Context?.Log.Exception("errore in " + where, e);
            StatusDetail = where + ": " + e.Message.Split('\n')[0].Trim();
            float now = Time.realtimeSinceStartup;
            if (now - errorWindowStart > ErrorWindow) { errorWindowStart = now; errorCount = 0; }
            if (++errorCount >= MaxErrors) QuarantineRequested = true;
        }

        internal void ResetErrors() { errorCount = 0; QuarantineRequested = false; StatusDetail = ""; }
    }
}
