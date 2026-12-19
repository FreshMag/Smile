using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using SmileModManager.Core;

namespace SmileModManager.UI
{
    /// <summary>Riga dell'elenco.</summary>
    public sealed class ModRow : INotifyPropertyChanged
    {
        internal InstalledMod Mod;
        public event PropertyChangedEventHandler PropertyChanged;
        internal void Update(InstalledMod mod, bool canSwitch)
        {
            Mod = mod;
            CanSwitch = canSwitch;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
        }

        public string Name => Mod.Name;
        public bool On => Mod.Enabled;
        public bool CanSwitch { get; private set; }
        public string SwitchName => (Mod.Enabled ? "Spegni " : "Accendi ") + Mod.Name;
        public string Line => Mod.Problem != "" ? Mod.Problem : "Versione " + Mod.Info.Manifest.Version;
        public Mood Mood => Mod.State == ModState.On ? Mood.Happy : Mod.State == ModState.Off ? Mood.Asleep : Mod.State == ModState.Blocked ? Mood.Worried : Mood.Broken;
    }

    public partial class MainWindow : Window
    {
        private readonly ObservableCollection<ModRow> rows = new ObservableCollection<ModRow>();
        private readonly DispatcherTimer watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        private Settings settings;
        private GameFolder game;
        private Engine engine;
        private ModLibrary library;
        private bool running, busy, showEngine, filling, importing;

        public MainWindow()
        {
            InitializeComponent();
            List.ItemsSource = rows;
            About.Text = "SmileModManager " + Assembly.GetExecutingAssembly().GetName().Version.ToString(3) + ", con Smile " + Engine.BundledVersion + ".";
            watch.Tick += (_, __) => WatchGame();
        }

        // ---- Avvio ----

        internal void Start(string[] packages)
        {
            settings = Settings.Load();
            string path = GameFolder.IsValid(settings.GamePath) ? settings.GamePath : GameFolder.Find();
            UseGame(path);
            watch.Start();
            if (packages.Length > 0) ImportFiles(packages);
        }

        private void UseGame(string path)
        {
            game = path == null ? null : new GameFolder(path);
            engine = game == null ? null : new Engine(game, Settings.SavedMods);
            running = game != null && game.IsRunning;
            showEngine = game == null || engine.State != EngineState.Installed;
            Reload(null);
        }

        internal void OpenFromOutside(string[] files)
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            if (files.Length > 0) ImportFiles(files);
        }

        private void WatchGame()
        {
            if (game == null || busy) return;
            bool now = game.IsRunning;
            if (now == running) return;
            running = now;
            // Nel frattempo si possono aver cambiato mod e ordine dal menu del gioco.
            Reload(Selected?.Folder);
        }

        private void OnActivated(object sender, EventArgs e)
        {
            // Aggiornamento quando si torna qui, per esempio dopo aver copiato una mod a mano.
            if (library != null && !busy && dragged == null && !importing) Reload(Selected?.Folder);
        }

        // ---- Aiuti ----

        private InstalledMod Selected => (List.SelectedItem as ModRow)?.Mod;

        private bool Try(Action action)
        {
            try { action(); return true; }
            catch (SmileException e) { Dialog.Error(this, "Non è stato possibile", e.Message); return false; }
        }

        /// <summary>Lavoro lungo fuori dalla finestra, che intanto non accetta comandi.</summary>
        private async Task<bool> Work(Action action)
        {
            busy = true;
            Everything.IsEnabled = false;
            Mouse.OverrideCursor = Cursors.Wait;
            string problem = null;
            try { await Task.Run(action); }
            catch (SmileException e) { problem = e.Message; }
            finally
            {
                Mouse.OverrideCursor = null;
                Everything.IsEnabled = true;
                busy = false;
            }
            if (problem != null) Dialog.Error(this, "Non è stato possibile", problem);
            return problem == null;
        }

        private static void Open(string path) => Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\""));

        // ---- Aggiornamento di ciò che si vede ----

        /// <param name="folder">Cartella della mod da lasciare scelta.</param>
        private void Reload(string folder)
        {
            library = game == null ? null : new ModLibrary(game, engine.InstalledVersion ?? Engine.BundledVersion);
            library?.Reload();
            ShowRows(folder);
        }

        private void ShowRows(string folder)
        {
            var mods = library?.Mods ?? new InstalledMod[0];
            filling = true;
            // Righe uguali si aggiornano sul posto: l'interruttore scorre e la posizione nell'elenco resta.
            if (!rows.Select(r => r.Mod.Folder).SequenceEqual(mods.Select(m => m.Folder)))
            {
                rows.Clear();
                foreach (var _ in mods) rows.Add(new ModRow());
            }
            for (int i = 0; i < rows.Count; i++) rows[i].Update(mods[i], !running && mods[i].Info != null);
            List.SelectedItem = rows.FirstOrDefault(r => r.Mod.Folder == folder) ?? (showEngine ? null : rows.FirstOrDefault());
            if (showEngine) List.SelectedItem = null;
            filling = false;

            var state = engine?.State ?? EngineState.NotInstalled;
            OrderHint.Visibility = rows.Count > 1 ? Visibility.Visible : Visibility.Hidden;
            Running.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
            ImportButton.IsEnabled = game != null && !running;
            PlayButton.IsEnabled = game != null && !running;
            PlayButton.Content = state == EngineState.Installed || state == EngineState.Outdated ? "Gioca" : "Gioca senza mod";
            EngineFace.Mood = MoodOf(state);
            EngineLine.Text = game == null ? "Gioco non trovato"
                : state == EngineState.Installed ? "Smile " + engine.InstalledVersion + " nel gioco"
                : state == EngineState.Paused ? "Mod in pausa"
                : state == EngineState.Outdated ? "Smile da aggiornare"
                : state == EngineState.Damaged ? "Smile da riparare" : "Smile non installato";
            ShowPanel();
        }

        private static Mood MoodOf(EngineState s) =>
            s == EngineState.Installed || s == EngineState.Outdated ? Mood.Happy : s == EngineState.Damaged ? Mood.Broken : Mood.Asleep;

        private void ShowPanel()
        {
            ModPanel.Visibility = EnginePanel.Visibility = EmptyPanel.Visibility = Visibility.Collapsed;
            if (showEngine) { EnginePanel.Visibility = Visibility.Visible; FillEngine(); }
            else if (Selected != null) { ModPanel.Visibility = Visibility.Visible; FillMod(Selected); }
            else EmptyPanel.Visibility = Visibility.Visible;
        }

        private void FillMod(InstalledMod mod)
        {
            var info = mod.Info;
            var m = info?.Manifest;
            ModName.Text = mod.Name;
            ModMeta.Text = m == null ? "Cartella " + Path.GetFileName(mod.Folder) : "Versione " + m.Version + (string.IsNullOrEmpty(m.Author) ? "" : ", di " + m.Author);
            ModDescription.Text = m?.Description ?? "";
            ModDescription.Visibility = string.IsNullOrEmpty(ModDescription.Text) ? Visibility.Collapsed : Visibility.Visible;
            ProblemBox.Visibility = mod.Problem == "" ? Visibility.Collapsed : Visibility.Visible;
            ProblemText.Text = mod.Problem;

            var cover = info == null ? null : Pictures.Load(info.Files, info.Preview ?? info.Screenshots.FirstOrDefault(), 1600);
            CoverImage.Source = cover;
            CoverFace.Visibility = cover == null ? Visibility.Visible : Visibility.Collapsed;
            CoverFace.Mood = new ModRow { Mod = mod }.Mood;

            SwitchButton.Content = mod.Enabled ? "Spegni" : "Accendi";
            SwitchButton.IsEnabled = ExportButton.IsEnabled = info != null;
            if (running) SwitchButton.IsEnabled = false;
            int index = rows.IndexOf(rows.First(r => r.Mod == mod)), last = rows.Count(r => r.Mod.Info != null) - 1;
            UpButton.IsEnabled = !running && info != null && index > 0;
            DownButton.IsEnabled = !running && info != null && index < last;
            ResetButton.Visibility = mod.HasSettings ? Visibility.Visible : Visibility.Collapsed;
            ResetButton.IsEnabled = DeleteButton.IsEnabled = !running;

            Shots.Children.Clear();
            // La prima schermata fa da copertina quando manca preview.png: qui sarebbe un doppione.
            foreach (var path in info == null ? Enumerable.Empty<string>() : info.Screenshots.Skip(info.Preview == null ? 1 : 0))
            {
                var picture = Pictures.Load(info.Files, path, 1600);
                if (picture == null) continue;
                var button = new Button { Padding = new Thickness(0), Margin = new Thickness(0, 0, 10, 6), Cursor = Cursors.Hand, ToolTip = "Ingrandisci",
                    Content = new Image { Source = picture, Height = 150, Stretch = Stretch.Uniform } };
                System.Windows.Automation.AutomationProperties.SetName(button, "Ingrandisci " + Path.GetFileNameWithoutExtension(path));
                button.Click += (_, __) => Enlarge(picture, mod.Name);
                Shots.Children.Add(button);
            }
            ShotsScroller.Visibility = Shots.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            string text = string.Join("\n\n", new[] { info?.Readme, info?.Changelog == null ? null : "# Novità\n" + info.Changelog }.Where(t => t != null));
            Markdown.Fill(Readme, text);
            FillFacts(mod);
        }

        private void FillFacts(InstalledMod mod)
        {
            Facts.Children.Clear();
            Facts.RowDefinitions.Clear();
            Facts.ColumnDefinitions.Clear();
            if (mod.Info == null) return;
            Facts.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            Facts.ColumnDefinitions.Add(new ColumnDefinition());
            var m = mod.Info.Manifest;

            string Names(IEnumerable<string> ids) => string.Join(", ", ids.Select(d =>
            {
                var spec = Smile.DependencySpec.Parse(d);
                return (library.Find(spec.Id)?.Name ?? spec.Id) + (spec.MinVersion == null ? "" : " " + spec.MinVersion + " o successiva");
            }));
            Fact("Contiene", string.Join(", ", mod.Info.Contents) + (mod.Info.Contents.Count > 0 ? ", " : "") + Files.Size(mod.Info.TotalSize));
            Fact("Parole chiave", string.Join(", ", m.Tags));
            Fact("Ha bisogno di", Names(m.Dependencies));
            Fact("Non va insieme a", Names(m.Incompatible));
            Fact("Provata con", string.IsNullOrEmpty(m.GameVersion) ? "" : "Boomerang Fu " + m.GameVersion);
            var link = string.IsNullOrEmpty(m.Website) ? null : Markdown.Link(m.Website, m.Website);
            if (link != null) Fact("Pagina web", "").Inlines.Add(link);
            Fact("Identificativo", m.Id);
        }

        private TextBlock Fact(string name, string value)
        {
            var v = new TextBlock { Text = value, Margin = new Thickness(0, 0, 0, 6) };
            if (value == "" && name != "Pagina web") return v;
            int row = Facts.RowDefinitions.Count;
            Facts.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var n = new TextBlock { Text = name };
            n.SetResourceReference(StyleProperty, "Nota");
            v.SetResourceReference(StyleProperty, "Testo");
            Grid.SetRow(n, row);
            Grid.SetRow(v, row);
            Grid.SetColumn(v, 1);
            Facts.Children.Add(n);
            Facts.Children.Add(v);
            return v;
        }

        private void FillEngine()
        {
            var state = engine?.State ?? EngineState.NotInstalled;
            BigFace.Mood = MoodOf(state);
            bool found = game != null;
            (string title, string text, string install) = !found
                ? ("Dove si trova Boomerang Fu?", "Non l'ho trovato tra i giochi di Steam. Scegli la cartella che contiene Boomerang Fu.exe.", null)
                : state == EngineState.Installed ? ("Il gioco è pronto per le mod", "Smile " + engine.InstalledVersion + " è installato. Nel menu principale del gioco trovi la voce Mods.", "Reinstalla")
                : state == EngineState.Paused ? ("Le mod sono in pausa", "Il gioco parte come l'originale. Smile e le mod restano al loro posto.", null)
                : state == EngineState.Outdated ? ("Smile si può aggiornare", "Questo programma contiene Smile " + Engine.BundledVersion + ". Le mod e le loro impostazioni restano.", "Aggiorna Smile")
                : state == EngineState.Damaged ? ("A Smile mancano dei file", "Può succedere se un antivirus li blocca. La riparazione li rimette e conserva le mod.", "Ripara Smile")
                : ("Aggiungi le mod a Boomerang Fu", "Smile è il motore che carica le mod. Si aggiunge accanto ai file del gioco, senza modificarli, e si toglie quando vuoi."
                    + (engine.HasSavedMods ? " Le mod che avevi conservato torneranno al loro posto." : ""), "Installa Smile");
            EngineTitle.Text = title;
            EngineText.Text = text;
            InstallButton.Content = install;
            InstallButton.Visibility = install == null ? Visibility.Collapsed : Visibility.Visible;
            InstallButton.SetResourceReference(StyleProperty, state == EngineState.Installed ? typeof(Button) : (object)"Principale");
            PauseButton.Content = state == EngineState.Paused ? "Riattiva le mod" : "Metti in pausa le mod";
            PauseButton.ToolTip = state == EngineState.Paused ? null : "Per giocare una partita come l'originale, senza rimuovere niente";
            PauseButton.SetResourceReference(StyleProperty, state == EngineState.Paused ? "Principale" : (object)typeof(Button));
            PauseButton.Visibility = state == EngineState.Installed || state == EngineState.Paused ? Visibility.Visible : Visibility.Collapsed;
            UninstallButton.Content = state == EngineState.NotInstalled ? "Rimuovi i resti…" : "Rimuovi Smile…";
            UninstallButton.Visibility = engine == null || !engine.HasTraces ? Visibility.Collapsed : Visibility.Visible;
            InstallButton.IsEnabled = PauseButton.IsEnabled = UninstallButton.IsEnabled = !running;
            GamePath.Text = found ? game.Root : "Non ancora scelta";
            OpenGameButton.IsEnabled = found;
            VerifyButton.Visibility = found && game.IsSteamCopy ? Visibility.Visible : Visibility.Collapsed;
            LogButton.IsEnabled = found && File.Exists(LogPath);
            Association.IsChecked = FileAssociation.IsActive;
        }

        private static void Enlarge(ImageSource picture, string title)
        {
            var area = SystemParameters.WorkArea;
            var w = new Window { Title = title, Owner = Application.Current.MainWindow, Background = Brushes.Black, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Width = Math.Min(area.Width * 0.85, picture.Width + 40), Height = Math.Min(area.Height * 0.85, picture.Height + 60), Content = new Image { Source = picture } };
            w.KeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); };
            w.MouseLeftButtonUp += (_, __) => w.Close();
            w.ShowDialog();
        }

        // ---- Mod ----

        private void OnSelect(object sender, SelectionChangedEventArgs e)
        {
            if (filling || List.SelectedItem == null) return;
            showEngine = false;
            ShowPanel();
            Scroller.ScrollToTop();
        }

        private void Change(InstalledMod mod, Action action)
        {
            if (mod == null) return;
            bool focused = List.IsKeyboardFocusWithin;
            Try(action);
            showEngine = false;
            ShowRows(mod.Folder);
            if (focused) FocusRow();
        }

        private void FocusRow()
        {
            List.UpdateLayout();
            (List.ItemContainerGenerator.ContainerFromItem(List.SelectedItem) as ListBoxItem)?.Focus();
        }

        private void Toggle(InstalledMod mod) => Change(mod, () => library.SetEnabled(mod, !mod.Enabled));
        private void Shift(int by) => Change(Selected, () => library.Move(Selected, rows.IndexOf((ModRow)List.SelectedItem) + by));

        private void OnSwitch(object sender, EventArgs e) => Toggle(((ModRow)((FrameworkElement)sender).DataContext).Mod);
        private void OnSwitchSelected(object sender, RoutedEventArgs e) => Toggle(Selected);
        private void OnUp(object sender, RoutedEventArgs e) => Shift(-1);
        private void OnDown(object sender, RoutedEventArgs e) => Shift(1);
        private void OnOpenModFolder(object sender, RoutedEventArgs e) => Open(Selected.Folder);

        private void OnKey(object sender, KeyEventArgs e)
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            bool alt = Keyboard.Modifiers == ModifierKeys.Alt, inList = List.IsKeyboardFocusWithin && Selected != null && !running;
            if (key == Key.O && Keyboard.Modifiers == ModifierKeys.Control && ImportButton.IsEnabled) OnImport(null, null);
            else if (inList && alt && key == Key.Up && UpButton.IsEnabled) Shift(-1);
            else if (inList && alt && key == Key.Down && DownButton.IsEnabled) Shift(1);
            else if (inList && key == Key.Space && Selected.Info != null) Toggle(Selected);
            else if (inList && key == Key.Delete) OnDelete(null, null);
            else return;
            e.Handled = true;
        }

        private async void OnDelete(object sender, RoutedEventArgs e)
        {
            var mod = Selected;
            var needed = library.Dependents(mod);
            string text = "La cartella della mod e le sue impostazioni vanno nel Cestino.";
            if (needed.Count > 0) text += " Smetteranno di funzionare: " + string.Join(", ", needed.Select(m => m.Name)) + ".";
            if (!Dialog.Confirm(this, "Rimuovere " + mod.Name + "?", text, "Rimuovi", true)) return;
            await Work(() => library.Delete(mod));
            Reload(null);
        }

        private void OnReset(object sender, RoutedEventArgs e)
        {
            var mod = Selected;
            if (Dialog.Confirm(this, "Azzerare le impostazioni di " + mod.Name + "?", "Alla prossima partita la mod riparte dalle impostazioni iniziali.", "Azzera", true))
                Change(mod, () => library.ResetSettings(mod));
        }

        private async void OnExport(object sender, RoutedEventArgs e)
        {
            var mod = Selected;
            var d = new SaveFileDialog { Filter = "Mod Smile|*" + SmilePackage.Extension, FileName = mod.Name + "-" + mod.Info.Manifest.Version + SmilePackage.Extension };
            if (d.ShowDialog(this) != true) return;
            bool done = await Work(() =>
            {
                try { SmilePackage.Create(mod.Folder, d.FileName); }
                catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { throw new SmileException(x.Message, x); }
            });
            if (done) Dialog.Tell(this, "Pacchetto creato", d.FileName + "\n\nLe tue impostazioni personali non sono incluse.", Mood.Happy);
        }

        // ---- Importazione ----

        private void OnImport(object sender, RoutedEventArgs e)
        {
            var d = new OpenFileDialog { Filter = "Mod Smile|*" + SmilePackage.Extension + ";*.zip", Multiselect = true, Title = "Importa una mod" };
            if (d.ShowDialog(this) == true) ImportFiles(d.FileNames);
        }

        private async void ImportFiles(string[] files)
        {
            if (game == null) { Dialog.Error(this, "Prima scegli il gioco", "Indica la cartella di Boomerang Fu, poi importa la mod."); return; }
            if (importing) return;
            importing = true;
            try
            {
                foreach (var file in files)
                {
                    SmilePackage package = null;
                    if (!Try(() => package = SmilePackage.Open(file))) continue;
                    using (package)
                    {
                        var old = library.Find(package.Info.Manifest.Id);
                        if (!Dialog.Import(this, package, old)) continue;
                        InstalledMod added = null;
                        if (!await Work(() => added = library.Import(package))) { Reload(Selected?.Folder); continue; }
                        // Senza Smile la mod c'è ma non parte: resta in vista il pulsante per installarlo.
                        showEngine = engine.State == EngineState.NotInstalled;
                        Reload(added.Folder);
                    }
                }
            }
            finally { importing = false; }
        }

        private static string[] Dropped(DragEventArgs e) => (e.Data.GetData(DataFormats.FileDrop) as string[] ?? new string[0])
            .Where(f => f.EndsWith(SmilePackage.Extension, StringComparison.OrdinalIgnoreCase) || f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)).ToArray();

        private void OnFilesOver(object sender, DragEventArgs e)
        {
            bool good = game != null && !running && !busy && Dropped(e).Length > 0;
            e.Effects = good ? DragDropEffects.Copy : DragDropEffects.None;
            DropHint.Visibility = good ? Visibility.Visible : Visibility.Collapsed;
            e.Handled = true;
        }

        private void OnFilesLeave(object sender, DragEventArgs e) => DropHint.Visibility = Visibility.Collapsed;

        private void OnFilesDropped(object sender, DragEventArgs e)
        {
            DropHint.Visibility = Visibility.Collapsed;
            var files = Dropped(e);
            // L'altro programma resta fermo finché il trascinamento non è concluso: la finestra di conferma si apre dopo.
            if (files.Length > 0 && !running && !busy) Dispatcher.BeginInvoke(new Action(() => ImportFiles(files)));
        }

        // ---- Riordino trascinando ----

        private ModRow pressed, dragged;
        private Point pressedAt;

        private ModRow RowAt(Point p)
        {
            var hit = List.InputHitTest(p) as DependencyObject;
            while (hit != null && !(hit is ListBoxItem)) hit = hit is Visual ? VisualTreeHelper.GetParent(hit) : LogicalTreeHelper.GetParent(hit);
            return (hit as ListBoxItem)?.DataContext as ModRow;
        }

        private void OnRowPress(object sender, MouseButtonEventArgs e)
        {
            pressedAt = e.GetPosition(List);
            pressed = running ? null : RowAt(pressedAt);
            if (pressed?.Mod.Info == null) pressed = null;
        }

        private void OnRowDrag(object sender, MouseEventArgs e)
        {
            if (pressed == null || e.LeftButton != MouseButtonState.Pressed) return;
            var p = e.GetPosition(List);
            if (dragged == null)
            {
                if (Math.Abs(p.Y - pressedAt.Y) < SystemParameters.MinimumVerticalDragDistance * 2) return;
                dragged = pressed;
                Mouse.Capture(List, CaptureMode.SubTree);
                List.Cursor = Cursors.SizeNS;
            }
            e.Handled = true;
            var over = RowAt(new Point(40, p.Y));
            if (over == null || over == dragged || over.Mod.Info == null) return;
            // Si scambia solo oltre la metà della riga, altrimenti righe alte diverse oscillerebbero.
            var item = (FrameworkElement)List.ItemContainerGenerator.ContainerFromItem(over);
            double y = e.GetPosition(item).Y;
            int from = rows.IndexOf(dragged), to = rows.IndexOf(over);
            if (to > from ? y < item.ActualHeight / 2 : y > item.ActualHeight / 2) return;
            filling = true;
            rows.Move(from, to);
            filling = false;
        }

        private void OnRowRelease(object sender, MouseButtonEventArgs e)
        {
            pressed = null;
            if (dragged == null) return;
            var row = dragged;
            dragged = null;
            List.Cursor = null;
            Mouse.Capture(null);
            e.Handled = true;
            int index = rows.IndexOf(row);
            Change(row.Mod, () => library.Move(row.Mod, index));
        }

        private void OnRowLost(object sender, MouseEventArgs e)
        {
            if (dragged == null || List.IsMouseCaptureWithin) return;
            string folder = dragged.Mod.Folder;
            pressed = dragged = null;
            List.Cursor = null;
            ShowRows(folder);
        }

        // ---- Smile nel gioco ----

        private void OnShowEngine(object sender, RoutedEventArgs e)
        {
            showEngine = true;
            ShowRows(null);
            Scroller.ScrollToTop();
        }

        private async void OnInstall(object sender, RoutedEventArgs e)
        {
            await Work(engine.Install);
            Reload(null);
        }

        private async void OnPause(object sender, RoutedEventArgs e)
        {
            bool pause = engine.State != EngineState.Paused;
            await Work(() => engine.SetPaused(pause));
            Reload(null);
        }

        private async void OnUninstall(object sender, RoutedEventArgs e)
        {
            var choice = Dialog.Uninstall(this, rows.Count, string.Join(", ", engine.ForeignPlugins));
            if (choice == null) return;
            RemovalReport report = null;
            bool done = await Work(() => report = engine.Uninstall(choice.Value.KeepMods, choice.Value.RemoveForeign));
            Reload(null);
            if (!done) return;
            string kept = report.KeptMods == null ? "" : "\n\nLe mod sono conservate in " + report.KeptMods;
            if (report.IsClean) Dialog.Tell(this, "Boomerang Fu è tornato com'era", "Nella cartella del gioco ci sono solo i file originali." + kept, Mood.Happy);
            else if (report.KeptPlugins.Count > 0) Dialog.Tell(this, "Smile è stato rimosso", "BepInEx resta nel gioco perché serve a: " + string.Join(", ", report.KeptPlugins) + "." + kept, Mood.Happy);
            else Dialog.Tell(this, "Smile è stato rimosso", "Nella cartella del gioco restano file che non sono né del gioco né di Smile: " + string.Join(", ", report.Leftovers) + "." + kept, Mood.Happy);
        }

        private void OnChooseGame(object sender, RoutedEventArgs e)
        {
            var d = new OpenFileDialog { Title = "Scegli Boomerang Fu.exe", Filter = "Boomerang Fu|" + GameFolder.Exe, InitialDirectory = game?.Root ?? "" };
            if (d.ShowDialog(this) != true) return;
            string folder = Path.GetDirectoryName(d.FileName);
            if (!GameFolder.IsValid(folder)) { Dialog.Error(this, "Non è la cartella del gioco", "Accanto a Boomerang Fu.exe manca la cartella Boomerang Fu_Data."); return; }
            settings.GamePath = folder;
            settings.Save();
            UseGame(folder);
            showEngine = true;
            ShowRows(null);
        }

        private string LogPath => Path.Combine(game.Root, @"BepInEx\LogOutput.log");
        private void OnOpenGame(object sender, RoutedEventArgs e) => Open(game.Root);
        private void OnOpenLog(object sender, RoutedEventArgs e) => Process.Start("notepad.exe", "\"" + LogPath + "\"");
        private void OnVerify(object sender, RoutedEventArgs e) => GameFolder.VerifyWithSteam();
        private void OnAssociation(object sender, RoutedEventArgs e)
        {
            bool wanted = Association.IsChecked == true;
            if (wanted != FileAssociation.IsActive) FileAssociation.Set(wanted);
        }

        private void OnPlay(object sender, RoutedEventArgs e) => game.Launch();

        private void OnLicenses(object sender, RoutedEventArgs e)
        {
            string path = Path.Combine(Path.GetTempPath(), "SmileModManager-licenze.txt");
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("LICENZE.txt"))
            using (var f = File.Create(path)) s.CopyTo(f);
            Process.Start("notepad.exe", "\"" + path + "\"");
        }
    }
}
