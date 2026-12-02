using System;
using FairyGUI;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.Video;

namespace BeastSagaEN
{
    /// <summary>
    /// The opening film has its sixteen Chinese lines painted into the video, so no text hook ever sees
    /// them. While that film plays, this shows the English of each line in the black bar the film leaves
    /// below its picture, at the frames where the Chinese line stands. Nothing in the game's files changes
    /// and nothing of the picture is covered. The film is the VideoClip OpeningMovie (OpeningMovieCHT for
    /// Traditional; same timings), 30 frames a second. The lines were translated and reviewed like the rest
    /// of the text; the frame numbers were read off the video.
    /// </summary>
    public class FilmSubs : MonoBehaviour
    {
        static readonly Feature F = Compat.Get("film-subtitles");
        public FilmSubs(IntPtr ptr) : base(ptr) { }

        readonly struct Line
        {
            public readonly long From, To;       // first frame with the line, first frame without it
            public readonly string Text;
            public Line(long from, long to, string text) { From = from; To = to; Text = text; }
        }

        static readonly Line[] Lines =
        {
            new Line(24, 114, "Legend tells that in the remote age"),
            new Line(119, 199, "When heaven and earth first parted from chaos"),
            new Line(212, 334, "The pure qi rose and became the boundless Zhenlong"),
            new Line(339, 401, "Who blessed all living things"),
            new Line(406, 494, "But the turbid qi sank"),
            new Line(497, 621, "And became the fierce beast Kunpeng, a scourge upon the world"),
            new Line(642, 713, "Zhenlong led the seven great divine beasts"),
            new Line(713, 776, "In a war of hundreds of years"),
            new Line(776, 839, "And at last sealed Kunpeng away"),
            new Line(844, 949, "The people bowed in homage, and peace endured"),
            new Line(952, 1061, "Thousands of years have passed since"),
            new Line(1078, 1101, "Grandpa"),
            new Line(1113, 1195, "I've heard this story so many times already"),
            new Line(1227, 1314, "Jiusi, listen well and remember"),
            new Line(1321, 1434, "Even after Grandpa is gone, remember to put on your medicine every day"),
            new Line(1442, 1540, "Think hard before you act"),
        };

        const string ClipName = "OpeningMovie";  // also the start of OpeningMovieCHT
        const float BarTop = 1270f / 1440f;       // the picture ends here; below it the film is black
        const float SideMargin = 0.08f;
        const float SizeAt1080 = 36f;

        VideoPlayer _player;
        GTextField _box;
        int _shown = -1;
        float _lookAt;
        bool _warned;

        public static int Count => Lines.Length;
        /// <summary>False: no lines are shown (the mod menu's "Film subtitles").</summary>
        internal static bool On = true;

        internal static void Begin(Plugin plugin)
        {
            // What this depends on: fail here, with a line in the report, when the game no longer has it.
            foreach (var p in new[] { "frame", "isPlaying", "clip" })
                if (typeof(VideoPlayer).GetProperty(p) == null) throw new MissingMemberException("VideoPlayer." + p);
            foreach (var p in new[] { "stroke", "strokeColor", "textFormat", "verticalAlign" })
                if (typeof(GTextField).GetProperty(p) == null) throw new MissingMemberException("GTextField." + p);
            plugin.AddComponent<FilmSubs>();
            Compat.Note($"film: {Lines.Length} lines for {ClipName}");
        }

        void Update()
        {
            if (!F.Ok) return;
            long __t = Perf.Start();
            try { Step(); } catch (Exception e) { Compat.Fail(F, e); } finally { Perf.Stop(Perf.Film, __t); }
        }

        void Step()
        {
            try
            {
                if (!On) { if (_shown >= 0) Hide(); _player = null; return; }
                if (_player == null || !Alive(_player))
                {
                    if (_shown >= 0) Hide();
                    _player = null;
                    float now = Time.realtimeSinceStartup;
                    if (now < _lookAt) return;
                    _lookAt = now + 0.5f;
                    _player = Find();
                    if (_player == null) return;
                    Plugin.L.LogInfo("film: the opening film is playing, English lines follow it");
                }
                if (!_player.isPlaying) { Hide(); _player = null; return; }
                Show(At(_player.frame));
            }
            catch (Exception e)
            {
                if (!_warned) { _warned = true; Plugin.L.LogWarning("film: " + e.GetType().Name + ": " + e.Message); }
                Compat.Fail(F, e);
                _player = null;
            }
        }

        static bool Alive(VideoPlayer p)
        {
            try { return p.Pointer != IntPtr.Zero && p.gameObject != null; }
            catch { return false; }
        }

        static VideoPlayer Find()
        {
            var all = Resources.FindObjectsOfTypeAll(Il2CppType.Of<VideoPlayer>());
            if (all == null) return null;
            foreach (var o in all)
            {
                if (o == null) continue;
                var p = o.TryCast<VideoPlayer>();
                if (p == null || !p.isPlaying) continue;
                var clip = p.clip;
                if (clip == null) continue;
                var name = clip.name;
                if (!string.IsNullOrEmpty(name) && name.StartsWith(ClipName, StringComparison.Ordinal)) return p;
            }
            return null;
        }

        static int At(long frame)
        {
            for (int i = 0; i < Lines.Length; i++)
                if (frame >= Lines[i].From && frame < Lines[i].To) return i;
            return -1;
        }

        void Show(int line)
        {
            if (line == _shown && (line < 0 || (_box != null && !_box.isDisposed))) return;
            if (line < 0) { Hide(); return; }
            var root = GRoot.inst;
            if (root == null) return;
            if (_box == null || _box.isDisposed)
            {
                _box = new GTextField();
                _box.touchable = false;              // a click still skips the film
                _box.autoSize = AutoSizeType.None;
                _box.verticalAlign = VertAlignType.Middle;
                _box.stroke = 2;
                _box.strokeColor = Color.black;
            }
            float w = root.width, h = root.height;
            _box.SetSize(w * (1f - 2f * SideMargin), h * (1f - BarTop));
            _box.SetXY(w * SideMargin, h * BarTop);
            var fmt = _box.textFormat;
            fmt.size = Mathf.RoundToInt(SizeAt1080 * h / 1080f);
            fmt.color = Color.white;
            fmt.align = AlignType.Center;
            fmt.font = Fonts.Alias;
            _box.textFormat = fmt;
            _box.text = Lines[line].Text;
            _box.visible = true;
            root.AddChild(_box);                     // last child: above the film's own window
            _shown = line;
        }

        void Hide()
        {
            _shown = -1;
            if (_box != null && !_box.isDisposed) _box.visible = false;
        }
    }
}
