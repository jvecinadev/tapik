// "Mga Dala": everything the player carries, readable at full size.
// - In the top bar: larger potion slots (ready-to-drink glow in combat) and relic medallions; any of them, the
//   "Dala" bag button, or the I / Tab key opens the panel.
// - The panel lists each potion with its art, full text and DRINK / DISCARD buttons (discarding is no longer a tiny
//   corner X), and every relic with art, rarity and full text.
using System.Linq;
using Tapik.Core;
using UnityEngine;
using UnityEngine.UI;
using static Tapik.UI.UIKit;

namespace Tapik.UI
{
    public partial class TapikGame
    {
        int itemsFocus = -1;          // potion slot highlighted when the panel opens, -1 for none
        Run relicRun; int relicsSeen; // to pop in a newly gained relic
        bool itemsWasOpen, itemsPop;    // pop the panel's cards in only when it first opens

        bool CanDrinkNow
        {
            get
            {
                var c = run.Combat;
                return run.Screen == Tapik.Core.Screen.Combat && c != null && !c.Over && c.Pending == null && run.Choice == null && !resolving && !busy;
            }
        }

        void OpenItems(int focus) { itemsFocus = focus; pileView = "items"; selectedPotion = -1; selectedCard = null; }

        // ========================== Top bar section ==========================

        /// <summary>Potion slots, relic medallions and the bag button, built into the top bar row.</summary>
        void BuildItemBar(Transform row)
        {
            const float Slot = 74;
            if (pileView != "items") itemsWasOpen = false;
            bool drinkable = CanDrinkNow;

            var pots = HRow(row, 8);
            Size(pots, run.Potions.Length * Slot + (run.Potions.Length - 1) * 8, 76);
            for (int i = 0; i < run.Potions.Length; i++)
            {
                int slot = i;
                var pot = run.Potions[i];
                if (pot == null)
                {
                    var empty = Btn(pots.transform, null, new Color(1, 1, 1, 0.035f), Do(() => OpenItems(-1)));
                    ((Image)empty.targetGraphic).pixelsPerUnitMultiplier = 2.4f;
                    Size(empty, Slot, Slot);
                    Frame(empty.transform, new Color(1, 1, 1, 0.08f), 1);
                    Icon(empty.transform, Icons.Flask, new Color(1, 1, 1, 0.09f), 38);
                    Tip(empty, "<b>Walang laman</b>\nEmpty potion slot. Potions drop from fights and are sold by the Ermitanyo.");
                    continue;
                }
                bool sel = slot == selectedPotion;
                Color pc = PotionColor(pot);
                var pb = Btn(pots.transform, null, sel ? new Color(0.55f, 0.42f, 0.15f) : new Color(0.12f, 0.09f, 0.16f),
                             Do(() => { if (CanDrinkNow) ClickPotion(slot); else OpenItems(slot); }), 28, true);
                ((Image)pb.targetGraphic).pixelsPerUnitMultiplier = 2.4f;
                Size(pb, Slot, Slot);
                var pg = Box(pb.transform, new Color(pc.r, pc.g, pc.b, drinkable ? 0.42f : 0.22f), "Glow"); pg.sprite = Tex.Glow; pg.raycastTarget = false;
                Place(pg.rectTransform, 0.5f, 0.45f, 84, 84);
                if (drinkable && !sel) AddPulse(pg, 0.12f, slot * 0.4f, 1.3f);
                PotionImage(pb.transform, pot, 66);
                Frame(pb.transform, sel ? Gold : drinkable ? new Color(pc.r, pc.g, pc.b, 0.75f) : new Color(1, 1, 1, 0.14f), sel ? 2.5f : 1.5f);
                Tip(pb, "<b>" + pot.Name + "</b>\n" + pot.Text + "\n<color=#8f8a86>" +
                        (drinkable ? "Click to drink" + (pot.NeedsTarget ? ", then choose a target." : ".") : "Usable on your turn in combat. Click for details.") +
                        "\n[I] Mga Dala: details and discard</color>");
            }
            Divider(row);

            // Relics: medallions until the space runs out, then a "+N" chip. All open the panel.
            var relics = HRow(row, 8, TextAnchor.MiddleLeft);
            relics.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            if (relicRun != run) { relicRun = run; relicsSeen = run.Relics.Count; }
            const int MaxShown = 6;   // what fits beside the other top-bar items at 1920 wide
            int shown = Mathf.Min(run.Relics.Count, run.Relics.Count > MaxShown ? MaxShown - 1 : MaxShown);
            for (int i = 0; i < shown; i++)
            {
                var r = run.Relics[i];
                var hold = Btn(relics.transform, null, new Color(0, 0, 0, 0), Do(() => OpenItems(-1)));
                Size(hold, 62, 62);
                var badge = RelicBadge(hold.transform, r, 62);
                badge.raycastTarget = false;
                Tip(hold, "<b>" + r.Name + "</b>  <color=#8f8a86>" + RarityName(r.Rarity) + " relic</color>\n" + r.Text);
                if (i >= relicsSeen) hold.gameObject.AddComponent<PopIn>().Delay = 0.15f;
            }
            if (run.Relics.Count > shown)
            {
                var more = Btn(relics.transform, "<b>+" + (run.Relics.Count - shown) + "</b>", new Color(0.14f, 0.1f, 0.18f), Do(() => OpenItems(-1)), 24);
                Size(more, 62, 62);
                Frame(more.transform, GoldDim, 1.5f);
                Tip(more, "More relics. Click to see them all.");
            }
            relicsSeen = run.Relics.Count;

            // Bag: opens the panel.
            var bag = Btn(row, null, new Color(0.17f, 0.12f, 0.22f), Do(() => OpenItems(-1)));
            Size(bag, 112, 62);
            Frame(bag.transform, new Color(1, 1, 1, 0.12f), 1);
            var bi = Icon(bag.transform, Icons.Thing("chest"), Color.white, 40).rectTransform;
            bi.anchorMin = bi.anchorMax = new Vector2(0, 0.5f); bi.anchoredPosition = new Vector2(30, 2);
            var bl = Label(bag.transform, "<b>Dala</b>\n<size=14><color=#8f8a86>[I]</color></size>", 20, TextMain, TextAnchor.MiddleLeft);
            Stretch(bl.rectTransform, 56, 0, 4, 0);
            Tip(bag, "<b>Mga Dala</b>  <color=#8f8a86>[I]</color>\nYour potions and relics, in full.");
        }

        static string RarityName(RelicRarity r)
        {
            switch (r)
            {
                case RelicRarity.Starter: return "Panimula";
                case RelicRarity.Common: return "Karaniwan";
                case RelicRarity.Uncommon: return "Di-karaniwan";
                case RelicRarity.Rare: return "Bihira";
                default: return "Boss";
            }
        }

        // ========================== Panel ==========================

        void BuildItems()
        {
            itemsPop = !itemsWasOpen; itemsWasOpen = true;
            var dim = Box(root, new Color(0.02f, 0.01f, 0.04f, 0.94f), "Items");
            Stretch(dim.rectTransform);
            var vg = Box(dim.transform, new Color(0, 0, 0, 0.55f), "Vignette"); vg.sprite = Tex.Vignette; vg.raycastTarget = false;
            Stretch(vg.rectTransform);

            var title = Title(dim.transform, "Mga Dala", 52);
            Anchor(title.rectTransform, 0, 0.885f, 1, 0.975f);
            var sub = Label(dim.transform, "Ang iyong mga gayuma at relic", 22, TextDim);
            Anchor(sub.rectTransform, 0, 0.85f, 1, 0.895f);

            // ---- Potions ----
            var left = RBox(dim.transform, new Color(0.07f, 0.05f, 0.1f, 0.96f), "Potions", 1.2f);
            Anchor(left.rectTransform, 0.035f, 0.13f, 0.355f, 0.83f);
            Frame(left.transform, GoldDim, 1.5f);
            int filled = run.Potions.Count(p => p != null);
            var lh = Label(left.transform, "<b>GAYUMA</b>   <size=18><color=#8f8a86>" + filled + " / " + run.Potions.Length + "</color></size>", 28, Gold, TextAnchor.MiddleLeft);
            Anchor(lh.rectTransform, 0, 0.9f, 1, 1); lh.rectTransform.offsetMin = new Vector2(28, 0);
            var col = VCol(left.transform, 14, TextAnchor.UpperCenter, 0);
            Anchor((RectTransform)col.transform, 0, 0, 1, 0.9f);
            ((RectTransform)col.transform).offsetMin = new Vector2(20, 20); ((RectTransform)col.transform).offsetMax = new Vector2(-20, 0);
            bool drinkable = CanDrinkNow;
            for (int i = 0; i < run.Potions.Length; i++) PotionRow(col.transform, i, drinkable);

            // ---- Relics ----
            var right = RBox(dim.transform, new Color(0.07f, 0.05f, 0.1f, 0.96f), "Relics", 1.2f);
            Anchor(right.rectTransform, 0.37f, 0.13f, 0.965f, 0.83f);
            Frame(right.transform, GoldDim, 1.5f);
            var rh = Label(right.transform, "<b>MGA RELIC</b>   <size=18><color=#8f8a86>" + run.Relics.Count + "</color></size>", 28, Gold, TextAnchor.MiddleLeft);
            Anchor(rh.rectTransform, 0, 0.9f, 1, 1); rh.rectTransform.offsetMin = new Vector2(28, 0);
            if (run.Relics.Count == 0)
            {
                var none = Label(right.transform, "Wala ka pang relic.\n<size=20><color=#8f8a86>Relics come from elites, bosses, treasure and the Ermitanyo. They work on their own, all run long.</color></size>", 28, TextDim);
                Anchor(none.rectTransform, 0.1f, 0.3f, 0.9f, 0.7f);
            }
            else
            {
                RectTransform content;
                var sr = Scroll(right.transform, out content);
                Anchor((RectTransform)sr.transform, 0, 0, 1, 0.9f);
                ((RectTransform)sr.transform).offsetMin = new Vector2(16, 16); ((RectTransform)sr.transform).offsetMax = new Vector2(-16, 0);
                var grid = content.gameObject.AddComponent<GridLayoutGroup>();
                grid.cellSize = new Vector2(530, 138); grid.spacing = new Vector2(14, 14);
                grid.childAlignment = TextAnchor.UpperCenter;
                grid.padding = new RectOffset(4, 4, 4, 4);
                content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                int idx = 0;
                foreach (var r in run.Relics) RelicRow(content, r, idx++);
            }

            var close = Btn(dim.transform, "<b>Isara</b>  <size=16>[Esc] [I]</size>", ButtonCol, Do(() => { pileView = null; itemsFocus = -1; }), 28);
            Anchor((RectTransform)close.transform, 0.42f, 0.03f, 0.58f, 0.105f);
        }

        void PotionRow(Transform parent, int slot, bool drinkable)
        {
            var pot = run.Potions[slot];
            bool focus = slot == itemsFocus;
            var card = RBox(parent, pot == null ? new Color(1, 1, 1, 0.025f) : new Color(0.11f, 0.08f, 0.14f, 1f), "Potion", 1.4f);
            Size(card, 560, 168);
            Frame(card.transform, focus ? Gold : pot == null ? new Color(1, 1, 1, 0.07f) : new Color(1, 1, 1, 0.12f), focus ? 2.5f : 1);
            if (pot == null)
            {
                Icon(card.transform, Icons.Flask, new Color(1, 1, 1, 0.08f), 70).rectTransform.anchoredPosition = new Vector2(-190, 0);
                var e = Label(card.transform, "Walang laman\n<size=17><color=#77727a>From fights and the Ermitanyo.</color></size>", 22, TextDim, TextAnchor.MiddleLeft);
                Stretch(e.rectTransform, 140, 0, 20, 0);
                return;
            }
            Color pc = PotionColor(pot);
            var glow = Box(card.transform, new Color(pc.r, pc.g, pc.b, 0.3f), "Glow"); glow.sprite = Tex.Glow; glow.raycastTarget = false;
            Place(glow.rectTransform, 0, 0.5f, 170, 170, 80, 0);
            var art = PotionImage(card.transform, pot, 112);
            art.rectTransform.anchorMin = art.rectTransform.anchorMax = new Vector2(0, 0.5f); art.rectTransform.anchoredPosition = new Vector2(80, 0);
            var t = Label(card.transform, "<b>" + pot.Name + "</b>\n<size=18><color=#cfc6b8>" + pot.Text + "</color></size>", 24, TextMain, TextAnchor.UpperLeft);
            Stretch(t.rectTransform, 158, 56, 16, 14);

            int s = slot;
            var drink = Btn(card.transform, "<b>INUMIN</b>", drinkable ? new Color(0.2f, 0.4f, 0.24f) : new Color(0.16f, 0.16f, 0.18f),
                            Do(() => { pileView = null; itemsFocus = -1; ClickPotion(s); }), 20, drinkable);
            var drt = (RectTransform)drink.transform; drt.anchorMin = drt.anchorMax = new Vector2(0, 0); drt.pivot = new Vector2(0, 0);
            drt.sizeDelta = new Vector2(150, 42); drt.anchoredPosition = new Vector2(158, 12);
            Tip(drink, drinkable ? "Drink it now" + (pot.NeedsTarget ? ", then choose a target." : ".") : "Potions can only be drunk on your turn in combat.");
            var toss = Btn(card.transform, "ITAPON", new Color(0.3f, 0.1f, 0.11f), Do(() => { run.DiscardPotion(s); if (itemsFocus == s) itemsFocus = -1; }), 18);
            var trt = (RectTransform)toss.transform; trt.anchorMin = trt.anchorMax = new Vector2(0, 0); trt.pivot = new Vector2(0, 0);
            trt.sizeDelta = new Vector2(120, 42); trt.anchoredPosition = new Vector2(318, 12);
            Tip(toss, "Throw it away to free the slot.");
        }

        void RelicRow(Transform parent, RelicDef r, int index)
        {
            Color rc = RelicColor(r);
            var card = RBox(parent, new Color(0.11f, 0.08f, 0.14f, 1f), "Relic", 1.4f);
            Frame(card.transform, new Color(rc.r, rc.g, rc.b, 0.35f), 1);
            var hold = MakeRect("Badge", card.transform);
            hold.anchorMin = hold.anchorMax = new Vector2(0, 0.5f); hold.sizeDelta = new Vector2(100, 100); hold.anchoredPosition = new Vector2(70, 0);
            var badge = RelicBadge(hold, r, 100); badge.raycastTarget = false;
            var t = Label(card.transform, "<b>" + r.Name + "</b>   <size=16><color=#" + ColorUtility.ToHtmlStringRGB(Color.Lerp(rc, Color.white, 0.25f)) + ">" + RarityName(r.Rarity).ToUpper() + "</color></size>\n<size=18><color=#cfc6b8>" + r.Text + "</color></size>", 23, TextMain, TextAnchor.UpperLeft);
            Stretch(t.rectTransform, 136, 10, 16, 12);
            if (itemsPop) card.gameObject.AddComponent<PopIn>().Delay = 0.02f + Mathf.Min(index, 12) * 0.03f;
        }
    }
}
