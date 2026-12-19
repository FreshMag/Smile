using System.Linq;
using Smile.API;
using I2.Loc;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Smile.UI
{
    /// <summary>Scelta "Modalità mod" nella schermata "Modalità di gioco", presente solo se una mod ne aggiunge.</summary>
    internal static class GameModeMenu
    {
        private static ModPage page;
        private static GameObject choice;

        public static void Install() => page = ModPage.Create("Smile Modalità", null, Build);

        public static void Update(UIMenuMatchSettings menu)
        {
            bool wanted = GameModeSystem.Modes.Count > 0;
            if (choice == null && wanted) choice = AddChoice(menu);
            if (choice == null) return;
            choice.SetActive(wanted);
            var row = choice.transform.parent;
            // Con cinque scelte la riga del gioco non basta: si stringe in proporzione.
            row.localScale = Vector3.one * (wanted ? 0.84f : 1f);
            Link(row);
        }

        private static GameObject AddChoice(UIMenuMatchSettings menu)
        {
            var row = menu.GetMatchSettingModule(UIMatchSettingModule.MatchSetting.GameMode).transform.Find("Choices");
            var template = row.Cast<Transform>().First(c => c.GetComponentInChildren<UIButton>(true) != null && c.name == "Choice (1)");
            var go = Object.Instantiate(template.gameObject, row, false);
            go.name = "Choice (Mod)";
            foreach (var l in go.GetComponentsInChildren<Localize>(true)) Object.DestroyImmediate(l);
            var button = go.GetComponentInChildren<UIButton>(true);
            button.name = "BTN_Mod";
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(page.Open);
            button.GetComponentInChildren<TextMeshProUGUI>(true).text = Texts.ModModes;
            button.transform.Find("Illustration").GetComponent<Image>().sprite = Icon();
            foreach (var label in go.GetComponentsInChildren<TextMeshProUGUI>(true))
                if (!label.transform.IsChildOf(button.transform)) label.text = Texts.ModModesHelp;
            return go;
        }

        private static Sprite Icon()
        {
            using (var stream = typeof(GameModeMenu).Assembly.GetManifestResourceStream("Smile.Resources.modalita.png"))
            {
                var bytes = new byte[stream.Length];
                stream.Read(bytes, 0, bytes.Length);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                texture.LoadImage(bytes);
                return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            }
        }

        private static void Link(Transform row)
        {
            var items = row.Cast<Transform>().Where(c => c.gameObject.activeSelf).Select(c => c.GetComponentInChildren<UIButton>()).Where(b => b != null).ToList();
            for (int i = 0; i < items.Count; i++)
                items[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = i > 0 ? items[i - 1] : null,
                    selectOnRight = i < items.Count - 1 ? items[i + 1] : null,
                };
        }

        private static void Build(PageBuilder builder)
        {
            builder.Header(Texts.ModModes);
            foreach (var mode in GameModeSystem.Modes)
            {
                var lang = mode.Owner.Lang;
                builder.Button(lang[mode.Name], Texts.Play, () => Choose(mode), lang[mode.Description]);
            }
        }

        private static void Choose(GameMode mode)
        {
            GameModeSystem.Select(mode);
            page.Close();
            ((UIMenuMatchSettings)Game.Menus.GetCurrentMenu()).GoToNextSetting();
        }
    }
}
