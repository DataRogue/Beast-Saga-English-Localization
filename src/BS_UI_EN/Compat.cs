using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BeastSagaEN
{
    /// <summary>
    /// Each feature installs inside Compat.Try. If the game changed and a type or
    /// method is gone, only that feature is skipped and the report says why.
    /// </summary>
    internal static class Compat
    {
        static readonly List<string> On = new List<string>();
        static readonly StringBuilder Report = new StringBuilder();
        static string _path;

        public static string OnList => string.Join(", ", On);
        public static bool IsOn(string feature) => On.Contains(feature);

        public static void Begin(string path)
        {
            _path = path;
            Report.AppendLine($"Beast Saga English {Plugin.Version} compat report, {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            Report.AppendLine($"Unity {UnityEngine.Application.unityVersion}, game {UnityEngine.Application.version}");
        }

        public static void Try(string feature, Action install)
        {
            try
            {
                install();
                On.Add(feature);
                Report.AppendLine($"ON   {feature}");
            }
            catch (Exception e)
            {
                var root = e.InnerException ?? e;
                Report.AppendLine($"OFF  {feature}: {root.GetType().Name}: {root.Message}");
                Plugin.L.LogWarning($"Feature '{feature}' is off: {root.GetType().Name}: {root.Message}");
            }
        }

        public static void Note(string line) => Report.AppendLine("     " + line);

        public static void End()
        {
            try { File.WriteAllText(_path, Report.ToString(), new UTF8Encoding(false)); }
            catch (Exception e) { Plugin.L.LogWarning("Could not write compat report: " + e.Message); }
        }
    }
}
