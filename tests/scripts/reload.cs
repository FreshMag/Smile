using System.Collections; using System.IO; using System.Linq; using UnityEngine; using Smile; using Smile.API;
public static class Script { public static IEnumerator Run(string arg) {
    var m = ModManager.Find("someone.clitest");
    if (arg == "1") { yield return M.ToMainMenu(); T.Say("active " + string.Join(", ", ModManager.Active.Select(x => x.Manifest.Name)));
      var ui = Singleton<UIManager>.Instance; yield return M.FillLobby(2); Singleton<SettingsManager>.Instance.MatchSettings.includeTutorial = false; ui.StartCoroutine(ui.WaitForMatchStartThenClose()); ui.PopAllMenus();
      for (int i = 0; i < 80 && ui.GetCurrentMenu() == null; i++) yield return T.Wait(0.2f); yield return T.Wait(1f); T.Submit();
      for (int i = 0; i < 100 && !M.Human.playerInput.inputIsEnabled; i++) yield return T.Wait(0.1f); bool said = false; for (int i = 0; i < 60 && !said; i++) { said = M.Human.alertBar.GetComponentInChildren<TMPro.TextMeshProUGUI>(true).text == "Hello!"; yield return T.Wait(0.1f); }
      T.Say("greeting " + said); yield return T.Shot("w_hello"); T.Say("dll " + m.Assembly.GetName().Name); }
    else { M.Press(0x78); yield return T.Wait(0.1f); M.Release(0x78); yield return T.Wait(0.6f); yield return T.Shot("w_f9"); T.Say("after F9: " + m.Status + " " + m.Assembly.GetName().Name + " active " + ModManager.Active.Count); }
} }
