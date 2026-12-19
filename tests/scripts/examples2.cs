using System.Collections; using System.Linq; using UnityEngine; using UnityEngine.EventSystems; using Smile; using Smile.API;
public static class Script {
  public static IEnumerator Run(string arg) {
    var ui = Singleton<UIManager>.Instance; var gm = Singleton<GameManager>.Instance;
    yield return M.ToMainMenu();
    var mod = ModManager.Find("smile.esempi"); ModManager.SetEnabled(mod, true); T.Say("mod " + mod.Status);
    var rules = Singleton<SettingsManager>.Instance.MatchSettings; T.Say("tutorial scelto dal giocatore " + rules.includeTutorial);
    yield return M.FillLobby(3);
    yield return ui.StartCoroutine(((UIMenuLobby)ui.GetCurrentMenu()).UIResponse_Continue()); yield return T.Wait(1f);
    for (int i = 0; i < 4; i++) { T.Move(MoveDirection.Right); yield return T.Wait(0.1f); }
    yield return T.Wait(0.3f); yield return T.Shot("x_modes"); T.Submit(); yield return T.Wait(0.8f); T.Submit(); yield return T.Wait(1.2f);
    yield return M.Go(); M.FreezeBots();
    T.Say("in corso " + ModGameModes.Current?.Name + " copia regole " + !ReferenceEquals(rules, Singleton<SettingsManager>.Instance.MatchSettings));
    var king = gm.players.First(p => p.Has(PowerupType.MoveFaster)); T.Say("re " + king.character.characterType + " scala " + king.character.transform.localScale + " corone " + king.GetComponentsInChildren<MeshFilter>().Count(m => m.sharedMesh != null && m.sharedMesh.name == "corona"));
    yield return T.Shot("x_crown1");
    var other = gm.players.First(p => p != king);
    king.killer = other; king.Die(Actor.DeathType.melee); yield return T.Wait(0.4f);
    T.Say("nuovo re " + gm.players.FirstOrDefault(p => p.Has(PowerupType.MoveFaster))?.character.characterType + " atteso " + other.character.characterType + "; scala vecchio re " + king.character.transform.localScale);
    yield return T.Shot("x_crown2");
    // power-up
    var giant = LevelManager.Instance.possiblePowerups.Where(p => (int)p > 0x10000).ToList(); T.Say("sorteggio: " + string.Join(",", LevelManager.Instance.possiblePowerups) );
    var who = gm.players.First(p => p.IsAlive() && p != other);
    who.StartPowerup(giant[0]); if (who.alertBar != null) who.alertBar.ShowPowerup(giant[0]); yield return T.Wait(0.4f);
    T.Say("gigante " + who.character.characterType + " scala " + who.character.transform.localScale + " ha " + who.Has(giant[0])); yield return T.Shot("x_giant");
    yield return T.Wait(8.2f); T.Say("dopo 8 s: scala " + who.character.transform.localScale + " ha " + who.Has(giant[0]));
    // spegnere la mod a partita in corso
    ModManager.SetEnabled(mod, false); yield return T.Wait(0.3f);
    T.Say("spenta: modalita " + (ModGameModes.Current?.Name ?? "nessuna") + ", regole ripristinate " + ReferenceEquals(rules, Singleton<SettingsManager>.Instance.MatchSettings) + " tutorial " + rules.includeTutorial + " corone " + Resources.FindObjectsOfTypeAll<MeshFilter>().Count(m => m.sharedMesh != null && m.sharedMesh.name == "corona") + " scala " + other.character.transform.localScale + " power " + other.activePowerup);
    T.Say("sorteggio: " + string.Join(",", LevelManager.Instance.possiblePowerups));
    ui.QuitMatch(); yield return T.Wait(3f); yield return T.Shot("x_after");
    T.Say("menu " + string.Join(" ", ui.GetCurrentMenu().transform.Find("Wrapper/Content").Cast<Transform>().Where(t => t.gameObject.activeSelf).Select(t => t.name)));
  }
}
