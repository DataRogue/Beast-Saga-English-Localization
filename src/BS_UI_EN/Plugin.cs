using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace BeastSagaEN
{
    /// <summary>
    /// Beast Saga English UI and text layer. Same shape as LOM_UI_EN: text comes
    /// from files beside the DLL, every feature checks the game before it hooks
    /// and switches itself off with a line in compat_report.txt if the game
    /// no longer matches.
    /// </summary>
    [BepInPlugin(Id, "Beast Saga English", Version)]
    public class Plugin : BasePlugin
    {
        public const string Id = "bs.ui.en";
        public const string Version = "0.1.14";

        internal static ManualLogSource L;
        internal static string Dir;          // BepInEx/plugins/BS_UI_EN
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<bool> LogUntranslated;
        internal static ConfigEntry<bool> LogSeen;
        internal static ConfigEntry<bool> LogOverflow;
        internal static ConfigEntry<bool> LogPerf;
        internal static ConfigEntry<string> FontFile;
        internal static ConfigEntry<bool> SimplifiedSource;
        internal static ConfigEntry<bool> DevCommandsOn;

        public override void Load()
        {
            L = Log;
            Dir = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
            Enabled = Config.Bind("General", "Enabled", true, "Master switch for the English text layer.");
            SimplifiedSource = Config.Bind("General", "SimplifiedSource", true,
                "Keep the game on Simplified Chinese underneath, whatever its language setting says. The English text is matched on Simplified source text.");
            LogUntranslated = Config.Bind("Logs", "LogUntranslated", true,
                "Write every Chinese text that reaches the screen without a translation to logs/untranslated.tsv.");
            LogSeen = Config.Bind("Logs", "LogSeen", false,
                "Also write every text the UI shows (translated or not) with its UI path to logs/seen.tsv. For mapping screens.");

            LogPerf = Config.Bind("Logs", "LogPerf", false,
                "Write to logs/perf.tsv every frame in which the mod took over 4 ms or the game over 50 ms, and once a minute what each part of the mod costs. For finding stutters.");

            LogOverflow = Config.Bind("Logs", "LogOverflow", false,
                "Write every text that does not fit its place (cut, drawn small, out of its button, over its neighbour) to logs/overflow.tsv. For checking the mod: works only while Dev.Commands is on.");

            FontFile = Config.Bind("Font", "File", "Alegreya-Regular.bundle",
                "Latin font bundle in the plugin's fonts folder, used for text without Chinese characters. Empty = keep the game's font.");

            DevCommandsOn = Config.Bind("Dev", "Commands", false,
                "For checking the mod, not for play: read one command from dev_command.txt in the plugin folder (start a story battle, run a line of story script).");

            Menu.Bind(Config);

            if (!Enabled.Value) { L.LogInfo("Disabled in config."); return; }

            try
            {
                Directory.CreateDirectory(Path.Combine(Dir, "logs"));
                Compat.Begin(Path.Combine(Dir, "compat_report.txt"));
                Compat.Try("text-tables", () => TextStore.Load(Path.Combine(Dir, "text")));
                try { SeenLog.Open(Path.Combine(Dir, "logs")); }
                catch (Exception e) { L.LogWarning("Logs could not open: " + e.Message); }
                var harmony = new Harmony(Id);
                Hooks.Install(harmony);
                if (Menu.EnglishPictures.Value) Compat.Try("art", () => ArtSwap.Begin(this, Path.Combine(Dir, "art")));
                else Compat.Note("art: switched off in the mod menu (English signs and pictures)");
                Compat.Try("size-match", () => SizeMatch.Begin(this));
                Compat.Try("word-wrap", () => Rewrap.Begin(this));
                Compat.Try("talk-scroll", () => TalkScroll.Begin(this));
                Compat.Try("film-subtitles", () => FilmSubs.Begin(this));
                Compat.Try("detail-panel", () => DetailPanel.Begin(this));
                Compat.Child("element-rows", "detail-panel");
                Compat.Try("layout-later", () => Layout.Begin(this));
                // the arrangements of single panels ride on the layout rules and fail one by one
                foreach (var a in new[] { "arrange-kungfu-rows", "arrange-companion", "arrange-attack-list", "arrange-filter-drop" }) Compat.Child(a, "layout-rules");
                Compat.Try("badge-tips", () => Tip.Begin(this));
                Compat.Try("badge-icons", () => Badge.Begin(this, Path.Combine(Dir, "art", "badges")));
                Compat.Try("entrance-arrows", () => Doors.Begin(this));
                Compat.Try("shop-tools", () => Shop.Begin(this, harmony));
                Compat.Try("travel-markers", () => Relay.Begin(this, harmony));
                Compat.Try("crush-button", () => Crush.Begin(this, Path.Combine(Dir, "art", "hud")));
                Compat.Try("life-skill-notice", () => LifeLevel.Begin(this, harmony));
                Compat.Try("mod-menu", () => Menu.Begin(this));
                Compat.Try("version-line", () => Corner.Begin(this));
                Compat.Note("files: " + Fingerprint());
                Compat.Try("perf", () => AddComponent<PerfTick>());
                Compat.End();
                if (DevCommandsOn.Value)
                {
                    try { DevCommands.Begin(this); }
                    catch (Exception e) { L.LogWarning("Dev commands could not start: " + e.Message); }
                }
                L.LogInfo($"Beast Saga English {Version}: {TextStore.Count} strings, {TextStore.KeyCount} UI keys, {TextStore.PatternCount} patterns, {TextStore.NumCount} rows with number slots, {Layout.Count} layout rules, {ArtSwap.Count} pictures, features on: {Compat.OnList}");
            }
            catch (Exception e)
            {
                L.LogError("Startup failed, the game continues in Chinese: " + e);
            }
        }

        /// <summary>
        /// One value for "which files ran": a SHA-256 over the name and SHA-256 of the DLL, layout.json,
        /// every text file, every picture and the font bundle in use, sorted by name. tools/release.py computes the same
        /// value from the files it is about to package and refuses when the two differ.
        /// </summary>
        static string Fingerprint()
        {
            try
            {
                var names = new List<string> { "BS_UI_EN.dll", "layout.json" };
                foreach (var f in Directory.GetFiles(Path.Combine(Dir, "text"), "*.tsv")) names.Add("text/" + Path.GetFileName(f));
                if (!string.IsNullOrEmpty(FontFile.Value)) names.Add("fonts/" + FontFile.Value);
                var art = Path.Combine(Dir, "art");
                if (Directory.Exists(art))
                    foreach (var f in Directory.GetFiles(art, "*.png", SearchOption.AllDirectories))
                        names.Add("art/" + Path.GetRelativePath(art, f).Replace('\\', '/'));
                names.Sort(StringComparer.Ordinal);
                var lines = new StringBuilder();
                using (var sha = SHA256.Create())
                {
                    foreach (var n in names)
                    {
                        var path = Path.Combine(Dir, n.Replace('/', Path.DirectorySeparatorChar));
                        if (!File.Exists(path)) continue;
                        lines.Append(n).Append(':').Append(Convert.ToHexString(sha.ComputeHash(File.ReadAllBytes(path))).ToLowerInvariant()).Append('\n');
                    }
                    return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(lines.ToString()))).ToLowerInvariant();
                }
            }
            catch (Exception e) { return "unreadable (" + e.GetType().Name + ")"; }
        }
    }
}
