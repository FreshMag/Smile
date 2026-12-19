using System.Collections.Generic;
using System.Linq;
using Smile.API;

namespace Smile.UI
{
    /// <summary>Voce "Mods" del menu principale: elenco nell'ordine di caricamento e pagina di ogni mod.</summary>
    internal static class ModsMenu
    {
        private static ModPage list, details;
        private static ModContainer shown;
        /// <summary>Una pagina per ogni livello di sotto-menù, e il menu che ognuna sta mostrando.</summary>
        private static readonly List<ModPage> levels = new List<ModPage>();
        private static readonly List<ConfigMenu> path = new List<ConfigMenu>();

        public static void Install()
        {
            list = ModPage.Create("Smile Elenco", null, BuildList);
            details = ModPage.Create("Smile Dettagli", null, BuildDetails);
            MenuButtons.AddMain(Texts.Mods, () => { ModManager.Refresh(); list.Open(); });
            ModManager.Changed += () =>
            {
                if (list.IsOpen) list.Refresh();
                // Una mod ricaricata ha impostazioni nuove: i sotto-menù aperti mostrerebbero quelle vecchie.
                if (path.Count > 0 && path[0].Root != shown.Context?.Config)
                    for (int i = levels.Count - 1; i >= 0; i--) levels[i].Close();
                if (details.IsOpen) details.Refresh();
            };
        }

        private static void BuildList(PageBuilder page)
        {
            var mods = ModManager.All;
            page.Header(Texts.Mods);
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
            page.SelectLabel = Texts.OnOff;
            page.ExtraLabel = Texts.Details;
            page.SetExtra(() =>
            {
                int index = list.SelectedIndex;
                if (index < 0 || index >= ModManager.All.Count) return;
                shown = ModManager.All[index];
                details.Open();
            });
        }

        /// <summary>Scritta per lo stato "acceso": una mod abilitata può comunque non essere partita.</summary>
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
                // Se la mod ha già diviso le voci con i suoi titoli, quello generico è di troppo.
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
                levels.Add(ModPage.Create("Smile Sotto-menu " + (level + 1), null, page => BuildMenu(page, level)));
            path.RemoveRange(level, path.Count - level);
            path.Add(menu);
            levels[level].Open();
        }

        private static void BuildMenu(PageBuilder page, int level)
        {
            var menu = path[level];
            var context = menu.Root.Context;
            page.Header(context.Lang[menu.Label]);
            // Da dove si arriva: i titoli da soli non dicono di quale mod è la pagina.
            page.Text(string.Join(" > ", new[] { context.Manifest.Name }.Concat(path.Take(level).Select(m => context.Lang[m.Label]))));
            if (!string.IsNullOrEmpty(menu.Description)) page.Text(context.Lang[menu.Description]);
            page.Items(menu, menu.Shown(context), context, child => OpenMenu(level + 1, child));
            if (menu.CanReset) page.OnRestore(menu.ResetAll);
        }
    }
}
