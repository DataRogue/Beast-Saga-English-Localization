using System;
using UnityEngine;
using UnityEngine.UI;

namespace BeastSagaEN
{
    /// <summary>
    /// The talk box is a scrolling list that the game keeps at its lower end, and the letters of a line appear
    /// one by one inside a layout that is already final. A Chinese line never needs more than the box holds. An
    /// English line of more than seven rows began above the visible part: the reader saw only its last rows fill
    /// in. While such a line is being written, this keeps the row being written in view, starting at the top of
    /// the line. Once the line is complete the box is left alone, so the reader can scroll as before.
    /// </summary>
    internal static class TalkScroll
    {
        const string RectPath = "LJGFramework/Dialogue Manager/Canvas/WRPG Template Standard Dialogue UI/Dialogue Panel/Main Panel/Scroll Rect";
        const string Hidden = "<color=#00000000>";

        static ScrollRect _rect;
        static RectTransform _view;
        static int _wait;
        static bool _said;

        public static int Followed { get; private set; }
        internal static string Last = "";       // dev: what it saw last

        internal static void Begin(Plugin plugin)
        {
            if (typeof(ScrollRect).GetProperty("verticalNormalizedPosition") == null) throw new MissingMemberException("ScrollRect.verticalNormalizedPosition");
            if (typeof(Text).GetProperty("cachedTextGenerator") == null) throw new MissingMemberException("Text.cachedTextGenerator");
            plugin.AddComponent<TalkScrollTick>();
        }

        static readonly Feature F = Compat.Get("talk-scroll");

        internal static void Tick()
        {
            if (!F.Ok) return;
            try { Follow(); }
            catch (Exception e) { if (!_said) { _said = true; Plugin.L.LogWarning("talk-scroll: " + e.GetType().Name + ": " + e.Message); } Compat.Fail(F, e); }
        }

        static void Follow()
        {
            if (_rect == null)
            {
                if (--_wait > 0) return;
                _wait = 30;
                var go = GameObject.Find(RectPath);
                if (go == null) return;
                _rect = go.GetComponent<ScrollRect>();
                if (_rect == null) return;
                _view = go.GetComponent<RectTransform>();
            }
            if (!_rect.gameObject.activeInHierarchy) return;
            var content = _rect.content;
            if (content == null) return;

            // The line being written is the last text item of the list.
            Text text = null; RectTransform item = null;
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                var child = content.GetChild(i);
                if (!child.gameObject.activeSelf || !child.name.StartsWith("ItemTemp")) continue;
                text = child.GetComponent<Text>();
                item = child.GetComponent<RectTransform>();
                break;
            }
            if (text == null || item == null) return;
            string s = text.text;
            if (s == null) return;
            int typed = s.IndexOf(Hidden, StringComparison.OrdinalIgnoreCase);
            float viewH = _view.rect.height, contentH = content.rect.height, itemH = item.rect.height;
            bool dev = Plugin.DevCommandsOn.Value;            // the line for the dev command "talk": not built for play
            if (dev) Last = "text " + s.Length + " letters, written " + typed + ", item " + itemH.ToString("0") + " px, list " + contentH.ToString("0") + " px, box " + viewH.ToString("0") + " px";
            if (typed < 0) return;                                  // complete: the reader scrolls
            if (itemH <= viewH + 1f || contentH <= viewH + 1f) return;

            // Which row is being written.
            int rows = 0, row = 0;
            try
            {
                var lines = text.cachedTextGenerator.GetLinesArray();
                rows = lines.Length;
                for (int i = 0; i < rows; i++) if (lines[i].startCharIdx <= typed) row = i;
            }
            catch (Exception) { rows = 0; }
            float part = rows > 0 ? (row + 1.3f) / rows : (typed + 60f) / Math.Max(1, s.Length - Hidden.Length);
            if (part > 1f) part = 1f;

            float top = content.rect.yMax - content.InverseTransformPoint(item.TransformPoint(new Vector3(0f, item.rect.yMax, 0f))).y;
            float want = Math.Max(top, top + itemH * part - viewH);
            float room = contentH - viewH;
            if (want < 0f) want = 0f;
            if (want > room) want = room;
            _rect.verticalNormalizedPosition = 1f - want / room;
            if (dev) Last += ", row " + (row + 1) + " of " + rows + ", moved to " + want.ToString("0") + " of " + room.ToString("0");
            Followed++;
        }
    }

    public class TalkScrollTick : MonoBehaviour
    {
        public TalkScrollTick(IntPtr ptr) : base(ptr) { }
        void LateUpdate() { long t = Perf.Start(); TalkScroll.Tick(); Perf.Stop(Perf.Talk, t); }
    }
}
