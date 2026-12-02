using System;
using FairyGUI;
using UnityEngine;

namespace BeastSagaEN
{
    /// <summary>
    /// A small line in the bottom-right corner of every screen: "Beast Saga English 0.1.10". A bug report with a
    /// screenshot then carries the version it was made with. When a part of the mod is switched off (Compat), the
    /// line says how many and turns red, so a report also shows that a game update broke something; the mod menu
    /// names the parts. The line is FairyGUI text on the root, above the game's own panels, and never takes a click.
    /// </summary>
    internal static class Corner
    {
        internal const string Name = "Beast Saga English";
        const int Size = 16;
        const float Margin = 6f;
        static readonly Color Calm = new Color(0.86f, 0.86f, 0.86f, 0.62f);
        static readonly Color Alarm = new Color(0.98f, 0.50f, 0.45f, 0.95f);

        static GTextField _line;
        static int _changes = -1;
        static float _lookAt, _w, _h;

        internal static string State => _line == null || _line.isDisposed ? "not shown" : $"\"{_line.text}\" at {_line.x:0},{_line.y:0}";

        internal static void Begin(Plugin plugin)
        {
            if (typeof(GRoot).GetProperty("inst") == null) throw new MissingMemberException("GRoot.inst");
            if (typeof(GObject).GetProperty("sortingOrder") == null) throw new MissingMemberException("GObject.sortingOrder");
            plugin.AddComponent<CornerTick>();
        }

        internal static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (now < _lookAt) return;
            _lookAt = now + 0.5f;
            var root = GRoot.inst;
            if (root == null) return;
            if (_line == null || _line.isDisposed || _line.parent == null)
            {
                _line = new GTextField();
                _line.name = "bs_version";
                _line.touchable = false;
                _line.singleLine = true;
                _line.autoSize = AutoSizeType.Both;
                _line.align = AlignType.Right;
                var tf = _line.textFormat;
                tf.size = Size;
                tf.color = Calm;
                _line.textFormat = tf;      // the font: the English font is put on when the text is set (Fonts.Apply, once it has loaded)
                _line.stroke = 1f;
                _line.strokeColor = new Color(0f, 0f, 0f, 0.55f);
                _line.sortingOrder = int.MaxValue / 2;      // above every window the game opens on the root
                root.AddChild(_line);
                _changes = -1; _w = -1f;
            }
            if (_changes != Compat.Changes)
            {
                _changes = Compat.Changes;
                int down = Compat.DownList().Count;
                string text = Name + " " + Plugin.Version + (down == 0 ? "" : down == 1 ? "  (1 part not working, see the mod menu)" : $"  ({down} parts not working, see the mod menu)");
                if (_line.text != text) _line.text = text;
                var tf = _line.textFormat;
                var want = down == 0 ? Calm : Alarm;
                if (tf.color != want) { tf.color = want; _line.textFormat = tf; }
                _w = -1f;
            }
            // keep it in the corner when the window changes size (and after the text changed)
            if (_w != _line.width || _h != root.height)
            {
                _w = _line.width; _h = root.height;
                _line.SetXY(Mathf.Round(root.width - _line.width - Margin), Mathf.Round(root.height - _line.height - Margin + 2f));
            }
            else if (Math.Abs(_line.x + _line.width + Margin - root.width) > 1f) _w = -1f;
        }
    }

    public class CornerTick : MonoBehaviour
    {
        static readonly Feature F = Compat.Get("version-line");
        public CornerTick(IntPtr ptr) : base(ptr) { }
        void LateUpdate()
        {
            if (!F.Ok) return;
            try { Corner.Tick(); } catch (Exception e) { Compat.Fail(F, e); }
        }
    }
}
