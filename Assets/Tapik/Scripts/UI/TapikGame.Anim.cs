// Combat animation. Core resolves an action instantly and records what happened in Combat.Events; this file
// replays those events in order before the screen is rebuilt: cards fly, fighters lunge, slashes and impacts
// land, numbers pop, shields flare, the dead dissolve. Input is ignored while `busy`.
using System;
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
        /// <summary>A fighter on screen: Fig is placed by the layout; Act is the inner rect that animations move.
        /// Body is the visible figure inside Act (squashed and stretched by attack / Kalasag poses); Skin is its
        /// main image (tinted, and copied for afterimages). Either may be null.</summary>
        class FighterView
        {
            public RectTransform Fig, Act, Body;
            public Graphic Skin;
            public Color SkinBase = Color.white;
            public RiggedSprite Rig { get { return Skin as RiggedSprite; } }
            public void SetBody(RectTransform body, Graphic skin) { Body = body; Skin = skin; if (skin != null) SkinBase = skin.color; }
        }

        readonly Dictionary<Combatant, FighterView> views = new Dictionary<Combatant, FighterView>();
        readonly Dictionary<CardInstance, RectTransform> cardViews = new Dictionary<CardInstance, RectTransform>();
        RectTransform shakeRt;       // the combat body, shaken on heavy hits
        Vector2 shakeHome;
        bool busy;                   // an animation is playing: clicks and keys are ignored


        FighterView ViewOf(Combatant c) { FighterView v; return c != null && views.TryGetValue(c, out v) && v.Act != null ? v : null; }

        float Px { get { return root.lossyScale.x; } }   // world units per canvas pixel

        // ========================== Entry points ==========================

        /// <summary>"Lumaban!": play every queued card in order, then (unless new cards were drawn) the enemies act.</summary>
        IEnumerator ResolveTurnRoutine()
        {
            busy = true; resolving = true; HideTip(); selectedCard = null; selectedPotion = -1;
            var c = run.Combat;
            var before = new HashSet<CardInstance>(c.Hand);
            var queue = plan.ToList();
            if (queue.Count > 0) { TapikAudio.Play("turn", 1.26f); yield return Banner("Lumaban!", Gold, 0.3f); }

            foreach (var pl in queue)
            {
                c = run.Combat;
                if (c == null || c.Over || run.Screen != Tapik.Core.Screen.Combat) break;
                plan.Remove(pl);
                if (!c.Hand.Contains(pl.Card)) continue;
                string why;
                if (!c.CanPlay(pl.Card, out why))
                {
                    Toast(pl.Card.Name + ": " + why);
                    RectTransform rt;
                    if (cardViews.TryGetValue(pl.Card, out rt) && rt != null) StartCoroutine(Shake(rt, 10, 0.3f));
                    yield return Wait(0.35f);
                    continue;
                }
                var target = pl.Target != null && !pl.Target.Dead ? pl.Target : c.Alive.FirstOrDefault();
                yield return ResolveCard(pl.Card, target);
                SyncTrack();

                // A card that asks for a choice (pick a card...): let the player answer, then carry on.
                if (run.Combat != null && run.Combat.Pending != null)
                {
                    busy = false; Refresh();
                    while (run.Combat != null && run.Combat.Pending != null) yield return null;
                    busy = true; Refresh();
                    yield return null;
                }
            }
            plan.Clear();

            c = run.Combat;
            if (run.Screen != Tapik.Core.Screen.Combat || c == null || c.Over) { resolving = false; FinishAnimation(); yield break; }

            // Effects drew new cards that can still be played: give the player another planning step.
            string w;
            bool fresh = queue.Count > 0 && c.Hand.Any(h => !before.Contains(h) && c.CanPlay(h, out w));
            if (fresh)
            {
                resolving = false; FinishAnimation();
                Toast("May bagong baraha! Maglaro pa, o pindutin ang Tapusin.");
                yield break;
            }
            yield return EnemyPhase();
        }

        /// <summary>One card: it flies out of the hand, the player lunges for attacks, the effect lands, events replay.</summary>
        IEnumerator ResolveCard(CardInstance k, Enemy target)
        {
            var c = run.Combat;
            var pv = ViewOf(run.Player);
            bool attack = k.Def.Type == CardType.Attack;
            var tv = k.Def.Target == TargetMode.Enemy ? ViewOf(target) : null;

            Vector3 dest;
            var aliveViews = c.Alive.Select(e => ViewOf(e)).Where(v => v != null).ToList();
            TapikAudio.Play("card_draw", 0.8f);
            if (tv != null) dest = Center(tv.Act);
            else if (attack && aliveViews.Count > 0) dest = aliveViews.Select(v => Center(v.Act)).Aggregate((a, b) => a + b) / aliveViews.Count;
            else dest = pv != null ? Center(pv.Act) : root.position;

            bool lunge = attack && pv != null;
            RectTransform cardRt;
            if (cardViews.TryGetValue(k, out cardRt) && cardRt != null)
                yield return FlyCard(cardRt, lunge ? Center(pv.Act) : dest, !lunge && tv != null);

            bool done = false;
            Action resolve = () =>
            {
                c.Events.Clear();
                run.PlayCard(k, target);
                StartCoroutine(Then(PlayEvents(c.Events.ToList(), false), () => done = true));
            };
            if (lunge)
            {
                var targets = tv != null ? new List<Vector3> { Center(tv.Act) } : aliveViews.Select(v => Center(v.Act)).ToList();
                yield return PlayerAttack(pv, targets, dest, resolve);   // per-character attack (TapikGame.Attacks.cs)
            }
            else resolve();
            while (!done) yield return null;
        }

        IEnumerator EnemyPhase()
        {
            busy = true; resolving = true;
            var c = run.Combat;
            int i = 0;
            foreach (var k in c.Hand.ToList())
            {
                RectTransform rt;
                if (cardViews.TryGetValue(k, out rt) && rt != null) StartCoroutine(Discard(rt, i++ * 0.05f));
            }
            TapikAudio.Play("enemy_turn");
            yield return Banner("Turno ng Kaaway", new Color(1f, 0.45f, 0.38f), 0.7f);
            c.Events.Clear();
            run.EndTurn();
            yield return PlayEvents(c.Events.ToList(), true);
            bool stillFighting = run.Screen == Tapik.Core.Screen.Combat && run.Combat != null && !run.Combat.Over;
            resolving = false;
            FinishAnimation();
            if (stillFighting) { TapikAudio.Play("turn"); StartCoroutine(Banner("Iyong Turno", Gold, 0.6f)); }
        }

        IEnumerator Then(IEnumerator first, Action after) { yield return first; after(); }

        float busySince;

        /// <summary>Called every frame: if an animation ever fails part-way, give control back instead of locking input.</summary>
        void BusyWatchdog()
        {
            if (!busy) { busySince = Time.unscaledTime; return; }
            if (Time.unscaledTime - busySince > 45) { busy = false; resolving = false; Debug.LogWarning("Tapik: combat animation timed out."); SyncTrack(); Refresh(); }
        }

        void StartUsePotion(int slot, Enemy target) { StartCoroutine(UsePotionRoutine(slot, target)); }

        IEnumerator UsePotionRoutine(int slot, Enemy target)
        {
            busy = true; HideTip(); selectedCard = null;
            var c = run.Combat;
            var pv = ViewOf(run.Player);
            if (pv != null) { Burst(pv.Act, new Color(0.7f, 0.9f, 1f, 0.6f), 1.5f, 0.35f); yield return Pop(pv.Act, 1.06f, 0.2f); }
            c.Events.Clear();
            run.UsePotion(slot, target);
            yield return PlayEvents(c.Events.ToList(), false);
            FinishAnimation();
        }

        void FinishAnimation()
        {
            if (run.Combat != null) run.Combat.Events.Clear();
            SyncTrack();
            busy = false;
            Refresh();
        }

        /// <summary>The events already showed every HP change: mark them seen so Refresh adds no duplicate numbers.</summary>
        void SyncTrack()
        {
            foreach (var kv in views) { lastHp[kv.Key] = kv.Key.Hp; lastBlock[kv.Key] = kv.Key.Block; }
        }

        // ========================== Event replay ==========================

        IEnumerator PlayEvents(List<CombatEvent> evs, bool enemyTurn)
        {
            foreach (var ev in evs)
            {
                var tv = ViewOf(ev.Target);
                switch (ev.Kind)
                {
                    case CombatEventKind.EnemyAct:
                        var av = ViewOf(ev.Actor);
                        if (av != null) yield return Pop(av.Act, 1.1f, 0.16f);
                        break;

                    case CombatEventKind.Attack:
                        var atk = ViewOf(ev.Actor);
                        var e2 = ev;
                        TapikAudio.Play("swing", atk != null && atk.Fig != null && ev.Actor is Enemy ? 0.85f : 1.05f);
                        if (atk != null && tv != null) yield return Lunge(atk.Act, Center(tv.Act), () => Impact(ViewOf(e2.Target), e2, true), false);
                        else Impact(tv, ev, true);
                        yield return Wait(0.12f);
                        break;

                    case CombatEventKind.Hit:
                        // The player's damage on an enemy gets the character's own impact (claws, fire, orbs...).
                        bool mine = !enemyTurn && ev.Target is Enemy;
                        if (mine && ev.Amount > 0) PlayerHitFx(tv);
                        Impact(tv, ev, !enemyTurn && !mine);
                        yield return Wait(enemyTurn ? 0.25f : 0.13f);
                        break;

                    case CombatEventKind.Block:
                        TapikAudio.Play("block");
                        if (tv != null)
                        {
                            StartCoroutine(Brace(tv, !(ev.Target is Enemy)));
                            SpawnFloater(tv.Fig, "+" + ev.Amount, BlockCol, 70);
                        }
                        yield return Wait(tv != null ? 0.34f : 0.2f);
                        break;

                    case CombatEventKind.Heal:
                        TapikAudio.Play("heal");
                        if (tv != null) { Burst(tv.Act, new Color(0.4f, 1f, 0.5f, 0.7f), 1.6f, 0.45f); SpawnFloater(tv.Fig, "+" + ev.Amount, Good); }
                        yield return Wait(0.18f);
                        break;

                    case CombatEventKind.Status:
                        if (tv != null)
                        {
                            bool bad = StatusInfo.IsDebuff(ev.Status);
                            TapikAudio.Play(bad ? "debuff" : "buff");
                            Color sc = bad ? new Color(0.75f, 0.45f, 1f) : new Color(0.45f, 1f, 0.55f);
                            Burst(tv.Act, new Color(sc.r, sc.g, sc.b, 0.55f), 1.3f, 0.4f);
                            RingWave(tv.Act, sc);
                            SpawnFloater(tv.Fig, (ev.Status == Status.NakaUgat ? "Naka-ugat" : ev.Status.ToString()) + " " + ev.Amount, sc, 0, 34);
                        }
                        yield return Wait(0.16f);
                        break;

                    case CombatEventKind.Death:
                        TapikAudio.Play("death");
                        if (tv != null) StartCoroutine(Dissolve(tv));
                        yield return Wait(0.35f);
                        break;

                    case CombatEventKind.Summon:
                        TapikAudio.Play("summon");
                        yield return Wait(0.2f);
                        break;
                }
            }
            yield return Wait(0.3f);
        }

        /// <summary>A hit landing on a fighter: slash, flash, shake, number; the player's screen reddens and shakes.</summary>
        void Impact(FighterView v, CombatEvent ev, bool slash)
        {
            if (v == null) return;
            bool onPlayer = ev.Target == run.Player;
            if (ev.Amount > 0) TapikAudio.Play(ev.Amount >= 15 ? "hit_heavy" : "hit", onPlayer ? 0.9f : 1f);
            else if (ev.Blocked > 0) TapikAudio.Play("block", 1.1f);
            if (ev.Amount > 0)
            {
                if (slash) Slash(v.Act, onPlayer ? new Color(1f, 0.35f, 0.25f) : new Color(1f, 0.95f, 0.8f));
                Burst(v.Act, new Color(1f, 1f, 1f, 0.8f), 1.1f, 0.22f);
                StartCoroutine(Shake(v.Act, 14 + Mathf.Min(ev.Amount, 20), 0.3f));
                SpawnFloater(v.Fig, "-" + ev.Amount, DamageCol);
                if (onPlayer) { Flash(); StartCoroutine(Shake(shakeRt, 6 + Mathf.Min(ev.Amount, 16) * 0.8f, 0.3f)); }
            }
            else if (ev.Blocked > 0)
            {
                ShieldBurst(v);
                SpawnFloater(v.Fig, "Blocked", BlockCol, 0, 40);
                StartCoroutine(Shake(v.Act, 6, 0.18f));
                StartCoroutine(Guard(v));
            }
        }

        // ========================== Motions ==========================

        static float EaseOut(float t) { return 1 - (1 - t) * (1 - t) * (1 - t); }
        static float EaseIn(float t) { return t * t * t; }

        IEnumerator Tween(float dur, Action<float> step)
        {
            float t0 = Time.unscaledTime;
            while (true)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - t0) / dur);
                step(t);
                if (t >= 1) yield break;
                yield return null;
            }
        }

        IEnumerator Wait(float s) { float t0 = Time.unscaledTime; while (Time.unscaledTime - t0 < s) yield return null; }

        static Vector3 Center(RectTransform rt) { return rt.TransformPoint(rt.rect.center); }

        /// <summary>Wind up (crouch back), dash toward the target stretched and leaving afterimages, call
        /// <paramref name="impact"/> with a squash on contact, then spring back with a little wobble.</summary>
        IEnumerator Lunge(RectTransform act, Vector3 targetWorld, Action impact, bool player, float[] wind = null, float[] strike = null)
        {
            if (wind == null) wind = WindUp;
            if (strike == null) strike = Strike;
            if (act == null) { if (impact != null) impact(); yield break; }
            FighterView fv = null;
            foreach (var v in views.Values) if (v.Act == act) { fv = v; break; }
            RectTransform body = fv != null ? fv.Body : null;
            RiggedSprite rig = fv != null ? fv.Rig : null;
            Vector3 w = targetWorld - Center(act);
            Vector2 local = act.parent.InverseTransformVector(w);
            float dist = local.magnitude;
            Vector2 dir = dist > 1 ? local / dist : Vector2.right;
            float reach = Mathf.Min(dist * 0.55f, 320);
            float tilt = (dir.x >= 0 ? -1 : 1) * 10;

            // Anticipation: lean away from the target and crouch.
            yield return Tween(0.14f, t =>
            {
                if (act == null) return;
                float e = EaseOut(t);
                act.anchoredPosition = -dir * 34 * e;
                act.localEulerAngles = new Vector3(0, 0, -tilt * 0.7f * e);
                Squash(body, 1 + 0.1f * e, 1 - 0.13f * e);
                ArmPose(rig, e, wind);   // front arm draws back, the other swings forward
            });
            // Strike: stretch along the dash and leave a trail.
            int ghosts = 0;
            yield return Tween(0.09f, t =>
            {
                if (act == null) return;
                act.anchoredPosition = Vector2.Lerp(-dir * 34, dir * reach, EaseIn(t));
                act.localEulerAngles = new Vector3(0, 0, Mathf.Lerp(-tilt * 0.7f, tilt, t));
                Squash(body, Mathf.Lerp(1.1f, 0.9f, t), Mathf.Lerp(0.87f, 1.1f, t));
                ArmPose(rig, wind, strike, EaseOut(t));   // the strike: front arm whips out at the target
                if (fv != null && t >= ghosts * 0.34f) { Afterimage(fv, player ? 0.4f : 0.3f); ghosts++; }
            });
            if (impact != null) impact();
            // Contact: squash against the blow.
            Squash(body, 1.12f, 0.9f);
            yield return Wait(0.07f);
            // Recover: ease home, the body wobbling back into shape.
            yield return Tween(0.3f, t =>
            {
                if (act == null) return;
                act.anchoredPosition = Vector2.Lerp(dir * reach, Vector2.zero, EaseOut(t));
                act.localEulerAngles = new Vector3(0, 0, Mathf.Lerp(tilt, 0, EaseOut(t)));
                float k = Mathf.Cos(t * Mathf.PI * 2.5f) * (1 - t);
                Squash(body, 1 + 0.12f * k, 1 - 0.1f * k);
                ArmPose(rig, 1 - EaseOut(t), strike);
            });
            Squash(body, 1, 1);
            ArmPose(rig, 0, strike);
        }

        // Arm poses (degrees, counter-clockwise): front shoulder, front elbow, back shoulder, back elbow.
        static readonly float[] WindUp = { -28, 38, 14, 12 };
        static readonly float[] Strike = { 52, -18, -22, 6 };
        static readonly float[] Guarding = { 42, 58, 26, 44 };

        /// <summary>Set the arms to <paramref name="amount"/> of a pose.</summary>
        static void ArmPose(RiggedSprite r, float amount, float[] pose)
        {
            if (r == null) return;
            r.FrontU = pose[0] * amount; r.FrontF = pose[1] * amount; r.BackU = pose[2] * amount; r.BackF = pose[3] * amount;
        }

        /// <summary>Blend the arms from pose a to pose b.</summary>
        static void ArmPose(RiggedSprite r, float[] a, float[] b, float t)
        {
            if (r == null) return;
            r.FrontU = Mathf.Lerp(a[0], b[0], t); r.FrontF = Mathf.Lerp(a[1], b[1], t);
            r.BackU = Mathf.Lerp(a[2], b[2], t); r.BackF = Mathf.Lerp(a[3], b[3], t);
        }

        static void Squash(RectTransform rt, float sx, float sy) { if (rt != null) rt.localScale = new Vector3(sx, sy, 1); }

        /// <summary>Kalasag: the fighter braces (crouch, lean back, tinted steel-blue) and raises a shield wall in
        /// front of them that holds a moment, then fades. <paramref name="faceRight"/> is the side the enemy is on.</summary>
        IEnumerator Brace(FighterView v, bool faceRight)
        {
            if (v == null || v.Act == null) yield break;
            float side = faceRight ? 1 : -1;
            RectTransform body = v.Body;
            Graphic skin = v.Skin;
            RiggedSprite rig = v.Rig;
            Color baseCol = v.SkinBase;
            Color steel = new Color(0.62f, 0.8f, 1f, baseCol.a);
            Vector3 front = Center(v.Act) + Vector3.right * side * 125 * Px;

            var wall = FxImage(Icons.Shield, new Color(0.55f, 0.78f, 1f, 0), front, 240);
            var wrt = wall.rectTransform;
            wrt.localScale = new Vector3(0.4f, 0.4f, 1);
            var o = wall.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0.85f, 0.95f, 1f, 0.7f); o.effectDistance = new Vector2(3, -3);
            var glow = FxImage(Tex.Glow, new Color(0.5f, 0.75f, 1f, 0), front, 360);
            RingWave(v.Act, BlockCol);

            // Raise: crouch and lean back while the wall slams up.
            yield return Tween(0.14f, t =>
            {
                float e = EaseOut(t);
                Squash(body, 1 + 0.08f * e, 1 - 0.11f * e);
                if (body != null) body.localEulerAngles = new Vector3(0, 0, side * 5 * e);
                if (skin != null) skin.color = Color.Lerp(baseCol, steel, e);
                ArmPose(rig, e, Guarding);   // arms come up in front of the body
                if (wall != null) { wall.color = new Color(0.55f, 0.78f, 1f, 0.78f * e); wrt.localScale = Vector3.one * Mathf.Lerp(0.4f, 1.12f, e); }
                if (glow != null) glow.color = new Color(0.5f, 0.75f, 1f, 0.45f * e);
            });
            for (int i = 0; i < 5; i++) StartCoroutine(Spark(front + Vector3.up * UnityEngine.Random.Range(-60f, 60f) * Px, new Color(0.75f, 0.9f, 1f)));

            // Hold: the wall settles and shimmers, the body rises back up.
            yield return Tween(0.32f, t =>
            {
                float k = Mathf.Cos(t * Mathf.PI * 2f) * (1 - t);
                Squash(body, 1 + 0.08f * k, 1 - 0.11f * k);
                if (body != null) body.localEulerAngles = new Vector3(0, 0, side * 5 * (1 - EaseOut(t)));
                if (wall != null) { wrt.localScale = Vector3.one * Mathf.Lerp(1.12f, 1f, EaseOut(t)); wall.color = new Color(0.55f, 0.78f, 1f, 0.78f - 0.12f * Mathf.Sin(t * Mathf.PI * 3)); }
            });
            Squash(body, 1, 1);
            if (body != null) body.localEulerAngles = Vector3.zero;

            // Release: the wall dissolves outward, the tint drains away.
            yield return Tween(0.26f, t =>
            {
                if (skin != null) skin.color = Color.Lerp(steel, baseCol, t);
                ArmPose(rig, 1 - EaseOut(t), Guarding);
                if (wall != null) { wall.color = new Color(0.55f, 0.78f, 1f, 0.78f * (1 - t)); wrt.localScale = Vector3.one * (1 + 0.25f * t); }
                if (glow != null) glow.color = new Color(0.5f, 0.75f, 1f, 0.45f * (1 - t));
            });
            if (skin != null) skin.color = baseCol;
            ArmPose(rig, 0, Guarding);
            if (wall != null) Destroy(wall.gameObject);
            if (glow != null) Destroy(glow.gameObject);
        }

        /// <summary>A hit fully stopped by Kalasag: a quick braced squash.</summary>
        IEnumerator Guard(FighterView v)
        {
            RectTransform body = v != null ? v.Body : null;
            if (body == null) yield break;
            RiggedSprite rig = v.Rig;
            yield return Tween(0.24f, t =>
            {
                float k = Mathf.Sin(t * Mathf.PI) * (1 - t * 0.5f);
                Squash(body, 1 + 0.07f * k, 1 - 0.09f * k);
                ArmPose(rig, k * 0.6f, Guarding);
            });
            Squash(body, 1, 1);
            ArmPose(rig, 0, Guarding);
        }

        /// <summary>A fading copy of the fighter's image left where it stands (the dash trail).</summary>
        void Afterimage(FighterView v, float alpha)
        {
            if (v.Skin == null) return;
            var s = v.Skin.rectTransform;
            Graphic img;
            var rigged = v.Skin as RiggedSprite;
            var flat = v.Skin as Image;
            if (rigged != null && rigged.sprite != null)
            {
                // A frozen copy of the rig, so the trail keeps the arms where they were.
                var go = new GameObject("Ghost", typeof(RectTransform));
                go.transform.SetParent(fx, false);
                var g = go.AddComponent<RiggedSprite>();
                rigged.CopyPoseTo(g);
                img = g;
            }
            else if (flat != null && flat.sprite != null)
            {
                var g = Box(fx, Color.white, "Ghost");
                g.sprite = flat.sprite; g.preserveAspect = flat.preserveAspect;
                img = g;
            }
            else return;
            img.color = new Color(v.SkinBase.r, v.SkinBase.g, v.SkinBase.b, alpha);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.pivot = s.pivot;
            rt.sizeDelta = s.rect.size;
            Vector3 ls = s.lossyScale, fs = fx.lossyScale;
            rt.localScale = new Vector3(ls.x / fs.x, ls.y / fs.y, 1);
            rt.rotation = s.rotation;
            rt.position = s.position;
            StartCoroutine(FadeGhost(img, 0.28f));
        }

        IEnumerator FadeGhost(Graphic img, float dur)
        {
            float a0 = img.color.a;
            yield return Tween(dur, t => { if (img == null) return; var c = img.color; c.a = a0 * (1 - t) * (1 - t); img.color = c; });
            if (img != null) Destroy(img.gameObject);
        }

        IEnumerator Pop(RectTransform rt, float scale, float dur)
        {
            yield return Tween(dur, t => { if (rt != null) rt.localScale = Vector3.one * (1 + (scale - 1) * Mathf.Sin(t * Mathf.PI)); });
        }

        IEnumerator Shake(RectTransform rt, float amp, float dur)
        {
            if (rt == null) yield break;
            Vector2 home = rt == shakeRt ? shakeHome : Vector2.zero;
            var rng = new System.Random();
            yield return Tween(dur, t =>
            {
                if (rt == null) return;
                float a = amp * (1 - t) * (1 - t);
                rt.anchoredPosition = home + new Vector2((float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 2 - 1) * a;
            });
            if (rt != null) rt.anchoredPosition = home;
        }

        IEnumerator FlyCard(RectTransform card, Vector3 dest, bool toEnemy)
        {
            var motion = card.GetComponent<CardMotion>(); if (motion != null) Destroy(motion);
            var hover = card.GetComponent<CardHover>(); if (hover != null) Destroy(hover);
            card.SetParent(fx, true);
            var cg = card.gameObject.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false;
            Vector3 start = card.position; float s0 = card.localScale.x;
            Vector3 lift = Vector3.up * 140 * Px;
            yield return Tween(0.13f, t => { card.position = start + lift * EaseOut(t) * 0.6f; card.localScale = Vector3.one * Mathf.Lerp(s0, 1.15f, t); });
            Vector3 from = card.position;
            yield return Tween(0.2f, t =>
            {
                float e = EaseIn(t);
                card.position = Vector3.Lerp(from, dest, e);
                card.localScale = Vector3.one * Mathf.Lerp(1.15f, 0.35f, e);
                card.localEulerAngles = new Vector3(0, 0, Mathf.Lerp(0, toEnemy ? -25 : 10, e));
                cg.alpha = 1 - e * 0.6f;
            });
            Burst(card, new Color(1f, 0.85f, 0.5f, 0.8f), 1.2f, 0.25f, dest);
            Destroy(card.gameObject);
        }

        IEnumerator Discard(RectTransform card, float delay)
        {
            var motion = card.GetComponent<CardMotion>(); if (motion != null) Destroy(motion);
            var hover = card.GetComponent<CardHover>(); if (hover != null) Destroy(hover);
            var cg = card.gameObject.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false;
            var back = card.Find("Back");
            yield return Wait(delay);
            if (card == null) yield break;
            Vector3 p0 = card.position, p1 = discardStack != null ? Center(discardStack) : card.position + Vector3.right * 600 * Px;
            float s0 = card.localScale.y, r0 = card.localEulerAngles.z;
            Vector3 lift = Vector3.up * 120 * Px;
            yield return Tween(0.42f, t =>
            {
                if (card == null) return;
                float e = EaseIn(t);
                card.position = Vector3.Lerp(p0, p1, e) + lift * Mathf.Sin(t * Mathf.PI);
                float fx = Mathf.Abs(Mathf.Cos(t * Mathf.PI));
                if (back != null) back.gameObject.SetActive(t > 0.5f);
                float s = Mathf.Lerp(s0, 0.42f, e);
                card.localScale = new Vector3(s * Mathf.Max(0.03f, fx), s, 1);
                card.localEulerAngles = new Vector3(0, 0, Mathf.LerpAngle(r0, -25, e));
                cg.alpha = t < 0.85f ? 1 : (1 - t) / 0.15f;
            });
            if (card != null) card.gameObject.SetActive(false);
        }

        IEnumerator Dissolve(FighterView v)
        {
            var act = v.Act;
            if (act == null) yield break;
            var cg = act.GetComponent<CanvasGroup>(); if (cg == null) cg = act.gameObject.AddComponent<CanvasGroup>();
            Burst(act, new Color(1f, 0.9f, 0.7f, 0.9f), 2.2f, 0.5f);
            for (int i = 0; i < 16; i++) StartCoroutine(Spark(Center(act), new Color(1f, 0.8f, 0.5f)));
            var wisp = Glow(fx, new Vector2(0.5f, 0.5f), 90, new Color(0.8f, 0.9f, 1f, 0.7f), Tex.Glow);
            wisp.transform.position = Center(act);
            StartCoroutine(Rise(wisp.rectTransform));
            yield return Tween(0.55f, t => { if (act == null) return; cg.alpha = 1 - t; act.localScale = Vector3.one * (1 + 0.2f * t); });
        }

        // ========================== Creatures ==========================

        /// <summary>Draws a procedural creature, feet on the bottom of <paramref name="parent"/>: aura, rim light,
        /// a masked body with moonlight sheen, glowing eyes and mouth, breathing and embers.</summary>
        void CreatureFigure(RectTransform parent, CreatureLook look, float size, bool fierce, int seed)
        {
            Color g = look.Glow;
            var aura = Box(parent, new Color(g.r, g.g, g.b, fierce ? 0.34f : 0.22f), "Aura"); aura.sprite = Tex.Glow; aura.raycastTarget = false;
            Place(aura.rectTransform, 0.5f, 0.5f, size * 1.7f, size * 1.6f);
            AddPulse(aura, 0.08f, 0.4f, 1.3f + Math.Abs(seed % 7) * 0.1f);

            // Everything below shares one square frame standing on the slot's bottom edge.
            var frame = MakeRect("Creature", parent);
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0); frame.pivot = new Vector2(0.5f, 0);
            frame.sizeDelta = new Vector2(size, size); frame.anchoredPosition = new Vector2(0, -size * 0.02f);

            // Rim light: the silhouette, a little larger, in the creature's glow colour.
            var rim = Box(frame, new Color(g.r, g.g, g.b, 0.85f), "Rim"); rim.sprite = look.Silhouette; rim.raycastTarget = false;
            var rrt = rim.rectTransform; rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 0); rrt.pivot = new Vector2(0.5f, 0.02f);
            rrt.sizeDelta = new Vector2(size * 1.045f, size * 1.035f); rrt.anchoredPosition = new Vector2(0, -size * 0.01f);
            AddPulse(rim, 0, 0.5f, 2.1f + Math.Abs(seed % 5) * 0.2f);

            // Body, breathing from the feet up. The mask keeps the sheen inside the silhouette.
            var body = Box(frame, new Color(look.Body.r, look.Body.g, look.Body.b, look.Ghostly ? 0.82f : 1f), "Body");
            body.sprite = look.Silhouette; body.raycastTarget = false;
            var brt = body.rectTransform; brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;
            brt.pivot = new Vector2(0.5f, 0.03f);
            body.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            AddPulse(body, 0.018f, look.Ghostly ? 0.3f : 0, 1.7f + Math.Abs(seed % 4) * 0.15f);

            var sheen = Box(body.transform, new Color(Mathf.Lerp(g.r, 1, 0.5f), Mathf.Lerp(g.g, 1, 0.5f), Mathf.Lerp(g.b, 1, 0.5f), look.Ghostly ? 0.5f : 0.28f), "Sheen");
            sheen.sprite = Tex.Glow; sheen.raycastTarget = false; Place(sheen.rectTransform, 0.3f, 0.82f, size * 0.9f, size * 0.7f);
            var core = Box(body.transform, new Color(g.r, g.g, g.b, 0.22f), "Core");
            core.sprite = Tex.Glow; core.raycastTarget = false; Place(core.rectTransform, 0.5f, 0.45f, size * 0.7f, size * 0.7f);
            var dark = Box(body.transform, new Color(0, 0, 0, look.Ghostly ? 0.25f : 0.55f), "Shade");
            dark.sprite = Tex.Glow; dark.raycastTarget = false; Place(dark.rectTransform, 0.62f, 0.05f, size * 1.2f, size * 0.7f);

            // Eyes and mouth glow on top of the body (outside the mask, so their halo spills over).
            Color eye = look.Eye;
            for (int i = 0; i < look.Eyes.Length; i++)
            {
                var ep = look.Eyes[i];
                Vector2 a = new Vector2((ep.x + 1) / 2, (ep.y + 1) / 2);
                float r = ep.z * size;
                var halo = Box(frame, new Color(eye.r, eye.g, eye.b, 0.55f), "EyeGlow"); halo.sprite = Tex.Glow; halo.raycastTarget = false;
                Place(halo.rectTransform, a.x, a.y, r * 7, r * 7);
                AddPulse(halo, 0.15f, 0.45f, 2.6f + i * 0.37f);
                var pupil = Box(frame, Color.Lerp(eye, Color.white, look.Ghostly && eye.grayscale < 0.3f ? 0 : 0.55f), "Eye"); pupil.sprite = Tex.Disc; pupil.raycastTarget = false;
                Place(pupil.rectTransform, a.x, a.y, r * 2.1f, r * 1.6f);
            }
            if (look.Mouth.z > 0)
            {
                var m = look.Mouth;
                var mg = Box(frame, new Color(eye.r, eye.g * 0.7f, eye.b * 0.5f, 0.5f), "MouthGlow"); mg.sprite = Tex.Glow; mg.raycastTarget = false;
                Place(mg.rectTransform, (m.x + 1) / 2, (m.y + 1) / 2, m.z * size * 1.2f, m.w * size * 3.5f);
                var mouth = Box(frame, Color.Lerp(eye, Color.white, 0.3f), "Mouth"); mouth.sprite = Tex.Disc; mouth.raycastTarget = false;
                Place(mouth.rectTransform, (m.x + 1) / 2, (m.y + 1) / 2, m.z * size * 0.5f, m.w * size * 0.5f);
                AddPulse(mouth, 0.1f, 0.3f, 3.1f);
            }

            Embers(parent, Color.Lerp(g, Color.white, 0.3f), fierce ? 8 : 5, size, size, seed);
        }

        /// <summary>Little motes of light hovering around a fighter.</summary>
        void Embers(RectTransform parent, Color c, int n, float w, float h, int seed)
        {
            var rng = new System.Random(seed);
            for (int i = 0; i < n; i++)
            {
                var m = Box(parent, new Color(c.r, c.g, c.b, 0.9f), "Ember"); m.sprite = Tex.Glow; m.raycastTarget = false;
                float s = 10 + (float)rng.NextDouble() * 16;
                var rt = m.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0); rt.sizeDelta = new Vector2(s, s);
                rt.anchoredPosition = new Vector2(((float)rng.NextDouble() - 0.5f) * w * 0.9f, h * (0.1f + (float)rng.NextDouble() * 0.85f));
                AddDrift(rt, m, new Vector2(8 + (float)rng.NextDouble() * 14, 10 + (float)rng.NextDouble() * 22), 0.6f + (float)rng.NextDouble() * 0.9f, (float)rng.NextDouble() * 6, 0.8f);
            }
        }

        // ========================== Particles & flashes (fire and forget) ==========================

        Image FxImage(Sprite sprite, Color c, Vector3 world, float size)
        {
            var img = Box(fx, c, "Fx"); img.sprite = sprite; img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.transform.position = world;
            return img;
        }

        void Burst(RectTransform at, Color c, float scale, float dur, Vector3? world = null)
        {
            var img = FxImage(Tex.Glow, c, world ?? Center(at), 160);
            StartCoroutine(Fade(img, dur, 0.3f, scale));
        }

        void Slash(RectTransform at, Color c)
        {
            var img = FxImage(Icons.Slash, c, Center(at), 220);
            img.rectTransform.localEulerAngles = new Vector3(0, 0, UnityEngine.Random.Range(-60f, 30f));
            var o = img.gameObject.AddComponent<Outline>(); o.effectColor = new Color(c.r, c.g * 0.4f, c.b * 0.2f, 0.6f); o.effectDistance = new Vector2(3, -3);
            StartCoroutine(Fade(img, 0.28f, 0.5f, 1.35f));
            for (int i = 0; i < 6; i++) StartCoroutine(Spark(Center(at), c));
        }

        void ShieldBurst(FighterView v)
        {
            var img = FxImage(Icons.Shield, new Color(0.55f, 0.75f, 1f, 0.9f), Center(v.Act), 120);
            StartCoroutine(Fade(img, 0.45f, 0.6f, 1.5f));
            RingWave(v.Act, BlockCol);
        }

        void RingWave(RectTransform at, Color c)
        {
            var img = FxImage(Icons.Ring, new Color(c.r, c.g, c.b, 0.8f), Center(at), 80);
            StartCoroutine(Fade(img, 0.45f, 0.5f, 3f));
        }

        IEnumerator Fade(Image img, float dur, float fromScale, float toScale)
        {
            float a0 = img.color.a;
            yield return Tween(dur, t =>
            {
                if (img == null) return;
                img.rectTransform.localScale = Vector3.one * Mathf.Lerp(fromScale, toScale, EaseOut(t));
                var c = img.color; c.a = a0 * (1 - t); img.color = c;
            });
            if (img != null) Destroy(img.gameObject);
        }

        IEnumerator Spark(Vector3 world, Color c)
        {
            var img = FxImage(Tex.Glow, new Color(c.r, c.g, c.b, 1), world, UnityEngine.Random.Range(10f, 22f));
            Vector2 v = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(180f, 420f) * Px;
            Vector3 p0 = img.transform.position;
            yield return Tween(UnityEngine.Random.Range(0.3f, 0.55f), t =>
            {
                if (img == null) return;
                img.transform.position = p0 + (Vector3)(v * EaseOut(t)) + Vector3.down * 120 * Px * t * t;
                var cc = img.color; cc.a = 1 - t; img.color = cc;
            });
            if (img != null) Destroy(img.gameObject);
        }

        IEnumerator Rise(RectTransform rt)
        {
            Vector3 p0 = rt.position;
            var img = rt.GetComponent<Image>();
            yield return Tween(1.1f, t =>
            {
                if (rt == null) return;
                rt.position = p0 + Vector3.up * 260 * Px * EaseOut(t) + Vector3.right * Mathf.Sin(t * 9) * 14 * Px;
                var c = img.color; c.a = 0.7f * (1 - t); img.color = c;
            });
            if (rt != null) Destroy(rt.gameObject);
        }

        IEnumerator Banner(string text, Color c, float hold)
        {
            var band = Box(fx, new Color(0, 0, 0, 0.6f), "Banner"); band.raycastTarget = false; band.sprite = Tex.Glow;
            var brt = band.rectTransform; brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.55f); brt.sizeDelta = new Vector2(1500, 190);
            var t = Label(band.transform, "<b>" + text + "</b>", 76, c);
            Stretch(t.rectTransform);
            Glowing(t, new Color(0, 0, 0, 0.9f));
            yield return Tween(0.18f, k => { brt.localScale = new Vector3(1, Mathf.Lerp(0.2f, 1, EaseOut(k)), 1); t.color = new Color(c.r, c.g, c.b, k); });
            yield return Wait(hold);
            yield return Tween(0.2f, k => { if (band == null) return; band.color = new Color(0, 0, 0, 0.6f * (1 - k)); t.color = new Color(c.r, c.g, c.b, 1 - k); });
            if (band != null) Destroy(band.gameObject);
        }
    }
}
