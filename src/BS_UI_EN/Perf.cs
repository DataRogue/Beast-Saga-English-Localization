using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;

namespace BeastSagaEN
{
    /// <summary>
    /// How much of each frame the mod takes, part by part. Every tick and every text hook adds its time to its
    /// slot; once a frame the slots are summed. With [Logs] LogPerf on, logs/perf.tsv gets a line for every frame
    /// in which the mod took more than 4 ms, every frame the game took over 50 ms (with the mod's share), and
    /// once a minute the average per part and the size of the mod's own lists, so growth over a long session shows.
    /// </summary>
    internal static class Perf
    {
        public const int SizeMatch = 0, Rewrap = 1, Layout = 2, Overflow = 3, Talk = 4, Art = 5, Film = 6, Detail = 7, Tip = 8, Badge = 9,
            Menu = 10, Dev = 11, UiText = 12, UiVar = 13, DataText = 14, StoryText = 15, Ugui = 16, Format = 17, Extra = 18, N = 19;
        static readonly string[] Names = { "sizematch", "rewrap", "layout", "overflow", "talk", "art", "film", "detail", "tip", "badge",
            "menu", "dev", "ui-text", "ui-var", "data-text", "story-text", "ugui", "format", "extra" };
        static readonly long[] Frame = new long[N], Minute = new long[N], MinuteMax = new long[N], Max = new long[N];
        static readonly double Ms = 1000.0 / Stopwatch.Frequency;
        static int _frames, _slow, _spikes;
        static float _minuteAt = -1f, _worstDt;
        static StreamWriter _w;
        static int _lines;
        internal static string LastMinute = "";

        public static long Start() => Stopwatch.GetTimestamp();
        public static void Stop(int slot, long t0) => Frame[slot] += Stopwatch.GetTimestamp() - t0;

        /// <summary>Once a frame, from PerfTick: close the frame that just ended.</summary>
        internal static void Close()
        {
            long sum = 0;
            for (int i = 0; i < N; i++) sum += Frame[i];
            float dt = Time.unscaledDeltaTime * 1000f;
            double mod = sum * Ms;
            _frames++;
            if (dt > _worstDt) _worstDt = dt;
            bool log = Plugin.LogPerf != null && Plugin.LogPerf.Value;
            if (mod > 4.0) _spikes++;
            if (dt > 50f) _slow++;
            if (log && (mod > 4.0 || dt > 50f)) Line((mod > 4.0 ? "MOD" : "GAME") + "\t" + dt.ToString("0.0") + "\t" + mod.ToString("0.00") + "\t" + Top(Frame, 4));
            for (int i = 0; i < N; i++)
            {
                Minute[i] += Frame[i];
                if (Frame[i] > MinuteMax[i]) MinuteMax[i] = Frame[i];
                if (Frame[i] > Max[i]) Max[i] = Frame[i];
                Frame[i] = 0;
            }
            float now = Time.realtimeSinceStartup;
            if (_minuteAt < 0f) _minuteAt = now + 60f;
            if (now < _minuteAt) return;
            _minuteAt = now + 60f;
            var sb = new StringBuilder();
            sb.Append("frames ").Append(_frames).Append(", mod over 4 ms ").Append(_spikes).Append(", game over 50 ms ").Append(_slow)
              .Append(", worst frame ").Append(_worstDt.ToString("0")).Append(" ms; per frame avg/max ms: ");
            for (int i = 0; i < N; i++)
            {
                if (Minute[i] == 0) continue;
                sb.Append(Names[i]).Append(' ').Append((Minute[i] * Ms / Math.Max(1, _frames)).ToString("0.000")).Append('/').Append((MinuteMax[i] * Ms).ToString("0.0")).Append("  ");
                Minute[i] = 0; MinuteMax[i] = 0;
            }
            sb.Append("| ").Append(Counts());
            LastMinute = sb.ToString();
            if (log) Line("MINUTE\t\t\t" + LastMinute);
            _frames = 0; _spikes = 0; _slow = 0; _worstDt = 0f;
        }

        static string Top(long[] a, int n)
        {
            var sb = new StringBuilder();
            var used = new bool[N];
            for (int k = 0; k < n; k++)
            {
                int best = -1;
                for (int i = 0; i < N; i++) if (!used[i] && a[i] > 0 && (best < 0 || a[i] > a[best])) best = i;
                if (best < 0 || a[best] * Ms < 0.2) break;
                used[best] = true;
                sb.Append(Names[best]).Append(' ').Append((a[best] * Ms).ToString("0.0")).Append("  ");
            }
            return sb.ToString();
        }

        /// <summary>The size of every list the mod keeps: what grows over a session.</summary>
        internal static string Counts()
        {
            try { return Heavy() + " " + BeastSagaEN.SizeMatch.Sizes() + " " + BeastSagaEN.Layout.Sizes() + " " + BeastSagaEN.Rewrap.Sizes() + " tips " + BeastSagaEN.Tip.Count + " badges " + BeastSagaEN.Badge.Count + " " + BeastSagaEN.Arrange.Sizes(); }
            catch (Exception e) { return "counts failed: " + e.Message; }
        }

        /// <summary>Objects that leak show here: Unity's own count of materials and textures, and how often the pictures were checked.</summary>
        static string Heavy()
        {
            int mats = Resources.FindObjectsOfTypeAll<Material>().Length, texs = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
            return "materials " + mats + " textures " + texs + " picture checks " + ArtSwap.Renews + (ArtSwap.OldRenew ? " (old way)" : "");
        }

        /// <summary>For the dev command "perf".</summary>
        internal static string Report()
        {
            var sb = new StringBuilder("worst single frame per part, ms: ");
            for (int i = 0; i < N; i++) if (Max[i] > 0) sb.Append(Names[i]).Append(' ').Append((Max[i] * Ms).ToString("0.0")).Append("  ");
            sb.Append("\nlast minute: ").Append(LastMinute).Append("\nnow: ").Append(Counts());
            return sb.ToString();
        }

        static void Line(string s)
        {
            if (_lines >= 20000) return;
            try
            {
                if (_w == null)
                {
                    _w = new StreamWriter(Path.Combine(Plugin.Dir, "logs", "perf.tsv"), false, new UTF8Encoding(false));
                    _w.WriteLine("kind\tframe ms\tmod ms\twhat");
                }
                _lines++;
                _w.WriteLine(DateTime.Now.ToString("HH:mm:ss") + " " + s);
                _w.Flush();
            }
            catch (Exception) { _lines = int.MaxValue; }
        }
    }

    public class PerfTick : MonoBehaviour
    {
        public PerfTick(IntPtr ptr) : base(ptr) { }
        void Update() { try { Perf.Close(); } catch (Exception) { } }
    }
}
