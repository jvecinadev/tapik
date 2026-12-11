// Cinematic intro, played once each time the game starts (set TapikGame.PlayIntro = false to turn it off):
//   1. black, letterboxed; a low gong
//   2. studio card: "isang laro mula sa / SCHRODINGER'S CODE / naghahandog", with a small box emblem
//   3. a tagline fades through the dark
//   4. the logo (Resources/Branding/tapik_intro) rises out of the black with an agung strike, moss light and motes
//   5. the letterbox opens onto the main menu as its music fades in
// Any key, click or tap skips straight to step 5. It is built on the fx layer, which Refresh() keeps, so the menu
// is already built underneath and simply revealed.
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using static Tapik.UI.UIKit;

namespace Tapik.UI
{
    public partial class TapikGame
    {
        public static bool PlayIntro = true;
        bool introPlaying, introSkip;
        float introStarted;

        static Sprite introLogo;

        static Sprite IntroLogo()
        {
            if (introLogo != null) return introLogo;
            var tex = Resources.Load<Texture2D>("Branding/tapik_intro");
            if (tex == null) return null;
            introLogo = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100);
            return introLogo;
        }

        void StartIntro()
        {
            if (!PlayIntro || fx == null) return;
            introPlaying = true; introSkip = false; introStarted = Time.unscaledTime;
            TapikAudio.SetMood(AudioMood.Silent);
            StartCoroutine(IntroRoutine());
        }

        /// <summary>Polled every frame while the intro plays: any key, click or tap skips it.</summary>
        void IntroInput()
        {
            if (!introPlaying || introSkip || Time.unscaledTime - introStarted < 0.4f) return;
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            var touch = UnityEngine.InputSystem.Touchscreen.current;
            if ((kb != null && kb.anyKey.wasPressedThisFrame)
                || (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
                || (touch != null && touch.primaryTouch.press.wasPressedThisFrame))
                introSkip = true;
#endif
        }

        // A tween that stops early when the intro is skipped.
        IEnumerator Phase(float dur, Action<float> step)
        {
            float t0 = Time.unscaledTime;
            while (true)
            {
                if (introSkip) yield break;
                float u = (Time.unscaledTime - t0) / dur;
                if (u >= 1) { step(1); yield break; }
                step(u);
                yield return null;
            }
        }

        IEnumerator Hold(float s) { float t0 = Time.unscaledTime; while (!introSkip && Time.unscaledTime - t0 < s) yield return null; }

        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }

        IEnumerator IntroRoutine()
        {
            var pewter = new Color(0.8f, 0.81f, 0.86f);
            var holder = MakeRect("Intro", fx); Stretch(holder); holder.SetAsLastSibling();
            var all = holder.gameObject.AddComponent<CanvasGroup>();
            var black = Box(holder, Color.black, "Black"); Stretch(black.rectTransform);   // also swallows clicks

            // Letterbox (2.39:1 feel).
            var top = Box(holder, Color.black, "BarTop"); var bot = Box(holder, Color.black, "BarBottom");
            foreach (var bar in new[] { top, bot }) bar.raycastTarget = false;
            var trt = top.rectTransform; trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(1, 1); trt.pivot = new Vector2(0.5f, 1); trt.sizeDelta = new Vector2(0, 140);
            var brt = bot.rectTransform; brt.anchorMin = new Vector2(0, 0); brt.anchorMax = new Vector2(1, 0); brt.pivot = new Vector2(0.5f, 0); brt.sizeDelta = new Vector2(0, 140);

            var skipHint = Label(holder, "Pindutin ang anumang key para laktawan", 17, new Color(1, 1, 1, 0));
            var srt = skipHint.rectTransform; srt.anchorMin = srt.anchorMax = new Vector2(1, 0); srt.pivot = new Vector2(1, 0);
            srt.sizeDelta = new Vector2(520, 30); srt.anchoredPosition = new Vector2(-36, 52); skipHint.alignment = TextAnchor.MiddleRight;
            skipHint.gameObject.AddComponent<LiveTick>().Tick = () =>
            {
                float a = Mathf.Clamp01((Time.unscaledTime - introStarted - 1.2f) / 0.8f) * 0.32f;
                skipHint.color = new Color(1, 1, 1, a);
            };

            // ---------- 1-2. Studio card ----------
            var studio = MakeRect("Studio", holder); Stretch(studio);
            var sg = studio.gameObject.AddComponent<CanvasGroup>(); sg.alpha = 0;
            var emblem = MakeRect("Emblem", studio); Place(emblem, 0.5f, 0.5f, 62, 62, 0, 118);
            var boxImg = RBox(emblem, new Color(0, 0, 0, 0), "Box", 4f); boxImg.raycastTarget = false; Stretch(boxImg.rectTransform);
            Frame(boxImg.transform, pewter, 2);
            var dot = Box(emblem, new Color(0.45f, 0.85f, 0.6f, 1f), "Dot"); dot.sprite = Tex.Disc; dot.raycastTarget = false;
            Place(dot.rectTransform, 0.5f, 0.5f, 12, 12);
            var dotGlow = Box(emblem, new Color(0.45f, 0.85f, 0.6f, 0.35f), "DotGlow"); dotGlow.sprite = Tex.Glow; dotGlow.raycastTarget = false;
            Place(dotGlow.rectTransform, 0.5f, 0.5f, 60, 60);
            // Alive, or not: the dot flickers like an undecided state.
            dot.gameObject.AddComponent<LiveTick>().Tick = () =>
            {
                float f = 0.55f + 0.45f * Mathf.PerlinNoise(Time.unscaledTime * 2.3f, 0.5f);
                dot.color = new Color(0.45f, 0.85f, 0.6f, f); dotGlow.color = new Color(0.45f, 0.85f, 0.6f, 0.35f * f);
            };
            var by = Label(studio, "<i>isang laro mula sa</i>", 22, new Color(0.62f, 0.62f, 0.68f));
            Place(by.rectTransform, 0.5f, 0.5f, 900, 34, 0, 52);
            var studioName = Label(studio, "<b>S C H R O D I N G E R ' S   C O D E</b>", 46, pewter);
            Place(studioName.rectTransform, 0.5f, 0.5f, 1400, 70, 0, 0);
            var presents = Label(studio, "<i>naghahandog</i>", 22, new Color(0.62f, 0.62f, 0.68f));
            Place(presents.rectTransform, 0.5f, 0.5f, 900, 34, 0, -60);
            var ruleL = Box(studio, new Color(pewter.r, pewter.g, pewter.b, 0.5f), "RuleL"); ruleL.raycastTarget = false;
            var ruleR = Box(studio, new Color(pewter.r, pewter.g, pewter.b, 0.5f), "RuleR"); ruleR.raycastTarget = false;
            Place(ruleL.rectTransform, 0.5f, 0.5f, 0, 1, -330, -60); ruleL.rectTransform.pivot = new Vector2(1, 0.5f);
            Place(ruleR.rectTransform, 0.5f, 0.5f, 0, 1, 330, -60); ruleR.rectTransform.pivot = new Vector2(0, 0.5f);
            ruleL.rectTransform.anchoredPosition = new Vector2(-110, -60); ruleR.rectTransform.anchoredPosition = new Vector2(110, -60);

            yield return Hold(0.6f);
            if (!introSkip) TapikAudio.Play("~gong", 0.5f, 0.55f);
            yield return Phase(1.4f, t =>
            {
                float e = Smooth(t);
                sg.alpha = e;
                studio.localScale = Vector3.one * Mathf.Lerp(1.05f, 1f, e);
                ruleL.rectTransform.sizeDelta = new Vector2(260 * e, 1); ruleR.rectTransform.sizeDelta = new Vector2(260 * e, 1);
            });
            yield return Hold(1.7f);
            yield return Phase(0.8f, t => { sg.alpha = 1 - Smooth(t); studio.localScale = Vector3.one * Mathf.Lerp(1f, 0.985f, t); });
            sg.alpha = 0;

            // ---------- 3. Tagline ----------
            var tag = Label(holder, "<i>Sa pagitan ng liwanag at dilim,\nmay naghihintay.</i>", 36, new Color(pewter.r, pewter.g, pewter.b, 0));
            Place(tag.rectTransform, 0.5f, 0.5f, 1200, 120);
            yield return Hold(0.4f);
            if (!introSkip) TapikAudio.Play("~wind", 0.8f, 0.5f);
            yield return Phase(1.1f, t => tag.color = new Color(pewter.r, pewter.g, pewter.b, Smooth(t) * 0.9f));
            yield return Hold(1.3f);
            yield return Phase(0.8f, t => tag.color = new Color(pewter.r, pewter.g, pewter.b, (1 - Smooth(t)) * 0.9f));
            tag.color = new Color(0, 0, 0, 0);

            // ---------- 4. Logo ----------
            var moss = Box(holder, new Color(0.22f, 0.45f, 0.33f, 0), "Moss"); moss.sprite = Tex.Glow; moss.raycastTarget = false;
            Place(moss.rectTransform, 0.5f, 0.52f, 1500, 1100);
            var motes = MakeRect("Motes", holder); Stretch(motes);
            var rnd = new System.Random(7);
            for (int i = 0; i < 46; i++)
            {
                var m = Box(motes, new Color(0.7f, 0.9f, 0.78f, 0), "Mote"); m.sprite = Tex.Disc; m.raycastTarget = false;
                float s = 2f + (float)rnd.NextDouble() * 4f;
                m.rectTransform.anchorMin = m.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); m.rectTransform.sizeDelta = new Vector2(s, s);
                var mote = m.gameObject.AddComponent<IntroMote>();
                mote.Init(rnd, i % 3 == 0 ? new Color(0.95f, 0.85f, 0.6f) : new Color(0.7f, 0.95f, 0.8f));
            }
            var logoHold = MakeRect("Logo", holder); Place(logoHold, 0.5f, 0.5f, 1240, 930);
            var lg = logoHold.gameObject.AddComponent<CanvasGroup>(); lg.alpha = 0;
            var logo = IntroLogo();
            if (logo != null)
            {
                var li = Box(logoHold, Color.white, "Art"); li.sprite = logo; li.preserveAspect = true; li.raycastTarget = false;
                Stretch(li.rectTransform);
            }
            else
            {
                var title = Label(logoHold, "<b>TAPIK</b>\n<size=36>BALIK NG KADILIMAN</size>", 150, pewter);
                Stretch(title.rectTransform);
            }

            if (!introSkip) { TapikAudio.Play("~agung", 0.9f, 1f); TapikAudio.Play("~drum", 0.7f, 0.8f); }
            bool shimmer = false;
            yield return Phase(3.4f, t =>
            {
                float e = 1 - Mathf.Pow(1 - t, 3);
                lg.alpha = Smooth(t * 1.4f);
                logoHold.localScale = Vector3.one * Mathf.Lerp(1.12f, 1f, e);
                moss.color = new Color(0.22f, 0.45f, 0.33f, 0.32f * Smooth(t * 1.2f));
                IntroMote.Fade = Smooth(t * 1.5f);
                if (!shimmer && t > 0.4f) { shimmer = true; TapikAudio.Play("relic", 0.75f, 0.45f); }
            });
            yield return Hold(2.0f);

            // ---------- 5. Into the menu ----------
            introPlaying = false;
            UpdateMood();   // the menu music fades in under the reveal
            float outDur = introSkip ? 0.45f : 1.2f;
            introSkip = false;   // let the outro play to the end
            float logoA = lg.alpha, logoS = logoHold.localScale.x;
            yield return Phase(outDur, t =>
            {
                float e = Smooth(t);
                all.alpha = 1 - e;
                trt.anchoredPosition = new Vector2(0, 140 * e); brt.anchoredPosition = new Vector2(0, -140 * e);
                logoHold.localScale = Vector3.one * Mathf.Lerp(logoS, logoS * 1.04f, e);
                lg.alpha = logoA * (1 - e);
            });
            IntroMote.Fade = 0;
            Destroy(holder.gameObject);
        }
    }

    /// <summary>A drifting ember/mote for the intro's logo reveal; respawns at the bottom when it fades out.</summary>
    public class IntroMote : MonoBehaviour
    {
        public static float Fade;   // global brightness, driven by the intro
        RectTransform rt; Image img; Color col;
        Vector2 vel; float life, maxLife, sway, phase;
        System.Random rnd;

        public void Init(System.Random r, Color c)
        {
            rnd = r; col = c; rt = (RectTransform)transform; img = GetComponent<Image>();
            Respawn(true);
        }

        void Respawn(bool anywhere)
        {
            float x = (float)(rnd.NextDouble() * 2 - 1) * 820;
            float y = anywhere ? (float)(rnd.NextDouble() * 2 - 1) * 480 : -520;
            rt.anchoredPosition = new Vector2(x, y);
            vel = new Vector2((float)(rnd.NextDouble() - 0.5) * 12, 18 + (float)rnd.NextDouble() * 40);
            maxLife = 4 + (float)rnd.NextDouble() * 5; life = anywhere ? (float)rnd.NextDouble() * maxLife : 0;
            sway = 6 + (float)rnd.NextDouble() * 14; phase = (float)rnd.NextDouble() * 6.28f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            life += dt;
            if (life >= maxLife) Respawn(false);
            var p = rt.anchoredPosition + vel * dt;
            p.x += Mathf.Sin(Time.unscaledTime * 0.8f + phase) * sway * dt;
            rt.anchoredPosition = p;
            float a = Mathf.Sin(Mathf.PI * life / maxLife) * 0.75f * Fade;
            img.color = new Color(col.r, col.g, col.b, a);
        }
    }
}
