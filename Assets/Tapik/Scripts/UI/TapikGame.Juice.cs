// Small feedback that makes progress feel earned:
// - the Barya counter in the top bar rolls up or down instead of jumping;
// - every upgrade (rest, Hasa, events, Albularyo...) plays a reveal: the card flips into its upgraded self;
// - cards in a choice overlay pop in one after another the first time it opens.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Tapik.Core;
using UnityEngine;
using UnityEngine.UI;
using static Tapik.UI.UIKit;

namespace Tapik.UI
{
    public partial class TapikGame
    {
        // ---------------- Rolling Barya ----------------

        float shownBarya;
        Run baryaRun;

        void BaryaCounter(Text t)
        {
            if (baryaRun != run) { baryaRun = run; shownBarya = run.Barya; }
            t.text = "<b>" + Mathf.RoundToInt(shownBarya) + "</b>";
            t.gameObject.AddComponent<LiveTick>().Tick = () =>
            {
                if (run == null) return;
                float target = run.Barya;
                if (Mathf.Abs(shownBarya - target) < 0.5f) shownBarya = target;
                else shownBarya = Mathf.MoveTowards(shownBarya, target, Mathf.Max(30f, Mathf.Abs(target - shownBarya) * 3f) * Time.unscaledDeltaTime);
                t.text = "<b>" + Mathf.RoundToInt(shownBarya) + "</b>";
                t.color = shownBarya < target - 0.5f ? new Color(1f, 0.92f, 0.55f) : shownBarya > target + 0.5f ? new Color(1f, 0.6f, 0.5f) : TextMain;
            };
        }

        // ---------------- Upgrade reveal ----------------

        Run upgradeRun;
        readonly HashSet<CardInstance> knownUpgraded = new HashSet<CardInstance>();
        readonly Queue<CardInstance> revealQueue = new Queue<CardInstance>();
        bool revealing;

        /// <summary>Called every frame: notices any deck card that has just been upgraded, by any route.</summary>
        void WatchUpgrades()
        {
            if (run == null) { upgradeRun = null; return; }
            if (upgradeRun != run)
            {
                upgradeRun = run; knownUpgraded.Clear(); revealQueue.Clear();
                foreach (var k in run.Deck) if (k.Upgraded) knownUpgraded.Add(k);
                return;
            }
            foreach (var k in run.Deck)
                if (k.Upgraded && knownUpgraded.Add(k)) revealQueue.Enqueue(k);
            if (!revealing && revealQueue.Count > 0) StartCoroutine(UpgradeReveal(revealQueue.Dequeue()));
        }

        IEnumerator UpgradeReveal(CardInstance k)
        {
            revealing = true;
            const float W = 300, H = 445;
            var holder = MakeRect("UpgradeReveal", fx); Stretch(holder);
            var cg = holder.gameObject.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false; cg.interactable = false; cg.alpha = 0;
            var dim = Box(holder, new Color(0.01f, 0.01f, 0.03f, 0.6f), "Dim"); dim.raycastTarget = false; Stretch(dim.rectTransform);
            var glow = Box(holder, new Color(0.45f, 1f, 0.55f, 0.0f), "Glow"); glow.sprite = Tex.Glow; glow.raycastTarget = false;
            Place(glow.rectTransform, 0.5f, 0.5f, W * 2.6f, H * 2f, 0, 10);

            var spot = MakeRect("Spot", holder); Place(spot, 0.5f, 0.5f, W, H, 0, 10);
            var before = CardView(spot, new CardInstance(k.Def, false), W, H, k.Def.Cost, true, false, null);
            Stretch((RectTransform)before.transform);

            var title = Label(holder, "<b>NA-UPGRADE!</b>", 46, UpgradeGreen);
            Place(title.rectTransform, 0.5f, 0.5f, 800, 70, 0, H * 0.5f + 70);
            Glowing(title, new Color(0, 0, 0, 0.9f));
            title.color = new Color(UpgradeGreen.r, UpgradeGreen.g, UpgradeGreen.b, 0);

            yield return Tween(0.22f, t => { cg.alpha = t; float s = Mathf.Lerp(0.8f, 1f, EaseOut(t)); spot.localScale = new Vector3(s, s, 1); });
            yield return Wait(0.3f);
            yield return Tween(0.13f, t => spot.localScale = new Vector3(1 - t, 1 + t * 0.05f, 1));
            Destroy(before.gameObject);
            var after = CardView(spot, k, W, H, k.BaseCost, true, false, null);
            Stretch((RectTransform)after.transform);
            TapikAudio.Play("buff", 1.15f); TapikAudio.Play("relic", 1.3f, 0.6f);
            Burst(spot, new Color(0.45f, 1f, 0.55f, 0.8f), 2.2f, 0.6f);
            yield return Tween(0.18f, t =>
            {
                spot.localScale = new Vector3(Mathf.Lerp(0, 1.06f, EaseOut(t)), 1.05f - 0.05f * t, 1);
                glow.color = new Color(0.45f, 1f, 0.55f, 0.35f * t);
                title.color = new Color(UpgradeGreen.r, UpgradeGreen.g, UpgradeGreen.b, t);
            });
            yield return Tween(0.15f, t => spot.localScale = Vector3.one * Mathf.Lerp(1.06f, 1f, t));
            yield return Wait(1.1f);
            yield return Tween(0.3f, t => { cg.alpha = 1 - t; spot.localScale = Vector3.one * Mathf.Lerp(1f, 0.92f, t); });
            Destroy(holder.gameObject);
            revealing = false;
        }

        // ---------------- Pop-in for choice cards ----------------

        object poppedFor;

    }

    /// <summary>Scales a freshly shown element in from 85% with a little overshoot, after a delay.</summary>
    public class PopIn : MonoBehaviour
    {
        public float Delay, Duration = 0.32f;
        float t; CanvasGroup g;

        CardHover hover;

        void Awake()
        {
            g = gameObject.GetComponent<CanvasGroup>(); if (g == null) g = gameObject.AddComponent<CanvasGroup>();
            g.alpha = 0; transform.localScale = Vector3.one * 0.85f;
            hover = GetComponent<CardHover>(); if (hover != null) hover.enabled = false;   // both would drive the scale
        }

        void Update()
        {
            if (Delay > 0) { Delay -= Time.unscaledDeltaTime; return; }
            t += Time.unscaledDeltaTime / Duration;
            float k = Mathf.Clamp01(t);
            float back = 1 + 2.2f * Mathf.Pow(k - 1, 3) + 1.2f * Mathf.Pow(k - 1, 2);   // ease-out-back
            float s = Mathf.LerpUnclamped(0.85f, 1f, back);
            transform.localScale = new Vector3(s, s, 1);
            g.alpha = Mathf.Clamp01(k * 2.5f);
            if (k >= 1) { transform.localScale = Vector3.one; g.alpha = 1; if (hover != null) hover.enabled = true; Destroy(this); }
        }
    }
}
