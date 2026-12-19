using System;
using Smile.UI;
using TMPro;
using UnityEngine;

namespace Smile.API
{
    /// <summary>Menu, pagine e testi a schermo con la grafica del gioco. Si può usare già in OnEnable.</summary>
    public sealed class ModUI
    {
        private readonly ModContext context;
        internal ModUI(ModContext context) { this.context = context; }

        /// <summary>
        /// Crea una pagina di menu. <paramref name="build"/> viene chiamato ogni volta che la pagina compare
        /// e ne elenca le righe.
        /// </summary>
        /// <example><code>
        /// UI.AddPage("Torneo", page =>
        /// {
        ///     page.Header("Torneo");
        ///     page.Toggle("Solo finale", soloFinale, v => soloFinale = v);
        ///     page.Button("Classifica", "Azzera", Azzera);
        /// });
        /// </code></example>
        /// <param name="inMainMenu">Aggiunge un pulsante nel menu principale.</param>
        /// <param name="inPauseMenu">Aggiunge un pulsante nel menu di pausa.</param>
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

        /// <summary>Pulsante nel menu principale, sotto "Mods".</summary>
        public void AddMainMenuButton(string label, Action clicked) => context.WhenReady(() =>
        {
            var button = MenuButtons.AddMain(context.Lang[label], () => context.Run("pulsante " + label, clicked));
            context.OnUndo(() => MenuButtons.RemoveMain(button));
        });

        /// <summary>Pulsante nel menu di pausa, prima di "Abbandona partita".</summary>
        public void AddPauseButton(string label, Action clicked) => context.WhenReady(() =>
        {
            var button = MenuButtons.AddPause(context.Lang[label], () => context.Run("pulsante " + label, clicked));
            context.OnUndo(() => MenuButtons.RemovePause(button));
        });

        /// <summary>Messaggio temporaneo in basso a sinistra.</summary>
        public void ShowMessage(string text, float seconds = 3f) => Toasts.Show(context.Lang[text], seconds);

        /// <summary>
        /// Testo fisso sopra il gioco (punteggi, timer...). Si cambia con <c>text.text</c>.
        /// La posizione va da (0,0), in basso a sinistra, a (1,1), in alto a destra. Va chiamato a gioco pronto.
        /// </summary>
        public TextMeshProUGUI AddHudText(string text, Vector2 position, float size = 48f)
        {
            if (!Game.IsReady) throw new InvalidOperationException("AddHudText va chiamato in OnGameReady o dopo");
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

    /// <summary>Pagina di una mod.</summary>
    public sealed class ModPageHandle
    {
        internal ModPage Page;
        public bool IsOpen => Page != null && Page.IsOpen;
        public void Open() { if (Page != null) Page.Open(); }
        public void Close() { if (Page != null) Page.Close(); }
        /// <summary>Ricrea le righe, se la pagina è visibile.</summary>
        public void Refresh() { if (IsOpen) Page.Refresh(); }
    }
}
