using System.Collections; using System.Linq; using UnityEngine; using UnityEngine.EventSystems; using Smile; using Smile.API;
public static class Script {
  public static IEnumerator Run(string arg) {
    var ui = Singleton<UIManager>.Instance; var gm = Singleton<GameManager>.Instance;
    var ex = ModManager.Find("smile.esempi"); ModManager.SetEnabled(ex, true);
    yield return M.ToMainMenu(); yield return M.Start(2); M.FreezeBots();
    var giant = LevelManager.Instance.possiblePowerups.First(x => (int)x > 0x10000); var who = M.Human; float t0 = Time.time, r0 = Time.unscaledTime; who.StartPowerup(giant);
    while (who.Has(giant) && Time.unscaledTime - r0 < 20) yield return null;
    T.Say("gigante finito dopo " + (Time.time - t0).ToString("F2") + " s di gioco, " + (Time.unscaledTime - r0).ToString("F2") + " s reali, scala " + who.character.transform.localScale.x + " stato " + gm.gameState + " vivo " + who.actorState);
    M.Press(0x1B); yield return T.Wait(0.1f); M.Release(0x1B); yield return T.Wait(1f); T.Say("menu " + ui.GetCurrentMenu()?.name + " stato " + gm.gameState); 
    if (ui.GetCurrentMenu() == null) yield break;
    T.Move(MoveDirection.Down); yield return T.Wait(0.3f); T.Say("sel " + T.Selected.name); yield return T.Shot("q_pause"); T.Submit(); yield return T.Wait(1f); T.Say("pagina " + ui.GetCurrentMenu().name); yield return T.Shot("q_pausepage");
    M.Press(0x1B); yield return T.Wait(0.1f); M.Release(0x1B); yield return T.Wait(0.8f); T.Say("menu " + ui.GetCurrentMenu()?.name + " sel " + T.Selected?.name + " stato " + gm.gameState);
    ModManager.SetEnabled(ex, false); yield return T.Wait(0.3f); T.Say("pulsanti " + string.Join(" ", ui.GetCurrentMenu().transform.Find("Wrapper/Content").Cast<Transform>().Select(t => t.name)));
    ui.SetSelectedGameObject(ui.GetCurrentMenu().transform.Find("Wrapper/Content/BTN_Resume").gameObject); yield return T.Wait(0.2f); T.Submit(); yield return T.Wait(1f); T.Say("ripresa: " + gm.gameState + " menu " + ui.GetCurrentMenu()?.name);
  }
}
