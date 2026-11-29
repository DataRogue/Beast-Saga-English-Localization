using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml.Linq;

namespace BeastSagaEN
{
    /// <summary>
    /// Translations loaded from text/*.tsv beside the DLL.
    ///   strings*.tsv : Chinese source TAB English      (matched on the exact source text)
    ///   ui_keys*.tsv : FairyGUI string key TAB English (matched on the game's own UI key)
    /// In both files \n, \t and \\ are escapes, lines starting with # are comments.
    /// </summary>
    internal static class TextStore
    {
        static readonly Dictionary<string, string> BySource = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly Dictionary<string, string> ByKey = new Dictionary<string, string>(StringComparer.Ordinal);

        public static int Count => BySource.Count;
        public static int KeyCount => ByKey.Count;

        public static void Load(string dir)
        {
            if (!Directory.Exists(dir)) { Plugin.L.LogWarning("No text folder at " + dir); return; }
            foreach (var f in Directory.GetFiles(dir, "*.tsv"))
            {
                var name = Path.GetFileName(f);
                var target = name.StartsWith("ui_keys", StringComparison.OrdinalIgnoreCase) ? ByKey : BySource;
                int n = 0;
                foreach (var raw in File.ReadLines(f, Encoding.UTF8))
                {
                    if (raw.Length == 0 || raw[0] == '#') continue;
                    int tab = raw.IndexOf('\t');
                    if (tab <= 0) continue;
                    var k = Unescape(raw.Substring(0, tab));
                    var v = Unescape(raw.Substring(tab + 1));
                    if (v.Length == 0) continue;
                    target[k] = v;
                    n++;
                }
                Plugin.L.LogInfo($"text/{name}: {n} rows");
            }
        }

        static string Unescape(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char d = s[++i];
                    sb.Append(d == 'n' ? '\n' : d == 't' ? '\t' : d == 'r' ? '\r' : d);
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>True if the text holds at least one Chinese character.</summary>
        public static bool HasHan(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if ((c >= 0x4E00 && c <= 0x9FFF) || (c >= 0x3400 && c <= 0x4DBF)) return true;
            }
            return false;
        }

        /// <summary>Exact match first, then a match that ignores outer whitespace and keeps it.</summary>
        public static bool TryTranslate(string src, out string en)
        {
            en = null;
            if (string.IsNullOrEmpty(src)) return false;
            if (BySource.TryGetValue(src, out en)) return true;
            int a = 0, b = src.Length;
            while (a < b && char.IsWhiteSpace(src[a])) a++;
            while (b > a && char.IsWhiteSpace(src[b - 1])) b--;
            if (a == 0 && b == src.Length) return false;
            if (BySource.TryGetValue(src.Substring(a, b - a), out var core))
            {
                en = src.Substring(0, a) + core + src.Substring(b);
                return true;
            }
            return false;
        }

        /// <summary>
        /// The game hands FairyGUI a strings file (languageCH / languageCHT). Swap in
        /// English for every key or source text we have and leave the rest alone.
        /// </summary>
        public static string RewriteUiXml(string xml, out int byKey, out int bySource, out int left)
        {
            byKey = bySource = left = 0;
            var doc = XDocument.Parse(xml, LoadOptions.PreserveWhitespace);
            foreach (var e in doc.Root.Elements("string"))
            {
                var key = (string)e.Attribute("name");
                var val = e.Value;
                if (key != null && ByKey.TryGetValue(key, out var en)) { e.Value = en; byKey++; }
                else if (TryTranslate(val, out en)) { e.Value = en; bySource++; }
                else if (HasHan(val)) left++;
            }
            return "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" + doc.Root.ToString(SaveOptions.DisableFormatting);
        }
    }
}
