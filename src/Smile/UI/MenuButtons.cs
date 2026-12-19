using System;
using System.Collections.Generic;
using System.Linq;
using Smile.API;
using I2.Loc;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Smile.UI
{
    /// <summary>Pulsanti aggiunti al menu principale e al menu di pausa.</summary>
    internal static class MenuButtons
    {
        public static UIButton AddMain(string label, Action clicked)
        {
            var menu = (UIMenuMain)Game.Menus.GetMenu(UIMenuBase.MenuType.Main);
            var content = menu.transform.Find("Wrapper/Content");
            var template = content.Find("BTN_Options");
            // Dopo Opzioni e dopo gli altri pulsanti già aggiunti.
            int at = template.GetSiblingIndex() + 1;
            while (content.GetChild(at).name.StartsWith("MOD_")) at++;
            var button = Copy(template, label, clicked, at);
            // Il menu fa comparire i pulsanti uno alla volta e riattiva i comandi con l'ultimo: il nuovo va messo prima.
            menu.delayedTransforms = InsertAfter(menu.delayedTransforms, (RectTransform)content.GetChild(at - 1), (RectTransform)button.transform);
            menu.rightSideButtons = InsertAfter(menu.rightSideButtons, content.GetChild(at - 1).GetComponent<Selectable>(), button);
            Arrange(content);
            return button;
        }

        private const int RoomFor = 6;
        private const float ButtonHeight = 93f;
        private static float? originalY;

        /// <summary>Ricollega le frecce e, se i pulsanti sono tanti, fa crescere la colonna verso l'alto.</summary>
        private static void Arrange(Transform content)
        {
            content.GetComponent<UINavigationRefresher>().RefreshNavigation();
            int count = content.Cast<Transform>().Count(c => c.gameObject.activeSelf);
            var rect = (RectTransform)content;
            if (!originalY.HasValue) originalY = rect.anchoredPosition.y;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, originalY.Value + Math.Max(0, count - RoomFor) * ButtonHeight / 2f);
        }

        public static void RemoveMain(UIButton button)
        {
            if (button == null) return;
            var menu = (UIMenuMain)Game.Menus.GetMenu(UIMenuBase.MenuType.Main);
            menu.delayedTransforms = menu.delayedTransforms.Where(t => t != button.transform).ToArray();
            menu.rightSideButtons = menu.rightSideButtons.Where(b => b != button).ToArray();
            button.gameObject.SetActive(false);
            Arrange(menu.transform.Find("Wrapper/Content"));
            UnityEngine.Object.Destroy(button.gameObject);
        }

        public static UIButton AddPause(string label, Action clicked)
        {
            var content = Game.Menus.GetMenu(UIMenuBase.MenuType.Pause).transform.Find("Wrapper/Content");
            var button = Copy(content.Find("BTN_Resume"), label, clicked, content.Find("BTN_QuitMatch").GetSiblingIndex());
            LinkPause(content);
            return button;
        }

        public static void RemovePause(UIButton button)
        {
            if (button == null) return;
            var content = button.transform.parent;
            button.gameObject.SetActive(false);
            LinkPause(content);
            UnityEngine.Object.Destroy(button.gameObject);
        }

        private static void LinkPause(Transform content)
        {
            var items = new List<Selectable>();
            foreach (Transform child in content)
                if (child.gameObject.activeSelf && child.GetComponent<Selectable>() is Selectable s) items.Add(s);
            MenuKit.LinkVertically(items);
        }

        private static UIButton Copy(Transform template, string label, Action clicked, int index)
        {
            var go = UnityEngine.Object.Instantiate(template.gameObject, template.parent, false);
            go.name = "MOD_" + label;
            go.transform.SetSiblingIndex(index);
            foreach (var l in go.GetComponentsInChildren<Localize>(true)) UnityEngine.Object.DestroyImmediate(l);
            go.GetComponentInChildren<TextMeshProUGUI>(true).text = label;
            var button = go.GetComponent<UIButton>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => clicked());
            return button;
        }

        private static T[] InsertAfter<T>(T[] array, T previous, T item)
        {
            var list = array.ToList();
            int at = list.IndexOf(previous);
            list.Insert(at < 0 ? Math.Max(0, list.Count - 1) : at + 1, item);
            return list.ToArray();
        }
    }
}
