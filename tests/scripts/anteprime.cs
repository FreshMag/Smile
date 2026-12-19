using System.Collections; using System.IO; using System.Linq; using UnityEngine; using UnityEngine.EventSystems; using Smile; using Smile.API;
/// <summary>Scatta le immagini usate nelle pagine delle mod di questa cartella. Argomento: corsa oppure esempi.</summary>
public static class Script {
  /// <summary>Ridisegna la scena a 4K e ne ritaglia un riquadro 1280x720 attorno a un punto.</summary>
  static IEnumerator Close(string name, Vector3 at, float zoom = 2f) {
    yield return new WaitForEndOfFrame();
    var cam = Camera.main; int w = (int)(1280 * zoom), h = (int)(720 * zoom);
    var rt = new RenderTexture(w, h, 24); var old = cam.targetTexture;
    cam.targetTexture = rt; cam.Render(); var v = cam.WorldToViewportPoint(at); cam.targetTexture = old;
    RenderTexture.active = rt; var t = new Texture2D(1280, 720, TextureFormat.RGB24, false);
    int x = Mathf.Clamp((int)(v.x * w) - 640, 0, w - 1280), y = Mathf.Clamp((int)(v.y * h) - 360, 0, h - 720);
    t.ReadPixels(new Rect(x, y, 1280, 720), 0, 0); t.Apply(); RenderTexture.active = null;
    File.WriteAllBytes(Path.Combine(FuHarness.Harness.Dir, name + ".png"), t.EncodeToPNG()); Object.Destroy(t); rt.Release();
  }
  public static IEnumerator Run(string arg) {
    var ui = Singleton<UIManager>.Instance; var gm = Singleton<GameManager>.Instance;
    yield return M.ToMainMenu();
    T.Say("menu " + string.Join(" ", ui.GetCurrentMenu().transform.Find("Wrapper/Content").Cast<Transform>().Where(t => t.gameObject.activeSelf).Select(t => t.name)));
    T.Say(string.Join(", ", ModManager.All.Select(m => m.Manifest.Id + " " + m.Status + " " + m.StatusDetail)));
    if (arg == "corsa") {
      yield return M.Start(3); M.FreezeBots(); var p = M.Human; T.Say("fuoco " + M.Focused);
      byte[] dirs = { 0x27, 0x25, 0x26, 0x28 }; int n = 0;
      foreach (var d in dirs) { M.Press(0x20); M.Press(d); yield return T.Wait(0.4f); T.Say("vel " + p.velocity.magnitude); yield return Close("p_corsa" + n++, p.transform.position + Vector3.up, 2.6f); M.Release(d); M.Release(0x20); yield return T.Wait(0.2f); }
    } else {
      ModManager.SetEnabled(ModManager.Find("smile.esempi"), true);
      yield return M.FillLobby(3);
      yield return ui.StartCoroutine(((UIMenuLobby)ui.GetCurrentMenu()).UIResponse_Continue()); yield return T.Wait(1f);
      for (int i = 0; i < 4; i++) { T.Move(MoveDirection.Right); yield return T.Wait(0.1f); }
      yield return T.Wait(0.3f); T.Submit(); yield return T.Wait(0.8f); yield return T.Shot("p_modalita"); T.Submit(); yield return T.Wait(1.2f);
      yield return M.Go(); M.FreezeBots();
      var king = gm.players.FirstOrDefault(p => p.GetComponentsInChildren<MeshFilter>().Any(m => m.sharedMesh != null && m.sharedMesh.name == "corona"));
      yield return Close("p_corona", king.transform.position + Vector3.up, 3f);
      var giant = LevelManager.Instance.possiblePowerups.First(p => (int)p > 0x10000); var who = gm.players.First(p => p != king && p.IsAlive());
      who.StartPowerup(giant); yield return T.Wait(0.6f); yield return Close("p_gigante", who.transform.position + Vector3.up, 2.4f);
      ui.QuitMatch(); yield return T.Wait(3f);
    }
  }
}
