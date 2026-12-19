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
    /// <summary>A row of the list.</summary>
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
        public string SwitchName => (Mod.Enabled ? "Turn off " : "Turn on ") + Mod.Name;
        public string Line => Mod.Problem != "" ? Mod.Problem : "Version " + Mod.Info.Manifest.Version;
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
        private Smile.Release update;
        private bool running, busy, showEngine, filling, importing;

        public MainWindow()
        {
            InitializeComponent();
            List.ItemsSource = rows;
            About.Text = "SmileModManager " + Version + ", with Smile " + Engine.BundledVersion + ".";
            watch.Tick += (_, __) => WatchGame();
        }

        // ---- Startup ----

        private static string Version => Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
        private static string Program => Assembly.GetExecutingAssembly().Location;

        /// <param name="updated">True if the program has just replaced its previous version.</param>
        internal async void Start(string[] packages, bool updated)
        {
            settings = Settings.Load();
            FileAssociation.Upgrade();
            string path = GameFolder.IsValid(settings.GamePath) ? settings.GamePath : GameFolder.Find();
            UseGame(path);
            watch.Start();
            if (updated) await FinishUpdate();
            if (packages.Length > 0) ImportFiles(packages);
            // Without a connection nothing is shown: "Check for updates" says what is wrong.
            if (!updated) try { await CheckForUpdates(); } catch (SmileException) { }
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
            // Mods and their order may have been changed from the game's menu in the meantime.
            Reload(Selected?.Folder);
        }

        private void OnActivated(object sender, EventArgs e)
        {
            // Refresh when coming back here, for example after copying a mod by hand.
            if (library != null && !busy && dragged == null && !importing) Reload(Selected?.Folder);
        }

        // ---- Helpers ----

        private InstalledMod Selected => (List.SelectedItem as ModRow)?.Mod;

        private bool Try(Action action)
        {
            try { action(); return true; }
            catch (SmileException e) { Dialog.Error(this, "That didn't work", e.Message); return false; }
        }

        /// <summary>Long work outside the window, which takes no commands in the meantime.</summary>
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
            if (problem != null) Dialog.Error(this, "That didn't work", problem);
            return problem == null;
        }

        private static void Open(string path) => Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\""));

        // ---- Updating what is shown ----

        /// <param name="folder">Folder of the mod to keep selected.</param>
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
            // Unchanged rows are updated in place: the switch slides and the list keeps its position.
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
            UpdateButton.IsEnabled = !running;
            PlayButton.Content = state == EngineState.Installed || state == EngineState.Outdated ? "Play" : "Play without mods";
            EngineFace.Mood = MoodOf(state);
            EngineLine.Text = game == null ? "Game not found"
                : state == EngineState.Installed ? "Smile " + engine.InstalledVersion + " in the game"
                : state == EngineState.Paused ? "Mods paused"
                : state == EngineState.Outdated ? "Smile can be updated"
                : state == EngineState.Damaged ? "Smile needs repair" : "Smile not installed";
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
            ModMeta.Text = m == null ? "Folder " + Path.GetFileName(mod.Folder) : "Version " + m.Version + (string.IsNullOrEmpty(m.Author) ? "" : ", by " + m.Author);
            ModDescription.Text = m?.Description ?? "";
            ModDescription.Visibility = string.IsNullOrEmpty(ModDescription.Text) ? Visibility.Collapsed : Visibility.Visible;
            ProblemBox.Visibility = mod.Problem == "" ? Visibility.Collapsed : Visibility.Visible;
            ProblemText.Text = mod.Problem;

            var cover = info == null ? null : Pictures.Load(info.Files, info.Preview ?? info.Screenshots.FirstOrDefault(), 1600);
            CoverImage.Source = cover;
            CoverFace.Visibility = cover == null ? Visibility.Visible : Visibility.Collapsed;
            CoverFace.Mood = new ModRow { Mod = mod }.Mood;

            SwitchButton.Content = mod.Enabled ? "Turn off" : "Turn on";
            SwitchButton.IsEnabled = ExportButton.IsEnabled = info != null;
            if (running) SwitchButton.IsEnabled = false;
            int index = rows.IndexOf(rows.First(r => r.Mod == mod)), last = rows.Count(r => r.Mod.Info != null) - 1;
            UpButton.IsEnabled = !running && info != null && index > 0;
            DownButton.IsEnabled = !running && info != null && index < last;
            ResetButton.Visibility = mod.HasSettings ? Visibility.Visible : Visibility.Collapsed;
            ResetButton.IsEnabled = DeleteButton.IsEnabled = !running;

            Shots.Children.Clear();
            // The first screenshot is the cover when preview.png is missing: here it would be a duplicate.
            foreach (var path in info == null ? Enumerable.Empty<string>() : info.Screenshots.Skip(info.Preview == null ? 1 : 0))
            {
                var picture = Pictures.Load(info.Files, path, 1600);
                if (picture == null) continue;
                var button = new Button { Padding = new Thickness(0), Margin = new Thickness(0, 0, 10, 6), Cursor = Cursors.Hand, ToolTip = "Enlarge",
                    Content = new Image { Source = picture, Height = 150, Stretch = Stretch.Uniform } };
                System.Windows.Automation.AutomationProperties.SetName(button, "Enlarge " + Path.GetFileNameWithoutExtension(path));
                button.Click += (_, __) => Enlarge(picture, mod.Name);
                Shots.Children.Add(button);
            }
            ShotsScroller.Visibility = Shots.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            string text = string.Join("\n\n", new[] { info?.Readme, info?.Changelog == null ? null : "# What's new\n" + info.Changelog }.Where(t => t != null));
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
                return (library.Find(spec.Id)?.Name ?? spec.Id) + (spec.MinVersion == null ? "" : " " + spec.MinVersion + " or later");
            }));
            Fact("Contains", string.Join(", ", mod.Info.Contents) + (mod.Info.Contents.Count > 0 ? ", " : "") + Files.Size(mod.Info.TotalSize));
            Fact("Tags", string.Join(", ", m.Tags));
            Fact("Requires", Names(m.Dependencies));
            Fact("Incompatible with", Names(m.Incompatible));
            Fact("Tested with", string.IsNullOrEmpty(m.GameVersion) ? "" : "Boomerang Fu " + m.GameVersion);
            var link = string.IsNullOrEmpty(m.Website) ? null : Markdown.Link(m.Website, m.Website);
            if (link != null) Fact("Website", "").Inlines.Add(link);
            Fact("Identifier", m.Id);
        }

        private TextBlock Fact(string name, string value)
        {
            var v = new TextBlock { Text = value, Margin = new Thickness(0, 0, 0, 6) };
            if (value == "" && name != "Website") return v;
            int row = Facts.RowDefinitions.Count;
            Facts.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var n = new TextBlock { Text = name };
            n.SetResourceReference(StyleProperty, "Note");
            v.SetResourceReference(StyleProperty, "Body");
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
                ? ("Where is Boomerang Fu?", "It isn't among your Steam games. Choose the folder that contains Boomerang Fu.exe.", null)
                : state == EngineState.Installed ? ("The game is ready for mods", "Smile " + engine.InstalledVersion + " is installed. Look for Mods in the game's main menu.", engine.IsNewerThanBundled ? null : "Reinstall")
                : state == EngineState.Paused ? ("Mods are paused", "The game starts as the original. Smile and the mods stay in place.", null)
                : state == EngineState.Outdated ? ("Smile can be updated", "This program contains Smile " + Engine.BundledVersion + ". Your mods and their settings stay.", "Update Smile")
                : state == EngineState.Damaged ? ("Smile is missing some files", "This can happen when an antivirus blocks them. Repairing puts them back and keeps your mods.", "Repair Smile")
                : ("Add mods to Boomerang Fu", "Smile is the engine that loads mods. It is added next to the game's files, without changing them, and you can remove it at any time."
                    + (engine.HasSavedMods ? " The mods you kept will go back in place." : ""), "Install Smile");
            EngineTitle.Text = title;
            EngineText.Text = text;
            InstallButton.Content = install;
            InstallButton.Visibility = install == null ? Visibility.Collapsed : Visibility.Visible;
            InstallButton.SetResourceReference(StyleProperty, state == EngineState.Installed ? typeof(Button) : (object)"Primary");
            PauseButton.Content = state == EngineState.Paused ? "Resume mods" : "Pause mods";
            PauseButton.ToolTip = state == EngineState.Paused ? null : "Play the original game without removing anything";
            PauseButton.SetResourceReference(StyleProperty, state == EngineState.Paused ? "Primary" : (object)typeof(Button));
            PauseButton.Visibility = state == EngineState.Installed || state == EngineState.Paused ? Visibility.Visible : Visibility.Collapsed;
            UninstallButton.Content = state == EngineState.NotInstalled ? "Remove leftovers…" : "Remove Smile…";
            UninstallButton.Visibility = engine == null || !engine.HasTraces ? Visibility.Collapsed : Visibility.Visible;
            InstallButton.IsEnabled = PauseButton.IsEnabled = UninstallButton.IsEnabled = !running;
            GamePath.Text = found ? game.Root : "Not chosen yet";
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
            string text = "The mod's folder and its settings go to the Recycle Bin.";
            if (needed.Count > 0) text += " These will stop working: " + string.Join(", ", needed.Select(m => m.Name)) + ".";
            if (!Dialog.Confirm(this, "Remove " + mod.Name + "?", text, "Remove", true)) return;
            await Work(() => library.Delete(mod));
            Reload(null);
        }

        private void OnReset(object sender, RoutedEventArgs e)
        {
            var mod = Selected;
            if (Dialog.Confirm(this, "Reset the settings of " + mod.Name + "?", "The next time the game starts, the mod goes back to its default settings.", "Reset", true))
                Change(mod, () => library.ResetSettings(mod));
        }

        private async void OnExport(object sender, RoutedEventArgs e)
        {
            var mod = Selected;
            var d = new SaveFileDialog { Filter = "Smile mods|*" + SmilePackage.Extension, FileName = mod.Name + "-" + mod.Info.Manifest.Version + SmilePackage.Extension };
            if (d.ShowDialog(this) != true) return;
            bool done = await Work(() =>
            {
                try { SmilePackage.Create(mod.Folder, d.FileName); }
                catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { throw new SmileException(x.Message, x); }
            });
            if (done) Dialog.Tell(this, "Package created", d.FileName + "\n\nYour personal settings are not included.", Mood.Happy);
        }

        // ---- Importing ----

        private void OnImport(object sender, RoutedEventArgs e)
        {
            var d = new OpenFileDialog { Filter = "Smile mods|*" + SmilePackage.Extension + ";*.zip", Multiselect = true, Title = "Import a mod" };
            if (d.ShowDialog(this) == true) ImportFiles(d.FileNames);
        }

        private async void ImportFiles(string[] files)
        {
            if (game == null) { Dialog.Error(this, "Choose the game first", "Select the Boomerang Fu folder, then import the mod."); return; }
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
                        // Without Smile the mod is there but doesn't start: keep the button to install it in view.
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
            // The other program is blocked until the drag is over: the confirmation window opens afterwards.
            if (files.Length > 0 && !running && !busy) Dispatcher.BeginInvoke(new Action(() => ImportFiles(files)));
        }

        // ---- Reordering by dragging ----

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
            // Rows swap only past the middle, otherwise rows of different heights would flicker back and forth.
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

        // ---- Smile in the game ----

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

        // ---- New versions ----

        /// <returns>True if there is a newer version.</returns>
        private async Task<bool> CheckForUpdates()
        {
            var latest = await Updates.Latest();
            update = latest.IsNewerThan(Version) ? latest : null;
            UpdateBar.Visibility = update == null ? Visibility.Collapsed : Visibility.Visible;
            if (update != null) UpdateText.Text = "Version " + update.Version + " is available.";
            return update != null;
        }

        private async void OnCheck(object sender, RoutedEventArgs e)
        {
            CheckLink.IsEnabled = false;
            try { if (!await CheckForUpdates()) Dialog.Tell(this, "You have the latest version", "SmileModManager " + Version + " is up to date.", Mood.Happy); }
            catch (SmileException x) { Dialog.Error(this, "Can't check for updates", x.Message); }
            finally { CheckLink.IsEnabled = true; }
        }

        private void OnNews(object sender, RoutedEventArgs e) => Process.Start(update.Page);

        private async void OnUpdate(object sender, RoutedEventArgs e)
        {
            string before = UpdateText.Text;
            bool done = await Work(() =>
            {
                byte[] data = Updates.Download(update, p => Dispatcher.BeginInvoke(new Action(() => { if (busy) UpdateText.Text = "Downloading version " + update.Version + ": " + p + "%"; }))).GetAwaiter().GetResult();
                Updates.Replace(Program, data);
                Updates.Restart(Program);
            });
            if (done) Close();
            else UpdateText.Text = before;
        }

        /// <summary>The program is new: the game gets the Smile it contains.</summary>
        private async Task FinishUpdate()
        {
            bool inGame = engine != null && engine.State == EngineState.Outdated;
            if (inGame && !await Work(engine.Update)) { Reload(null); return; }
            showEngine = true;
            Reload(null);
            Dialog.Tell(this, "Updated to version " + Version, inGame ? "The new Smile is in the game too. Your mods and their settings are in place." : "SmileModManager is up to date.", Mood.Happy);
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
            string kept = report.KeptMods == null ? "" : "\n\nYour mods are kept in " + report.KeptMods;
            if (report.IsClean) Dialog.Tell(this, "Boomerang Fu is back to the original", "The game folder contains only the original files." + kept, Mood.Happy);
            else if (report.KeptPlugins.Count > 0) Dialog.Tell(this, "Smile has been removed", "BepInEx stays in the game because these need it: " + string.Join(", ", report.KeptPlugins) + "." + kept, Mood.Happy);
            else Dialog.Tell(this, "Smile has been removed", "The game folder still has files that belong neither to the game nor to Smile: " + string.Join(", ", report.Leftovers) + "." + kept, Mood.Happy);
        }

        private void OnChooseGame(object sender, RoutedEventArgs e)
        {
            var d = new OpenFileDialog { Title = "Choose Boomerang Fu.exe", Filter = "Boomerang Fu|" + GameFolder.Exe, InitialDirectory = game?.Root ?? "" };
            if (d.ShowDialog(this) != true) return;
            string folder = Path.GetDirectoryName(d.FileName);
            if (!GameFolder.IsValid(folder)) { Dialog.Error(this, "This isn't the game folder", "The Boomerang Fu_Data folder is missing next to Boomerang Fu.exe."); return; }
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
            string path = Path.Combine(Path.GetTempPath(), "SmileModManager-licenses.txt");
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("LICENSES.txt"))
            using (var f = File.Create(path)) s.CopyTo(f);
            Process.Start("notepad.exe", "\"" + path + "\"");
        }
    }
}
