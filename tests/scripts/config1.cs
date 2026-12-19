using System.Collections; using System.IO; using System.Linq; using UnityEngine; using UnityEngine.EventSystems; using Smile; using Smile.API;
// Menu e sotto-menù di impostazioni: navigazione con tasti veri, ShowIf, ripristino, errori, ricarica.
public static class Script {
  static UIManager ui => Singleton<UIManager>.Instance;
  static Transform Content => ui.GetCurrentMenu().transform.Find("Wrapper/OptionsHome/Scroll View/Viewport/Content");
  static string Rows() => string.Join(" | ", Content.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Where(t => t.isActiveAndEnabled).Select(t => t.text));
  static IEnumerator Key(byte k) { M.Press(k); yield return T.Wait(0.1f); M.Release(k); yield return T.Wait(0.7f); }
  static IEnumerator Go(string name) { for (int i = 0; i < 40 && !T.Selected.name.Contains(name); i++) { T.Move(MoveDirection.Down); yield return null; } if (!T.Selected.name.Contains(name)) T.Say("NON TROVATO " + name + ", sel " + T.Selected.name); yield return T.Wait(0.2f); }
  static void Where(string s) => T.Say(s + ": " + ui.GetCurrentMenu().name + " sel " + T.Selected?.name);
  public static IEnumerator Run(string arg) {
    var ex = ModManager.Find("smile.esempi"); var sprint = ModManager.Find("pesco.sprint"); string cfg = ex.Folder + "/config.json";
    yield return M.ToMainMenu(); ModManager.SetEnabled(ex, true); ModManager.SetEnabled(sprint, true); ex.Context.Config.ResetAll();
    ui.SetSelectedGameObject(ui.GetCurrentMenu().transform.Find("Wrapper/Content/MOD_Mods").gameObject); yield return T.Wait(0.3f); T.Submit(); yield return T.Wait(0.8f);
    yield return Go("Esempi"); yield return Key(0x4C); Where("dettagli"); T.Say(Rows()); yield return T.Shot("c1_root");
    yield return Go("Caccia"); T.Submit(); yield return T.Wait(0.8f); Where("livello 1"); T.Say(Rows()); yield return T.Shot("c2_crown");
    T.Move(MoveDirection.Left); yield return T.Wait(0.4f); T.Say("veloce " + ex.Context.Config.Entries.First(e => e.Key == "crown.fast").ToToken());
    yield return Go("Aspetto"); T.Submit(); yield return T.Wait(0.8f); Where("livello 2"); T.Say(Rows());
    T.Move(MoveDirection.Right); yield return T.Wait(0.4f); yield return T.Shot("c3_look");
    yield return Go("Suono"); T.Move(MoveDirection.Left); yield return T.Wait(0.5f); Where("suono spento"); T.Say(Rows()); yield return T.Shot("c4_nosound");
    T.Move(MoveDirection.Right); yield return T.Wait(0.5f); Where("suono acceso"); T.Say("volume visibile " + Rows().Contains("Volume"));
    T.Say(File.ReadAllText(cfg).Replace("\r\n", ""));
    yield return Key(0x1B); Where("Esc"); 
    // ripristino del solo menu della corona: il gigante non deve cambiare
    var time = (ConfigEntry<int>)ex.Context.Config.Entries.First(e => e.Key == "giantTime"); time.Value = 12;
    M.Press(0x4C); yield return T.Wait(1.5f); M.Release(0x4C); yield return T.Wait(0.5f); Where("ripristino"); T.Say(File.ReadAllText(cfg).Replace("\r\n", ""));
    yield return Key(0x1B); Where("Esc");
    // voci aggiunte al volo: errori, testo vivo, tasto, menu vuoto, pagina lunga, profondità
    var c = ex.Context.Config; var t = c.Menu("Prova"); int n = 0; bool on = false;
    t.Text(() => "Conteggio " + n); t.Button("Conta", "Più uno", () => n++); t.Button("Rotto", "Errore", () => throw new System.Exception("pulsante rotto"));
    t.Toggle("p.bad", true, "Condizione rotta").ShowIf(() => throw new System.Exception("ShowIf rotta")); t.Text(() => throw new System.Exception("testo rotto"));
    t.Section("Sezione vuota"); t.Toggle("p.hid", true, "Nascosta").ShowIf(() => on); var empty = t.Menu("Menu vuoto"); empty.Toggle("p.hid2", true, "Nascosta 2").ShowIf(() => on);
    t.Section("Tasti"); t.Key(ex.Context.Keys.Add("prova", "Tasto di prova", KeyCode.K));
    var deep = t; for (int i = 3; i < 7; i++) deep = deep.Menu("Livello " + i); for (int i = 0; i < 25; i++) deep.Number("p.n" + i, 5, 0, 10, "Numero " + i);
    try { t.Toggle("giantTime", true, "doppia"); T.Say("DOPPIONE ACCETTATO"); } catch (System.ArgumentException e) { T.Say("doppione: " + e.Message); }
    yield return T.Wait(0.5f); yield return Go("Prova"); T.Submit(); yield return T.Wait(0.8f); Where("prova"); T.Say(Rows() + " stato " + ex.Status);
    yield return Go("Conta"); T.Submit(); yield return T.Wait(0.6f); T.Submit(); yield return T.Wait(0.6f); Where("conta"); T.Say(Rows().Split('|').First(r => r.Contains("Conteggio")));
    yield return Go("Rotto"); T.Submit(); yield return T.Wait(0.6f); Where("rotto, stato " + ex.Status);
    on = true; yield return T.Wait(0.4f); Where("condizione accesa"); T.Say(Rows()); yield return T.Shot("c5_test"); on = false; yield return T.Wait(0.4f);
    for (int i = 3; i < 7; i++) { yield return Go("Livello " + i); T.Submit(); yield return T.Wait(0.7f); }
    Where("in fondo"); T.Say(Rows().Split('|')[1]); yield return Go("Numero 20"); yield return T.Wait(0.5f); yield return T.Shot("c6_long");
    float y = ((RectTransform)Content).anchoredPosition.y; T.Move(MoveDirection.Right); yield return T.Wait(0.4f); ((ModPageAccess)null).Touch(ui.GetCurrentMenu()); yield return T.Wait(0.5f); Where("dopo aggiornamento, spostamento " + (((RectTransform)Content).anchoredPosition.y - y));
    // ricarica a pagine aperte
    ModManager.Reload(ex); yield return T.Wait(1f); Where("ricaricata " + ex.Status); T.Say(Rows()); 
    yield return Key(0x1B); Where("Esc"); yield return Key(0x1B); Where("Esc"); T.Say("comandi " + ui.eventSystem.sendNavigationEvents);
  }
}
public class ModPageAccess { } 
public static class ModPageAccessX { public static void Touch(this ModPageAccess _, UIMenuBase m) => ((Smile.UI.ModPage)m).Refresh(); }
