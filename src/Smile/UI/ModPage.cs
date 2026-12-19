using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Smile.API;
using Rewired;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Smile.UI
{
    /// <summary>Pagina di menu costruita da codice. Il contenuto viene ricreato ogni volta che la pagina compare.</summary>
    public sealed class ModPage : UIMenuBase
    {
        internal Action<PageBuilder> Build;
        /// <summary>Chi esegue il contenuto: gli errori vengono attribuiti alla mod giusta.</summary>
        internal ModContext Owner;
        internal Action OnRestore;

        private Transform content;
        private UIAutoScroller scroller;
        private ScrollRect scroll;
        private UIFillButton restorePrompt;
        private Transform backPrompt, selectPrompt, extraPrompt;
        private List<Selectable> items = new List<Selectable>();
        private Action extraAction;
        private float restoreCharge;
        private bool restoreBlocked, capturing, rebuildRequested;
        private readonly List<Func<bool>> watches = new List<Func<bool>>();
        private GameObject hiddenPlayers;

        internal static ModPage Create(string name, ModContext owner, Action<PageBuilder> build)
        {
            MenuKit.Prepare();
            var go = MenuKit.NewPage(name);
            var page = go.AddComponent<ModPage>();
            page.Owner = owner;
            page.Build = build;
            page.Setup();
            return page;
        }

        /// <summary>Vero mentre la pagina è sullo schermo.</summary>
        public bool IsOpen => Game.Menus != null && Game.Menus.GetCurrentMenu() == this;

        /// <summary>Mostra la pagina sopra il menu corrente.</summary>
        public void Open()
        {
            if (Game.Menus.IsMenu(this)) return;
            Game.Menus.PushMenu(this);
        }

        public void Close()
        {
            if (IsOpen) Game.Menus.PopMenu();
        }

        /// <summary>Ricrea il contenuto mantenendo la voce selezionata.</summary>
        public void Refresh() => rebuildRequested = true;

        /// <summary>Controllo fatto a ogni fotogramma: appena risponde vero, la pagina viene ricreata.</summary>
        internal void Watch(Func<bool> outdated) => watches.Add(outdated);

        public override void Setup()
        {
            base.Setup();
            content = MenuKit.ContentOf(gameObject);
            scroller = GetComponentInChildren<UIAutoScroller>(true);
            scroll = scroller.GetComponent<ScrollRect>();
            var footer = transform.Find("Wrapper/Footer");
            backPrompt = footer.Find("BackPrompt");
            selectPrompt = footer.Find("SelectPrompt");
            restorePrompt = footer.GetComponentInChildren<UIFillButton>(true);

            extraPrompt = Instantiate(backPrompt, footer, false);
            extraPrompt.name = "ExtraPrompt";
            var place = (RectTransform)extraPrompt;
            place.anchorMin = place.anchorMax = new Vector2(0.5f, 1f);
            place.pivot = new Vector2(0.5f, 1f);
            place.anchoredPosition = Vector2.zero;
            extraPrompt.GetComponentInChildren<ButtonPrompt>(true).action = "UIRestore";
        }

        public override void Init()
        {
            Rebuild(0);
            initialSelection = items.Count > 0 ? items[0].gameObject : null;
            lastSelection = null;
            base.Init();
            HideLobbyPlayers();
            // Da qui in poi lo sfondo animato del menu principale è coperto.
            if (Game.State == GameManager.GameState.Menu) Game.Menus.mainMenuBGCamera.enabled = false;
            ZoomInWrapper();
            restoreBlocked = true;
        }

        public override void Resume()
        {
            int index = lastSelection != null ? items.FindIndex(i => i != null && i.gameObject == lastSelection) : 0;
            Rebuild(index, lastSelection != null ? lastSelection.name : null);
            base.Resume();
            RefreshPrompts();
            restoreBlocked = true;
        }

        public override void Cleanup()
        {
            base.Cleanup();
            if (hiddenPlayers != null) hiddenPlayers.SetActive(true);
            hiddenPlayers = null;
            restorePrompt.SetFill(0f);
            restoreCharge = 0f;
        }

        /// <summary>I personaggi della lobby stanno su un piano proprio, sopra i menu: il gioco li nasconde nelle sue pagine, qui serve lo stesso.</summary>
        private void HideLobbyPlayers()
        {
            var canvas = (Game.Menus.GetMenu(MenuType.Lobby) as UIMenuLobby)?.uiPlayersCanvas;
            if (canvas == null || !canvas.gameObject.activeSelf) return;
            hiddenPlayers = canvas.gameObject;
            hiddenPlayers.SetActive(false);
        }

        /// <param name="select">Posizione da selezionare.</param>
        /// <param name="keep">Nome della voce da riselezionare, se c'è ancora: può essersi spostata.</param>
        private void Rebuild(int select, string keep = null)
        {
            MenuKit.Clear(content);
            watches.Clear();
            extraAction = null;
            OnRestore = null;
            var builder = new PageBuilder(this, content);
            if (Owner != null) Owner.Run("pagina " + name, () => Build(builder));
            else Plugin.Guard("pagina " + name, () => Build(builder));

            items = content.GetComponentsInChildren<Selectable>(false).ToList();
            MenuKit.LinkVertically(items);
            var same = Enumerable.Range(0, items.Count).Where(i => items[i].name == keep).ToList();
            if (same.Count > 0) select = same.OrderBy(i => Math.Abs(i - select)).First();
            scroller.selectables = items;
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)content);

            lastSelection = items.Count > 0 ? items[Mathf.Clamp(select, 0, items.Count - 1)].gameObject : null;
            restorePrompt.gameObject.SetActive(OnRestore != null);
            extraPrompt.gameObject.SetActive(extraAction != null);
            selectPrompt.gameObject.SetActive(builder.SelectLabel != null);
            SetPrompt(backPrompt, Texts.Back);
            SetPrompt(extraPrompt, builder.ExtraLabel);
            SetPrompt(selectPrompt, builder.SelectLabel);
            if (OnRestore != null)
            {
                var texts = restorePrompt.GetComponentsInChildren<TextMeshProUGUI>(true);
                foreach (var t in texts)
                {
                    if (t.name == "Text (1)") t.text = Texts.HoldToRestore;
                    else if (t.transform.parent == restorePrompt.transform) t.text = Texts.Hold;
                }
            }
            RefreshPrompts();
        }

        private static void SetPrompt(Transform prompt, string label)
        {
            if (label != null) prompt.Find("Label").GetComponent<TextMeshProUGUI>().text = label;
        }

        private void RefreshPrompts()
        {
            var player = Game.Menus.GetCurrentMasterPlayer();
            if (player == null) return;
            foreach (var prompt in new[] { backPrompt, extraPrompt, selectPrompt })
                if (prompt.gameObject.activeSelf) prompt.GetComponentInChildren<ButtonPrompt>(true).Init(player);
            if (restorePrompt.gameObject.activeSelf) restorePrompt.InitButtonPrompt(player);
        }

        internal void SetExtra(Action action) => extraAction = action;

        private void Update()
        {
            if (capturing || !IsOpen) return;
            if (!rebuildRequested) foreach (var outdated in watches) if (outdated()) { rebuildRequested = true; break; }
            if (rebuildRequested)
            {
                rebuildRequested = false;
                var current = Game.Menus.eventSystem.currentSelectedGameObject;
                int index = current != null ? items.FindIndex(i => i != null && i.gameObject == current) : 0;
                var place = ((RectTransform)content).anchoredPosition;
                Rebuild(index, current != null ? current.name : null);
                Game.Menus.SetSelectedGameObject(lastSelection);
                ((RectTransform)content).anchoredPosition = place;
                return;
            }

            if (Game.Menus.GetButtonDownFromEventSystem("UICancel"))
            {
                Game.Menus.VibrateMasterPlayer(1, 1f, 0.03f);
                Game.Sound.PlayOneShot("event:/ui/back");
                Close();
                return;
            }

            var player = Game.Menus.GetCurrentMasterPlayer();
            if (restoreBlocked)
            {
                if (!player.GetButton("UIRestore")) restoreBlocked = false;
                return;
            }
            if (extraAction != null && Game.Menus.GetButtonDownFromEventSystem("UIRestore"))
            {
                Game.Sound.PlayOneShot("event:/ui/submit");
                extraAction();
                return;
            }
            if (OnRestore == null) return;
            restoreCharge = player.GetButton("UIRestore") ? restoreCharge + Time.unscaledDeltaTime : 0f;
            restorePrompt.SetFill(Mathf.Min(restoreCharge, 1f));
            if (restoreCharge < 1f) return;
            restoreCharge = 0f;
            restoreBlocked = true;
            restorePrompt.SetFill(0f);
            restorePrompt.Flash();
            Game.Sound.PlayOneShot("event:/ui/restore_defaults");
            var restore = OnRestore;
            if (Owner != null) Owner.Run("ripristino", restore); else Plugin.Guard("ripristino", restore);
            Refresh();
        }

        /// <summary>Indice della voce selezionata tra quelle della pagina, o -1.</summary>
        internal int SelectedIndex
        {
            get
            {
                var current = Game.Menus.eventSystem.currentSelectedGameObject;
                return current == null ? -1 : items.FindIndex(i => i != null && i.gameObject == current);
            }
        }

        // ---- Lettura di un nuovo tasto ----

        private static readonly KeyCode[] keyboardKeys = ((KeyCode[])Enum.GetValues(typeof(KeyCode)))
            .Where(k => k > KeyCode.None && k < KeyCode.Mouse0).Distinct().ToArray();

        internal void CaptureKey(TextMeshProUGUI label, Action<KeyCode> done) => StartCoroutine(Capture(label, () =>
        {
            foreach (var k in keyboardKeys)
                if (Input.GetKeyDown(k)) { if (k != KeyCode.Escape) done(k == KeyCode.Backspace ? KeyCode.None : k); return true; }
            return false;
        }));

        internal void CapturePad(TextMeshProUGUI label, Action<PadButton> done) => StartCoroutine(Capture(label, () =>
        {
            if (Input.GetKeyDown(KeyCode.Escape)) return true;
            if (Input.GetKeyDown(KeyCode.Backspace)) { done(PadButton.None); return true; }
            foreach (var joystick in ReInput.controllers.Joysticks)
                foreach (PadButton b in Enum.GetValues(typeof(PadButton)))
                    if (KeyBind.Pad(joystick, b, s => s.justPressed)) { done(b); return true; }
            return false;
        }));

        private IEnumerator Capture(TextMeshProUGUI label, Func<bool> poll)
        {
            capturing = true;
            var events = Game.Menus.eventSystem;
            events.sendNavigationEvents = false;
            string before = label.text;
            label.text = Texts.PressKey;
            // Il tasto con cui si è scelta la voce deve prima essere rilasciato.
            while (Input.anyKey) yield return null;
            yield return null;
            while (!poll()) yield return null;
            Game.Sound.PlayOneShot("event:/ui/on");
            label.text = before;
            while (Input.anyKey) yield return null;
            yield return null;
            events.sendNavigationEvents = true;
            capturing = false;
            restoreBlocked = true;
            Refresh();
        }

        private void OnDisable()
        {
            if (!capturing) return;
            capturing = false;
            if (Game.Menus != null && Game.Menus.eventSystem != null) Game.Menus.eventSystem.sendNavigationEvents = true;
        }
    }

    /// <summary>Descrive il contenuto di una pagina: ogni chiamata aggiunge una riga.</summary>
    public sealed class PageBuilder
    {
        private readonly ModPage page;
        private readonly Transform content;
        internal string SelectLabel, ExtraLabel;

        internal PageBuilder(ModPage page, Transform content) { this.page = page; this.content = content; }

        private string T(string text) => page.Owner != null ? page.Owner.Lang[text] : text;

        /// <summary>Titolo grande, in cima alla pagina.</summary>
        public void Header(string text) => MenuKit.Header(content, T(text));
        /// <summary>Titolo di sezione con linea.</summary>
        public void Section(string text) => MenuKit.Section(content, T(text));
        /// <summary>Testo su tutta la larghezza.</summary>
        public void Text(string text) => MenuKit.Note(content, T(text), true);
        /// <summary>Spiegazione della riga precedente.</summary>
        public void Help(string text) { if (!string.IsNullOrEmpty(text)) MenuKit.Note(content, T(text), false); }

        public void Toggle(string label, bool value, Action<bool> changed, string help = null)
        {
            MenuKit.Slider(content, T(label), new[] { Texts.No, Texts.Yes }, value ? 1 : 0, true, v => Guard(label, () => changed(v == 1)));
            Help(help);
        }

        /// <summary>Scelta con le frecce tra più valori.</summary>
        public void Choice(string label, string[] options, int selected, Action<int> changed, string help = null)
        {
            MenuKit.Slider(content, T(label), options.Select(T).ToArray(), selected, false, v => Guard(label, () => changed(v)));
            Help(help);
        }

        public void Button(string label, string text, Action clicked, string help = null)
        {
            MenuKit.Button(content, T(label), T(text), () => Guard(label, clicked));
            Help(help);
        }

        /// <summary>Interruttore "Attiva/Spenta" di una mod.</summary>
        internal void ModRow(string label, string onText, bool enabled, Action<bool> changed) =>
            MenuKit.Slider(content, label, new[] { Texts.Off, onText }, enabled ? 1 : 0, true, v => Guard(label, () => changed(v == 1)));

        internal void SetExtra(Action action) => page.SetExtra(action);

        /// <summary>Riga per un'impostazione di <see cref="ModConfig"/>.</summary>
        public void Setting(ConfigEntry entry) => Setting(entry, page.Owner);

        internal void Setting(ConfigEntry entry, ModContext owner)
        {
            var options = Enumerable.Range(0, entry.OptionCount).Select(entry.OptionText).ToArray();
            if (options.Length == 0) return;
            var control = MenuKit.Slider(content, owner.Lang[entry.Label], options, entry.OptionIndex, entry.IsToggle, v => entry.OptionIndex = v);
            // Il valore può cambiare anche per mano della mod: la riga deve seguirlo.
            page.Watch(() => control.value != entry.OptionIndex);
            if (entry.Description != null) Help(owner.Lang[entry.Description]);
        }

        /// <summary>Le voci di un menu di impostazioni, aggiornate quando cambiano le condizioni di <c>ShowIf</c>.</summary>
        internal void Items(ConfigMenu menu, List<ConfigItem> shown, ModContext owner, Action<ConfigMenu> open)
        {
            foreach (var item in shown)
            {
                switch (item)
                {
                    case ConfigEntry entry: Setting(entry, owner); continue;
                    case ConfigKey key: Key(key.Bind, owner); continue;
                    case ConfigSection _: MenuKit.Section(content, owner.Lang[item.Label]); continue;
                    case ConfigText text:
                        var label = MenuKit.Note(content, text.Read(owner), true);
                        page.Watch(() => { string now = text.Read(owner); if (label.text != now) label.text = now; return false; });
                        continue;
                    case ConfigMenu child:
                        MenuKit.Button(content, owner.Lang[child.Label], Texts.Open, () => open(child));
                        break;
                    case ConfigButton button:
                        MenuKit.Button(content, owner.Lang[button.Label], owner.Lang[button.Text],
                            () => { owner.Run("pulsante " + button.Label, button.Clicked); page.Refresh(); });
                        break;
                }
                if (item.Description != null) Help(owner.Lang[item.Description]);
            }
            page.Watch(() => !menu.Shown(owner).SequenceEqual(shown));
        }

        /// <summary>Tre righe per cambiare un tasto: tastiera 1, tastiera 2, gamepad.</summary>
        public void Key(KeyBind bind) => Key(bind, page.Owner);

        internal void Key(KeyBind bind, ModContext owner)
        {
            string label = owner.Lang[bind.Label];
            KeyRow(label, Texts.KeyboardOne, ModKeys.NameOf(bind.KeyboardOne.Value), l => page.CaptureKey(l, k => bind.KeyboardOne.Value = k));
            KeyRow(label, Texts.KeyboardTwo, ModKeys.NameOf(bind.KeyboardTwo.Value), l => page.CaptureKey(l, k => bind.KeyboardTwo.Value = k));
            KeyRow(label, Texts.Gamepad, ModKeys.NameOf(bind.Gamepad.Value), l => page.CapturePad(l, b => bind.Gamepad.Value = b));
        }

        private void KeyRow(string label, string device, string current, Action<TextMeshProUGUI> capture)
        {
            UIButton control = null;
            control = MenuKit.Button(content, label + " (" + device + ")", current,
                () => capture(control.GetComponentInChildren<TextMeshProUGUI>(true)));
            control.delayOnClick = false;
        }

        /// <summary>Tenendo premuto il tasto "ripristina" viene eseguita questa azione.</summary>
        public void OnRestore(Action restore) => page.OnRestore = restore;

        /// <summary>Aggiorna la pagina dopo aver cambiato qualcosa che ne modifica le righe.</summary>
        public void Refresh() => page.Refresh();

        private void Guard(string where, Action action)
        {
            if (page.Owner != null) page.Owner.Run("menu, " + where, action);
            else Plugin.Guard("menu, " + where, action);
        }
    }
}
