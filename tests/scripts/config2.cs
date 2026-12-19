using System; using System.Collections; using System.Linq; using UnityEngine; using UnityEngine.EventSystems; using Smile; using Smile.API;
// Le impostazioni dei sotto-menù di Esempi agiscono davvero in partita.
public static class Script {
  public static IEnumerator Run(string arg) {
    var ui = Singleton<UIManager>.Instance; var gm = Singleton<GameManager>.Instance; yield return M.ToMainMenu();
    var mod = ModManager.Find("smile.esempi"); ModManager.SetEnabled(mod, true); var c = mod.Context.Config;
    void Set(string key, int option) => c.Entries.First(e => e.Key == key).OptionIndex = option;
    Set("crown.fast", 0); Set("crown.size", 10); Set("crown.color", 2); Set("crown.announce", 0); Set("giantSize", 8);
    yield return M.FillLobby(3);
    yield return ui.StartCoroutine(((UIMenuLobby)ui.GetCurrentMenu()).UIResponse_Continue()); yield return T.Wait(1f);
    for (int i = 0; i < 4; i++) { T.Move(MoveDirection.Right); yield return T.Wait(0.1f); }
    yield return T.Wait(0.3f); T.Submit(); yield return T.Wait(0.8f); T.Submit(); yield return T.Wait(1.2f);
    yield return M.Go(); M.FreezeBots();
    Func<MeshFilter, bool> crown = m => m.sharedMesh != null && m.sharedMesh.name == "corona";
    var king = gm.players.First(p => p.GetComponentsInChildren<MeshFilter>().Any(crown));
    T.Say("re scala " + king.character.transform.localScale.x + " veloce " + king.Has(PowerupType.MoveFaster) + " colore " + (Color32)king.GetComponentsInChildren<MeshFilter>().First(crown).GetComponent<Renderer>().sharedMaterial.color);
    yield return T.Shot("c7_pink");
    var giant = LevelManager.Instance.possiblePowerups.First(p => (int)p > 0x10000); var who = gm.players.First(p => p.IsAlive() && p != king); who.StartPowerup(giant); yield return T.Wait(0.4f);
    T.Say("gigante scala " + who.character.transform.localScale.x);
    Set("crown.color", 1); Set("crown.fast", 1); var other = gm.players.First(p => p != king && p != who); king.killer = other; king.Die(Actor.DeathType.melee); yield return T.Wait(0.4f);
    T.Say("cambio a partita in corso: veloce " + other.Has(PowerupType.MoveFaster) + " colore " + (Color32)other.GetComponentsInChildren<MeshFilter>().First(crown).GetComponent<Renderer>().sharedMaterial.color);
    c.ResetAll(); ui.QuitMatch(); yield return T.Wait(3f);
  }
}
