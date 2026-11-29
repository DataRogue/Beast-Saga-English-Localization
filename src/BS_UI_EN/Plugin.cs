using System;
using System.IO;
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
        public const string Version = "0.1.0";

        internal static ManualLogSource L;
        internal static string Dir;          // BepInEx/plugins/BS_UI_EN
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<bool> LogUntranslated;
        internal static ConfigEntry<bool> LogSeen;
        internal static ConfigEntry<string> FontFile;
        internal static ConfigEntry<bool> SimplifiedSource;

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

            FontFile = Config.Bind("Font", "File", "Alegreya-Regular.bundle",
                "Latin font bundle in the plugin's fonts folder, used for text without Chinese characters. Empty = keep the game's font.");

            if (!Enabled.Value) { L.LogInfo("Disabled in config."); return; }

            try
            {
                Directory.CreateDirectory(Path.Combine(Dir, "logs"));
                Compat.Begin(Path.Combine(Dir, "compat_report.txt"));
                TextStore.Load(Path.Combine(Dir, "text"));
                SeenLog.Open(Path.Combine(Dir, "logs"));
                Hooks.Install(new Harmony(Id));
                Compat.End();
                L.LogInfo($"Beast Saga English {Version}: {TextStore.Count} strings, {TextStore.KeyCount} UI keys, {TextStore.PatternCount} patterns, {Layout.Count} layout rules, features on: {Compat.OnList}");
            }
            catch (Exception e)
            {
                L.LogError("Startup failed, the game continues in Chinese: " + e);
            }
        }
    }
}
