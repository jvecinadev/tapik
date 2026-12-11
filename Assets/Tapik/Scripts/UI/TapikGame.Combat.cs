// The combat screen. Turns are planned, then fought (like Axie Infinity): clicking a card queues it (it rises in
// the hand with its order number), and nothing happens until "Lumaban!" / End Turn, when the queued cards resolve
// one by one with their animations and then the enemies act. Core rules are unchanged: the plan is UI-only and
// each queued card goes through Run.PlayCard when its turn comes.
using System;
using System.Collections.Generic;
using System.Linq;
using Tapik.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Tapik.UI.UIKit;

namespace Tapik.UI
{
    public partial class TapikGame
    {
        class Planned { public CardInstance Card; public Enemy Target; }

        readonly List<Planned> plan = new List<Planned>();
        Combat planCombat;
        bool resolving;                                 // the plan is being played out
        readonly List<CardInstance> handOrder = new List<CardInstance>();
        readonly HashSet<CardInstance> lastShown = new HashSet<CardInstance>();

        /// <summary>Where each hand card was last frame, so a rebuilt hand continues smoothly instead of jumping.</summary>
        internal struct CardPose { public Vector3 Pos; public float Rot, Scale; }
        internal readonly Dictionary<CardInstance, CardPose> cardPose = new Dictionary<CardInstance, CardPose>();
        RectTransform drawStack, discardStack;

        // Hand geometry (canvas pixels).
        internal const float CardW = 240, CardH = 356;

        int PlannedCost { get { var c = run.Combat; return c == null ? 0 : plan.Sum(p => c.CostOf(p.Card)); } }
        int EnergyLeft { get { return run.Combat == null ? 0 : run.Combat.Energy - PlannedCost; } }

        bool CanQueue(CardInstance k, out string why)
        {
            var c = run.Combat;
            if (!c.CanPlay(k, out why)) return false;
            if (c.CostOf(k) > EnergyLeft) { why = "Not enough Energy left this turn (" + EnergyLeft + " left)."; return false; }
            return true;
        }

        // ========================== Build ==========================

        void BuildCombat(RectTransform body)
        {
            var c = run.Combat;
            if (planCombat != c) { plan.Clear(); planCombat = c; lastShown.Clear(); cardPose.Clear(); }
            plan.RemoveAll(p => !c.Hand.Contains(p.Card));
            if (selectedCard != null && (!c.Hand.Contains(selectedCard) || plan.Any(p => p.Card == selectedCard))) selectedCard = null;
            if (selectedPotion >= 0 && run.Potions[selectedPotion] == null) selectedPotion = -1;
            BeginTrack();
            views.Clear(); cardViews.Clear();
            shakeRt = body; shakeHome = body.anchoredPosition;
            bool targeting = !resolving && ((selectedCard != null && selectedCard.Def.Target == TargetMode.Enemy) || selectedPotion >= 0);
            var track = new List<KeyValuePair<Combatant, RectTransform>>();

            // ---- Battlefield ----
            var field = MakeRect("Field", body);
            Anchor(field, 0, 0.38f, 1, 1);

            var pSlot = MakeRect("Player", field);
            Anchor(pSlot, 0.02f, 0, 0.24f, 1);
            track.Add(new KeyValuePair<Combatant, RectTransform>(run.Player, BuildPlayerFigure(pSlot)));

            var eArea = MakeRect("Enemies", field);
            Anchor(eArea, 0.28f, 0, 0.98f, 1);
            var eRow = HRow(eArea, 20, TextAnchor.LowerCenter);
            Stretch((RectTransform)eRow.transform);
            foreach (var e in c.Alive.ToList())
                track.Add(new KeyValuePair<Combatant, RectTransform>(e, BuildEnemyFigure(eRow.transform, e, targeting)));
            Canvas.ForceUpdateCanvases();
            PlanMarkers();

            // ---- Log (toggle) ----
            var logBtn = Btn(field, null, new Color(0.14f, 0.11f, 0.18f, 0.9f), Do(() => showLog = !showLog));
            var lbr = (RectTransform)logBtn.transform; lbr.anchorMin = lbr.anchorMax = new Vector2(1, 1); lbr.pivot = new Vector2(1, 1);
            lbr.sizeDelta = new Vector2(64, 52); lbr.anchoredPosition = Vector2.zero;
            Icon(logBtn.transform, Icons.Cards, new Color(0.85f, 0.8f, 0.7f, showLog ? 1 : 0.7f), 30);
            Tip(logBtn, "Combat log");
            if (showLog)
            {
                var logImg = RBox(field, Shadow, "Log");
                var lrt = logImg.rectTransform; lrt.anchorMin = new Vector2(0.72f, 0.05f); lrt.anchorMax = new Vector2(1, 1); lrt.offsetMin = Vector2.zero; lrt.offsetMax = new Vector2(0, -60);
                var lines = c.LogLines.Skip(Math.Max(0, c.LogLines.Count - 16));
                var logT = Label(logImg.transform, string.Join("\n", lines.ToArray()), 18, TextDim, TextAnchor.LowerLeft, true);
                Stretch(logT.rectTransform, 14, 10, 14, 10);
            }

            // ---- Prompt ----
            string prompt = null;
            if (targeting) prompt = "<b>Choose a target for " + (selectedPotion >= 0 ? run.Potions[selectedPotion].Name : selectedCard.Name) + "</b>   <size=20><color=#bbb>Esc to cancel</color></size>";
            else if (resolving) prompt = null;
            else if (plan.Count == 0 && c.Pending == null) prompt = "<color=#d9cdb8>Piliin ang mga baraha — lahat ay titira kapag pinindot ang </color><b><color=#f2c75a>Lumaban!</color></b>";
            if (prompt != null)
            {
                var pr = Label(field, prompt, targeting ? 28 : 22, targeting ? Gold : TextMain);
                Anchor(pr.rectTransform, 0.2f, 0.93f, 0.8f, 1f);
                Glowing(pr, new Color(0, 0, 0, 0.9f));
            }

            BuildCombatControls(c);
            BuildHand(c);

            // Floating numbers for HP / Kalasag changes since the last frame drawn.
            foreach (var kv in track) TrackHp(kv.Key, kv.Value);
        }

        /// <summary>Small numbered badges over each enemy, one per queued card aimed at it.</summary>
        void PlanMarkers()
        {
            for (int i = 0; i < plan.Count; i++)
            {
                var p = plan[i];
                if (p.Card.Def.Target != TargetMode.Enemy || p.Target == null) continue;
                var v = ViewOf(p.Target);
                if (v == null) continue;
                int n = plan.Take(i).Count(q => q.Target == p.Target && q.Card.Def.Target == TargetMode.Enemy);
                var b = Box(v.Fig, new Color(0.75f, 0.18f, 0.14f), "PlanMark"); b.sprite = Tex.Disc; b.raycastTarget = false;
                var rt = b.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1); rt.sizeDelta = new Vector2(44, 44);
                rt.anchoredPosition = new Vector2(-40 + n * 40, 10);
                Icon(b.transform, Icons.Ring, Gold, 44);
                var t = Label(b.transform, "<b>" + (i + 1) + "</b>", 22, Color.white); Stretch(t.rectTransform);
                AddPulse(b, 0.08f, 0, 3 + i * 0.3f);
            }
        }

        void BuildCombatControls(Combat c)
        {
            int maxEnergy = 3 + run.Relics.Count(r => r.Rarity == RelicRarity.Boss);
            int left = EnergyLeft;

            // Draw pile (left) and discard pile (right): stacks of card backs.
            drawStack = PileStack("draw", c.DrawPile.Count, new Vector2(0, 0), new Vector2(118, 112), 1f,
                "<b>Draw pile</b>\nYou draw from here each turn.");
            discardStack = PileStack("discard", c.Discard.Count, new Vector2(1, 0), new Vector2(-118, 112), 0.55f,
                "<b>Discard pile</b>\nShuffled back into the draw pile when that runs out.");
            var ex = Btn(root, null, new Color(0.14f, 0.11f, 0.18f, 0.92f), Do(() => pileView = "exhaust"));
            var ert = (RectTransform)ex.transform; ert.anchorMin = ert.anchorMax = new Vector2(1, 0); ert.sizeDelta = new Vector2(86, 50); ert.anchoredPosition = new Vector2(-236, 52);
            var eic = Icon(ex.transform, Icons.Cross, new Color(0.85f, 0.7f, 0.9f), 26).rectTransform; eic.anchorMin = eic.anchorMax = new Vector2(0.3f, 0.5f);
            var etx = Label(ex.transform, "<b>" + c.ExhaustPile.Count + "</b>", 22, TextMain); Anchor(etx.rectTransform, 0.5f, 0, 0.95f, 1);
            Tip(ex, "<b>Maubos</b>\nExhausted cards are gone until the combat ends.\n<color=#8f8a86>Click to view.</color>");

            // Energy orb.
            var orb = MakeRect("Energy", root);
            orb.anchorMin = orb.anchorMax = new Vector2(0, 0); orb.sizeDelta = new Vector2(150, 150); orb.anchoredPosition = new Vector2(285, 112);
            var og = Box(orb, new Color(1f, 0.6f, 0.2f, left > 0 ? 0.5f : 0.1f), "Glow"); og.sprite = Tex.Glow; og.raycastTarget = false;
            Place(og.rectTransform, 0.5f, 0.5f, 230, 230);
            if (left > 0) AddPulse(og, 0.08f, 0.3f, 2.2f);
            var od = Box(orb, left > 0 ? new Color(0.98f, 0.66f, 0.22f) : new Color(0.35f, 0.3f, 0.3f), "Orb"); od.sprite = Tex.Disc;
            Place(od.rectTransform, 0.5f, 0.5f, 124, 124);
            var hi = Box(od.transform, new Color(1, 1, 0.9f, 0.45f), "Hi"); hi.sprite = Tex.Glow; hi.raycastTarget = false; Place(hi.rectTransform, 0.36f, 0.68f, 70, 50);
            Icon(od.transform, Icons.Ring, new Color(0.5f, 0.2f, 0.05f, 0.8f), 124);
            var et = Label(od.transform, "<b>" + left + "<size=24>/" + maxEnergy + "</size></b>", 42, new Color(0.2f, 0.07f, 0.02f));
            Stretch(et.rectTransform);
            Tip(od, "<b>Energy</b>\nEach queued card spends its cost. Refills at the start of each turn." + (plan.Count > 0 ? "\n<color=#f2c75a>Queued: " + PlannedCost + "</color>" : ""));

            // End turn / fight.
            bool fight = plan.Count > 0;
            string why;
            bool anyQueueable = c.Hand.Any(h => !plan.Any(p => p.Card == h) && CanQueue(h, out why));
            string label = fight ? "<b>Lumaban!</b>\n<size=17><color=#ffe2b0>" + plan.Count + " baraha  ·  [E]</color></size>"
                                 : "<b>Tapusin</b>\n<size=17><color=#e8c9a8>end turn  ·  [E]</color></size>";
            var end = Btn(root, label, fight ? new Color(0.72f, 0.2f, 0.12f) : new Color(0.32f, 0.2f, 0.24f), Do(EndTurnClick), 32, c.Pending == null && !resolving);
            var ent = (RectTransform)end.transform; ent.anchorMin = ent.anchorMax = new Vector2(1, 0); ent.sizeDelta = new Vector2(240, 100); ent.anchoredPosition = new Vector2(-150, 292);
            Frame(end.transform, fight || !anyQueueable ? Gold : GoldDim, fight ? 3 : 1.5f);
            if ((fight || !anyQueueable) && c.Pending == null && !resolving)
            {
                var eg = Box(end.transform, new Color(1f, 0.55f, 0.2f, 0.35f), "Glow"); eg.sprite = Tex.Glow; eg.raycastTarget = false;
                Stretch(eg.rectTransform, -50, -50, -50, -50); eg.transform.SetAsFirstSibling();
                AddPulse(eg, 0.06f, 0.5f, 3.5f);
            }
            Tip(end, fight ? "Play your queued cards in order, then the enemies act." : "End your turn. Enemies then act as their intents show.");
        }

        RectTransform PileStack(string pile, int n, Vector2 anchor, Vector2 pos, float bright, string tip)
        {
            var b = Btn(root, null, new Color(0, 0, 0, 0), Do(() => pileView = pile));
            var rt = (RectTransform)b.transform; rt.anchorMin = rt.anchorMax = anchor; rt.sizeDelta = new Vector2(124, 170); rt.anchoredPosition = pos;
            var back = Art("back_0");
            int layers = n == 0 ? 0 : Math.Min(3, 1 + n / 6);
            for (int i = 0; i < Math.Max(1, layers); i++)
            {
                var img = n == 0 ? RBox(b.transform, new Color(1, 1, 1, 0.06f), "Empty") : CardBackImage(b.transform, back, bright);
                var irt = img.rectTransform; irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.5f); irt.sizeDelta = new Vector2(108, 150);
                irt.anchoredPosition = new Vector2(-i * 3, i * 4); irt.localEulerAngles = new Vector3(0, 0, (i - 1) * 3);
                img.raycastTarget = false;
            }
            var badge = Box(b.transform, new Color(0.08f, 0.05f, 0.1f, 0.95f), "Count"); badge.sprite = Tex.Disc; badge.raycastTarget = false;
            var brt = badge.rectTransform; brt.anchorMin = brt.anchorMax = new Vector2(pile == "draw" ? 1 : 0, 0); brt.sizeDelta = new Vector2(50, 50); brt.anchoredPosition = new Vector2(pile == "draw" ? -8 : 8, 10);
            Icon(badge.transform, Icons.Ring, GoldDim, 50);
            var t = Label(badge.transform, "<b>" + n + "</b>", 22, TextMain); Stretch(t.rectTransform);
            Tip(b, tip + "\n<color=#8f8a86>Click to view.</color>");
            return rt;
        }

        static Image CardBackImage(Transform parent, Sprite back, float bright)
        {
            if (back != null)
            {
                var img = Box(parent, new Color(bright, bright, bright, 1), "Back"); img.sprite = back; img.raycastTarget = false;
                return img;
            }
            // Drawn fallback: a dark violet back with a teal rim and moon.
            var r = RBox(parent, new Color(0.25f * bright, 0.08f * bright, 0.3f * bright), "Back"); r.raycastTarget = false;
            var ring = Box(r.transform, new Color(0.3f, 0.85f, 0.75f, 0.9f), "Rim"); ring.sprite = Icons.RoundedRing(4); ring.type = Image.Type.Sliced; ring.raycastTarget = false;
            Stretch(ring.rectTransform, 5, 5, 5, 5);
            var moon = Icon(r.transform, Icons.Ring, new Color(0.3f, 0.85f, 0.75f, 0.8f), 60);
            return r;
        }

        // ========================== Hand ==========================

        void BuildHand(Combat c)
        {
            var handRt = MakeRect("Hand", root);
            handRt.anchorMin = handRt.anchorMax = new Vector2(0.5f, 0); handRt.pivot = new Vector2(0.5f, 0);
            handRt.sizeDelta = new Vector2(1120, 10); handRt.anchoredPosition = new Vector2(-10, 0);
            var fan = handRt.gameObject.AddComponent<HandFan>();
            fan.Width = 1120;

            handOrder.Clear();
            handOrder.AddRange(c.Hand);
            var back = Art("back_0");
            Vector3 deckWorld = Center(drawStack);
            int dealt = 0;
            for (int i = 0; i < handOrder.Count; i++)
            {
                var k = handOrder[i];
                int qi = plan.FindIndex(p => p.Card == k);
                string why;
                bool queued = qi >= 0;
                bool canQ = CanQueue(k, out why);
                bool playable = queued || (!resolving && canQ);
                var cv = CardView(handRt, k, CardW, CardH, c.CostOf(k), playable, k == selectedCard || queued, Do(() => ClickCard(k)));
                var hover = cv.GetComponent<CardHover>(); if (hover != null) DestroyImmediate(hover);
                var rt = (RectTransform)cv.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0); rt.pivot = new Vector2(0.5f, 0); rt.sizeDelta = new Vector2(CardW, CardH);
                cardViews[k] = rt;

                if (queued)
                {
                    var bd = Box(rt, new Color(0.7f, 0.16f, 0.1f), "Order"); bd.sprite = Tex.Disc; bd.raycastTarget = false;
                    var brt = bd.rectTransform; brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1); brt.sizeDelta = new Vector2(58, 58); brt.anchoredPosition = new Vector2(0, 18);
                    Icon(bd.transform, Icons.Ring, Gold, 58);
                    var bt = Label(bd.transform, "<b>" + (qi + 1) + "</b>", 30, Color.white); Stretch(bt.rectTransform);
                }
                if (i < 10)
                {
                    var key = Label(rt, (i == 9 ? 0 : i + 1).ToString(), 16, new Color(1, 1, 1, 0.4f));
                    var krt = key.rectTransform; krt.anchorMin = krt.anchorMax = new Vector2(0.5f, 0); krt.sizeDelta = new Vector2(30, 20); krt.anchoredPosition = new Vector2(0, 14);
                }
                if (!playable && why != null && !resolving) Tip(cv, "<color=#ff8a80>" + why + "</color>");
                else if (queued) Tip(cv, "<color=#f2c75a>Queued #" + (qi + 1) + "</color>  ·  click to take it back");

                var backImg = CardBackImage(rt, back, 1);
                Stretch(backImg.rectTransform);
                backImg.gameObject.SetActive(false);

                var m = cv.gameObject.AddComponent<CardMotion>();
                m.Card = k; m.Fan = fan; m.Back = backImg.gameObject; m.Lifted = queued; m.Selected = k == selectedCard;
                CardPose pose;
                if (lastShown.Contains(k) && cardPose.TryGetValue(k, out pose))
                {
                    rt.position = pose.Pos; rt.localEulerAngles = new Vector3(0, 0, pose.Rot); m.CurScale = pose.Scale;
                }
                else
                {
                    // Newly drawn: start face down on the draw pile and fly in, flipping on the way.
                    rt.position = deckWorld; rt.localEulerAngles = new Vector3(0, 0, 18); m.CurScale = 0.42f;
                    m.Flip = 0; m.Delay = dealt * 0.09f;
                    backImg.gameObject.SetActive(true);
                    dealt++;
                }
                fan.Cards.Add(m);
            }
            fan.Layout(true);
            lastShown.Clear();
            foreach (var k in handOrder) lastShown.Add(k);
        }

        // ========================== Input ==========================

        void ClickCard(CardInstance k)
        {
            if (resolving) return;
            var c = run.Combat;
            selectedPotion = -1;
            int qi = plan.FindIndex(p => p.Card == k);
            if (qi >= 0) { plan.RemoveAt(qi); if (selectedCard == k) selectedCard = null; TapikAudio.Play("card_flip", 0.85f); return; }
            if (selectedCard == k) { selectedCard = null; TapikAudio.Play("card_flip", 0.85f); return; }
            string why;
            if (!CanQueue(k, out why)) { Toast(why); return; }
            if (k.Def.Target == TargetMode.Enemy && c.Alive.Count() > 1) { selectedCard = k; TapikAudio.Play("card_flip", 1.15f); return; }
            selectedCard = null;
            plan.Add(new Planned { Card = k, Target = k.Def.Target == TargetMode.Enemy ? c.Alive.FirstOrDefault() : null });
            TapikAudio.Play("card_play", 1f + plan.Count * 0.04f);
        }

        void ClickEnemy(Enemy e)
        {
            if (resolving) return;
            if (selectedPotion >= 0) { int slot = selectedPotion; selectedPotion = -1; StartUsePotion(slot, e); return; }
            if (selectedCard != null) { plan.Add(new Planned { Card = selectedCard, Target = e }); selectedCard = null; TapikAudio.Play("card_play", 1f + plan.Count * 0.04f); }
        }

        void UnqueueLast() { if (!resolving && plan.Count > 0) plan.RemoveAt(plan.Count - 1); }

        void EndTurnClick()
        {
            if (busy || resolving || run.Combat == null || run.Combat.Pending != null) return;
            selectedCard = null; selectedPotion = -1;
            StartCoroutine(ResolveTurnRoutine());
        }
    }

    /// <summary>Lays out the hand as a fan: cards overlap on an arc, a hovered card rises and straightens while its
    /// neighbours make room, queued cards stay raised. CardMotion eases each card toward its target.</summary>
    public class HandFan : MonoBehaviour
    {
        public readonly List<CardMotion> Cards = new List<CardMotion>();
        public float Width = 1100;
        public CardMotion Hovered;
        const float Rest = 0.92f, HoverScale = 1.3f, RestY = -46, LiftY = 34, HoverY = 18;

        public void Layout(bool force = false)
        {
            Cards.RemoveAll(m => m == null);
            int n = Cards.Count;
            if (n == 0) return;
            float w = TapikGame.CardW * Rest;
            float spacing = n > 1 ? Mathf.Min(w * 0.96f, (Width - w) / (n - 1)) : 0;
            int h = Hovered != null ? Cards.IndexOf(Hovered) : -1;
            for (int i = 0; i < n; i++)
            {
                var m = Cards[i];
                float off = i - (n - 1) / 2f;
                float x = off * spacing;
                float y = RestY - off * off * 3.2f;
                float rot = -off * Mathf.Min(3.2f, 20f / n);
                float s = Rest;
                if (m.Lifted || m.Selected) { y = LiftY - off * off * 1.5f; s = 0.97f; }
                if (h >= 0 && i != h)
                {
                    int d = i - h;
                    x += Mathf.Sign(d) * 70f / Mathf.Abs(d);
                }
                if (i == h) { y = HoverY; rot = 0; s = HoverScale; }
                m.Pos = new Vector2(x, y); m.Rot = rot; m.Scale = s;
            }
            // Draw order: left to right, the hovered card on top.
            for (int i = 0; i < n; i++) Cards[i].transform.SetSiblingIndex(i);
            if (Hovered != null) Hovered.transform.SetAsLastSibling();
        }

        public void SetHover(CardMotion m, bool on)
        {
            if (on) { if (Hovered != m) TapikAudio.Play("hover", 1.25f, 0.8f); Hovered = m; }
            else if (Hovered == m) Hovered = null;
            Layout();
        }
    }

    /// <summary>Eases a hand card toward the target HandFan sets, and plays the draw flip (back to face).</summary>
    public class CardMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public CardInstance Card;
        public HandFan Fan;
        public GameObject Back;
        public Vector2 Pos;
        public float Rot, Scale = 1, CurScale = 1;
        public float Flip = 1;          // 0 = showing the back, 1 = face up
        public float Delay;             // wait before flying in (staggered dealing)
        bool dealSound;
        public bool Lifted, Selected;
        RectTransform rt;

        void Awake() { rt = (RectTransform)transform; }

        public void OnPointerEnter(PointerEventData e) { if (Fan != null && Delay <= 0) Fan.SetHover(this, true); }
        public void OnPointerExit(PointerEventData e) { if (Fan != null) Fan.SetHover(this, false); }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (Delay > 0) { Delay -= dt; Apply(); return; }
            if (!dealSound) { dealSound = true; if (Flip < 1) TapikAudio.Play("card_draw", 1f + UnityEngine.Random.Range(-0.05f, 0.08f), 0.8f); }
            float k = 1 - Mathf.Exp(-13f * dt);
            rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, Pos, k);
            float z = Mathf.LerpAngle(rt.localEulerAngles.z, Rot, k);
            rt.localEulerAngles = new Vector3(0, 0, z);
            CurScale = Mathf.Lerp(CurScale, Scale, k);
            if (Flip < 1) Flip = Mathf.MoveTowards(Flip, 1, dt * 2.4f);
            Apply();
        }

        void Apply()
        {
            float fx = Mathf.Abs(Mathf.Cos(Flip * Mathf.PI));
            if (Back != null && Back.activeSelf != (Flip < 0.5f)) Back.SetActive(Flip < 0.5f);
            rt.localScale = new Vector3(CurScale * Mathf.Max(0.03f, fx), CurScale * (1 + 0.08f * (1 - fx)), 1);
            var g = TapikGame.Instance;
            if (g != null && Card != null)
                g.cardPose[Card] = new TapikGame.CardPose { Pos = rt.position, Rot = rt.localEulerAngles.z, Scale = CurScale };
        }
    }
}
