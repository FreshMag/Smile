using System;
using Smile;
using UnityEngine;

/// <summary>Mod difettosa per il collaudo: ogni modalità sbaglia in un punto diverso.</summary>
public sealed class ErroriMod : ModBase
{
    public const int Versione = 1;
    public static string Dove = "";
    protected override void OnEnable()
    {
        new GameObject("oggetto di " + Versione).transform.SetParent(null);
        if (Dove == "enable") throw new InvalidOperationException("errore in OnEnable");
        Patches.Postfix(typeof(UIManager), "Update", nameof(Dopo));
        Events.MenuOpened += m => { if (Dove == "evento") throw new InvalidOperationException("errore in un evento"); };
    }
    protected override void OnUpdate() { if (Dove == "update") throw new InvalidOperationException("errore in OnUpdate"); }
    private static void Dopo() { if (Dove == "patch") throw new InvalidOperationException("errore in una patch"); }
}
