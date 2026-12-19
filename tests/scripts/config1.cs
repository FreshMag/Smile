using System.Collections; using System.IO; using System.Linq; using UnityEngine; using UnityEngine.EventSystems; using Smile; using Smile.API;
// Settings menus and sub-menus: navigation with real keys, ShowIf, reset, errors, reload.
public static class Script {
  static UIManager ui => Singleton<UIManager>.Instance;
  static Transform Content => ui.GetCurrentMenu().transform.Find("Wrapper/OptionsHome/Scroll View/Viewport/Content");
  static string Rows() => string.Join(" | ", Content.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Where(t => t.isActiveAndEnabled).Select(t => t.text));
  static IEnumerator Key(byte k) { M.Press(k); yield return T.Wait(0.1f); M.Release(k); yield return T.Wait(0.7f); }
  static IEnumerator Go(string name) { for (int i = 0; i < 40 && !T.Selected.name.Contains(name); i++) { T.Move(MoveDirection.Down); yield return null; } if (!T.Selected.name.Contains(name)) T.Say("NOT FOUND " + name + ", sel " + T.Selected.name); yield return T.Wait(0.2f); }
  static void Where(string s) => T.Say(s + ": " + ui.GetCurrentMenu().name + " sel " + T.Selected?.name);
  public static IEnumerator Run(string arg) {
    var ex = ModManager.Find("smile.examples"); var sprint = ModManager.Find("pesco.sprint"); string cfg = ex.Folder + "/config.json";
    yield return M.ToMainMenu(); ModManager.SetEnabled(ex, true); ModManager.SetEnabled(sprint, true); ex.Context.Config.ResetAll();
    ui.SetSelectedGameObject(ui.GetCurrentMenu().transform.Find("Wrapper/Content/MOD_Mods").gameObject); yield return T.Wait(0.3f); T.Submit(); yield return T.Wait(0.8f);
    yield return Go("Examples"); yield return Key(0x4C); Where("details"); T.Say(Rows()); yield return T.Shot("c1_root");
    yield return Go("Crown hunt"); T.Submit(); yield return T.Wait(0.8f); Where("level 1"); T.Say(Rows()); yield return T.Shot("c2_crown");
    T.Move(MoveDirection.Left); yield return T.Wait(0.4f); T.Say("fast " + ex.Context.Config.Entries.First(e => e.Key == "crown.fast").ToToken());
    yield return Go("Look"); T.Submit(); yield return T.Wait(0.8f); Where("level 2"); T.Say(Rows());
    T.Move(MoveDirection.Right); yield return T.Wait(0.4f); yield return T.Shot("c3_look");
    yield return Go("Sound when"); T.Move(MoveDirection.Left); yield return T.Wait(0.5f); Where("sound off"); T.Say(Rows()); yield return T.Shot("c4_nosound");
    T.Move(MoveDirection.Right); yield return T.Wait(0.5f); Where("sound on"); T.Say("volume visible " + Rows().Contains("Volume"));
    T.Say(File.ReadAllText(cfg).Replace("\r\n", ""));
    yield return Key(0x1B); Where("Esc");
    // reset of the crown menu only: the giant must not change
    var time = (ConfigEntry<int>)ex.Context.Config.Entries.First(e => e.Key == "giantTime"); time.Value = 12;
    M.Press(0x4C); yield return T.Wait(1.5f); M.Release(0x4C); yield return T.Wait(0.5f); Where("reset"); T.Say(File.ReadAllText(cfg).Replace("\r\n", ""));
    yield return Key(0x1B); Where("Esc");
    // entries added on the fly: errors, live text, key, empty menu, long page, depth
    var c = ex.Context.Config; var t = c.Menu("Trial"); int n = 0; bool on = false;
    t.Text(() => "Counter " + n); t.Button("Count", "One more", () => n++); t.Button("Broken", "Error", () => throw new System.Exception("broken button"));
    t.Toggle("p.bad", true, "Broken condition").ShowIf(() => throw new System.Exception("broken ShowIf")); t.Text(() => throw new System.Exception("broken text"));
    t.Section("Empty section"); t.Toggle("p.hid", true, "Hidden").ShowIf(() => on); var empty = t.Menu("Empty menu"); empty.Toggle("p.hid2", true, "Hidden 2").ShowIf(() => on);
    t.Section("Keys"); t.Key(ex.Context.Keys.Add("trial", "Trial key", KeyCode.K));
    var deep = t; for (int i = 3; i < 7; i++) deep = deep.Menu("Level " + i); for (int i = 0; i < 25; i++) deep.Number("p.n" + i, 5, 0, 10, "Number " + i);
    try { t.Toggle("giantTime", true, "double"); T.Say("DUPLICATE ACCEPTED"); } catch (System.ArgumentException e) { T.Say("duplicate: " + e.Message); }
    yield return T.Wait(0.5f); yield return Go("Trial"); T.Submit(); yield return T.Wait(0.8f); Where("trial"); T.Say(Rows() + " status " + ex.Status);
    yield return Go("Count"); T.Submit(); yield return T.Wait(0.6f); T.Submit(); yield return T.Wait(0.6f); Where("count"); T.Say(Rows().Split('|').First(r => r.Contains("Counter")));
    yield return Go("Broken"); T.Submit(); yield return T.Wait(0.6f); Where("broken, status " + ex.Status);
    on = true; yield return T.Wait(0.4f); Where("condition on"); T.Say(Rows()); yield return T.Shot("c5_test"); on = false; yield return T.Wait(0.4f);
    for (int i = 3; i < 7; i++) { yield return Go("Level " + i); T.Submit(); yield return T.Wait(0.7f); }
    Where("deepest"); T.Say(Rows().Split('|')[1]); yield return Go("Number 20"); yield return T.Wait(0.5f); yield return T.Shot("c6_long");
    float y = ((RectTransform)Content).anchoredPosition.y; T.Move(MoveDirection.Right); yield return T.Wait(0.4f); ((ModPageAccess)null).Touch(ui.GetCurrentMenu()); yield return T.Wait(0.5f); Where("after refresh, shift " + (((RectTransform)Content).anchoredPosition.y - y));
    // reload with pages open
    ModManager.Reload(ex); yield return T.Wait(1f); Where("reloaded " + ex.Status); T.Say(Rows());
    yield return Key(0x1B); Where("Esc"); yield return Key(0x1B); Where("Esc"); T.Say("navigation " + ui.eventSystem.sendNavigationEvents);
  }
}
public class ModPageAccess { }
public static class ModPageAccessX { public static void Touch(this ModPageAccess _, UIMenuBase m) => ((Smile.UI.ModPage)m).Refresh(); }
