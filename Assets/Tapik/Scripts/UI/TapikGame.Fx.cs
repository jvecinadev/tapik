// Feedback layer: tooltips, floating damage numbers, hit flash, toasts, pulses, ambient drift,
// card hover and keyboard shortcuts. Lives on a persistent "FX" layer that Refresh() does not destroy.
using System.Collections.Generic;
using Tapik.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Tapik.UI.UIKit;

namespace Tapik.UI
{
    public partial class TapikGame
    {
        RectTransform fx;                 // persistent overlay, always the last child of the canvas
        RectTransform tip; Text tipText;
        Image flash; float flashAt = -10;
        Text toast; float toastAt = -10;

        static readonly Color DamageCol = new Color(1f, 0.38f, 0.32f);
        static readonly Color BlockCol = new Color(0.5f, 0.72f, 1f);

        void BuildFxLayer()
        {
            fx = MakeRect("FX", root);
            Stretch(fx);

            flash = Box(fx, new Color(0.8f, 0.05f, 0.05f, 0), "HitFlash"); flash.raycastTarget = false;
            Stretch(flash.rectTransform);

            toast = Label(fx, "", 28, Gold);
            var trt = toast.rectTransform; trt.anchorMin = new Vector2(0.15f, 1); trt.anchorMax = new Vector2(0.85f, 1);
            trt.offsetMin = new Vector2(0, -170); trt.offsetMax = new Vector2(0, -110);
            var o = toast.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.9f); o.effectDistance = new Vector2(2, -2);

            var tipImg = RBox(fx, new Color(0.06f, 0.045f, 0.08f, 0.97f), "Tooltip", 2.2f); tipImg.raycastTarget = false;
            tip = tipImg.rectTransform;
            tip.anchorMin = tip.anchorMax = new Vector2(0.5f, 0.5f);
            var lay = tipImg.gameObject.AddComponent<VerticalLayoutGroup>();
            lay.padding = new RectOffset(16, 16, 12, 12); lay.childControlWidth = lay.childControlHeight = true;
            lay.childForceExpandWidth = lay.childForceExpandHeight = false;
            tipImg.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            tipText = Label(tip, "", 21, TextMain, TextAnchor.UpperLeft);
            Size(tipText, 360, -1);
            var edge = Box(tip, GoldDim, "Edge"); edge.raycastTarget = false;
            edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var ert = edge.rectTransform; ert.anchorMin = new Vector2(0, 1); ert.anchorMax = new Vector2(1, 1);
            ert.offsetMin = new Vector2(10, -2); ert.offsetMax = new Vector2(-10, 0);
            tip.gameObject.SetActive(false);
        }

        // ========================== Tooltip ==========================

        /// <summary>Shows <paramref name="text"/> when the pointer is over <paramref name="c"/> (which needs a raycast-target graphic).</summary>
        static void Tip(Component c, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            var g = c.GetComponent<Graphic>();
            if (g != null) g.raycastTarget = true;
            var t = c.gameObject.GetComponent<TipTrigger>();
            if (t == null) t = c.gameObject.AddComponent<TipTrigger>();   // not ??: a missing component is a Unity "fake null"
            t.Text = text;
        }

        public void ShowTip(string text, RectTransform target)
        {
            if (tip == null || target == null) return;
            tipText.text = text;
            tip.gameObject.SetActive(true);
            tip.SetAsLastSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(tip);

            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Vector2 lo = fx.InverseTransformPoint(corners[0]), hi = fx.InverseTransformPoint(corners[2]);
            Vector2 size = tip.rect.size, half = fx.rect.size / 2;
            bool above = hi.y + size.y + 14 < half.y;
            float x = Mathf.Clamp((lo.x + hi.x) / 2, -half.x + size.x / 2 + 8, half.x - size.x / 2 - 8);
            float y = above ? hi.y + 10 + size.y / 2 : lo.y - 10 - size.y / 2;
            y = Mathf.Clamp(y, -half.y + size.y / 2 + 8, half.y - size.y / 2 - 8);
            tip.anchoredPosition = new Vector2(x, y);
        }

        public void HideTip() { if (tip != null) tip.gameObject.SetActive(false); }

        // ========================== Toast, flash, floaters ==========================

        void Toast(string msg)
        {
            if (toast == null || string.IsNullOrEmpty(msg)) return;
            toast.text = msg; toastAt = Time.unscaledTime;
        }

        void Flash() { flashAt = Time.unscaledTime; }

        class Floater { public RectTransform Rt; public Text T; public float Born; public Vector2 Start; }
        readonly List<Floater> floaters = new List<Floater>();

        /// <summary>A number that rises from the centre of <paramref name="at"/> and fades out.</summary>
        void SpawnFloater(RectTransform at, string text, Color c, float dx = 0, int size = 54)
        {
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4];
            at.GetWorldCorners(corners);
            Vector2 center = fx.InverseTransformPoint((corners[0] + corners[2]) / 2);
            var t = Label(fx, "<b>" + text + "</b>", size, c);
            var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.95f); o.effectDistance = new Vector2(3, -3);
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(300, 80);
            var start = center + new Vector2(dx, floaters.Count % 3 * 22);
            rt.anchoredPosition = start;
            floaters.Add(new Floater { Rt = rt, T = t, Born = Time.unscaledTime, Start = start });
        }

        // HP / Kalasag change tracking for the current combat.
        readonly Dictionary<Combatant, int> lastHp = new Dictionary<Combatant, int>();
        readonly Dictionary<Combatant, int> lastBlock = new Dictionary<Combatant, int>();
        Combat trackedCombat;

        void BeginTrack()
        {
            if (trackedCombat == run.Combat) return;
            trackedCombat = run.Combat; lastHp.Clear(); lastBlock.Clear();
        }

        void TrackHp(Combatant who, RectTransform at)
        {
            int hp, bl;
            if (lastHp.TryGetValue(who, out hp))
            {
                int dh = who.Hp - hp;
                if (dh < 0) { SpawnFloater(at, dh.ToString(), DamageCol); if (who == run.Player) Flash(); }
                else if (dh > 0) SpawnFloater(at, "+" + dh, Good);
                lastBlock.TryGetValue(who, out bl);
                if (who.Block > bl) SpawnFloater(at, "+" + (who.Block - bl), BlockCol, 90);
            }
            lastHp[who] = who.Hp; lastBlock[who] = who.Block;
        }

        // ========================== Ambient animation ==========================

        class Drift { public RectTransform Rt; public Graphic G; public Vector2 Origin, Amp; public float Speed, Phase, BaseAlpha, Twinkle; }
        readonly List<Drift> drifts = new List<Drift>();

        void AddDrift(RectTransform rt, Graphic g, Vector2 amp, float speed, float phase, float twinkle)
        {
            drifts.Add(new Drift { Rt = rt, G = g, Origin = rt.anchoredPosition, Amp = amp, Speed = speed, Phase = phase,
                BaseAlpha = g != null ? g.color.a : 1, Twinkle = twinkle });
        }

        class Pulse { public Transform T; public Graphic G; public float Scale, Alpha, Speed, BaseAlpha; }
        readonly List<Pulse> pulses = new List<Pulse>();

        /// <summary>Breathing scale (and optional alpha) to draw the eye: available map nodes, End Turn, targets.</summary>
        void AddPulse(Component c, float scale, float alpha, float speed)
        {
            var g = c.GetComponent<Graphic>();
            pulses.Add(new Pulse { T = c.transform, G = g, Scale = scale, Alpha = alpha, Speed = speed, BaseAlpha = g != null ? g.color.a : 1 });
        }

        void ClearAnimations() { drifts.Clear(); pulses.Clear(); }

        void Update()
        {
            IntroInput();
            SaveWatch();
            AudioWatch();
            WatchUpgrades();
            UpdateFx();
        }

        void UpdateFx()
        {
            float t = Time.unscaledTime;
            foreach (var d in drifts)
            {
                if (d.Rt == null) continue;
                if (d.Amp != Vector2.zero)
                    d.Rt.anchoredPosition = d.Origin + new Vector2(Mathf.Sin(t * d.Speed + d.Phase) * d.Amp.x,
                                                                   Mathf.Sin(t * d.Speed * 1.37f + d.Phase * 1.7f) * d.Amp.y);
                if (d.G != null && d.Twinkle > 0)
                {
                    var c = d.G.color;
                    c.a = d.BaseAlpha * (1 - d.Twinkle * (0.5f + 0.5f * Mathf.Sin(t * d.Speed * 2.3f + d.Phase * 3f)));
                    d.G.color = c;
                }
            }
            foreach (var p in pulses)
            {
                if (p.T == null) continue;
                float s = 0.5f + 0.5f * Mathf.Sin(t * p.Speed);
                p.T.localScale = Vector3.one * (1 + p.Scale * s);
                if (p.G != null && p.Alpha > 0) { var c = p.G.color; c.a = p.BaseAlpha * (1 - p.Alpha * s); p.G.color = c; }
            }
            for (int i = floaters.Count - 1; i >= 0; i--)
            {
                var f = floaters[i];
                float age = t - f.Born;
                if (f.Rt == null || age > 1.3f) { if (f.Rt != null) Destroy(f.Rt.gameObject); floaters.RemoveAt(i); continue; }
                f.Rt.anchoredPosition = f.Start + new Vector2(0, 90 * (1 - Mathf.Pow(1 - Mathf.Clamp01(age / 1.3f), 3)));
                f.Rt.localScale = Vector3.one * (age < 0.12f ? 0.6f + age / 0.12f * 0.6f : Mathf.Lerp(1.2f, 1f, (age - 0.12f) * 4));
                var c = f.T.color; c.a = Mathf.Clamp01((1.3f - age) / 0.5f); f.T.color = c;
            }
            if (flash != null)
            {
                var fc = flash.color; fc.a = Mathf.Clamp01(0.35f - (t - flashAt) * 0.9f); flash.color = fc;
            }
            if (toast != null)
            {
                var tc = toast.color; tc.a = Mathf.Clamp01(3.2f - (t - toastAt)); toast.color = tc;
            }
            BusyWatchdog();
            HandleKeys();
        }

        // ========================== Keyboard ==========================

        void HandleKeys()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;
            if (kb.f11Key.wasPressedThisFrame) { UnityEngine.Screen.fullScreen = !UnityEngine.Screen.fullScreen; wantFullscreen = UnityEngine.Screen.fullScreen ? 0 : 1; }
            if (introPlaying) return;
            if (run == null)
            {
                if (kb.escapeKey.wasPressedThisFrame && page != Page.MainMenu) { page = Page.MainMenu; Refresh(); }
                else if (page == Page.MainMenu && !confirmNewRun && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                {
                    TapikAudio.Play("click");
                    if (HasSave) ContinueRun(); else page = Page.CharacterSelect;
                    Refresh();
                }
                else if (confirmNewRun && kb.escapeKey.wasPressedThisFrame) { confirmNewRun = false; Refresh(); }
                return;
            }
            if (busy) return;
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (!paused && (selectedCard != null || selectedPotion >= 0 || pileView != null || showLog))
                {
                    selectedCard = null; selectedPotion = -1; pileView = null; showLog = false;
                    Refresh();
                }
                else if (!resolving) TogglePause();
                return;
            }
            if (paused) return;
            if ((kb.iKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame) && run.Choice == null && (run.Combat == null || run.Combat.Pending == null) && !resolving)
            {
                if (pileView == "items") { pileView = null; itemsFocus = -1; } else OpenItems(-1);
                Refresh(); return;
            }
            var c = run.Combat;
            if (run.Screen != Tapik.Core.Screen.Combat || c == null || c.Over || run.Choice != null || c.Pending != null || pileView != null || resolving) return;
            if (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) { EndTurnClick(); return; }
            if (kb.backspaceKey.wasPressedThisFrame) { UnqueueLast(); Refresh(); return; }
            for (int i = 0; i < 10; i++)
            {
                if (!kb[UnityEngine.InputSystem.Key.Digit1 + i].wasPressedThisFrame) continue;
                if (i < handOrder.Count) { ClickCard(handOrder[i]); if (!busy) Refresh(); }
                return;
            }
#endif
        }
    }

    /// <summary>Shows a tooltip while the pointer is over this element.</summary>
    public class TipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public string Text;
        public void OnPointerEnter(PointerEventData e) { if (TapikGame.Instance != null) TapikGame.Instance.ShowTip(Text, (RectTransform)transform); }
        public void OnPointerExit(PointerEventData e) { if (TapikGame.Instance != null) TapikGame.Instance.HideTip(); }
    }

    /// <summary>Smoothly enlarges a card while the pointer is over it.</summary>
    public class CardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public float Scale = 1.08f;
        float target = 1;
        public void OnPointerEnter(PointerEventData e) { target = Scale; }
        public void OnPointerExit(PointerEventData e) { target = 1; }
        void Update()
        {
            float s = Mathf.Lerp(transform.localScale.x, target, 1 - Mathf.Exp(-18 * Time.unscaledDeltaTime));
            transform.localScale = new Vector3(s, s, 1);
        }
    }
}

namespace Tapik.UI
{
    public partial class TapikGame
    {
        string lastBaseKey, lastOverlayKey;

        /// <summary>Fades in what <see cref="Refresh"/> just built, but only when something actually changed:
        /// a new screen fades (and settles from a slight zoom) as a whole; a newly opened overlay (choice, pile,
        /// pause) fades on its own. Rebuilds of the same screen, like every combat action, stay instant.</summary>
        void Transition(string baseKey, string overlayKey, int from, int overlayFrom)
        {
            int start = -1;
            bool zoom = false;
            UpdateMood();
            if (baseKey != lastBaseKey) { ScreenCue(baseKey); start = from; zoom = !baseKey.StartsWith("Combat"); }
            else if (overlayKey != lastOverlayKey && overlayKey != "") start = overlayFrom;
            lastBaseKey = baseKey; lastOverlayKey = overlayKey;
            if (start < 0) return;
            for (int i = start; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c == fx || c.name == "Background") continue;
                var fade = c.gameObject.AddComponent<FadeIn>();
                fade.Zoom = zoom && c.name == "Body";   // the scenery only fades; the content settles in
            }
        }
    }

    /// <summary>Eases a freshly built element in: alpha 0 → 1 and an optional 1.5% zoom settle.</summary>
    public class FadeIn : MonoBehaviour
    {
        public bool Zoom;
        public float Duration = 0.26f;
        CanvasGroup g; float t;

        void Awake() { g = GetComponent<CanvasGroup>(); if (g == null) g = gameObject.AddComponent<CanvasGroup>(); g.alpha = 0; }

        void Update()
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / Duration);
            float e = 1 - (1 - k) * (1 - k) * (1 - k);
            g.alpha = e;
            if (Zoom) { float s = Mathf.Lerp(1.015f, 1f, e); transform.localScale = new Vector3(s, s, 1); }
            if (k >= 1) { if (Zoom) transform.localScale = Vector3.one; Destroy(this); }
        }
    }

    /// <summary>Tactile feedback for every button: eases up a touch on hover and dips when pressed.
    /// It multiplies whatever scale the element already has, so it composes with pulses.</summary>
    public class ButtonFeel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        Button button; bool over, down, init;
        float f = 1; Vector3 baseScale, written;

        void Start()
        {
            if (GetComponent<CardHover>() != null || GetComponent<CardMotion>() != null) { Destroy(this); return; }
            button = GetComponent<Button>();
        }

        public void OnPointerEnter(PointerEventData e) { over = true; if (button == null || button.interactable) TapikAudio.Play("hover"); }
        public void OnPointerExit(PointerEventData e) { over = false; down = false; }
        public void OnPointerDown(PointerEventData e) { down = true; }
        public void OnPointerUp(PointerEventData e) { down = false; }

        void LateUpdate()
        {
            var cur = transform.localScale;
            if (!init || cur != written) baseScale = cur;   // someone else (a pulse, a fade) set the scale this frame
            init = true;
            bool live = button == null || button.interactable;
            float target = !live ? 1 : down ? 0.965f : over ? 1.035f : 1;
            f = Mathf.Lerp(f, target, 1 - Mathf.Exp(-22 * Time.unscaledDeltaTime));
            written = baseScale * f;
            transform.localScale = written;
        }
    }
}

namespace Tapik.UI
{
    public partial class TapikGame
    {
        public const string Studio = "Schrodinger's Code";

        /// <summary>The studio mark: small, quiet, never clickable. On menus it sits in the bottom-right corner
        /// with the version; in a run it sits bottom-centre behind the content, so it never covers a card or button.</summary>
        void Watermark(bool inRun, Transform behind)
        {
            var t = Label(root, (inRun ? "" : "<b>") + Studio.ToUpperInvariant() + (inRun ? "" : "</b>  <color=#ffffff55>v" + Application.version + "</color>"),
                inRun ? 15 : 17, new Color(0.92f, 0.86f, 0.76f, inRun ? 0.22f : 0.42f), inRun ? TextAnchor.LowerCenter : TextAnchor.LowerRight);
            t.name = "Watermark";
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(inRun ? 0.5f : 1, 0); rt.pivot = new Vector2(inRun ? 0.5f : 1, 0);
            rt.sizeDelta = new Vector2(520, 28); rt.anchoredPosition = inRun ? new Vector2(0, 6) : new Vector2(-26, 14);
            t.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.6f);
            if (behind != null) rt.SetSiblingIndex(behind.GetSiblingIndex());
        }
    }
}
