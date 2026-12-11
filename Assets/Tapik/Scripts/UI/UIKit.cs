// Small helpers that build uGUI elements from code, so the game needs no prefabs.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Tapik.UI
{
    public static class UIKit
    {
        static Font font;
        public static Font Font
        {
            get
            {
                if (font != null) return font;
                // Unity 2022.2+ ships LegacyRuntime.ttf; older versions ship Arial.ttf.
                string[] v = Application.unityVersion.Split('.');
                int major = 0, minor = 0;
                if (v.Length > 1) { int.TryParse(v[0], out major); int.TryParse(v[1], out minor); }
                bool legacyRuntime = major > 2022 || (major == 2022 && minor >= 2);  // Unity 6 reports "6000.x"
                try { font = Resources.GetBuiltinResource<Font>(legacyRuntime ? "LegacyRuntime.ttf" : "Arial.ttf"); } catch (Exception) { }
                return font;
            }
        }

        public static readonly Color Bg = new Color(0.07f, 0.06f, 0.09f);
        public static readonly Color Panel = new Color(0.13f, 0.12f, 0.16f);
        public static readonly Color PanelLight = new Color(0.2f, 0.18f, 0.24f);
        public static readonly Color Gold = new Color(0.95f, 0.78f, 0.35f);
        public static readonly Color TextMain = new Color(0.93f, 0.91f, 0.86f);
        public static readonly Color TextDim = new Color(0.65f, 0.62f, 0.6f);
        public static readonly Color Danger = new Color(0.85f, 0.3f, 0.28f);
        public static readonly Color Good = new Color(0.35f, 0.7f, 0.45f);
        public static readonly Color ButtonCol = new Color(0.32f, 0.26f, 0.4f);
        public static readonly Color Disabled = new Color(0.22f, 0.21f, 0.24f);

        public static RectTransform MakeRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(RectTransform rt, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Anchors by fractions of the parent (0..1) with no offsets.</summary>
        public static RectTransform Anchor(RectTransform rt, float xMin, float yMin, float xMax, float yMax)
        {
            rt.anchorMin = new Vector2(xMin, yMin); rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image Box(Transform parent, Color c, string name = "Box")
        {
            var rt = MakeRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            return img;
        }

        /// <summary>A rounded (9-sliced) panel. A larger <paramref name="corner"/> gives smaller corners.</summary>
        public static Image RBox(Transform parent, Color c, string name = "Panel", float corner = 1.6f)
        {
            var img = Box(parent, c, name);
            img.sprite = Icons.Rounded; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = corner;
            return img;
        }

        /// <summary>An icon sprite of the given size, centred on its anchor (default: parent centre).</summary>
        public static Image Icon(Transform parent, Sprite sprite, Color c, float size)
        {
            var img = Box(parent, c, "Icon");
            img.sprite = sprite; img.raycastTarget = false; img.preserveAspect = true;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            return img;
        }

        public static Text Label(Transform parent, string s, int size, Color c, TextAnchor align = TextAnchor.MiddleCenter, bool bestFit = false)
        {
            var rt = MakeRect("Text", parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font; t.text = s; t.fontSize = size; t.color = c; t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = bestFit ? VerticalWrapMode.Truncate : VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            if (bestFit) { t.resizeTextForBestFit = true; t.resizeTextMinSize = Math.Max(10, size / 2); t.resizeTextMaxSize = size; }
            return t;
        }

        public static Button Btn(Transform parent, string label, Color bg, Action onClick, int size = 28, bool interactable = true)
        {
            var img = RBox(parent, interactable ? bg : Disabled, "Button");
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.interactable = interactable;
            var cb = b.colors;
            cb.highlightedColor = new Color(0.88f, 0.88f, 0.95f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.disabledColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            b.colors = cb;
            if (onClick != null) b.onClick.AddListener(() => { if (img.GetComponent<CardHover>() == null && img.GetComponent<CardMotion>() == null) TapikAudio.Play("click"); onClick(); });
            img.gameObject.AddComponent<ButtonFeel>();
            if (label != null)
            {
                var t = Label(img.transform, label, size, interactable ? TextMain : TextDim, TextAnchor.MiddleCenter, true);
                Stretch(t.rectTransform, 8, 4, 8, 4);
            }
            return b;
        }

        public static LayoutElement Size(Component c, float w, float h)
        {
            var le = c.gameObject.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            if (w >= 0) { le.preferredWidth = w; le.minWidth = w; }
            if (h >= 0) { le.preferredHeight = h; le.minHeight = h; }
            return le;
        }

        public static HorizontalLayoutGroup HRow(Transform parent, float spacing, TextAnchor align = TextAnchor.MiddleCenter, int pad = 0)
        {
            var rt = MakeRect("Row", parent);
            var g = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = spacing; g.childAlignment = align;
            g.childControlWidth = true; g.childControlHeight = true;
            g.childForceExpandWidth = false; g.childForceExpandHeight = false;
            g.padding = new RectOffset(pad, pad, pad, pad);
            return g;
        }

        public static VerticalLayoutGroup VCol(Transform parent, float spacing, TextAnchor align = TextAnchor.UpperCenter, int pad = 0)
        {
            var rt = MakeRect("Column", parent);
            var g = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            g.spacing = spacing; g.childAlignment = align;
            g.childControlWidth = true; g.childControlHeight = true;
            g.childForceExpandWidth = false; g.childForceExpandHeight = false;
            g.padding = new RectOffset(pad, pad, pad, pad);
            return g;
        }

        /// <summary>A vertical scroll view. Returns the content transform; children should be laid out by the caller.</summary>
        public static ScrollRect Scroll(Transform parent, out RectTransform content)
        {
            var root = MakeRect("Scroll", parent);
            var sr = root.gameObject.AddComponent<ScrollRect>();
            var viewport = Stretch(MakeRect("Viewport", root));
            viewport.gameObject.AddComponent<RectMask2D>();
            var vimg = viewport.gameObject.AddComponent<Image>();
            vimg.color = new Color(0, 0, 0, 0.01f);   // catches drags
            content = MakeRect("Content", viewport);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = Vector2.zero; content.offsetMax = Vector2.zero;
            sr.viewport = viewport; sr.content = content;
            sr.horizontal = false; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 40;
            return sr;
        }

        /// <summary>A straight line between two points, drawn as a rotated thin Image.</summary>
        public static Image Line(Transform parent, Vector2 a, Vector2 b, float width, Color c)
        {
            var img = Box(parent, c, "Line");
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 0);
            rt.pivot = new Vector2(0.5f, 0.5f);
            Vector2 d = b - a;
            rt.sizeDelta = new Vector2(d.magnitude, width);
            rt.anchoredPosition = (a + b) / 2f;
            rt.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            return img;
        }

        public static string Hex(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", (int)(Mathf.Clamp01(c.r) * 255), (int)(Mathf.Clamp01(c.g) * 255), (int)(Mathf.Clamp01(c.b) * 255));
        }
    }
}
