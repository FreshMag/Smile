using System;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace SmileModManager.UI
{
    /// <summary>The Markdown a description needs: headings, lists, bold, italic, code and links.</summary>
    internal static class Markdown
    {
        private static readonly Regex Marks = new Regex(@"\*\*(?<b>.+?)\*\*|\*(?<i>[^*]+)\*|`(?<c>[^`]+)`|\[(?<t>[^\]]+)\]\((?<u>[^)\s]+)\)");

        public static void Fill(Panel panel, string text)
        {
            panel.Children.Clear();
            string paragraph = "";
            bool code = false;
            void Flush() { if (paragraph != "") Add(panel, paragraph, "Body", new Thickness(0, 0, 0, 12)); paragraph = ""; }

            foreach (var raw in text.Replace("\r", "").Split('\n'))
            {
                if (raw.TrimStart().StartsWith("```")) { Flush(); code = !code; continue; }
                string line = raw.Trim();
                if (code)
                {
                    var block = Add(panel, "", "Body", new Thickness(12, 0, 0, 0));
                    block.Text = raw;
                    block.FontFamily = new FontFamily("Consolas");
                }
                else if (line == "") Flush();
                else if (line.StartsWith("#"))
                {
                    Flush();
                    Add(panel, line.TrimStart('#').Trim(), "H2", new Thickness(0, 10, 0, 6));
                }
                else if (Regex.IsMatch(line, @"^([-*+]|\d+\.)\s"))
                {
                    Flush();
                    int space = line.IndexOf(' ');
                    string mark = char.IsDigit(line[0]) ? line.Substring(0, space) : "•";
                    Add(panel, mark + "  " + line.Substring(space).Trim(), "Body", new Thickness(8, 0, 0, 4));
                }
                else paragraph += (paragraph == "" ? "" : " ") + line;
            }
            Flush();
        }

        private static TextBlock Add(Panel panel, string text, string style, Thickness margin)
        {
            var block = new TextBlock { Margin = margin };
            block.SetResourceReference(FrameworkElement.StyleProperty, style);
            int at = 0;
            foreach (Match m in Marks.Matches(text))
            {
                if (m.Index > at) block.Inlines.Add(text.Substring(at, m.Index - at));
                if (m.Groups["b"].Success) block.Inlines.Add(new Bold(new Run(m.Groups["b"].Value)));
                else if (m.Groups["i"].Success) block.Inlines.Add(new Italic(new Run(m.Groups["i"].Value)));
                else if (m.Groups["c"].Success) block.Inlines.Add(new Run(m.Groups["c"].Value) { FontFamily = new FontFamily("Consolas") });
                else block.Inlines.Add(Link(m.Groups["t"].Value, m.Groups["u"].Value) ?? (Inline)new Run(m.Groups["t"].Value));
                at = m.Index + m.Length;
            }
            if (at < text.Length) block.Inlines.Add(text.Substring(at));
            panel.Children.Add(block);
            return block;
        }

        /// <summary>Web pages only: a mod's link must not be able to start programs. Null if it isn't one.</summary>
        public static Hyperlink Link(string text, string address)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || (uri.Scheme != "https" && uri.Scheme != "http")) return null;
            var link = new Hyperlink(new Run(text)) { ToolTip = uri.AbsoluteUri };
            link.SetResourceReference(TextElement.ForegroundProperty, "Seaweed");
            link.Click += (_, __) => Process.Start(uri.AbsoluteUri);
            return link;
        }
    }
}
