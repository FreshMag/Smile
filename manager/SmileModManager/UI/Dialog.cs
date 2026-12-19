using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SmileModManager.Core;

namespace SmileModManager.UI
{
    /// <summary>Finestra per avvisi, conferme e anteprima di importazione.</summary>
    internal sealed class Dialog : Window
    {
        private readonly StackPanel body = new StackPanel { Margin = new Thickness(32, 28, 32, 24) };
        private readonly StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 24, 0, 0) };

        private Dialog(Window owner, string title, Mood? mood)
        {
            if (owner != null && owner.IsVisible) Owner = owner;
            Title = "SmileModManager";
            Width = 520;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = Owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
            ShowInTaskbar = Owner == null;
            Background = Brushes.White;
            SetResourceReference(ForegroundProperty, "Inchiostro");
            UseLayoutRounding = true;

            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            if (mood != null)
            {
                var face = new Face { Mood = mood.Value, Width = 44, Height = 44, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top };
                face.SetResourceReference(Face.FillProperty, "Giallo");
                head.Children.Add(face);
            }
            var heading = Text(title, "H2");
            heading.FontSize = 22;
            heading.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(heading);
            body.Children.Add(head);

            var all = new StackPanel();
            all.Children.Add(body);
            body.Children.Add(buttons);
            Content = all;
        }

        private static TextBlock Text(string text, string style)
        {
            var t = new TextBlock { Text = text };
            t.SetResourceReference(StyleProperty, style);
            return t;
        }

        private void Add(UIElement e) => body.Children.Insert(body.Children.Count - 1, e);

        private void AddButton(string text, string style, bool? result)
        {
            var b = new Button { Content = text, Margin = new Thickness(10, 0, 0, 0), IsDefault = result == true, IsCancel = result != true };
            if (style != null) b.SetResourceReference(StyleProperty, style);
            if (result == true) b.Click += (_, __) => DialogResult = true;
            buttons.Children.Add(b);
        }

        public static void Error(Window owner, string title, string text) => Tell(owner, title, text, Mood.Worried);

        public static void Tell(Window owner, string title, string text, Mood mood)
        {
            var d = new Dialog(owner, title, mood);
            d.Add(Text(text, "Testo"));
            d.AddButton("Ho capito", "Principale", true);
            d.ShowDialog();
        }

        public static bool Confirm(Window owner, string title, string text, string action, bool removes)
        {
            var d = new Dialog(owner, title, null);
            d.Add(Text(text, "Testo"));
            d.AddButton("Annulla", null, false);
            d.AddButton(action, removes ? "Toglie" : "Principale", true);
            return d.ShowDialog() == true;
        }

        /// <returns>Null se annullato.</returns>
        public static (bool KeepMods, bool RemoveForeign)? Uninstall(Window owner, int mods, string foreign)
        {
            var d = new Dialog(owner, "Rimuovere Smile dal gioco?", Mood.Asleep);
            d.Add(Text((foreign.Length > 0 ? "Nel gioco ci sono anche plugin che non sono di Smile." : "Boomerang Fu torna com'era appena installato.") + " I salvataggi del gioco non cambiano.", "Testo"));
            RadioButton keep = null;
            CheckBox others = null;
            if (mods > 0)
            {
                keep = new RadioButton { IsChecked = true, Margin = new Thickness(0, 16, 0, 0), Content = Text("Conserva le mod: tornano al loro posto se reinstalli Smile", "Testo") };
                d.Add(keep);
                d.Add(new RadioButton { Margin = new Thickness(0, 6, 0, 0), Content = Text("Sposta nel Cestino anche le mod e le loro impostazioni", "Testo") });
            }
            if (foreign.Length > 0)
            {
                others = new CheckBox { Margin = new Thickness(0, 16, 0, 0), Content = Text("Sposta nel Cestino anche BepInEx e questi plugin: " + foreign, "Testo") };
                d.Add(others);
                d.Add(Text("Serve per tornare al gioco originale. Altrimenti BepInEx resta, perché quei plugin ne hanno bisogno.", "Nota"));
            }
            d.AddButton("Annulla", null, false);
            d.AddButton("Rimuovi Smile", "Toglie", true);
            if (d.ShowDialog() != true) return null;
            return (keep == null || keep.IsChecked == true, others?.IsChecked == true);
        }

        public static bool Import(Window owner, SmilePackage package, InstalledMod old)
        {
            var info = package.Info;
            var m = info.Manifest;
            var d = new Dialog(owner, m.Name, null);

            var picture = Pictures.Load(info.Files, info.Preview ?? (info.Screenshots.Count > 0 ? info.Screenshots[0] : null), 1000);
            if (picture != null)
                ((StackPanel)d.Content).Children.Insert(0, new Image { Source = picture, MaxHeight = 280, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center });

            d.Add(Text("Versione " + m.Version + (string.IsNullOrEmpty(m.Author) ? "" : ", di " + m.Author) + ", " + Core.Files.Size(info.TotalSize), "Nota"));
            if (!string.IsNullOrEmpty(m.Description)) { var t = Text(m.Description, "Testo"); t.Margin = new Thickness(0, 10, 0, 0); d.Add(t); }
            if (info.Contents.Count > 0) { var t = Text("Contiene: " + string.Join(", ", info.Contents).ToLowerInvariant() + ".", "Testo"); t.Margin = new Thickness(0, 10, 0, 0); d.Add(t); }

            string action = "Importa";
            if (old != null)
            {
                int order = Compare(m.Version, old.Info.Manifest.Version);
                action = order > 0 ? "Aggiorna" : order < 0 ? "Torna a questa versione" : "Reinstalla";
                var t = Text("Hai già la versione " + old.Info.Manifest.Version + ". Le tue impostazioni restano.", "Testo");
                t.Margin = new Thickness(0, 10, 0, 0);
                d.Add(t);
            }
            if (info.HasCode)
            {
                var box = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 16, 0, 0) };
                box.SetResourceReference(Border.BackgroundProperty, "Fumo");
                box.Child = Text("Questa mod contiene codice, che nel gioco può fare tutto ciò che può fare un programma. Importala solo se ti fidi di chi l'ha creata.", "Nota");
                d.Add(box);
            }
            d.AddButton("Annulla", null, false);
            d.AddButton(action, "Principale", true);
            return d.ShowDialog() == true;
        }

        private static int Compare(string a, string b) =>
            Smile.ModManifest.TryParseVersion(a, out var x) && Smile.ModManifest.TryParseVersion(b, out var y) ? x.CompareTo(y) : 0;
    }
}
