using System.Collections; using System.Linq; using UnityEngine; using Smile; using Smile.API;
public static class Script {
  public static IEnumerator Run(string arg) {
    yield return M.ToMainMenu();
    T.Say("attive " + string.Join(",", ModManager.Active.Select(m => m.Manifest.Id)));
    yield return M.Start(2);
    M.FreezeBots();
    var p = M.Human; T.Say("umano " + p.character.characterType + " tastiera " + p.playerInput.rewiredController.rewiredPlayer.controllers.hasKeyboard + " fuoco " + M.Focused);
    yield return T.Shot("s_start");
    byte[] dirs = { 0x27, 0x25, 0x26, 0x28 }; // frecce
    foreach (byte run in new byte[] { 0, 0x20, 0xA0 }) {
      float best = 0, speed = 0; bool pfx = false;
      foreach (var d in dirs) {
        if (run != 0) M.Press(run);
        M.Press(d);
        for (float t = 0; t < 0.45f; t += Time.unscaledDeltaTime) { best = Mathf.Max(best, p.velocity.magnitude); speed = Mathf.Max(speed, p.GetMoveSpeed());
          pfx |= p.GetComponentsInChildren<ParticleSystem>(true).Any(x => x.name == p.moveFasterPFX.name + "(Clone)" && x.isEmitting); yield return null; }
        if (run != 0 && d == 0x27) yield return T.Shot("s_run" + run);
        M.Release(d); if (run != 0) M.Release(run);
        yield return T.Wait(0.15f);
      }
      T.Say("tasto " + run.ToString("X") + ": velocita max " + best.ToString("F2") + " GetMoveSpeed " + speed + " scia " + pfx + " fuoco " + M.Focused);
    }
    ModManager.SetEnabled(ModManager.Find("pesco.sprint"), false); yield return null;
    M.Press(0x20); yield return T.Wait(0.2f); T.Say("spenta, con spazio: " + p.GetMoveSpeed() + " scie rimaste " + p.GetComponentsInChildren<ParticleSystem>(true).Count(x => x.name == p.moveFasterPFX.name + "(Clone)")); M.Release(0x20);
    ModManager.SetEnabled(ModManager.Find("pesco.sprint"), true); yield return null;
    M.Press(0x20); yield return T.Wait(0.2f); T.Say("riaccesa, con spazio: " + p.GetMoveSpeed()); M.Release(0x20);
    foreach (var b in Singleton<GameManager>.Instance.players.Where(x => x != p)) T.Say("bot " + b.GetMoveSpeed());
  }
}
