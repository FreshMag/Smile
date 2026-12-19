using System.Collections; using System.IO; using System.Linq; using System.Reflection; using UnityEngine; using UnityEngine.EventSystems; using Smile; using Smile.API; using Smile.Dev;
public static class Script {
  static void Where(ModContainer m, string w) => m.Assembly.GetType("FaultyMod").GetField("Where").SetValue(null, w);
  static object Version(ModContainer m) => m.Assembly.GetType("FaultyMod").GetField("Version").GetRawConstantValue();
  public static IEnumerator Run(string arg) {
    var ui = Singleton<UIManager>.Instance; var gm = Singleton<GameManager>.Instance;
    yield return M.ToMainMenu(); ModManager.Refresh();
    var bad = ModManager.Find("test.faulty"); var sprint = ModManager.Find("pesco.sprint");
    ModManager.SetEnabled(bad, true); T.Say("started " + bad.Status + " version " + Version(bad));
    foreach (var w in new[] { "update", "event", "patch" }) {
      Where(bad, w); int frames = 0;
      while (bad.Status == ModStatus.Active && frames < 600) { frames++; if (w == "event" && frames % 5 == 0) { ui.PushMenu(ui.GetMenu(UIMenuBase.MenuType.Credits)); ui.PopMenu(false); } yield return null; }
      T.Say(w + ": after " + frames + " frames " + bad.Status + " (" + bad.StatusDetail + "), sprint " + sprint.Status);
      if (w == "update") { yield return T.Wait(0.3f); yield return T.Shot("q_toast"); }
      Where(bad, ""); ModManager.SetEnabled(bad, false); ModManager.SetEnabled(bad, true); if (bad.Status != ModStatus.Active) T.Say("doesn't start again: " + bad.StatusDetail);
    }
    // hot reload
    File.Copy(arg + "/v2.dll", bad.Folder + "/FaultyMod.dll", true); ModManager.Reload(bad); T.Say("reloaded: " + bad.Status + " version " + Version(bad));
    ModManager.SetEnabled(bad, false);
    // music
    var src = File.ReadAllBytes(arg + "/crown.wav"); string dir = ModManager.ModsFolder + "/_t_rep/assets/replace/sounds/music"; Directory.CreateDirectory(dir); File.WriteAllBytes(dir + "/menu.wav", src);
    var rep = ModManager.Find("test.rep"); ModManager.SetEnabled(rep, true); var am = Singleton<AudioManager>.Instance; am.menuMusic.stop(FMOD.Studio.STOP_MODE.IMMEDIATE); yield return T.Wait(0.3f); am.PlayMenuMusic(); yield return T.Wait(2.5f);
    T.Say("mod music after 2.5 s (0.75 s file, must loop): " + AudioSystem.PlayingCount); ModManager.SetEnabled(rep, false); yield return T.Wait(0.3f); T.Say("off: " + AudioSystem.PlayingCount);
    // key change with real keys
    ModsMenuOpen(sprint); yield return T.Wait(0.8f);
    for (int i = 0; i < 20 && !T.Selected.name.Contains("keyboard 1"); i++) { T.Move(MoveDirection.Down); yield return null; }
    T.Say("sel " + T.Selected.name + " focus " + M.Focused); yield return T.Wait(0.2f); T.Submit(); yield return T.Wait(0.3f); yield return T.Shot("q_key");
    M.Press(0x56); yield return T.Wait(0.1f); M.Release(0x56); yield return T.Wait(0.5f);
    T.Say("key is now " + sprint.Context.Keys.All[0].KeyboardOne.Value + " sel " + T.Selected?.name + " menu " + ui.GetCurrentMenu().name); yield return T.Shot("q_key2");
    sprint.Context.Keys.ResetAll(); sprint.Context.Config.ResetAll(); yield return T.Wait(0.3f); T.Say(File.ReadAllText(sprint.Folder + "/config.json").Replace("\r\n", ""));
    // giant and pause
    var ex = ModManager.Find("smile.examples"); ModManager.SetEnabled(ex, true);
    yield return M.Start(2); M.FreezeBots(); var giant = LevelManager.Instance.possiblePowerups.First(x => (int)x > 0x10000); var who = M.Human; float t0 = Time.time; who.StartPowerup(giant);
    while (who.Has(giant) && Time.time - t0 < 20) yield return null; T.Say("giant over after " + (Time.time - t0).ToString("F2") + " s of game time, scale " + who.character.transform.localScale.x + " state " + gm.gameState + " alive " + who.actorState);
    ui.StartCoroutine(Pause(gm)); yield return T.Wait(1f); T.Say("menu " + ui.GetCurrentMenu()?.name); yield return T.Shot("q_pause");
    ModManager.SetEnabled(ex, false); yield return T.Wait(0.3f); yield return T.Shot("q_pause2");
  }
  static IEnumerator Pause(GameManager gm) { gm.Pause(); var ui = Singleton<UIManager>.Instance; if (ui.GetCurrentMenu() == null) ui.PushMenu(ui.GetMenu(UIMenuBase.MenuType.Pause)); yield break; }
  static void ModsMenuOpen(ModContainer m) { var t = typeof(ModManager).Assembly.GetType("Smile.UI.ModsMenu"); t.GetField("shown", (BindingFlags)40).SetValue(null, m); ((Smile.UI.ModPage)t.GetField("details", (BindingFlags)40).GetValue(null)).Open(); }
}
