using System.Collections; using System.IO; using System.Linq; using UnityEngine; using UnityEngine.EventSystems; using Smile; using Smile.API; using Smile.Dev;
public static class Script {
  static Color Avg(Texture2D t) { var r = TextureTools.ReadableCopy(t); var p = r.GetPixels32(); Object.Destroy(r); float a = 0, b = 0, c = 0; foreach (var x in p) { a += x.r; b += x.g; c += x.b; } return new Color(a / p.Length, b / p.Length, c / p.Length); }
  public static IEnumerator Run(string arg) {
    var ui = Singleton<UIManager>.Instance; var gm = Singleton<GameManager>.Instance;
    yield return M.ToMainMenu(); yield return M.Start(2); M.FreezeBots();
    var p = gm.players.First(x => x != M.Human); var tex = (Texture2D)p.character._bodyMatNormal.mainTexture;
    var mesh = p.character.colorableBits.OfType<SkinnedMeshRenderer>().Select(s => s.sharedMesh).FirstOrDefault() ?? p.character.GetComponentInChildren<MeshFilter>().sharedMesh;
    var box = Resources.FindObjectsOfTypeAll<MeshFilter>().Where(m => m.gameObject.scene.IsValid() && m.gameObject.activeInHierarchy && m.sharedMesh != null && m.sharedMesh.name.ToLower().Contains("crate")).Select(m => m.sharedMesh).FirstOrDefault()
       ?? Resources.FindObjectsOfTypeAll<MeshFilter>().Where(m => m.gameObject.scene.IsValid() && m.GetComponent<Renderer>() != null && m.GetComponent<Renderer>().isVisible && m.sharedMesh != null && m.transform.root.name.Contains("Level")).Select(m => m.sharedMesh).FirstOrDefault();
    T.Say("texture " + tex.name + " " + tex.width + "x" + tex.height + " " + tex.format + " readable " + tex.isReadable + " average " + Avg(tex) + "; body mesh " + mesh?.name + "; scene mesh " + box?.name + " vertices " + box?.vertexCount + " readable " + box?.isReadable);
    // content-only mod
    string dir = ModManager.ModsFolder + "/_t_rep"; foreach (var d in new[] { "textures", "models", "sounds/ui" }) Directory.CreateDirectory(dir + "/assets/replace/" + d);
    File.WriteAllText(dir + "/mod.json", "{\"id\":\"test.rep\",\"name\":\"Replacements\",\"version\":\"1.0.0\"}");
    var copy = TextureTools.ReadableCopy(tex); var px = copy.GetPixels32(); for (int i = 0; i < px.Length; i++) px[i] = new Color32(px[i].b, px[i].g, (byte)Mathf.Max(px[i].r, 200), px[i].a); copy.SetPixels32(px); copy.Apply();
    File.WriteAllBytes(dir + "/assets/replace/textures/" + tex.name + ".png", copy.EncodeToPNG());
    if (box != null) File.Copy(arg + "/crown.obj", dir + "/assets/replace/models/" + box.name + ".obj", true);
    File.Copy(arg + "/crown.wav", dir + "/assets/replace/sounds/ui/on.wav", true);
    yield return T.Shot("r_before"); int v0 = box != null ? box.vertexCount : 0; var bounds0 = box != null ? box.bounds : default(Bounds);
    ModManager.Refresh(); yield return T.Wait(0.5f);
    var rep = ModManager.Find("test.rep"); T.Say("status " + rep.Status + " " + rep.StatusDetail + "; average " + Avg(tex) + "; scene vertices " + box?.vertexCount);
    Singleton<AudioManager>.Instance.PlayOneShot("event:/ui/on"); T.Say("mod sounds playing " + AudioSystem.PlayingCount);
    yield return T.Shot("r_after");
    ModManager.SetEnabled(rep, false); yield return T.Wait(0.3f);
    T.Say("off: average " + Avg(tex) + "; scene vertices " + box?.vertexCount + " of " + v0 + " same bounds " + (box != null && box.bounds == bounds0));
    Singleton<AudioManager>.Instance.PlayOneShot("event:/ui/on"); T.Say("mod sounds playing " + AudioSystem.PlayingCount);
    yield return T.Shot("r_restored");
    // the giant's duration, in game time
    var ex = ModManager.Find("smile.examples"); ModManager.SetEnabled(ex, true); yield return null;
    var giant = LevelManager.Instance.possiblePowerups.FirstOrDefault(x => (int)x > 0x10000); T.Say("giant among the possible power-ups during a match: " + giant);
    ModManager.SetEnabled(ex, false);
    var sw = System.Diagnostics.Stopwatch.StartNew(); T.Say(DevTools.ExportAll() + " in " + sw.ElapsedMilliseconds + " ms; sounds " + DevTools.SoundNames().Count);
  }
}
