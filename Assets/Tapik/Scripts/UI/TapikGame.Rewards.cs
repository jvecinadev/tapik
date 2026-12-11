// Tagumpay (victory) screen: each reward is a large card with its art, name and what it does, instead of a thin row.
// - Barya, potion and relic cards are taken with one click; "Kunin Lahat" takes all of them at once.
// - The card-reward card previews the actual cards on offer as a small fan; clicking it opens the card choice.
// - After a boss, the boss relic choice gets its own row of larger cards.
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
        object rewardsPopFor;   // pop the cards in only the first time this reward set is shown

        void BuildRewards(RectTransform body)
        {
            bool pop = rewardsPopFor != run.Rewards; rewardsPopFor = run.Rewards;

            // ---- Banner ----
            var halo = Box(body, new Color(1f, 0.78f, 0.35f, 0.16f), "Halo"); halo.sprite = Tex.Glow; halo.raycastTarget = false;
            Place(halo.rectTransform, 0.5f, 0.9f, 1100, 260);
            var t = Title(body, "TAGUMPAY!", 76);
            Anchor(t.rectTransform, 0, 0.84f, 1, 0.99f);
            Glowing(t, new Color(0.35f, 0.15f, 0.02f, 0.9f));
            for (int side = -1; side <= 1; side += 2)
            {
                var rule = Box(body, GoldDim, "Rule"); rule.raycastTarget = false;
                Place(rule.rectTransform, 0.5f, 0.915f, 220, 2, side * 380, 0);
            }
            var sub = Label(body, "Kunin ang iyong mga gantimpala.  <size=18><color=#8f8a86>Take your rewards.</color></size>", 24, TextDim);
            Anchor(sub.rectTransform, 0, 0.8f, 1, 0.85f);

            var boss = run.Rewards.FirstOrDefault(r => r.Kind == RewardKind.BossRelic && !r.Claimed);
            var normal = run.Rewards.Where(r => r.Kind != RewardKind.BossRelic).ToList();

            // ---- Reward cards ----
            float w = normal.Count <= 4 ? 300 : 250, h = boss != null ? 330 : 420;
            var row = HRow(body, 28, TextAnchor.MiddleCenter);
            Place((RectTransform)row.transform, 0.5f, boss != null ? 0.6f : 0.47f, 1800, h + 20);
            int i = 0;
            foreach (var r in normal) RewardCard(row.transform, r, w, h, pop ? i++ : -1);

            // ---- Boss relic choice ----
            if (boss != null)
            {
                var bh = Label(body, "<b>PUMILI NG ISANG RELIC NG BOSS</b>   <size=18><color=#8f8a86>Choose one. Boss relics are powerful, with a cost.</color></size>", 26, new Color(1f, 0.7f, 0.65f));
                Place(bh.rectTransform, 0.5f, 0.395f, 1400, 40);
                var brow = HRow(body, 30, TextAnchor.MiddleCenter);
                Place((RectTransform)brow.transform, 0.5f, 0.2f, 1600, 330);
                foreach (var rel in boss.RelicChoices) BossRelicCard(brow.transform, boss, rel, pop ? i++ : -1);
            }

            // ---- Actions ----
            var actions = HRow(body, 24, TextAnchor.MiddleCenter);
            Place((RectTransform)actions.transform, 0.5f, 0.055f, 900, 80);
            var quick = normal.Where(r => !r.Claimed && (r.Kind == RewardKind.Barya || r.Kind == RewardKind.Relic || (r.Kind == RewardKind.Potion && run.CanTakePotion))).ToList();
            if (quick.Count > 1)
            {
                var all = Btn(actions.transform, "<b>Kunin Lahat</b>", new Color(0.36f, 0.27f, 0.1f), Do(() => { foreach (var r in quick) run.ClaimReward(r); }), 26);
                Size(all, 260, 74);
                Frame(all.transform, Gold, 1.5f);
                Tip(all, "Take every Barya, potion and relic reward.");
            }
            bool left = run.Rewards.Any(r => !r.Claimed);
            var go = GoButton(actions.transform, left ? "Ituloy" : "Ituloy  ›", Do(() => run.LeaveRewards()), 300, 74);
            if (left) Tip(go, "Unclaimed rewards are left behind.");
        }

        /// <summary>One reward as a large card. index &gt;= 0 pops it in with a stagger.</summary>
        void RewardCard(Transform parent, Reward r, float w, float h, int index)
        {
            var rw = r;
            Color accent; string kind, name, desc; Sprite art = null; float artSize = h * 0.42f;
            switch (r.Kind)
            {
                case RewardKind.Barya:
                    accent = Gold; kind = "BARYA"; name = "+" + r.Amount + " Barya";
                    desc = r.Note != null ? r.Note + (r.Note == "Walang galos!" ? "\nWon without losing HP." : "") : "Spend it at the Ermitanyo.";
                    art = Icons.Thing("barya"); break;
                case RewardKind.Potion:
                    accent = PotionColor(r.Potion); kind = "GAYUMA"; name = r.Potion.Name; desc = r.Potion.Text;
                    if (!r.Claimed && !run.CanTakePotion) desc += "\n<color=#ff8a7a>Puno ang lalagyan: drink or discard one first.</color>";
                    art = PotionSprite(r.Potion); break;
                case RewardKind.Relic:
                    accent = RelicColor(r.Relic); kind = "RELIC"; name = r.Relic.Name; desc = r.Relic.Text;
                    art = RelicSprite(r.Relic); break;
                case RewardKind.Cards:
                    accent = new Color(0.72f, 0.6f, 1f); kind = "BARAHA"; name = "Bagong Baraha";
                    desc = "Pumili ng 1 sa " + (r.Cards != null ? r.Cards.Count : 3) + ", o laktawan para sa " + run.SkipBarya + " Barya.";
                    break;
                default:
                    accent = Gold; kind = "GANTIMPALA"; name = r.Label; desc = ""; break;
            }

            var b = Btn(parent, null, r.Claimed ? new Color(0.07f, 0.06f, 0.08f, 0.9f) : new Color(0.1f, 0.075f, 0.13f, 0.97f), Do(() => run.ClaimReward(rw)), 28, !r.Claimed);
            Size(b, w, h);
            var cb = b.colors; cb.highlightedColor = new Color(1.25f, 1.2f, 1.3f, 1f); cb.disabledColor = Color.white; b.colors = cb;
            Frame(b.transform, r.Claimed ? new Color(1, 1, 1, 0.08f) : new Color(accent.r, accent.g, accent.b, 0.75f), r.Claimed ? 1 : 2);
            var inner = MakeRect("Inner", b.transform); Stretch(inner);
            var cg = inner.gameObject.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false; cg.alpha = r.Claimed ? 0.4f : 1f;

            var k = Label(inner, "<b>" + kind + "</b>", 16, new Color(accent.r, accent.g, accent.b, 0.9f));
            Place(k.rectTransform, 0.5f, 1, w, 30, 0, -24);

            var glow = Box(inner, new Color(accent.r, accent.g, accent.b, 0.28f), "Glow"); glow.sprite = Tex.Glow; glow.raycastTarget = false;
            Place(glow.rectTransform, 0.5f, 0.62f, artSize * 1.9f, artSize * 1.9f);
            if (r.Kind == RewardKind.Cards && r.Cards != null && r.Cards.Count > 0)
            {
                // A little fan of the actual cards on offer.
                var fan = MakeRect("Fan", inner); Place(fan, 0.5f, 0.6f, artSize * 1.6f, artSize * 1.1f);
                int n = r.Cards.Count;
                for (int c = 0; c < n; c++)
                {
                    float u = n == 1 ? 0 : c / (float)(n - 1) * 2 - 1;
                    var holder = MakeRect("C", fan); Place(holder, 0.5f, 0.5f, artSize * 0.62f, artSize * 0.92f, u * artSize * 0.42f, -Mathf.Abs(u) * 8);
                    holder.localEulerAngles = new Vector3(0, 0, -u * 12);
                    var cv = CardView(holder, r.Cards[c], artSize * 0.62f, artSize * 0.92f, r.Cards[c].BaseCost, true, false, null);
                    Stretch((RectTransform)cv.transform);
                }
            }
            else if (art != null)
            {
                var ai = Icon(inner, art, Color.white, artSize);
                Place(ai.rectTransform, 0.5f, 0.62f, artSize, artSize);
            }

            var nt = Label(inner, "<b>" + name + "</b>", w > 280 ? 26 : 23, r.Claimed ? TextDim : TextMain);
            Place(nt.rectTransform, 0.5f, 0.31f, w - 24, 40);
            var dt = Label(inner, desc, 16, new Color(0.8f, 0.76f, 0.7f), TextAnchor.UpperCenter);
            Place(dt.rectTransform, 0.5f, 0.17f, w - 30, h * 0.2f);

            // Footer: what clicking does, or a taken mark.
            var foot = RBox(inner, r.Claimed ? new Color(0.2f, 0.3f, 0.2f, 0.9f) : new Color(accent.r * 0.35f, accent.g * 0.35f, accent.b * 0.35f, 0.95f), "Foot", 3f);
            Place(foot.rectTransform, 0.5f, 0, w - 40, 38, 0, 26);
            var fl = Label(foot.transform, r.Claimed ? "<b>NAKUHA</b>" : r.Kind == RewardKind.Cards ? "<b>PUMILI</b>" : "<b>KUNIN</b>", 18, r.Claimed ? new Color(0.7f, 1f, 0.72f) : Color.white);
            Stretch(fl.rectTransform);

            if (r.Potion != null) Tip(b, "<b>" + r.Potion.Name + "</b>\n" + r.Potion.Text);
            else if (r.Relic != null) Tip(b, "<b>" + r.Relic.Name + "</b>\n" + r.Relic.Text);
            if (index >= 0) b.gameObject.AddComponent<PopIn>().Delay = 0.12f + index * 0.08f;
        }

        void BossRelicCard(Transform parent, Reward boss, RelicDef rel, int index)
        {
            var rr = rel; var bw = boss;
            Color rc = RelicColor(rel);
            var b = Btn(parent, null, new Color(0.14f, 0.06f, 0.09f, 0.97f), Do(() => run.ChooseBossRelic(bw, rr)));
            Size(b, 420, 310);
            var cb = b.colors; cb.highlightedColor = new Color(1.3f, 1.2f, 1.2f, 1f); b.colors = cb;
            Frame(b.transform, new Color(1f, 0.45f, 0.4f, 0.7f), 2);
            var glow = Box(b.transform, new Color(rc.r, rc.g, rc.b, 0.3f), "Glow"); glow.sprite = Tex.Glow; glow.raycastTarget = false;
            Place(glow.rectTransform, 0.5f, 0.66f, 240, 240);
            var hold = MakeRect("Badge", b.transform); Place(hold, 0.5f, 0.66f, 130, 130);
            var badge = RelicBadge(hold, rel, 130); badge.raycastTarget = false;
            var t = Label(b.transform, "<b>" + rel.Name + "</b>\n<size=17><color=#d8cfc2>" + rel.Text + "</color></size>", 25, TextMain, TextAnchor.UpperCenter);
            Place(t.rectTransform, 0.5f, 0.2f, 390, 110);
            Tip(b, "<b>" + rel.Name + "</b>\n" + rel.Text);
            if (index >= 0) b.gameObject.AddComponent<PopIn>().Delay = 0.12f + index * 0.08f;
        }
    }
}
