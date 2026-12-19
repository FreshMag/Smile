using System;
using System.Collections;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>Starts matches and presses real keys for the test scripts.</summary>
public static class M
{
    public static IEnumerator ToMainMenu()
    {
        var ui = Singleton<UIManager>.Instance;
        if (Singleton<GameManager>.Instance.gameState != GameManager.GameState.Menu) { ui.QuitMatch(); yield return T.Wait(3f); }
        for (int i = 0; i < 60 && ui.GetCurrentMenu() == null; i++) yield return T.Wait(0.5f);
        if (ui.GetCurrentMenu().MenuID == UIMenuBase.MenuType.Splash) ui.PopMenu(false);
        while (ui.GetCurrentMenu() != null && ui.GetCurrentMenu().MenuID != UIMenuBase.MenuType.Main) ui.PopMenu(false);
        if (ui.GetCurrentMenu() == null) ui.PushMenu(ui.GetMenu(UIMenuBase.MenuType.Main));
        yield return T.Wait(2f);
    }

    /// <summary>One human player in the first lobby seat, plus some bots.</summary>
    public static IEnumerator FillLobby(int bots)
    {
        var ui = Singleton<UIManager>.Instance;
        var lobby = (UIMenuLobby)ui.GetMenu(UIMenuBase.MenuType.Lobby);
        ui.PushMenu(lobby);
        yield return T.Wait(1f);
        lobby.ResetAllPlayers();
        var seat = lobby.uiPlayers[0];
        seat.SetReadyState(UILobbyPlayer.ReadyState.Selecting, true);
        yield return T.Wait(0.5f);
        seat.SetReadyState(UILobbyPlayer.ReadyState.Ready, true);
        for (int i = 0; i < bots; i++) lobby.AddBot();
        Singleton<SettingsManager>.Instance.numBots = bots;
        Singleton<SettingsManager>.Instance.numPlayers = 1;
        yield return T.Wait(0.3f);
    }

    public static IEnumerator Start(int bots)
    {
        yield return FillLobby(bots);
        Singleton<SettingsManager>.Instance.MatchSettings.includeTutorial = false;
        yield return Go();
    }

    public static IEnumerator Go()
    {
        var ui = Singleton<UIManager>.Instance;
        ui.StartCoroutine(ui.WaitForMatchStartThenClose());
        ui.PopAllMenus();
        for (int i = 0; i < 80 && Singleton<GameManager>.Instance.gameState != GameManager.GameState.Playing; i++) yield return T.Wait(0.25f);
        yield return T.Wait(0.5f);
        // Controls screen and countdown.
        while (ui.GetCurrentMenu() != null) { yield return T.Wait(0.5f); T.Submit(); yield return T.Wait(1f); }
        var gm = Singleton<GameManager>.Instance;
        for (int i = 0; i < 40 && (gm.gameState != GameManager.GameState.Playing || !Human.playerInput.inputIsEnabled); i++) yield return T.Wait(0.25f);
        yield return T.Wait(2.5f);
        T.Say("match: " + Singleton<GameManager>.Instance.gameState + " players " + Singleton<GameManager>.Instance.players.Count);
    }

    public static Player Human => Singleton<GameManager>.Instance.players.First(p => p.playerType == PlayerType.Human);

    /// <summary>Stops the bots, so that the test doesn't depend on them.</summary>
    public static void FreezeBots()
    {
        foreach (var p in Singleton<GameManager>.Instance.players)
            if (p.playerType != PlayerType.Human) { p.playerInput.enabled = false; foreach (var ai in p.GetComponents<PlayerAI>()) ai.enabled = false; }
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr w);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
    [DllImport("user32.dll")] private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint type);

    /// <summary>True only if the foreground window is the game: otherwise the keys would go to another program.</summary>
    public static bool Focused
    {
        get { GetWindowThreadProcessId(GetForegroundWindow(), out uint pid); return pid == System.Diagnostics.Process.GetCurrentProcess().Id; }
    }

    public static void Press(byte vk) { if (Focused) keybd_event(vk, (byte)MapVirtualKey(vk, 0), 0, UIntPtr.Zero); }
    public static void Release(byte vk) => keybd_event(vk, (byte)MapVirtualKey(vk, 0), 2, UIntPtr.Zero);
}
