using System.Collections; using System.Linq; using UnityEngine; using UnityEngine.EventSystems; using Smile;
public static class Script {
  static void State(string w) => T.Say(w + ": " + string.Join(" | ", ModManager.All.Select(m => m.Manifest.Id + "=" + m.Status + (m.StatusDetail=="" ? "" : "(" + m.StatusDetail + ")"))) + "  attive=" + string.Join(",", ModManager.Active.Select(m => m.Manifest.Id)));
  static Smile.UI.ModPage Page => Singleton<UIManager>.Instance.GetCurrentMenu() as Smile.UI.ModPage;
  public static IEnumerator Run(string arg) {
    var ui = Singleton<UIManager>.Instance;
    ModManager.Refresh(); yield return T.Wait(0.5f); State("dopo refresh");
    yield return T.Shot("m_list2");
    for (int i = 0; i < 12; i++) T.Move(MoveDirection.Down);
    yield return T.Wait(0.8f); T.Say("ultimo " + T.Selected.name); yield return T.Shot("m_list3");
    T.Submit(); yield return T.Wait(0.6f); State("F accesa"); T.Say("sel " + T.Selected.name);
    for (int i = 0; i < 12; i++) T.Move(MoveDirection.Up);
    yield return T.Wait(0.3f); T.Say("primo " + T.Selected.name);
    // dettagli della mod Corsa
    var sprint = ModManager.Find("pesco.sprint"); int at = ModManager.All.ToList().IndexOf(sprint);
    for (int i = 0; i < at; i++) T.Move(MoveDirection.Down);
    yield return T.Wait(0.2f); T.Say("sel " + T.Selected.name);
    typeof(Smile.UI.ModPage).GetField("extraAction", (System.Reflection.BindingFlags)52).GetValue(Page).GetType();
    ((System.Action)typeof(Smile.UI.ModPage).GetField("extraAction", (System.Reflection.BindingFlags)52).GetValue(Page))();
    yield return T.Wait(0.6f); T.Say("menu " + ui.GetCurrentMenu().name + " sel " + T.Selected.name);
    yield return T.Shot("m_det1");
    T.Move(MoveDirection.Down); T.Move(MoveDirection.Right); yield return T.Wait(0.5f); State("corsa +1"); T.Say("sel " + T.Selected.name);
    T.Move(MoveDirection.Down); T.Move(MoveDirection.Right); T.Move(MoveDirection.Right); yield return T.Wait(0.4f);
    T.Say("velocita " + System.IO.File.ReadAllText(sprint.Folder + "/config.json").Replace("\r\n", ""));
    for (int i = 0; i < 12; i++) T.Move(MoveDirection.Down);
    yield return T.Wait(1f); yield return T.Shot("m_det2");
    Page.Close(); yield return T.Wait(0.4f); T.Say("menu " + ui.GetCurrentMenu().name + " sel " + T.Selected?.name);
    yield return T.Shot("m_list4");
    T.Say(System.IO.File.ReadAllText(ModManager.ModsFolder + "/mods.json").Replace("\r\n", ""));
  }
}
