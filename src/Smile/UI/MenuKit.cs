using System;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using Smile.API;
using I2.Loc;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Smile.UI
{
    /// <summary>
    /// Pezzi dell'interfaccia del gioco pronti da copiare. Le pagine delle mod sono costruite con gli stessi elementi
    /// del menu Opzioni: stessa grafica, stessi suoni, stesso comportamento con tastiera e gamepad.
    /// </summary>
    internal static class MenuKit
    {
        private static Transform store;
        private static GameObject page, header, section, slider, button, note;

        public static TMP_FontAsset Font { get; private set; }
        public static Sprite RoundedBox { get; private set; }
        public static bool Ready => store != null;

        public static void Prepare()
        {
            if (Ready) return;
            var options = (UIMenuOptions)Game.Menus.GetMenu(UIMenuBase.MenuType.Options);
            var holder = new GameObject("Smile Modelli UI", typeof(RectTransform));
            holder.SetActive(false);
            holder.transform.SetParent(options.transform.parent, false);
            store = holder.transform;

            // Copiando da un menu spento dentro un contenitore spento, nessuno script della copia parte.
            page = UnityEngine.Object.Instantiate(options.gameObject, store, false);
            page.name = "Smile Pagina";
            UnityEngine.Object.DestroyImmediate(page.transform.Find("Wrapper/OptionsControls").gameObject);

            var copy = page.GetComponent<UIMenuOptions>();
            var content = ContentOf(page);
            header = Keep(content.GetChild(0));
            section = Keep(content.Find("ROW_HEAD"));
            note = Keep(content.Find("ROW_HLP"));
            slider = Keep(copy.resolution.transform.parent);
            button = Keep(content.GetComponentsInChildren<UIButton>(true).First(b => b.name == "BTN_ConfigureKeyboard").transform.parent);

            Strip<UIMenuOptions>(page);
            Strip<UIOptionsModule>(page);
            Clear(content);
            foreach (var template in new[] { page, header, section, slider, button, note })
            {
                Strip<Localize>(template);
                Strip<UIHelper>(template);
            }
            DropChild(slider.transform, "SelectPrompt");
            DropChild(button.transform, "SelectPrompt");
            note.transform.GetChild(0).gameObject.SetActive(true);

            Font = header.GetComponentInChildren<TextMeshProUGUI>(true).font;
            RoundedBox = button.GetComponentInChildren<UIButton>(true).image.sprite;
        }

        private static GameObject Keep(Transform row)
        {
            row.SetParent(store, false);
            row.gameObject.SetActive(true);
            return row.gameObject;
        }

        private static void Strip<T>(GameObject go) where T : Component
        {
            foreach (var c in go.GetComponentsInChildren<T>(true)) UnityEngine.Object.DestroyImmediate(c);
        }

        private static void DropChild(Transform parent, string name)
        {
            var child = parent.Find(name);
            if (child != null) UnityEngine.Object.DestroyImmediate(child.gameObject);
        }

        public static Transform ContentOf(GameObject page) => page.transform.Find("Wrapper/OptionsHome/Scroll View/Viewport/Content");

        /// <summary>Toglie le righe, fermando prima le animazioni che le muovono.</summary>
        public static void Clear(Transform content)
        {
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                var child = content.GetChild(i);
                foreach (var t in child.GetComponentsInChildren<Transform>(true)) t.DOKill();
                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }

        public static GameObject NewPage(string name)
        {
            var go = UnityEngine.Object.Instantiate(page, store.parent, false);
            go.name = name;
            return go;
        }

        private static GameObject Row(GameObject template, Transform content)
        {
            var row = UnityEngine.Object.Instantiate(template, content, false);
            row.SetActive(true);
            return row;
        }

        public static void Header(Transform content, string text) =>
            Row(header, content).GetComponentInChildren<TextMeshProUGUI>(true).text = text;

        public static TextMeshProUGUI Section(Transform content, string text)
        {
            var label = Row(section, content).GetComponentInChildren<TextMeshProUGUI>(true);
            label.text = text;
            return label;
        }

        /// <param name="wide">Vero: a tutta larghezza. Falso: sotto la colonna dei valori, come gli aiuti del gioco.</param>
        public static TextMeshProUGUI Note(Transform content, string text, bool wide)
        {
            var row = Row(note, content);
            var label = row.GetComponentInChildren<TextMeshProUGUI>(true);
            label.enableWordWrapping = true;
            label.text = text;
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            if (wide) layout.padding = new RectOffset(0, layout.padding.right, layout.padding.top, layout.padding.bottom);
            // La riga del gioco ha altezza fissa per un solo rigo: qui deve seguire il testo.
            var size = row.GetComponent<LayoutElement>();
            size.minHeight = -1;
            size.preferredHeight = -1;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            var labelSize = label.GetComponent<LayoutElement>();
            if (labelSize != null)
            {
                labelSize.minHeight = -1;
                labelSize.preferredHeight = -1;
                labelSize.preferredWidth = wide ? 1660 : 900;
            }
            return label;
        }

        public static UISliderButton Slider(Transform content, string label, string[] options, int value, bool toggle, Action<int> changed)
        {
            var row = Row(slider, content);
            var control = row.GetComponentInChildren<UISliderButtonNoLocalization>(true);
            control.name = "SLD_" + label;
            control.rawStringMap = options;
            control.minValue = 0;
            control.maxValue = options.Length - 1;
            control.value = Mathf.Clamp(value, 0, options.Length - 1);
            // Nel gioco questo tipo di scelta aspetta una conferma a parte: qui Invio passa subito al valore successivo.
            control.allowOnSubmit = true;
            control.specialSubmitAction = false;
            control.hiddenValues = new List<int>();
            control.OnValueChanged = new UISliderButton.SlideButtonEvent();
            control.OnSubmitEvent = new UISliderButton.SlideButtonEvent();
            control.OnDeselectEvent = new UnityEngine.Events.UnityEvent();
            control.OnValueChanged.AddListener(v => changed(v));
            control.label.text = label;
            var style = control.GetComponent<UIButtonStyle>();
            style.style = toggle ? UIButtonStyle.Style.LightBoolean : UIButtonStyle.Style.Light;
            style.UpdateButtonColors();
            return control;
        }

        public static UIButton Button(Transform content, string label, string text, Action clicked)
        {
            var row = Row(button, content);
            var control = row.GetComponentInChildren<UIButton>(true);
            control.name = "BTN_" + label;
            control.onClick = new Button.ButtonClickedEvent();
            control.onClick.AddListener(() => clicked());
            control.delayOnClick = true;
            row.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => !t.transform.IsChildOf(control.transform)).text = label;
            control.GetComponentInChildren<TextMeshProUGUI>(true).text = text;
            return control;
        }

        /// <summary>Frecce su e giù tra gli elementi, nell'ordine in cui si vedono.</summary>
        public static void LinkVertically(IList<Selectable> items)
        {
            for (int i = 0; i < items.Count; i++)
                items[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? items[i - 1] : null,
                    selectOnDown = i < items.Count - 1 ? items[i + 1] : null,
                };
        }
    }
}
