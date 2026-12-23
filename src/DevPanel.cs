using System;
using System.Collections.Generic;
using UnityEngine;

namespace BouncyCastle
{
    /// <summary>
    /// The shared look of the Sokenzane dev menus. Every mod carries the same copy of this file (only the
    /// namespace changes); a mod only picks its accent colour. Everything scales with the screen height.
    /// </summary>
    internal static class DevPanel
    {
        /// <summary>One line of the list: a label, and optionally a value shown on the right.</summary>
        internal readonly struct Row
        {
            public readonly string Label, Value;
            public readonly bool? On;

            private Row(string label, string value, bool? on) { Label = label; Value = value; On = on; }

            public static implicit operator Row(string label) => new Row(label, null, null);
            public static Row Text(string label, string value) => new Row(label, value, null);
            public static Row Toggle(string label, bool on) => new Row(label, on ? Lang.T("ON", "OUI") : Lang.T("OFF", "NON"), on);
            /// <summary>A value changed with Left / Right.</summary>
            public static Row Choice(string label, string value) => new Row(label, "<  " + value + "  >", null);
        }

        // Palette (the accent comes from the mod).
        static readonly Color Back = new Color(.055f, .06f, .075f, .94f);
        static readonly Color Band = new Color(.11f, .12f, .145f, 1f);
        static readonly Color Rule = new Color(1f, 1f, 1f, .10f);
        static readonly Color Ink = new Color(.07f, .07f, .085f);
        static readonly Color Body = new Color(.94f, .94f, .92f);
        static readonly Color Soft = new Color(.70f, .72f, .76f);
        static readonly Color Faint = new Color(.56f, .58f, .63f);
        static readonly Color Good = new Color(.49f, 1f, .54f);
        static readonly Color Warn = new Color(1f, .61f, .54f);

        // Last commands of every Sokenzane dev menu, shared between the mods through the AppDomain
        // (plain BCL types, so no mod needs a reference to another). Each entry: time, mod, command, count.
        const string HistoryKey = "Sokenzane.DevMenuHistory";
        const int Kept = 20, Shown = 4;

        static List<string[]> History
        {
            get
            {
                if (AppDomain.CurrentDomain.GetData(HistoryKey) is List<string[]> list) return list;
                list = new List<string[]>();
                AppDomain.CurrentDomain.SetData(HistoryKey, list);
                return list;
            }
        }

        /// <summary>Adds a command to the shared history. The same command twice in a row only counts up.</summary>
        internal static void Remember(string mod, string command)
        {
            var list = History;
            string time = DateTime.Now.ToString("HH:mm:ss");
            var last = list.Count > 0 ? list[list.Count - 1] : null;
            if (last != null && last[1] == mod && last[2] == command)
            {
                last[0] = time;
                last[3] = (int.Parse(last[3]) + 1).ToString();
                return;
            }
            list.Add(new[] { time, mod, command, "1" });
            if (list.Count > Kept) list.RemoveAt(0);
        }

        const float Left = 20f, Top = .18f, MinWidth = 560f, MaxWidth = 860f, Pad = 14f;

        static GUIStyle _title, _row, _value, _small, _one;
        static int _builtFor = -1;

        /// <summary>Draws the panel. Call it from OnGUI; it only draws on repaint.</summary>
        /// <param name="header">Lines between the title and the list (a choice that applies to every action).</param>
        /// <param name="warning">Why the menu can't act right now, or null.</param>
        /// <param name="status">Result of the last action, or null.</param>
        /// <param name="info">Live facts under the list, or null.</param>
        internal static void Draw(string title, Color accent, IList<Row> header, IList<Row> rows, int selected,
            string warning, string status, IEnumerable<string> info, string keys, int historyLines = Shown)
        {
            if (Event.current.type != EventType.Repaint) return;
            Build();
            float s = Screen.height / 1080f, pad = Pad * s, rowH = 28f * s, gap = 9f * s, bandH = 40f * s;

            // Width: wide enough for the list, so nothing is cut.
            float inner = Mathf.Max(Wide(_title, title), Wide(_small, keys));
            if (header != null) foreach (var r in header) inner = Mathf.Max(inner, Wide(r, s));
            if (rows != null) foreach (var r in rows) inner = Mathf.Max(inner, Wide(r, s));
            float width = Mathf.Clamp(inner + pad * 2f, MinWidth * s, Mathf.Min(MaxWidth * s, Screen.width - Left * s * 2f));
            inner = width - pad * 2f;

            var notes = new List<(string text, Color color, float height)>();
            void Note(string text, Color color)
            {
                if (!string.IsNullOrEmpty(text)) notes.Add((text, color, _small.CalcHeight(new GUIContent(text), inner)));
            }
            Note(warning, Warn);
            Note(status, Good);
            if (info != null) foreach (var line in info) Note(line, Soft);

            int headers = header?.Count ?? 0, count = rows?.Count ?? 0;
            float keysH = _small.CalcHeight(new GUIContent(keys), inner);
            float height = bandH + gap;
            if (headers > 0) height += headers * rowH + gap;
            if (count > 0) height += count * rowH + gap;
            foreach (var n in notes) height += n.height;
            if (notes.Count > 0) height += gap * 2f;
            var past = History;
            int shown = Mathf.Min(past.Count, historyLines);
            float lineH = _one.fontSize * 1.35f;
            if (shown > 0) height += (shown + 1) * lineH + gap * 2f;
            height += keysH + gap * 2f;

            float x = Left * s, y = Mathf.Max(8f * s, Mathf.Min(Screen.height * Top, Screen.height - height - 8f * s));
            Fill(new Rect(x, y, width, height), Back);
            Fill(new Rect(x, y, width, bandH), Band);
            Put(_title, new Rect(x + pad, y, inner, bandH), title, accent);
            y += bandH + gap;

            if (headers > 0)
            {
                foreach (var r in header) { DrawRow(r, new Rect(x, y, width, rowH), pad, false, accent, true); y += rowH; }
                y += gap;
            }
            if (count > 0)
            {
                for (int i = 0; i < count; i++) { DrawRow(rows[i], new Rect(x, y, width, rowH), pad, i == selected, accent, false); y += rowH; }
                y += gap;
            }
            if (notes.Count > 0)
            {
                Fill(new Rect(x + pad, y, inner, Mathf.Max(1f, s)), Rule);
                y += gap;
                foreach (var n in notes) { Put(_small, new Rect(x + pad, y, inner, n.height), n.text, n.color); y += n.height; }
                y += gap;
            }
            if (shown > 0)
            {
                Fill(new Rect(x + pad, y, inner, Mathf.Max(1f, s)), Rule);
                y += gap;
                Put(_one, new Rect(x + pad, y, inner, lineH), Lang.T("Last commands", "Dernières commandes"), Soft);
                y += lineH;
                float timeW = 66f * s, modW = 0f;
                for (int i = past.Count - shown; i < past.Count; i++) modW = Mathf.Max(modW, Wide(_one, past[i][1]));
                modW += 16f * s;
                for (int i = past.Count - 1; i >= past.Count - shown; i--)
                {
                    var e = past[i];
                    Put(_one, new Rect(x + pad, y, timeW, lineH), e[0], Faint);
                    Put(_one, new Rect(x + pad + timeW, y, modW, lineH), e[1], Faint);
                    Put(_one, new Rect(x + pad + timeW + modW, y, inner - timeW - modW, lineH), e[3] == "1" ? e[2] : e[2] + "  x" + e[3], Faint);
                    y += lineH;
                }
                y += gap;
            }
            Fill(new Rect(x + pad, y, inner, Mathf.Max(1f, s)), Rule);
            Put(_small, new Rect(x + pad, y + gap, inner, keysH), keys, Soft);
        }

        static void DrawRow(Row r, Rect at, float pad, bool selected, Color accent, bool header)
        {
            if (selected) Fill(at, accent);
            var inside = new Rect(at.x + pad, at.y, at.width - pad * 2f, at.height);
            Put(_row, inside, r.Label, selected ? Ink : Body);
            if (r.Value == null) return;
            var color = selected ? Ink : r.On == true ? Good : r.On == false ? Soft : header ? accent : Body;
            Put(_value, inside, r.Value, color);
        }

        static float Wide(GUIStyle style, string text) => style.CalcSize(new GUIContent(text)).x;
        static float Wide(Row r, float s) => Wide(_row, r.Label) + (r.Value == null ? 0f : Wide(_value, r.Value) + 28f * s);

        static void Put(GUIStyle style, Rect at, string text, Color color)
        {
            style.normal.textColor = color;
            GUI.Label(at, text, style);
        }

        static void Fill(Rect at, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(at, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Build()
        {
            if (_row != null && _builtFor == Screen.height) return;
            _builtFor = Screen.height;
            float s = Screen.height / 1080f;
            GUIStyle Make(float size, FontStyle weight, TextAnchor anchor, bool wrap) => new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(size * s), fontStyle = weight, alignment = anchor, richText = false, wordWrap = wrap,
                clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0)
            };
            _title = Make(20f, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            _row = Make(16f, FontStyle.Normal, TextAnchor.MiddleLeft, false);
            _value = Make(16f, FontStyle.Bold, TextAnchor.MiddleRight, false);
            _small = Make(14f, FontStyle.Normal, TextAnchor.UpperLeft, true);
            _one = Make(13f, FontStyle.Normal, TextAnchor.UpperLeft, false);
        }
    }
}
