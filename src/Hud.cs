using System;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static BouncyCastle.Lang;

namespace BouncyCastle
{
    /// <summary>
    /// Prompt, hold ring and air bar, drawn with the game's own font. Sizes are in 1080p pixels from the crosshair.
    /// The air bar stays away while the castle is full.
    /// </summary>
    internal sealed class Hud
    {
        internal const float StrokeTime = .22f, FullTime = 1f, FadeTime = .4f;
        const float BarWidth = 120, BarHeight = 4, InsideBar = -367;
        const string KeyTag = "<color=#FFFB00>[";

        static readonly Color Ink = new Color32(241,238,228,255), Key = new Color32(255,251,0,255),
            Low = new Color32(255,140,56,255), Full = new Color32(95,227,138,255), Track = new Color(0,0,0,.6f);
        static readonly Regex Tags = new Regex("<[^>]*>");

        /// <summary>A line of text and its dark copy, so that it reads on any background.</summary>
        sealed class Line
        {
            internal readonly TextMeshProUGUI Text, Shadow;
            string shown;

            internal Line(Transform parent, float size)
            {
                Shadow = Make(parent,size,new Color(0,0,0,.85f));
                Text = Make(parent,size,Ink);
            }

            static TextMeshProUGUI Make(Transform parent, float size, Color color)
            {
                var t = new GameObject("Text",typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
                t.transform.SetParent(parent,false);
                t.rectTransform.sizeDelta = new Vector2(900,50);
                t.fontSize = size; t.color = color; t.alignment = TextAlignmentOptions.Center;
                t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false;
                return t;
            }

            internal void Font(TMP_FontAsset font) { Text.font = font; Shadow.font = font; }

            internal void Set(string value, float y, float alpha = 1, float scale = 1)
            {
                bool on = value != null && alpha > 0;
                if (Text.enabled != on) Text.enabled = Shadow.enabled = on;
                if (!on) return;
                if (shown != value)
                {
                    shown = value;
                    Text.text = value;
                    Shadow.text = Tags.Replace(value,"");
                }
                Text.rectTransform.anchoredPosition = new Vector2(0,y);
                Shadow.rectTransform.anchoredPosition = new Vector2(1.5f,y-2);
                Text.rectTransform.localScale = Shadow.rectTransform.localScale = Vector3.one*scale;
                Text.alpha = alpha;
                Shadow.alpha = .85f*alpha;
            }
        }

        GameObject root;
        TMP_FontAsset font;
        Line first, second, air;
        Image ringBack, ring, track, fill, gain;
        CastleItem castle;
        bool wasFull, airFrench, airLeak;
        float fullAt = -10;
        int airShown = -1;
        string airLabel;
        static CastleItem stroked;
        static float strokedAt = -10;

        static string keyName = "E";
        static float keyCheckedAt = -10;

        /// <summary>The player's own Interact binding, ready to be put in a prompt.</summary>
        internal static string InteractKey()
        {
            if (Time.unscaledTime-keyCheckedAt < 5) return KeyTag+keyName+"]</color>";
            keyCheckedAt = Time.unscaledTime;
            string name = "E";
            try
            {
                string path = InputManager.instance ? InputManager.instance.GetKeyString(InputKey.Interact) : null;
                if (!string.IsNullOrEmpty(path))
                {
                    string n = path.Substring(path.LastIndexOf('/')+1);
                    if (n.Length > 0) name = n.Length <= 2 ? n.ToUpperInvariant() : char.ToUpperInvariant(n[0])+n.Substring(1);
                }
            }
            catch (Exception) { }
            keyName = name;
            return KeyTag+keyName+"]</color>";
        }

        /// <summary>Someone pumped this castle: the new slice of air flashes on the bar.</summary>
        internal static void Stroke(CastleItem c) { stroked = c; strokedAt = Time.unscaledTime; }

        internal void Hide() { if (root && root.activeSelf) root.SetActive(false); }

        internal void Show(Transform parent, string prompt, string pump, float hold, CastleItem gauge, bool inside)
        {
            Build(parent);
            if (!root.activeSelf) root.SetActive(true);
            first.Set(prompt ?? pump,-73);
            second.Set(prompt != null ? pump : null,-101);
            bool holding = hold > 0;
            ring.enabled = ringBack.enabled = holding;
            if (holding) ring.fillAmount = Mathf.Clamp01(hold);
            Air(gauge,inside ? InsideBar : prompt != null && pump != null ? -122 : -95);
        }

        void Air(CastleItem c, float y)
        {
            float amount = c ? Mathf.Clamp01(c.Air) : 0, now = Time.unscaledTime;
            bool leaking = c && c.Pressure.State == Condition.Leaking, full = c && !leaking && amount >= .995f;
            if (c != castle) { castle = c; fullAt = -10; wasFull = full; }
            if (full && !wasFull) fullAt = now;
            wasFull = full;
            float alpha = !c ? 0 : full ? Mathf.Clamp01(1-(now-fullAt-FullTime)/FadeTime) : 1;
            bool on = alpha > 0;
            track.enabled = fill.enabled = on;
            float pop = on && stroked == c ? Mathf.Clamp01(1-(now-strokedAt)/StrokeTime) : 0;
            gain.enabled = pop > 0;
            if (!on) { air.Set(null,0); return; }

            var color = full ? Full : leaking || amount <= .2f ? Low : Ink;
            if (leaking && Mathf.Repeat(now,.5f) < .2f) color.a = .45f;
            color.a *= alpha;
            Place(track,-BarWidth/2-1,y,BarWidth+2,BarHeight+2,new Color(Track.r,Track.g,Track.b,Track.a*alpha));
            Place(fill,-BarWidth/2,y,BarWidth*amount,BarHeight,color);
            if (pop > 0)
            {
                float slice = Mathf.Min(amount,(float)Pressure.PumpStroke);
                Place(gain,-BarWidth/2+BarWidth*(amount-slice),y,BarWidth*slice,BarHeight+6*pop,new Color(Key.r,Key.g,Key.b,pop*alpha));
            }

            int shown = full ? 100 : Mathf.CeilToInt(amount*100-.01f);
            if (shown != airShown || leaking != airLeak || airFrench != French)
            {
                airShown = shown; airLeak = leaking; airFrench = French;
                airLabel = (leaking ? T("Leak! Air ","Fuite ! Air ") : "Air ") + shown + T("%"," %");
            }
            air.Text.color = color;
            air.Set(airLabel,y-18,color.a,1+.18f*pop);
        }

        static void Place(Image image, float left, float y, float width, float height, Color color)
        {
            image.rectTransform.anchoredPosition = new Vector2(left,y);
            image.rectTransform.sizeDelta = new Vector2(width,height);
            image.color = color;
        }

        void Build(Transform parent)
        {
            if (!root)
            {
                root = new GameObject("BouncyCastle.Hud") { hideFlags = HideFlags.HideAndDontSave };
                root.transform.SetParent(parent,false);
                var canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 2100;
                var scaler = root.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920,1080);
                scaler.matchWidthOrHeight = 1;
                ringBack = Ring(26.5f,5,new Color(0,0,0,.6f));
                ring = Ring(25.5f,3,Key);
                track = Bar(); fill = Bar(); gain = Bar();
                first = new Line(root.transform,28);
                second = new Line(root.transform,24);
                air = new Line(root.transform,23);
                font = null;
            }
            if (font) return;
            font = GameFont();
            if (!font) return;
            first.Font(font); second.Font(font); air.Font(font);
        }

        static TMP_FontAsset GameFont()
        {
            foreach (var ui in new SemiUI[] { ItemInfoUI.instance, HealthUI.instance })
            {
                var text = ui ? ui.GetComponent<TextMeshProUGUI>() : null;
                if (text && text.font && text.font.HasCharacters("Aé[]%!",out uint[] _,true,true)) return text.font;
            }
            return TMP_Settings.defaultFontAsset;
        }

        Image Bar()
        {
            var image = new GameObject("Bar",typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(root.transform,false);
            image.rectTransform.pivot = new Vector2(0,.5f);
            image.raycastTarget = false;
            return image;
        }

        Image Ring(float radius, float width, Color color)
        {
            const int size = 128;
            var pixels = new Color32[size*size];
            float unit = size/(2*radius+2), middle = (size-1)*.5f, outer = radius*unit, inner = (radius-width)*unit;
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = i%size-middle, y = i/size-middle, d = Mathf.Sqrt(x*x+y*y);
                float a = Mathf.Clamp01(outer-d+.5f)*Mathf.Clamp01(d-inner+.5f);
                pixels[i] = new Color32(255,255,255,(byte)Mathf.RoundToInt(255*a));
            }
            var texture = new Texture2D(size,size,TextureFormat.RGBA32,false) { hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            var sprite = Sprite.Create(texture,new Rect(0,0,size,size),Vector2.one*.5f);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            var image = Bar();
            image.name = "Ring";
            image.rectTransform.pivot = Vector2.one*.5f;
            image.rectTransform.sizeDelta = Vector2.one*(2*radius+2);
            image.sprite = sprite; image.color = color;
            image.type = Image.Type.Filled; image.fillMethod = Image.FillMethod.Radial360;
            image.fillOrigin = (int)Image.Origin360.Top; image.fillClockwise = true; image.fillAmount = 1;
            return image;
        }
    }
}
