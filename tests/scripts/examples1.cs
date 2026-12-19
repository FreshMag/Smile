using System.Collections; using System.Linq; using UnityEngine; using UnityEngine.EventSystems; using Smile; using Smile.API;
public static class Script {
  public static IEnumerator Run(string arg) {
    var ui = Singleton<UIManager>.Instance;
    yield return M.ToMainMenu(); ModManager.Refresh();
    var mod = ModManager.Find("smile.examples"); T.Say("before " + mod.Status);
    ModManager.SetEnabled(mod, true); T.Say("after " + mod.Status + " " + mod.StatusDetail);
    yield return T.Wait(1f); yield return T.Shot("e_main");
    T.Say(string.Join(" ", ui.GetCurrentMenu().transform.Find("Wrapper/Content").Cast<Transform>().Where(t => t.gameObject.activeSelf).Select(t => t.name)));
    ui.SetSelectedGameObject(ui.GetCurrentMenu().transform.Find("Wrapper/Content/MOD_Examples").gameObject); yield return T.Wait(0.3f); T.Submit(); yield return T.Wait(1f);
    T.Say("page " + ui.GetCurrentMenu().name + " sel " + T.Selected?.name); T.Submit(); yield return T.Wait(0.6f); yield return T.Shot("e_page");
    ui.PopMenu(); yield return T.Wait(0.5f);
    // choosing the mode through the real menus
    yield return M.FillLobby(3);
    yield return ui.StartCoroutine(((UIMenuLobby)ui.GetCurrentMenu()).UIResponse_Continue()); yield return T.Wait(1.5f);
    yield return T.Shot("e_modes"); T.Say("menu " + ui.GetCurrentMenu().name + " sel " + T.Selected?.name);
    for (int i = 0; i < 4; i++) { T.Move(MoveDirection.Right); yield return T.Wait(0.2f); }
    T.Say("sel " + T.Selected?.name); yield return T.Shot("e_modes2"); T.Submit(); yield return T.Wait(1f);
    T.Say("menu " + ui.GetCurrentMenu().name + " sel " + T.Selected?.name); yield return T.Shot("e_modelist"); T.Submit(); yield return T.Wait(1.5f);
    T.Say("menu " + ui.GetCurrentMenu().name + " sel " + T.Selected?.name + " chosen " + (GameModeSystem.Selected?.Name)); yield return T.Shot("e_next");
  }
}
