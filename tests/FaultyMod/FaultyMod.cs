using System;
using Smile;
using UnityEngine;

/// <summary>Faulty mod for testing: each mode fails in a different place.</summary>
public sealed class FaultyMod : ModBase
{
    public const int Version = 1;
    public static string Where = "";
    protected override void OnEnable()
    {
        new GameObject("object of " + Version).transform.SetParent(null);
        if (Where == "enable") throw new InvalidOperationException("error in OnEnable");
        Patches.Postfix(typeof(UIManager), "Update", nameof(After));
        Events.MenuOpened += m => { if (Where == "event") throw new InvalidOperationException("error in an event"); };
    }
    protected override void OnUpdate() { if (Where == "update") throw new InvalidOperationException("error in OnUpdate"); }
    private static void After() { if (Where == "patch") throw new InvalidOperationException("error in a patch"); }
}
