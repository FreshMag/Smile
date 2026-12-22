using System.Collections; using System.IO; using System.Linq; using UnityEngine; using Smile; using Smile.API;
/// Starts from a new save, so that there is something to unlock. Needs the Unlock Everything mod.
public static class Script {
  static UnlockedItems Mem => Game.Settings.UnlockedItems;
  static UnlockedItems Disk => JsonUtility.FromJson<UnlockedItems>(File.ReadAllText(Path.Combine(FuHarness.Harness.Dir, "save.data")));
  static string Count(UnlockedItems u) => u.unlockedCharacters.Count + " characters, " + u.unlockedCharacterHats.Sum(h => h.unlockedHats.Count(x => x != 0)) + " hats";
  static HatType Last(UnlockedItems u, CharacterType c) => u.unlockedCharacterHats.First(h => h.characterType == c).lastSelectedHat;
  static void Turn(bool on) => ModManager.SetEnabled(ModManager.Find("pesco.unlockeverything"), on);
  static string Locks() => string.Join(",", ((UIMenuLobby)Game.Menus.GetMenu(UIMenuBase.MenuType.Lobby)).GetComponentsInChildren<UICharacterGridCell>(true).Where(c => c.padlock.activeSelf).Select(c => c.character.characterType.ToString()).ToArray());
  public static IEnumerator Run(string arg) {
    yield return M.ToMainMenu();
    T.Say("mod " + ModManager.Find("pesco.unlockeverything").Status);
    Turn(false); Game.Settings.UnlockedItems = new UnlockedItems(); Game.Manager.UnlockDLCItems(); Game.Settings.SaveUnlockedItems(null); yield return T.Wait(0.5f);
    string real = File.ReadAllText(Path.Combine(FuHarness.Harness.Dir, "save.data"));
    T.Say("new save, mod off: " + Count(Mem) + "; left to unlock " + Game.Manager.AreAnyItemsLeftToUnlock());
    Turn(true);
    T.Say("mod on: " + Count(Mem) + "; left to unlock " + Game.Manager.AreAnyItemsLeftToUnlock() + "; locked: " + string.Join(",", Game.Manager.characters.Where(c => !Game.Manager.IsCharacterUnlocked(c.characterType)).Select(c => c.characterType.ToString()).ToArray()));
    foreach (var h in Mem.unlockedCharacterHats) if (h.unlockedHats.Distinct().Count() != h.unlockedHats.Count) T.Say("DUPLICATE hats " + h.characterType);
    Game.Settings.SaveUnlockedItems(null); yield return T.Wait(0.5f);
    T.Say("save on disk unchanged: " + (File.ReadAllText(Path.Combine(FuHarness.Harness.Dir, "save.data")) == real));
    // choose a hat unlocked by the mod
    Game.Manager.SaveLastSelectedHat(CharacterType.HotSauce, HatType.Chef); Game.Manager.SaveLastSelectedHat(CharacterType.Bread, HatType.Wizard);
    Game.Settings.SaveUnlockedItems(null); yield return T.Wait(0.5f);
    T.Say("hats chosen: memory " + Last(Mem, CharacterType.Bread) + "/" + Last(Mem, CharacterType.HotSauce) + ", disk " + Last(Disk, CharacterType.Bread) + "/" + Last(Disk, CharacterType.HotSauce) + "; same progress " + (Count(Disk) == Count(JsonUtility.FromJson<UnlockedItems>(real))));
    // the save is read again, like at the next start
    Game.Settings.LoadUnlockedItems(null); yield return T.Wait(0.5f); T.Say("read again: " + Count(Mem)); Game.Manager.UnlockDLCItems();
    T.Say("after the menu starts: " + Count(Mem) + ", hats " + Last(Mem, CharacterType.Bread) + "/" + Last(Mem, CharacterType.HotSauce));
    yield return M.FillLobby(3); T.Say("padlocks in the lobby: [" + Locks() + "]"); yield return T.Shot("u_lobby");
    yield return M.ToMainMenu(); Turn(false); T.Say("off: " + Count(Mem) + ", hats " + Last(Mem, CharacterType.Bread));
    yield return M.FillLobby(1); T.Say("padlocks: [" + Locks() + "]"); yield return T.Shot("u_off");
    yield return M.ToMainMenu(); Turn(true); T.Say("on again: " + Count(Mem) + ", hats " + Last(Mem, CharacterType.Bread));
    yield return M.FillLobby(1); T.Say("padlocks: [" + Locks() + "]"); yield return T.Shot("u_on");
    yield return M.ToMainMenu();
  }
}
