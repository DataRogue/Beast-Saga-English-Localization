using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BeastSagaEN
{
    /// <summary>
    /// logs/untranslated.tsv: each Chinese text that reached the screen without a
    /// translation, once, with where it was seen. This is the list that says
    /// what the text layer still misses. logs/seen.tsv (off by default) lists
    /// everything shown, for mapping screens to layout rules.
    /// </summary>
    internal static class SeenLog
    {
        static readonly HashSet<string> Missing = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<string> Seen = new HashSet<string>(StringComparer.Ordinal);
        static StreamWriter _missing, _seen;

        public static void Open(string dir)
        {
            if (Plugin.LogUntranslated.Value)
            {
                _missing = new StreamWriter(Path.Combine(dir, "untranslated.tsv"), false, new UTF8Encoding(false)) { AutoFlush = true };
                _missing.WriteLine("where\tpath\ttext");
            }
            if (Plugin.LogSeen.Value)
            {
                _seen = new StreamWriter(Path.Combine(dir, "seen.tsv"), false, new UTF8Encoding(false)) { AutoFlush = true };
                _seen.WriteLine("where\tpath\tshown\tsource");
            }
        }

        static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\r", "").Replace("\n", "\\n");

        public static void Untranslated(string where, string text, Func<string> path)
        {
            if (_missing == null || !Missing.Add(text)) return;
            string p = "";
            try { if (path != null) p = path(); } catch { }
            _missing.WriteLine(where + "\t" + p + "\t" + Esc(text));
        }

        public static void Shown(string where, string shown, string source, Func<string> path)
        {
            if (_seen == null) return;
            string p = "";
            try { if (path != null) p = path(); } catch { }
            if (!Seen.Add(p + "\u0001" + shown)) return;
            _seen.WriteLine(where + "\t" + p + "\t" + Esc(shown) + "\t" + (source == null ? "" : Esc(source)));
        }
    }
}
