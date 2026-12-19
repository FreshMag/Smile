using System.Collections; using System.Linq; using UnityEngine; using UnityEngine.EventSystems; using Smile; using Smile.API;
public static class Script {
  public static IEnumerator Run(string arg) {
    var ui = Singleton<UIManager>.Instance; var gm = Singleton<GameManager>.Instance;
    yield return M.ToMainMenu();
    var mod = ModManager.Find("smile.examples"); ModManager.SetEnabled(mod, true); T.Say("mod " + mod.Status);
    var rules = Singleton<SettingsManager>.Instance.MatchSettings; T.Say("tutorial chosen by the player " + rules.includeTutorial);
    yield return M.FillLobby(3);
    yield return ui.StartCoroutine(((UIMenuLobby)ui.GetCurrentMenu()).UIResponse_Continue()); yield return T.Wait(1f);
    for (int i = 0; i < 4; i++) { T.Move(MoveDirection.Right); yield return T.Wait(0.1f); }
    yield return T.Wait(0.3f); yield return T.Shot("x_modes"); T.Submit(); yield return T.Wait(0.8f); T.Submit(); yield return T.Wait(1.2f);
    yield return M.Go(); M.FreezeBots();
    T.Say("running " + ModGameModes.Current?.Name + " rules copied " + !ReferenceEquals(rules, Singleton<SettingsManager>.Instance.MatchSettings));
    var king = gm.players.First(p => p.Has(PowerupType.MoveFaster)); T.Say("king " + king.character.characterType + " scale " + king.character.transform.localScale + " crowns " + king.GetComponentsInChildren<MeshFilter>().Count(m => m.sharedMesh != null && m.sharedMesh.name == "crown"));
    yield return T.Shot("x_crown1");
    var other = gm.players.First(p => p != king);
    king.killer = other; king.Die(Actor.DeathType.melee); yield return T.Wait(0.4f);
    T.Say("new king " + gm.players.FirstOrDefault(p => p.Has(PowerupType.MoveFaster))?.character.characterType + " expected " + other.character.characterType + "; old king's scale " + king.character.transform.localScale);
    yield return T.Shot("x_crown2");
    // power-up
    var giant = LevelManager.Instance.possiblePowerups.Where(p => (int)p > 0x10000).ToList(); T.Say("possible power-ups: " + string.Join(",", LevelManager.Instance.possiblePowerups) );
    var who = gm.players.First(p => p.IsAlive() && p != other);
    who.StartPowerup(giant[0]); if (who.alertBar != null) who.alertBar.ShowPowerup(giant[0]); yield return T.Wait(0.4f);
    T.Say("giant " + who.character.characterType + " scale " + who.character.transform.localScale + " has " + who.Has(giant[0])); yield return T.Shot("x_giant");
    yield return T.Wait(8.2f); T.Say("after 8 s: scale " + who.character.transform.localScale + " has " + who.Has(giant[0]));
    // turning the mod off during a match
    ModManager.SetEnabled(mod, false); yield return T.Wait(0.3f);
    T.Say("off: mode " + (ModGameModes.Current?.Name ?? "none") + ", rules restored " + ReferenceEquals(rules, Singleton<SettingsManager>.Instance.MatchSettings) + " tutorial " + rules.includeTutorial + " crowns " + Resources.FindObjectsOfTypeAll<MeshFilter>().Count(m => m.sharedMesh != null && m.sharedMesh.name == "crown") + " scale " + other.character.transform.localScale + " power " + other.activePowerup);
    T.Say("possible power-ups: " + string.Join(",", LevelManager.Instance.possiblePowerups));
    ui.QuitMatch(); yield return T.Wait(3f); yield return T.Shot("x_after");
    T.Say("menu " + string.Join(" ", ui.GetCurrentMenu().transform.Find("Wrapper/Content").Cast<Transform>().Where(t => t.gameObject.activeSelf).Select(t => t.name)));
  }
}
