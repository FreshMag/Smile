using System.Collections.Generic;
using System.Linq;
using Smile.API;
using UnityEngine;

namespace Smile.UI
{
    /// <summary>The main menu's "Mods" item: the list in load order and a page for each mod.</summary>
    internal static class ModsMenu
    {
        private static ModPage list, details, update;
        private static ModContainer shown;
        /// <summary>One page for each level of submenus, and the menu each one is showing.</summary>
        private static readonly List<ModPage> levels = new List<ModPage>();
        private static readonly List<ConfigMenu> path = new List<ConfigMenu>();

        public static void Install()
        {
            list = ModPage.Create("Smile List", null, BuildList);
            details = ModPage.Create("Smile Details", null, BuildDetails);
            update = ModPage.Create("Smile Update", null, BuildUpdate);
            MenuButtons.AddMain(Texts.Mods, () => { ModManager.Refresh(); list.Open(); Updater.Check(); });
            Updater.Changed += () =>
            {
                if (list.IsOpen) list.Refresh();
                if (update.IsOpen) update.Refresh();
            };
            ModManager.Changed += () =>
            {
                if (list.IsOpen) list.Refresh();
                // A reloaded mod has new settings: open submenus would show the old ones.
                if (path.Count > 0 && path[0].Root != shown.Context?.Config)
                    for (int i = levels.Count - 1; i >= 0; i--) levels[i].Close();
                if (details.IsOpen) details.Refresh();
            };
        }

        private static void BuildList(PageBuilder page)
        {
            var mods = ModManager.All;
            page.Header(Texts.Mods);
            // It is the first item of the page: the mods come after it.
            int first = Updater.HasNews ? 1 : 0;
            if (Updater.HasNews)
                page.Button(Updater.State == UpdateState.Installed ? Texts.UpdateReady(Updater.Latest.Version) : Texts.UpdateAvailable(Updater.Latest.Version), Texts.Open, update.Open);
            if (mods.Count == 0)
            {
                page.Text(Texts.NoMods);
                page.Text(ModManager.ModsFolder);
                return;
            }
            page.Section(Texts.ModCount(ModManager.Active.Count, mods.Count));
            for (int i = 0; i < mods.Count; i++)
            {
                var mod = mods[i];
                page.ModRow((i + 1) + ". " + mod.Manifest.Name, StateName(mod), mod.Enabled, on => ModManager.SetEnabled(mod, on));
                string about = string.IsNullOrEmpty(mod.Manifest.Description) ? Texts.Version(mod.Manifest) : mod.Manifest.Description;
                page.Help(Problem(mod) ?? about);
            }
            page.Text("Smile " + Plugin.Version);
            page.SelectLabelFor(i => i < first ? Texts.Open : Texts.OnOff);
            page.ExtraLabel = Texts.Details;
            page.SetExtra(() =>
            {
                int index = list.SelectedIndex - first;
                if (index < 0 || index >= ModManager.All.Count) return;
                shown = ModManager.All[index];
                details.Open();
            });
        }

        /// <summary>Text for the "on" state: an enabled mod may still not have started.</summary>
        private static string StateName(ModContainer mod)
        {
            switch (mod.Status)
            {
                case ModStatus.Blocked: return Texts.Blocked;
                case ModStatus.Error: return Texts.Error;
                default: return Texts.On;
            }
        }

        private static string Problem(ModContainer mod) =>
            mod.Status == ModStatus.Blocked || mod.Status == ModStatus.Error ? mod.StatusDetail : null;

        private static void BuildUpdate(PageBuilder page)
        {
            page.Header(Texts.UpdateTitle);
            switch (Updater.State)
            {
                case UpdateState.Downloading:
                    page.LiveText(() => Texts.Downloading(Updater.Progress));
                    return;
                case UpdateState.Installed:
                    page.Text(Texts.UpdateDone(Updater.Latest.Version));
                    page.Button(Texts.CloseGame, Texts.Close, Application.Quit);
                    return;
                case UpdateState.Failed:
                    page.Text(Updater.Problem);
                    page.Button(Texts.UpdateTitle, Texts.TryAgain, Updater.Install);
                    return;
            }
            page.Text(Texts.UpdateVersions(Plugin.Version, Updater.Latest.Version));
            page.Button(Texts.UpdateTitle, Texts.Update, Updater.Install, Texts.UpdateHelp);
            if (Updater.Latest.Changes.Count == 0) return;
            page.Section(Texts.WhatsNew);
            // The page only scrolls between buttons: a longer list wouldn't be reachable.
            foreach (var change in Updater.Latest.Changes.Take(6)) page.Text("- " + change);
        }

        private static void BuildDetails(PageBuilder page)
        {
            var mod = shown;
            var mods = ModManager.All;
            page.Header(mod.Manifest.Name);
            page.Text(Texts.Version(mod.Manifest));
            if (!string.IsNullOrEmpty(mod.Manifest.Description)) page.Text(mod.Manifest.Description);
            if (Problem(mod) != null) page.Text(StateName(mod) + ": " + Problem(mod));

            page.Section(Texts.General);
            page.ModRow(Texts.State, StateName(mod), mod.Enabled, on => ModManager.SetEnabled(mod, on));
            int position = mods.ToList().IndexOf(mod);
            page.Choice(Texts.LoadPosition, Enumerable.Range(1, mods.Count).Select(i => Texts.Position(i, mods.Count)).ToArray(), position,
                to => ModManager.Move(mod, to - mods.ToList().IndexOf(mod)), Texts.LoadPositionHelp);

            if (mod.Context == null) { page.Text(Texts.EnableToConfigure); return; }
            var context = mod.Context;
            var config = context.Config;
            var items = config.Shown(context);
            if (items.Count > 0)
            {
                // If the mod already splits its items with its own headings, the generic one isn't needed.
                if (!(items[0] is ConfigSection)) page.Section(Texts.Settings);
                page.Items(config, items, context, menu => OpenMenu(0, menu));
            }
            var keys = context.Keys.All.Where(k => !k.InMenu).ToList();
            if (keys.Count > 0)
            {
                page.Section(Texts.Keys);
                foreach (var bind in keys) page.Key(bind, context);
            }
            if (config.CanReset || keys.Count > 0)
                page.OnRestore(() => { config.ResetAll(); context.Keys.ResetAll(); });
        }

        private static void OpenMenu(int level, ConfigMenu menu)
        {
            if (levels.Count == level)
                levels.Add(ModPage.Create("Smile Submenu" + (level + 1), null, page => BuildMenu(page, level)));
            path.RemoveRange(level, path.Count - level);
            path.Add(menu);
            levels[level].Open();
        }

        private static void BuildMenu(PageBuilder page, int level)
        {
            var menu = path[level];
            var context = menu.Root.Context;
            page.Header(context.Lang[menu.Label]);
            // Where we came from: the titles alone don't tell which mod the page belongs to.
            page.Text(string.Join(" > ", new[] { context.Manifest.Name }.Concat(path.Take(level).Select(m => context.Lang[m.Label]))));
            if (!string.IsNullOrEmpty(menu.Description)) page.Text(context.Lang[menu.Description]);
            page.Items(menu, menu.Shown(context), context, child => OpenMenu(level + 1, child));
            if (menu.CanReset) page.OnRestore(menu.ResetAll);
        }
    }
}
