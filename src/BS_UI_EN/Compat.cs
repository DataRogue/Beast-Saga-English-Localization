using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BeastSagaEN
{
    /// <summary>
    /// One record per feature of the mod, so that a game update that breaks one part switches off that part only.
    ///   install  every feature installs inside Compat.Try. If a type or method it needs is gone, only that feature
    ///            is skipped (state Off) and the report says why.
    ///   run      every hook and every per-frame step of a feature reports what it throws with Compat.Fail. The first
    ///            error is logged with its stack; at <see cref="Limit"/> errors within <see cref="Window"/> seconds the
    ///            feature is Broken: its hooks and steps return at once from then on (the game goes on as if the
    ///            feature were not there), the log says so, and compat_report.txt is written again.
    ///   show     the mod menu marks the row of a feature that is Off or Broken, its last lines list every other part
    ///            that is not working, and the version line in the corner of the screen says how many parts are down.
    /// </summary>
    internal sealed class Feature
    {
        public readonly string Name;
        public bool Installed;           // its install ran without an error
        public bool Broken;              // switched off at run time after repeated errors
        public bool Tried;               // Compat.Try ran for it (a feature never tried is not reported)
        public string Why = "";          // the reason it is Off or Broken (type and message of the exception)
        public int Errors;               // every error reported at run time, also those below the limit
        internal readonly Queue<float> Recent = new Queue<float>();

        public Feature(string name) { Name = name; }

        /// <summary>Installed and not broken: hooks and steps check this before doing anything.</summary>
        public bool Ok => Installed && !Broken;
        public bool Down => Tried && !Ok;
    }

    internal static class Compat
    {
        public const int Limit = 5;          // errors ...
        public const float Window = 120f;    // ... within this many seconds switch a feature off

        static readonly Dictionary<string, Feature> All = new Dictionary<string, Feature>();
        static readonly List<Feature> Order = new List<Feature>();
        static readonly StringBuilder Report = new StringBuilder();
        static readonly StringBuilder Later = new StringBuilder();
        static string _path;

        /// <summary>Goes up by one whenever a feature changes state, so the menu and the corner line redraw only then.</summary>
        public static int Changes { get; private set; }

        /// <summary>The features in the order they were installed.</summary>
        public static IReadOnlyList<Feature> Features => Order;

        /// <summary>The record of a feature (made on first use, so a hook can hold it in a static field before install).</summary>
        public static Feature Get(string name)
        {
            if (!All.TryGetValue(name, out var f))
            {
                f = new Feature(name);
                All[name] = f;
                Order.Add(f);
            }
            return f;
        }

        public static string OnList
        {
            get
            {
                var on = new List<string>();
                foreach (var f in Order) if (f.Ok) on.Add(f.Name);
                return string.Join(", ", on);
            }
        }

        public static bool IsOn(string feature) => All.TryGetValue(feature, out var f) && f.Ok;

        /// <summary>How many features were tried at start (the parts the menu counts).</summary>
        public static int TriedCount
        {
            get { int n = 0; foreach (var f in Order) if (f.Tried) n++; return n; }
        }

        /// <summary>The features that were tried and do not work now (Off at install or Broken since).</summary>
        public static List<Feature> DownList()
        {
            var l = new List<Feature>();
            foreach (var f in Order) if (f.Down) l.Add(f);
            return l;
        }

        public static void Begin(string path)
        {
            _path = path;
            Report.AppendLine($"Beast Saga English {Plugin.Version} compat report, {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            try { Report.AppendLine($"Unity {UnityEngine.Application.unityVersion}, game {UnityEngine.Application.version}"); }
            catch (Exception) { Report.AppendLine("Unity and game version unreadable"); }
        }

        public static void Try(string feature, Action install)
        {
            var f = Get(feature);
            f.Tried = true;
            try
            {
                install();
                f.Installed = true;
                Report.AppendLine($"ON   {feature}");
            }
            catch (Exception e)
            {
                var root = e.InnerException ?? e;
                f.Installed = false;
                f.Why = root.GetType().Name + ": " + root.Message;
                Report.AppendLine($"OFF  {feature}: {f.Why}");
                Plugin.L.LogWarning($"Feature '{feature}' is off: {f.Why}");
            }
            Changes++;
        }

        /// <summary>A feature that is not installed through Try (it rides on another one) but should still be
        /// reported and switched off on its own: it counts as installed when its parent is.</summary>
        public static void Child(string feature, string parent)
        {
            var f = Get(feature);
            var p = Get(parent);
            f.Tried = true;
            f.Installed = p.Installed;
            if (!p.Installed) f.Why = "needs " + parent + ", which is off";
            Report.AppendLine((f.Installed ? "ON   " : "OFF  ") + feature + (f.Installed ? "" : ": " + f.Why));
            Changes++;
        }

        public static void Note(string line) => Report.AppendLine("     " + line);

        /// <summary>An error at run time. Logged once per kind with its stack; repeated errors switch the feature off.</summary>
        public static void Fail(string feature, Exception e) => Fail(Get(feature), e);

        public static void Fail(Feature f, Exception e)
        {
            if (f == null) return;
            try
            {
                var root = e?.InnerException ?? e;
                string what = root == null ? "unknown error" : root.GetType().Name + ": " + root.Message;
                f.Errors++;
                if (f.Errors == 1) Plugin.L.LogWarning($"Feature '{f.Name}' error: {what}\n{root?.StackTrace}");
                if (f.Broken) return;
                float now = Now();
                f.Recent.Enqueue(now);
                while (f.Recent.Count > 0 && now - f.Recent.Peek() > Window) f.Recent.Dequeue();
                if (f.Recent.Count >= Limit) Break(f, what);
            }
            catch (Exception) { }
        }

        /// <summary>Switch a feature off at once (a step that cannot be tried again safely, like half a page built).</summary>
        public static void Break(string feature, Exception e)
        {
            var root = e?.InnerException ?? e;
            var f = Get(feature);
            f.Errors++;
            Break(f, root == null ? "unknown error" : root.GetType().Name + ": " + root.Message);
        }

        static void Break(Feature f, string why)
        {
            if (f.Broken) return;
            f.Broken = true;
            f.Why = why;
            Changes++;
            Plugin.L.LogError($"Feature '{f.Name}' is switched off after {f.Errors} errors (the game may have been updated): {why}. The rest of the mod goes on.");
            Later.AppendLine($"BROKEN {f.Name} at {DateTime.Now:HH:mm:ss} after {f.Errors} errors: {why}");
            Write();
        }

        static float Now()
        {
            try { return UnityEngine.Time.realtimeSinceStartup; }
            catch (Exception) { return (float)(Environment.TickCount & int.MaxValue) / 1000f; }
        }

        public static void End() => Write();

        static void Write()
        {
            if (_path == null) return;
            try
            {
                var all = new StringBuilder(Report.ToString());
                if (Later.Length > 0) { all.AppendLine("While the game ran:"); all.Append(Later); }
                File.WriteAllText(_path, all.ToString(), new UTF8Encoding(false));
            }
            catch (Exception e) { Plugin.L.LogWarning("Could not write compat report: " + e.Message); }
        }

        /// <summary>Plain-English names for the parts, for the menu and the corner line.</summary>
        public static string Label(string name)
        {
            switch (name)
            {
                case "text-tables": return "Text tables";
                case "ui-strings-file": return "Menu strings file";
                case "story-text": return "Story text";
                case "data-text": return "Names and descriptions";
                case "code-text": return "Numbers and hours";
                case "simplified-source": return "Language setting";
                case "ui-text": return "Screen text";
                case "ui-prompt": return "Search box hints";
                case "search-english": return "English search";
                case "ugui-text": return "Talk box text";
                case "tmp-text": return "TextMeshPro text";
                case "latin-font": return "English font";
                case "layout-rules": return "Layout rules";
                case "size-hold": return "Fixed text sizes";
                case "art": return "English signs and pictures";
                case "size-match": return "One size per group";
                case "word-wrap": return "Word wrap";
                case "talk-scroll": return "Talk box scrolling";
                case "film-subtitles": return "Film subtitles";
                case "detail-panel": return "Detail panels";
                case "layout-later": return "Late layout";
                case "badge-tips": return "Badge names on hover";
                case "badge-icons": return "Badge icons";
                case "element-rows": return "Element rows of arts";
                case "arrange-kungfu-rows": return "Martial arts slot rows";
                case "arrange-companion": return "Companion page";
                case "arrange-attack-list": return "Attack list";
                case "arrange-filter-drop": return "Filter lists";
                case "entrance-arrows": return "Entrance arrows";
                case "shop-tools": return "Shop filter and Buy All";
                case "travel-markers": return "Travel markers";
                case "crush-button": return "Crushing Victory button";
                case "life-skill-notice": return "Life skill notice";
                case "mod-menu": return "Mod menu";
                case "version-line": return "Version line";
                case "perf": return "Performance log";
                default: return name;
            }
        }
    }
}
