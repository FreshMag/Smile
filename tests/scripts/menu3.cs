using System.Collections; using System.Linq; using UnityEngine; using UnityEngine.EventSystems; using Smile; using I2.Loc;
public static class Script {
  public static IEnumerator Run(string arg) {
    var ui = Singleton<UIManager>.Instance; var sprint = ModManager.Find("pesco.sprint");
    yield return M.ToMainMenu();
    ui.SetSelectedGameObject(ui.GetCurrentMenu().transform.Find("Wrapper/Content/MOD_Mods").gameObject); yield return T.Wait(0.3f); T.Submit(); yield return T.Wait(0.8f);
    for (int i = 0; i < 10 && !T.Selected.name.Contains("Sprint"); i++) T.Move(MoveDirection.Down);
    T.Submit(); yield return T.Wait(0.5f); T.Say("Enter: " + sprint.Status + " sel " + T.Selected.name); T.Submit(); yield return T.Wait(0.5f); T.Say("Enter: " + sprint.Status);
    T.Move(MoveDirection.Left); yield return T.Wait(0.3f); T.Say("left: " + sprint.Status); T.Move(MoveDirection.Right); yield return T.Wait(0.3f); T.Say("right: " + sprint.Status);
    M.Press(0x4C); yield return T.Wait(0.1f); M.Release(0x4C); yield return T.Wait(0.8f); T.Say("L key: " + ui.GetCurrentMenu().name);
    M.Press(0x1B); yield return T.Wait(0.1f); M.Release(0x1B); yield return T.Wait(0.6f); T.Say("Esc: " + ui.GetCurrentMenu().name + " sel " + T.Selected?.name);
    M.Press(0x1B); yield return T.Wait(0.1f); M.Release(0x1B); yield return T.Wait(1f); T.Say("Esc: " + ui.GetCurrentMenu().name + " sel " + T.Selected?.name + " nav " + ui.eventSystem.sendNavigationEvents);
    ui.PushMenu(ui.GetMenu(UIMenuBase.MenuType.Options)); yield return T.Wait(0.8f); yield return T.Shot("z_options"); T.Say("options sel " + T.Selected?.name); ui.PopMenu(); yield return T.Wait(0.5f);
    // Smile speaks English whatever the game's language is.
    string lang = LocalizationManager.CurrentLanguage; LocalizationManager.CurrentLanguage = "Italian"; yield return T.Wait(0.5f);
    ui.SetSelectedGameObject(ui.GetCurrentMenu().transform.Find("Wrapper/Content/MOD_Mods").gameObject); yield return T.Wait(0.3f); T.Submit(); yield return T.Wait(0.8f);
    M.Press(0x4C); yield return T.Wait(0.1f); M.Release(0x4C); yield return T.Wait(0.8f); yield return T.Shot("z_italian"); ui.PopMenu(); ui.PopMenu();
    LocalizationManager.CurrentLanguage = lang; T.Say("language " + LocalizationManager.CurrentLanguage);
  }
}
