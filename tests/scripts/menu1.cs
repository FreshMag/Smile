using System.Collections; using System.Linq; using UnityEngine; using UnityEngine.EventSystems;
public static class Script {
  public static IEnumerator Run(string arg) {
    var ui = Singleton<UIManager>.Instance;
    for (int i = 0; i < 60 && ui.GetCurrentMenu() == null; i++) yield return T.Wait(0.5f);
    T.Say("menu " + ui.GetCurrentMenu());
    if (ui.GetCurrentMenu().MenuID == UIMenuBase.MenuType.Splash) { ui.PopMenu(false); ui.PushMenu(ui.GetMenu(UIMenuBase.MenuType.Main)); }
    yield return T.Wait(2.5f);
    T.Say("sel " + T.Selected?.name + " nav " + ui.eventSystem.sendNavigationEvents);
    yield return T.Shot("m_main");
    for (int i = 0; i < 3; i++) { T.Move(MoveDirection.Down); yield return T.Wait(0.2f); T.Say("down -> " + T.Selected?.name); if (T.Selected.name.StartsWith("MOD_")) break; }
    yield return T.Shot("m_main_sel");
    T.Submit(); yield return T.Wait(1f);
    T.Say("menu " + ui.GetCurrentMenu()?.name + " sel " + T.Selected?.name);
    yield return T.Shot("m_list");
  }
}
