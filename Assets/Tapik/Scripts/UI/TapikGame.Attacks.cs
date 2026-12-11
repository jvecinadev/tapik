// Each hero attacks in their own way. Melee heroes lunge (Kapre claws while his tabako smokes, Tikbalang and Sigbin
// rake with both arms, Sigbin wreathed in purple fire); casters stay put and shoot from the hand (Mambabarang green
// orbs, Nuno sa Punso sparks, Magindara water balls). The card's effect resolves when the blow or first shot lands;
// each Hit event then plays the character's own impact (PlayerHitFx).
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static Tapik.UI.UIKit;

namespace Tapik.UI
{
    public partial class TapikGame
    {
        enum AttackStyle { Generic, Kapre, Tikbalang, Sigbin, Mambabarang, Nuno, Magindara }

        AttackStyle PlayerStyle
        {
            get
            {
                if (run == null || run.Character == null) return AttackStyle.Generic;
                switch (run.Character.Id)
                {
                    case "kapre": return AttackStyle.Kapre;
                    case "tikbalang": return AttackStyle.Tikbalang;
                    case "sigbin": return AttackStyle.Sigbin;
                    case "mambabarang": return AttackStyle.Mambabarang;
                    case "nuno": return AttackStyle.Nuno;
                    case "magindara": return AttackStyle.Magindara;
                }
                return AttackStyle.Generic;
            }
        }

        static readonly Color SmokeCol = new Color(0.8f, 0.78f, 0.74f);
        static readonly Color EmberCol = new Color(1f, 0.5f, 0.18f);
        static readonly Color ClawCol = new Color(1f, 0.9f, 0.78f);
        static readonly Color TikCol = new Color(0.6f, 1f, 0.88f);
        static readonly Color SigbinFire = new Color(0.66f, 0.32f, 1f);
        static readonly Color MambaGreen = new Color(0.55f, 1f, 0.32f);
        static readonly Color NunoGold = new Color(1f, 0.86f, 0.3f);
        static readonly Color WaterBlue = new Color(0.42f, 0.82f, 1f);

        // Arm poses (front shoulder, front elbow, back shoulder, back elbow), see ArmPose.
        static readonly float[] BothWind = { 70, 50, -40, -20 };     // rearing: front arm raised high, back arm drawn back
        static readonly float[] BothStrike = { 36, -15, 50, 25 };    // both arms rake forward at the enemy
        static readonly float[] MambaWind = { -15, 30, 6, 0 };
        static readonly float[] MambaThrust = { 32, -35, -6, 0 };
        static readonly float[] NunoWind = { 0, 10, -20, 15 };
        static readonly float[] NunoThrust = { 28, -20, 35, -40 };
        static readonly float[] WaterWind = { -22, 28, 6, 0 };
        static readonly float[] WaterThrust = { 30, -26, -10, 0 };

        Vector3 HandPos(FighterView v, bool front)
        {
            var r = v.Rig;
            return r != null ? r.HandWorld(front) : Center(v.Act);
        }

        /// <summary>The player's attack animation; <paramref name="resolve"/> plays the card when the hit lands.</summary>
        IEnumerator PlayerAttack(FighterView pv, List<Vector3> targets, Vector3 dest, Action resolve)
        {
            switch (PlayerStyle)
            {
                case AttackStyle.Kapre:
                    StartCoroutine(Smoke(pv, 1.0f));
                    yield return Lunge(pv.Act, dest, resolve, true);
                    break;
                case AttackStyle.Tikbalang:
                    yield return Lunge(pv.Act, dest, resolve, true, BothWind, BothStrike);
                    break;
                case AttackStyle.Sigbin:
                    StartCoroutine(HandFlames(pv, 0.8f));
                    yield return Lunge(pv.Act, dest, resolve, true, BothWind, BothStrike);
                    break;
                case AttackStyle.Mambabarang:
                    yield return Cast(pv, targets, resolve, true, MambaWind, MambaThrust, 3, 0.09f, ShootOrb, 1.1f);
                    break;
                case AttackStyle.Nuno:
                    yield return Cast(pv, targets, resolve, false, NunoWind, NunoThrust, 9, 0.03f, ShootSpark, 1.5f);
                    break;
                case AttackStyle.Magindara:
                    yield return Cast(pv, targets, resolve, true, WaterWind, WaterThrust, 2, 0.13f, ShootWater, 0.8f);
                    break;
                default:
                    yield return Lunge(pv.Act, dest, resolve, true);
                    break;
            }
        }

        // ========================== Casting (ranged heroes) ==========================

        /// <summary>Gather, thrust the hand at the enemy, fire shots at every target; the card resolves when the first lands.</summary>
        IEnumerator Cast(FighterView pv, List<Vector3> targets, Action resolve, bool frontHand, float[] wind, float[] thrust,
                         int shots, float gap, Func<Vector3, Vector3, float, IEnumerator> shoot, float pitch)
        {
            var rig = pv.Rig; var body = pv.Body; var act = pv.Act;
            yield return Tween(0.17f, t =>
            {
                if (act == null) return;
                float e = EaseOut(t);
                ArmPose(rig, e, wind);
                Squash(body, 1 + 0.05f * e, 1 - 0.06f * e);
                act.anchoredPosition = new Vector2(-16 * e, 0);
            });
            yield return Tween(0.08f, t =>
            {
                if (act == null) return;
                float e = EaseOut(t);
                ArmPose(rig, wind, thrust, e);
                Squash(body, Mathf.Lerp(1.05f, 0.96f, e), Mathf.Lerp(0.94f, 1.05f, e));
                act.anchoredPosition = new Vector2(Mathf.Lerp(-16, 20, e), 0);
            });
            TapikAudio.Play("swing", pitch);

            bool landed = false;
            Action first = () => { if (!landed) { landed = true; resolve(); } };
            if (targets.Count == 0) first();
            Vector3 from = HandPos(pv, frontHand);
            for (int i = 0; i < targets.Count; i++)
                for (int k = 0; k < shots; k++)
                    StartCoroutine(Then(shoot(from, targets[i], k * gap + i * 0.05f), first));
            while (!landed) yield return null;

            yield return Tween(0.3f, t =>
            {
                if (act == null) return;
                float e = EaseOut(t);
                ArmPose(rig, 1 - e, thrust);
                Squash(body, 1, 1);
                act.anchoredPosition = new Vector2(Mathf.Lerp(20, 0, e), 0);
            });
            ArmPose(rig, 0, thrust);
        }

        /// <summary>Mambabarang: a green spirit orb with a turning cube inside, weaving toward the target.</summary>
        IEnumerator ShootOrb(Vector3 from, Vector3 to, float delay)
        {
            yield return Wait(delay);
            var glow = FxImage(Tex.Glow, new Color(MambaGreen.r, MambaGreen.g, MambaGreen.b, 0.85f), from, 110);
            var ring = FxImage(Icons.Ring, new Color(0.8f, 1f, 0.6f, 0.9f), from, 58);
            var cube = FxImage(Icons.Gem, new Color(0.9f, 1f, 0.75f, 1f), from, 30);
            Vector3 d = to - from;
            Vector3 n = new Vector3(-d.y, d.x, 0).normalized;
            float wob = UnityEngine.Random.Range(-1f, 1f) * 70 * Px;
            float last = 0;
            yield return Tween(0.4f, t =>
            {
                if (glow == null) return;
                float e = t * t * (3 - 2 * t);
                Vector3 p = from + d * e + n * Mathf.Sin(t * Mathf.PI * 2) * wob;
                glow.transform.position = ring.transform.position = cube.transform.position = p;
                cube.rectTransform.localEulerAngles = new Vector3(0, 0, t * 540);
                ring.rectTransform.localScale = Vector3.one * (1 + 0.25f * Mathf.Sin(t * 30));
                if (t - last > 0.04f) { last = t; StartCoroutine(Puff(p, MambaGreen, 40, 0.3f, 0)); }
            });
            Vector3 end = glow != null ? glow.transform.position : to;
            DestroyAll(glow, ring, cube);
            Burst(null, new Color(MambaGreen.r, MambaGreen.g, MambaGreen.b, 0.8f), 1.3f, 0.3f, end);
        }

        /// <summary>Nuno sa Punso: a hot spark flung on a curved path, leaving a glittering trail.</summary>
        IEnumerator ShootSpark(Vector3 from, Vector3 to, float delay)
        {
            yield return Wait(delay);
            float size = UnityEngine.Random.Range(18f, 34f);
            var s = FxImage(Tex.Glow, new Color(1f, 0.95f, 0.6f, 1f), from, size);
            var core = FxImage(Tex.Glow, Color.white, from, size * 0.4f);
            Vector3 d = to - from;
            Vector3 ctrl = from + d * 0.5f + new Vector3(-d.y, d.x, 0).normalized * UnityEngine.Random.Range(-160f, 160f) * Px
                           + Vector3.up * UnityEngine.Random.Range(40f, 140f) * Px;
            Vector3 dest = to + (Vector3)(UnityEngine.Random.insideUnitCircle * 40 * Px);
            float last = 0;
            yield return Tween(UnityEngine.Random.Range(0.22f, 0.32f), t =>
            {
                if (s == null) return;
                Vector3 p = (1 - t) * (1 - t) * from + 2 * (1 - t) * t * ctrl + t * t * dest;
                s.transform.position = core.transform.position = p;
                if (t - last > 0.05f) { last = t; StartCoroutine(Puff(p, NunoGold, size * 0.7f, 0.22f, 0)); }
            });
            DestroyAll(s, core);
            StartCoroutine(Spark(dest, NunoGold));
        }

        /// <summary>Magindara: a ball of water lobbed in an arc, dripping on the way.</summary>
        IEnumerator ShootWater(Vector3 from, Vector3 to, float delay)
        {
            yield return Wait(delay);
            var ball = FxImage(Tex.Glow, new Color(WaterBlue.r, WaterBlue.g, WaterBlue.b, 0.95f), from, 120);
            var shell = FxImage(Icons.Ring, new Color(0.85f, 0.97f, 1f, 0.85f), from, 66);
            var shine = FxImage(Tex.Glow, new Color(1, 1, 1, 0.95f), from, 24);
            Vector3 d = to - from;
            float arc = (110 + UnityEngine.Random.Range(0f, 60f)) * Px;
            float last = 0;
            yield return Tween(0.42f, t =>
            {
                if (ball == null) return;
                Vector3 p = from + d * t + Vector3.up * arc * 4 * t * (1 - t);
                ball.transform.position = shell.transform.position = p;
                shine.transform.position = p + new Vector3(-12, 12, 0) * Px;
                float wob = 1 + 0.12f * Mathf.Sin(t * 40);
                shell.rectTransform.localScale = new Vector3(wob, 2 - wob, 1);
                if (t - last > 0.06f) { last = t; StartCoroutine(Drip(p)); }
            });
            Vector3 end = ball != null ? ball.transform.position : to;
            DestroyAll(ball, shell, shine);
            Splash(end);
        }

        // ========================== Melee extras ==========================

        /// <summary>Kapre's tabako: smoke curling up from the cigar hand, with the odd ember.</summary>
        IEnumerator Smoke(FighterView pv, float dur)
        {
            float t0 = Time.unscaledTime, next = 0;
            while (Time.unscaledTime - t0 < dur && pv.Act != null)
            {
                if (Time.unscaledTime >= next)
                {
                    next = Time.unscaledTime + 0.05f;
                    Vector3 p = HandPos(pv, false) + new Vector3(-30, -40, 0) * Px;
                    StartCoroutine(Puff(p, SmokeCol, UnityEngine.Random.Range(34f, 54f), 0.9f, 140));
                    if (UnityEngine.Random.value < 0.25f) StartCoroutine(Spark(p, EmberCol));
                }
                yield return null;
            }
        }

        /// <summary>Sigbin: purple fire licking up from both hands while it lunges.</summary>
        IEnumerator HandFlames(FighterView pv, float dur)
        {
            float t0 = Time.unscaledTime, next = 0;
            while (Time.unscaledTime - t0 < dur && pv.Act != null)
            {
                if (Time.unscaledTime >= next)
                {
                    next = Time.unscaledTime + 0.035f;
                    StartCoroutine(Flame(HandPos(pv, true), SigbinFire, UnityEngine.Random.Range(40f, 64f)));
                    StartCoroutine(Flame(HandPos(pv, false), SigbinFire, UnityEngine.Random.Range(34f, 56f)));
                }
                yield return null;
            }
        }

        // ========================== Impacts ==========================

        /// <summary>The player's blow landing on an enemy, in the hero's own style.</summary>
        void PlayerHitFx(FighterView v)
        {
            if (v == null) return;
            Vector3 c = Center(v.Act);
            switch (PlayerStyle)
            {
                case AttackStyle.Kapre:
                    ClawMarks(c, ClawCol, -40, 3, 44);
                    for (int i = 0; i < 6; i++) StartCoroutine(Spark(c, EmberCol));
                    for (int i = 0; i < 3; i++) StartCoroutine(Puff(c + (Vector3)(UnityEngine.Random.insideUnitCircle * 40 * Px), SmokeCol, 70, 0.8f, 90));
                    break;
                case AttackStyle.Tikbalang:
                    ClawMarks(c, TikCol, -38, 3, 34);
                    ClawMarks(c, TikCol, 38, 3, 34, 0.07f);
                    for (int i = 0; i < 6; i++) StartCoroutine(Spark(c, TikCol));
                    break;
                case AttackStyle.Sigbin:
                    ClawMarks(c, new Color(0.85f, 0.65f, 1f), -38, 3, 34);
                    ClawMarks(c, new Color(0.85f, 0.65f, 1f), 38, 3, 34, 0.07f);
                    for (int i = 0; i < 9; i++)
                        StartCoroutine(Flame(c + new Vector3(UnityEngine.Random.Range(-80f, 80f), UnityEngine.Random.Range(-70f, 30f), 0) * Px, SigbinFire, UnityEngine.Random.Range(60f, 100f)));
                    break;
                case AttackStyle.Mambabarang:
                    Burst(v.Act, new Color(MambaGreen.r, MambaGreen.g, MambaGreen.b, 0.75f), 1.8f, 0.4f);
                    RingWave(v.Act, MambaGreen);
                    for (int i = 0; i < 8; i++) StartCoroutine(Spark(c, MambaGreen));
                    break;
                case AttackStyle.Nuno:
                    Burst(v.Act, new Color(1f, 0.9f, 0.5f, 0.85f), 1.5f, 0.3f);
                    for (int i = 0; i < 14; i++) StartCoroutine(Spark(c, NunoGold));
                    break;
                case AttackStyle.Magindara:
                    Splash(c);
                    break;
                default:
                    Slash(v.Act, new Color(1f, 0.95f, 0.8f));
                    break;
            }
        }

        /// <summary>Parallel claw scratches raked across a point at <paramref name="angle"/> degrees.</summary>
        void ClawMarks(Vector3 at, Color c, float angle, int count, float spacing, float delay = 0)
        {
            StartCoroutine(ClawRoutine(at, c, angle, count, spacing, delay));
        }

        IEnumerator ClawRoutine(Vector3 at, Color c, float angle, int count, float spacing, float delay)
        {
            if (delay > 0) yield return Wait(delay);
            float r = (angle + 90) * Mathf.Deg2Rad;
            Vector3 across = new Vector3(Mathf.Cos(r), Mathf.Sin(r), 0) * spacing * Px;
            for (int i = 0; i < count; i++)
            {
                var img = FxImage(Icons.Slash, c, at + across * (i - (count - 1) * 0.5f), 230);
                img.rectTransform.localEulerAngles = new Vector3(0, 0, angle);
                var o = img.gameObject.AddComponent<Outline>(); o.effectColor = new Color(c.r * 0.5f, c.g * 0.3f, c.b * 0.3f, 0.6f); o.effectDistance = new Vector2(2, -2);
                StartCoroutine(Fade(img, 0.32f, 0.55f, 1.3f));
                yield return Wait(0.03f);
            }
        }

        void Splash(Vector3 at)
        {
            var ring = FxImage(Icons.Ring, new Color(0.8f, 0.95f, 1f, 0.9f), at, 90);
            StartCoroutine(Fade(ring, 0.4f, 0.4f, 2.6f));
            Burst(null, new Color(WaterBlue.r, WaterBlue.g, WaterBlue.b, 0.8f), 1.6f, 0.35f, at);
            for (int i = 0; i < 12; i++) StartCoroutine(Spark(at, new Color(0.7f, 0.92f, 1f)));
        }

        // ========================== Particles ==========================

        /// <summary>A soft blob that swells, rises <paramref name="rise"/> px and fades (smoke, trails).</summary>
        IEnumerator Puff(Vector3 at, Color c, float size, float dur, float rise)
        {
            var img = FxImage(Tex.Glow, new Color(c.r, c.g, c.b, 0.5f), at, size);
            float drift = UnityEngine.Random.Range(-30f, 30f);
            yield return Tween(dur, t =>
            {
                if (img == null) return;
                img.transform.position = at + new Vector3(drift * t + Mathf.Sin(t * 7) * 8, rise * EaseOut(t), 0) * Px;
                img.rectTransform.localScale = Vector3.one * (1 + t * 1.2f);
                var k = img.color; k.a = 0.5f * (1 - t); img.color = k;
            });
            if (img != null) Destroy(img.gameObject);
        }

        /// <summary>A tongue of fire: tall glow that rises, flickers, narrows and darkens.</summary>
        IEnumerator Flame(Vector3 at, Color c, float size)
        {
            var img = FxImage(Tex.Glow, new Color(c.r, c.g, c.b, 0.9f), at, size);
            var core = FxImage(Tex.Glow, new Color(0.95f, 0.85f, 1f, 0.8f), at, size * 0.4f);
            float phase = UnityEngine.Random.Range(0f, 6f);
            float rise = UnityEngine.Random.Range(90f, 150f);
            yield return Tween(UnityEngine.Random.Range(0.35f, 0.5f), t =>
            {
                if (img == null) return;
                Vector3 p = at + new Vector3(Mathf.Sin(t * 14 + phase) * 10, rise * t, 0) * Px;
                img.transform.position = p;
                core.transform.position = p + Vector3.down * size * 0.15f * Px;
                img.rectTransform.localScale = new Vector3(0.6f * (1 - t * 0.6f), 1.2f + t * 0.4f, 1);
                core.rectTransform.localScale = Vector3.one * (1 - t);
                img.color = new Color(Mathf.Lerp(c.r, 0.25f, t), Mathf.Lerp(c.g, 0.05f, t), Mathf.Lerp(c.b, 0.45f, t), 0.9f * (1 - t));
                core.color = new Color(0.95f, 0.85f, 1f, 0.8f * (1 - t * 1.5f));
            });
            DestroyAll(img, core);
        }

        /// <summary>A falling droplet from a water ball.</summary>
        IEnumerator Drip(Vector3 at)
        {
            var img = FxImage(Tex.Glow, new Color(0.65f, 0.9f, 1f, 0.9f), at, UnityEngine.Random.Range(12f, 20f));
            float vx = UnityEngine.Random.Range(-40f, 40f);
            yield return Tween(0.4f, t =>
            {
                if (img == null) return;
                img.transform.position = at + new Vector3(vx * t, -160 * t * t, 0) * Px;
                var k = img.color; k.a = 0.9f * (1 - t); img.color = k;
            });
            if (img != null) Destroy(img.gameObject);
        }

        static void DestroyAll(params Image[] imgs)
        {
            foreach (var i in imgs) if (i != null) Destroy(i.gameObject);
        }
    }
}
