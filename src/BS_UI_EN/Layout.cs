using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using FairyGUI;

namespace BeastSagaEN
{
    /// <summary>
    /// Layout rules as data, one per text box, matched on the end of its UI path
    /// (the same path the logs print). Every value is absolute, so applying a rule
    /// twice changes nothing. layout.json:
    ///   { "rules": [ { "path": "&lt;Options/LanguagePanel&gt; > n6", "x": -70, "note": "why" } ] }
    /// Fields: x, y, width, height, fontSize, autoSize (None|Both|Height|Shrink|Ellipsis),
    /// singleLine, align (left|center|right).
    /// A rule can also change the wording in its box: "text" replaces what would be shown, and with
    /// "whenText" only when that is exactly the text on its way in (one Chinese word, two English ones).
    /// </summary>
    internal static class Layout
    {
        public sealed class Rule
        {
            public string path { get; set; }
            public float? x { get; set; }
            public float? y { get; set; }
            public float? width { get; set; }
            public float? height { get; set; }
            public int? fontSize { get; set; }
            public string autoSize { get; set; }
            public bool? singleLine { get; set; }
            public string align { get; set; }
            public string whenText { get; set; }
            public string text { get; set; }
            public string note { get; set; }
        }

        sealed class RuleFile { public List<Rule> rules { get; set; } }

        // rules by the name of the text box itself, the cheap first test
        static readonly Dictionary<string, List<Rule>> ByName = new Dictionary<string, List<Rule>>(StringComparer.Ordinal);
        public static int Count { get; private set; }
        static int Rewordings;

        public static void Load(string file)
        {
            if (!File.Exists(file)) throw new FileNotFoundException("no layout.json", file);
            var opts = new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            var parsed = JsonSerializer.Deserialize<RuleFile>(File.ReadAllText(file), opts);
            if (parsed == null || parsed.rules == null) return;
            foreach (var r in parsed.rules)
            {
                if (string.IsNullOrWhiteSpace(r.path)) continue;
                int cut = r.path.LastIndexOf(" > ", StringComparison.Ordinal);
                var last = cut < 0 ? r.path : r.path.Substring(cut + 3);
                int lt = last.IndexOf('<');
                var name = lt < 0 ? last : last.Substring(0, lt);
                if (!ByName.TryGetValue(name, out var list)) ByName[name] = list = new List<Rule>();
                list.Add(r);
                Count++;
                if (r.text != null) Rewordings++;
            }
            Compat.Note($"layout rules: {Count}");
        }

        public static void Apply(GTextField box)
        {
            if (Count == 0) return;
            var name = box.name ?? "";
            if (!ByName.TryGetValue(name, out var list)) return;
            var path = Hooks.PathOf(box);
            foreach (var r in list)
            {
                if (!path.EndsWith(r.path, StringComparison.Ordinal)) continue;
                ApplyRule(box, r);
                if (r.text == null) return;     // a rule that changes the wording may sit beside a layout rule
            }
        }

        /// <summary>The wording a rule wants in this box instead of <paramref name="shown"/>, if any.</summary>
        public static bool Reword(GTextField box, string shown, out string other)
        {
            other = null;
            if (Rewordings == 0) return false;
            if (!ByName.TryGetValue(box.name ?? "", out var list)) return false;
            string path = null;
            foreach (var r in list)
            {
                if (r.text == null || (r.whenText != null && !string.Equals(r.whenText, shown, StringComparison.Ordinal))) continue;
                if (path == null) path = Hooks.PathOf(box);
                if (!path.EndsWith(r.path, StringComparison.Ordinal)) continue;
                other = r.text;
                return true;
            }
            return false;
        }

        static void ApplyRule(GTextField box, Rule r)
        {
            if (r.autoSize != null && Enum.TryParse<AutoSizeType>(r.autoSize, true, out var a) && box.autoSize != a) box.autoSize = a;
            if (r.singleLine.HasValue && box.singleLine != r.singleLine.Value) box.singleLine = r.singleLine.Value;
            if (r.fontSize.HasValue || r.align != null)
            {
                var fmt = box.textFormat;
                bool dirty = false;
                if (r.fontSize.HasValue)
                {
                    int want = SizeMatch.Allowed(box, r.fontSize.Value);     // like boxes share one size, see SizeMatch
                    if (fmt.size != want) { fmt.size = want; dirty = true; }
                }
                if (r.align != null && Enum.TryParse<AlignType>(r.align, true, out var al) && fmt.align != al) { fmt.align = al; dirty = true; }
                if (dirty) box.textFormat = fmt;
            }
            if (r.width.HasValue || r.height.HasValue)
            {
                float w = r.width ?? box.width, h = r.height ?? box.height;
                if (Math.Abs(w - box.width) > 0.5f || Math.Abs(h - box.height) > 0.5f) box.SetSize(w, h);
            }
            if (r.x.HasValue || r.y.HasValue)
            {
                float x = r.x ?? box.x, y = r.y ?? box.y;
                if (Math.Abs(x - box.x) > 0.5f || Math.Abs(y - box.y) > 0.5f) box.SetXY(x, y);
            }
        }
    }
}
