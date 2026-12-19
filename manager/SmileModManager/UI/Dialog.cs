using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SmileModManager.Core;

namespace SmileModManager.UI
{
    /// <summary>Window for messages, confirmations and import previews.</summary>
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
            SetResourceReference(ForegroundProperty, "Ink");
            UseLayoutRounding = true;

            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            if (mood != null)
            {
                var face = new Face { Mood = mood.Value, Width = 44, Height = 44, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top };
                face.SetResourceReference(Face.FillProperty, "Yellow");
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
            d.Add(Text(text, "Body"));
            d.AddButton("OK", "Primary", true);
            d.ShowDialog();
        }

        public static bool Confirm(Window owner, string title, string text, string action, bool removes)
        {
            var d = new Dialog(owner, title, null);
            d.Add(Text(text, "Body"));
            d.AddButton("Cancel", null, false);
            d.AddButton(action, removes ? "Destructive" : "Primary", true);
            return d.ShowDialog() == true;
        }

        /// <returns>Null if canceled.</returns>
        public static (bool KeepMods, bool RemoveForeign)? Uninstall(Window owner, int mods, string foreign)
        {
            var d = new Dialog(owner, "Remove Smile from the game?", Mood.Asleep);
            d.Add(Text((foreign.Length > 0 ? "The game also has plugins that aren't part of Smile." : "Boomerang Fu goes back to how it was when first installed.") + " Your saved games don't change.", "Body"));
            RadioButton keep = null;
            CheckBox others = null;
            if (mods > 0)
            {
                keep = new RadioButton { IsChecked = true, Margin = new Thickness(0, 16, 0, 0), Content = Text("Keep the mods: they go back in place if you reinstall Smile", "Body") };
                d.Add(keep);
                d.Add(new RadioButton { Margin = new Thickness(0, 6, 0, 0), Content = Text("Also move the mods and their settings to the Recycle Bin", "Body") });
            }
            if (foreign.Length > 0)
            {
                others = new CheckBox { Margin = new Thickness(0, 16, 0, 0), Content = Text("Also move BepInEx and these plugins to the Recycle Bin: " + foreign, "Body") };
                d.Add(others);
                d.Add(Text("This is needed to get the original game back. Otherwise BepInEx stays, because those plugins need it.", "Note"));
            }
            d.AddButton("Cancel", null, false);
            d.AddButton("Remove Smile", "Destructive", true);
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

            d.Add(Text("Version " + m.Version + (string.IsNullOrEmpty(m.Author) ? "" : ", by " + m.Author) + ", " + Core.Files.Size(info.TotalSize), "Note"));
            if (!string.IsNullOrEmpty(m.Description)) { var t = Text(m.Description, "Body"); t.Margin = new Thickness(0, 10, 0, 0); d.Add(t); }
            if (info.Contents.Count > 0) { var t = Text("Contains: " + string.Join(", ", info.Contents).Replace("Code", "code") + ".", "Body"); t.Margin = new Thickness(0, 10, 0, 0); d.Add(t); }

            string action = "Import";
            if (old != null)
            {
                int order = Compare(m.Version, old.Info.Manifest.Version);
                action = order > 0 ? "Update" : order < 0 ? "Go back to this version" : "Reinstall";
                var t = Text("You already have version " + old.Info.Manifest.Version + ". Your settings stay.", "Body");
                t.Margin = new Thickness(0, 10, 0, 0);
                d.Add(t);
            }
            if (info.HasCode)
            {
                var box = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 16, 0, 0) };
                box.SetResourceReference(Border.BackgroundProperty, "Smoke");
                box.Child = Text("This mod contains code, which can do anything a program can do once the game runs. Import it only if you trust whoever made it.", "Note");
                d.Add(box);
            }
            d.AddButton("Cancel", null, false);
            d.AddButton(action, "Primary", true);
            return d.ShowDialog() == true;
        }

        private static int Compare(string a, string b) =>
            Smile.ModManifest.TryParseVersion(a, out var x) && Smile.ModManifest.TryParseVersion(b, out var y) ? x.CompareTo(y) : 0;
    }
}
