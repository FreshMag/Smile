using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Smile.UI
{
    /// <summary>Messaggi temporanei in basso a sinistra, sopra qualsiasi schermata.</summary>
    internal static class Toasts
    {
        private sealed class Item { public GameObject Box; public CanvasGroup Group; public float End; }

        private static readonly List<Item> items = new List<Item>();
        private static readonly Queue<KeyValuePair<string, float>> waiting = new Queue<KeyValuePair<string, float>>();
        private static Transform column;

        /// <summary>Canvas delle mod, disegnato sopra il gioco. Vale anche per i testi fissi di <c>ModUI.AddHudText</c>.</summary>
        public static Transform Overlay { get; private set; }

        public static void Show(string text, float seconds) => waiting.Enqueue(new KeyValuePair<string, float>(text, seconds));

        public static void Install()
        {
            var go = new GameObject("Smile Messaggi", typeof(Canvas), typeof(CanvasScaler));
            Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            Overlay = go.transform;

            var list = new GameObject("Elenco", typeof(RectTransform), typeof(VerticalLayoutGroup));
            list.transform.SetParent(go.transform, false);
            var rect = (RectTransform)list.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(40, 40);
            rect.offsetMax = new Vector2(-40, -40);
            var layout = list.GetComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.LowerLeft;
            layout.spacing = 10;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            column = list.transform;
        }

        public static void Update()
        {
            if (column == null) return;
            while (waiting.Count > 0)
            {
                var next = waiting.Dequeue();
                Add(next.Key, next.Value);
            }
            for (int i = items.Count - 1; i >= 0; i--)
            {
                float left = items[i].End - Time.unscaledTime;
                if (left > 0) { items[i].Group.alpha = Mathf.Clamp01(left / 0.3f); continue; }
                Object.Destroy(items[i].Box);
                items.RemoveAt(i);
            }
        }

        private static void Add(string text, float seconds)
        {
            var box = new GameObject("Messaggio", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(CanvasGroup));
            box.transform.SetParent(column, false);
            var image = box.GetComponent<Image>();
            image.sprite = MenuKit.RoundedBox;
            image.type = Image.Type.Sliced;
            image.color = new Color32(0x2E, 0x2A, 0x28, 0xE6);
            image.raycastTarget = false;
            var layout = box.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(26, 26, 12, 14);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            Label(box.transform, text, 34, new Color32(0xFF, 0xFA, 0xF6, 0xFF));
            items.Add(new Item { Box = box, Group = box.GetComponent<CanvasGroup>(), End = Time.unscaledTime + seconds });
        }

        public static TextMeshProUGUI Label(Transform parent, string text, float size, Color color)
        {
            var go = new GameObject("Testo", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var label = go.AddComponent<TextMeshProUGUI>();
            label.font = MenuKit.Font;
            label.fontSize = size;
            label.color = color;
            label.raycastTarget = false;
            label.enableWordWrapping = false;
            label.text = text;
            return label;
        }
    }
}
