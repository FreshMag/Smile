using System.Collections; using System.Linq; using TMPro; using UnityEngine; using UnityEngine.EventSystems;
/// Updates Smile from the Mods menu, then press "Close" by hand or close the game. Needs an older Smile, or SMILE_RELEASES (see CONTRIBUTING.md).
public static class Script {
  static string Texts() => string.Join(" | ", Singleton<UIManager>.Instance.GetCurrentMenu().GetComponentsInChildren<TextMeshProUGUI>().Select(t => t.text));
  public static IEnumerator Run(string arg) {
    var ui = Singleton<UIManager>.Instance;
    for (int i = 0; i < 60 && ui.GetCurrentMenu() == null; i++) yield return T.Wait(0.5f);
    if (ui.GetCurrentMenu().MenuID == UIMenuBase.MenuType.Splash) { ui.PopMenu(false); ui.PushMenu(ui.GetMenu(UIMenuBase.MenuType.Main)); yield return T.Wait(2.5f); }
    for (int i = 0; i < 5 && !T.Selected.name.StartsWith("MOD_"); i++) { T.Move(MoveDirection.Down); yield return T.Wait(0.2f); }
    T.Submit(); yield return T.Wait(0.2f);
    T.Say("at first: " + Texts() + " sel " + T.Selected?.name);
    for (int i = 0; i < 40 && !Texts().Contains("available"); i++) yield return T.Wait(0.25f);
    yield return T.Wait(0.5f);
    T.Say("checked: " + Texts() + " sel " + T.Selected?.name);
    yield return T.Shot("up_list");
    if (!Texts().Contains("available")) yield break;
    for (int i = 0; i < 9 && !T.Selected.name.Contains("available"); i++) { T.Move(MoveDirection.Up); yield return T.Wait(0.2f); }
    yield return T.Wait(0.2f); T.Say("on the update: " + T.Selected.name + " prompt " + Texts().Split('|').Last());
    yield return T.Shot("up_list2");
    T.Submit(); yield return T.Wait(1f);
    T.Say("page: " + Texts() + " sel " + T.Selected?.name);
    yield return T.Shot("up_page");
    T.Submit();
    string last = null;
    for (int i = 0; i < 600; i++) {
      string now = Texts(); if (now != last) T.Say((last = now));
      if (now.Contains("ready") || now.Contains("Try again")) break;
      yield return null; if (i > 100) yield return T.Wait(0.1f);
    }
    yield return T.Wait(0.5f); T.Say("sel " + T.Selected?.name);
    yield return T.Shot("up_done");
  }
}
