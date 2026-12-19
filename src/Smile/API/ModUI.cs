using System;
using Smile.UI;
using TMPro;
using UnityEngine;

namespace Smile.API
{
    /// <summary>Menus, pages and on-screen text in the game's own style. Can be used as early as OnEnable.</summary>
    public sealed class ModUI
    {
        private readonly ModContext context;
        internal ModUI(ModContext context) { this.context = context; }

        /// <summary>
        /// Creates a menu page. <paramref name="build"/> is called every time the page appears
        /// and lists its rows.
        /// </summary>
        /// <example><code>
        /// UI.AddPage("Tournament", page =>
        /// {
        ///     page.Header("Tournament");
        ///     page.Toggle("Final only", finalOnly, v => finalOnly = v);
        ///     page.Button("Leaderboard", "Clear", Clear);
        /// });
        /// </code></example>
        /// <param name="inMainMenu">Adds a button to the main menu.</param>
        /// <param name="inPauseMenu">Adds a button to the pause menu.</param>
        public ModPageHandle AddPage(string title, Action<PageBuilder> build, bool inMainMenu = true, bool inPauseMenu = false)
        {
            var handle = new ModPageHandle();
            context.WhenReady(() =>
            {
                handle.Page = ModPage.Create(context.Manifest.Id + "/" + title, context, build);
                context.OnUndo(() =>
                {
                    while (handle.Page.IsOpen) handle.Page.Close();
                    UnityEngine.Object.Destroy(handle.Page.gameObject);
                    handle.Page = null;
                });
            });
            if (inMainMenu) AddMainMenuButton(title, handle.Open);
            if (inPauseMenu) AddPauseButton(title, handle.Open);
            return handle;
        }

        /// <summary>Button in the main menu, below "Mods".</summary>
        public void AddMainMenuButton(string label, Action clicked) => context.WhenReady(() =>
        {
            var button = MenuButtons.AddMain(context.Lang[label], () => context.Run("button " + label, clicked));
            context.OnUndo(() => MenuButtons.RemoveMain(button));
        });

        /// <summary>Button in the pause menu, before "Quit match".</summary>
        public void AddPauseButton(string label, Action clicked) => context.WhenReady(() =>
        {
            var button = MenuButtons.AddPause(context.Lang[label], () => context.Run("button " + label, clicked));
            context.OnUndo(() => MenuButtons.RemovePause(button));
        });

        /// <summary>Temporary message in the bottom left corner.</summary>
        public void ShowMessage(string text, float seconds = 3f) => Toasts.Show(context.Lang[text], seconds);

        /// <summary>
        /// Fixed text over the game (scores, timers...). Change it with <c>text.text</c>.
        /// Positions go from (0,0), bottom left, to (1,1), top right. Call it once the game is ready.
        /// </summary>
        public TextMeshProUGUI AddHudText(string text, Vector2 position, float size = 48f)
        {
            if (!Game.IsReady) throw new InvalidOperationException("Call AddHudText in OnGameReady or later");
            var label = Toasts.Label(Toasts.Overlay, text, size, Color.white);
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = position;
            rect.anchoredPosition = new Vector2((0.5f - position.x) * 80f, (0.5f - position.y) * 80f);
            label.alignment = position.x < 0.34f ? TextAlignmentOptions.Left
                : position.x > 0.66f ? TextAlignmentOptions.Right : TextAlignmentOptions.Center;
            rect.sizeDelta = new Vector2(900, size * 1.4f);
            label.outlineWidth = 0.2f;
            label.outlineColor = new Color32(0x2E, 0x2A, 0x28, 0xFF);
            context.OnUndo(() => { if (label != null) UnityEngine.Object.Destroy(label.gameObject); });
            return label;
        }
    }

    /// <summary>A mod's page.</summary>
    public sealed class ModPageHandle
    {
        internal ModPage Page;
        public bool IsOpen => Page != null && Page.IsOpen;
        public void Open() { if (Page != null) Page.Open(); }
        public void Close() { if (Page != null) Page.Close(); }
        /// <summary>Rebuilds the rows, if the page is visible.</summary>
        public void Refresh() { if (IsOpen) Page.Refresh(); }
    }
}
