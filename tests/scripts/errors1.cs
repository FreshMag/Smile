using System.Collections; using System.IO; using System.Linq; using System.Reflection; using UnityEngine; using UnityEngine.EventSystems; using Smile; using Smile.API; using Smile.Dev;
public static class Script {
  static void Where(ModContainer m, string w) => m.Assembly.GetType("ErroriMod").GetField("Dove").SetValue(null, w);
  static object Version(ModContainer m) => m.Assembly.GetType("ErroriMod").GetField("Versione").GetRawConstantValue();
  public static IEnumerator Run(string arg) {
    var ui = Singleton<UIManager>.Instance; var gm = Singleton<GameManager>.Instance;
    yield return M.ToMainMenu(); ModManager.Refresh();
    var bad = ModManager.Find("test.errori"); var sprint = ModManager.Find("pesco.sprint");
    ModManager.SetEnabled(bad, true); T.Say("avvio " + bad.Status + " versione " + Version(bad));
    foreach (var w in new[] { "update", "evento", "patch" }) {
      Where(bad, w); int frames = 0; 
      while (bad.Status == ModStatus.Active && frames < 600) { frames++; if (w == "evento" && frames % 5 == 0) { ui.PushMenu(ui.GetMenu(UIMenuBase.MenuType.Credits)); ui.PopMenu(false); } yield return null; }
      T.Say(w + ": dopo " + frames + " fotogrammi " + bad.Status + " (" + bad.StatusDetail + "), corsa " + sprint.Status);
      if (w == "update") { yield return T.Wait(0.3f); yield return T.Shot("q_toast"); }
      Where(bad, ""); ModManager.SetEnabled(bad, false); ModManager.SetEnabled(bad, true); if (bad.Status != ModStatus.Active) T.Say("non riparte: " + bad.StatusDetail);
    }
    // ricarica a caldo
    File.Copy(arg + "/v2.dll", bad.Folder + "/ModErrori.dll", true); ModManager.Reload(bad); T.Say("ricaricata: " + bad.Status + " versione " + Version(bad));
    ModManager.SetEnabled(bad, false);
    // musica
    var src = File.ReadAllBytes(arg + "/corona.wav"); string dir = ModManager.ModsFolder + "/_t_rep/assets/replace/sounds/music"; Directory.CreateDirectory(dir); File.WriteAllBytes(dir + "/menu.wav", src);
    var rep = ModManager.Find("test.rep"); ModManager.SetEnabled(rep, true); Singleton<AudioManager>.Instance.PlayMenuMusic(); yield return T.Wait(2.5f);
    T.Say("musica mod dopo 2,5 s (file di 0,75 s, deve ripetersi): " + AudioSystem.PlayingCount); ModManager.SetEnabled(rep, false); yield return T.Wait(0.3f); T.Say("spenta: " + AudioSystem.PlayingCount);
    // cambio tasto con tasti veri
    ModsMenuOpen(sprint); yield return T.Wait(0.8f);
    for (int i = 0; i < 20 && !T.Selected.name.Contains("tastiera 1"); i++) { T.Move(MoveDirection.Down); yield return null; }
    T.Say("sel " + T.Selected.name + " fuoco " + M.Focused); yield return T.Wait(0.2f); T.Submit(); yield return T.Wait(0.3f); yield return T.Shot("q_key");
    M.Press(0x56); yield return T.Wait(0.1f); M.Release(0x56); yield return T.Wait(0.5f); 
    T.Say("tasto ora " + sprint.Context.Keys.All[0].KeyboardOne.Value + " sel " + T.Selected?.name + " menu " + ui.GetCurrentMenu().name); yield return T.Shot("q_key2");
    sprint.Context.Keys.ResetAll(); sprint.Context.Config.ResetAll(); yield return T.Wait(0.3f); T.Say(File.ReadAllText(sprint.Folder + "/config.json").Replace("\r\n", ""));
    // gigante e pausa
    var ex = ModManager.Find("smile.esempi"); ModManager.SetEnabled(ex, true);
    yield return M.Start(2); M.FreezeBots(); var giant = LevelManager.Instance.possiblePowerups.First(x => (int)x > 0x10000); var who = M.Human; float t0 = Time.time; who.StartPowerup(giant);
    while (who.Has(giant) && Time.time - t0 < 20) yield return null; T.Say("gigante finito dopo " + (Time.time - t0).ToString("F2") + " s di gioco, scala " + who.character.transform.localScale.x + " stato " + gm.gameState + " vivo " + who.actorState);
    ui.StartCoroutine(Pause(gm)); yield return T.Wait(1f); T.Say("menu " + ui.GetCurrentMenu()?.name); yield return T.Shot("q_pause");
    ModManager.SetEnabled(ex, false); yield return T.Wait(0.3f); yield return T.Shot("q_pause2");
  }
  static IEnumerator Pause(GameManager gm) { gm.Pause(); var ui = Singleton<UIManager>.Instance; if (ui.GetCurrentMenu() == null) ui.PushMenu(ui.GetMenu(UIMenuBase.MenuType.Pause)); yield break; }
  static void ModsMenuOpen(ModContainer m) { var t = typeof(ModManager).Assembly.GetType("Smile.UI.ModsMenu"); t.GetField("shown", (BindingFlags)40).SetValue(null, m); ((Smile.UI.ModPage)t.GetField("details", (BindingFlags)40).GetValue(null)).Open(); }
}
