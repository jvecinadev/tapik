// The in-run HUD (top bar with portrait, HP, Barya, potions, relics, deck and pause), item badges with the painted
// relic/potion art, and the pause menu (resume, Card Book, back to main menu, quit).
using System;
using System.Linq;
using Tapik.Core;
using UnityEngine;
using UnityEngine.UI;
using static Tapik.UI.UIKit;

namespace Tapik.UI
{
    public partial class TapikGame
    {
        bool paused;
        string pausePage = "menu";   // "menu", "book" or "confirm"

        // ========================== Item art ==========================

        static Sprite RelicSprite(RelicDef r) { var a = Art(r.Id); return a != null ? a : Icons.Relic(r.Id); }
        static Sprite PotionSprite(PotionDef p) { var a = Art(p.Id); return a != null ? a : Icons.Potion(p.Id); }

        /// <summary>A round medallion holding a relic's art, ringed in its rarity colour.</summary>
        static Image RelicBadge(Transform parent, RelicDef r, float size)
        {
            Color rc = RelicColor(r);
            var disc = Box(parent, new Color(0.09f, 0.07f, 0.12f, 0.95f), "Relic"); disc.sprite = Tex.Disc;
            disc.rectTransform.sizeDelta = new Vector2(size, size);
            var glow = Box(disc.transform, new Color(rc.r, rc.g, rc.b, 0.28f), "Glow"); glow.sprite = Tex.Glow; glow.raycastTarget = false;
            Stretch(glow.rectTransform, -size * 0.12f, -size * 0.12f, -size * 0.12f, -size * 0.12f);
            Icon(disc.transform, Icons.Ring, new Color(rc.r, rc.g, rc.b, 0.9f), size);
            Icon(disc.transform, RelicSprite(r), Color.white, size * 0.86f);
            return disc;
        }

        static Image PotionImage(Transform parent, PotionDef p, float size) { return Icon(parent, PotionSprite(p), Color.white, size); }

        // ========================== Top bar ==========================

        void BuildTopBar()
        {
            var barImg = Box(root, new Color(0.035f, 0.025f, 0.05f, 0.92f), "TopBar");
            var bar = barImg.rectTransform;
            bar.anchorMin = new Vector2(0, 1); bar.anchorMax = new Vector2(1, 1);
            bar.offsetMin = new Vector2(0, -88); bar.offsetMax = Vector2.zero;
            var sheen = Box(bar, new Color(1, 1, 1, 0.035f), "Sheen"); sheen.raycastTarget = false;
            Anchor(sheen.rectTransform, 0, 0.5f, 1, 1);
            var line = Box(bar, GoldDim, "Line"); line.raycastTarget = false;
            var lrt = line.rectTransform; lrt.anchorMin = Vector2.zero; lrt.anchorMax = new Vector2(1, 0); lrt.offsetMin = new Vector2(0, -1); lrt.offsetMax = new Vector2(0, 1);
            var shade = Box(bar, new Color(0, 0, 0, 0.35f), "Shade"); shade.sprite = Tex.Glow; shade.raycastTarget = false;
            var srt = shade.rectTransform; srt.anchorMin = Vector2.zero; srt.anchorMax = new Vector2(1, 0); srt.offsetMin = new Vector2(0, -26); srt.offsetMax = new Vector2(0, -1);

            var row = HRow(bar, 16, TextAnchor.MiddleLeft, 0);
            Stretch((RectTransform)row.transform, 16, 8, 16, 8);
            var p = run.Player;

            // Who and where.
            var med = MakeRect("Portrait", row.transform); Size(med, 70, 70);
            Portrait(med, run.Character, 70);
            string where = run.Act <= 3 ? ActName(run.Act) + (run.Current != null ? "  ·  Floor " + Math.Min(run.Current.Floor, 16) : "") : ActName(run.Act);
            Size(Label(row.transform, "<b>" + run.Character.Name + "</b>\n<size=17><color=#c9b48a>" + where + "</color></size>", 26, TextMain, TextAnchor.MiddleLeft), 300, 70);
            Divider(row.transform);

            // Vital stats.
            var hp = Stat(row.transform, Icons.Heart, Danger, p.Hp + "/" + p.MaxHp, "<b>HP</b>\nAt 0 the run ends.", 156);
            var fillBg = Box(hp.transform, new Color(0.3f, 0.05f, 0.07f, 0.9f), "HpLine"); fillBg.raycastTarget = false;
            var frt = fillBg.rectTransform; frt.anchorMin = new Vector2(0.36f, 0.14f); frt.anchorMax = new Vector2(0.9f, 0.14f); frt.offsetMin = new Vector2(0, -2); frt.offsetMax = new Vector2(0, 2);
            var fill = Box(fillBg.transform, Danger, "Fill"); fill.raycastTarget = false;
            Anchor(fill.rectTransform, 0, 0, Mathf.Clamp01((float)p.Hp / Mathf.Max(1, p.MaxHp)), 1);
            var hpText = hp.GetComponentInChildren<Text>(); var fillRt = fill.rectTransform;
            hp.gameObject.AddComponent<LiveTick>().Tick = () =>
            {
                hpText.text = "<b>" + Mathf.Max(0, p.Hp) + "/" + p.MaxHp + "</b>";
                fillRt.anchorMax = new Vector2(Mathf.Clamp01((float)p.Hp / Mathf.Max(1, p.MaxHp)), 1);
            };
            var by = Stat(row.transform, null, Gold, ((int)shownBarya).ToString(), "<b>Barya</b>\nCoins. Spend them at the Ermitanyo (merchant), on Hasa upgrades and in events.", 132);
            BaryaCounter(by.GetComponentInChildren<Text>());
            Divider(row.transform);

            // Potions.
            var pots = HRow(row.transform, 8);
            Size(pots, run.Potions.Length * 66 + (run.Potions.Length - 1) * 8, 70);
            for (int i = 0; i < run.Potions.Length; i++)
            {
                int slot = i;
                var pot = run.Potions[i];
                if (pot == null)
                {
                    var empty = RBox(pots.transform, new Color(1, 1, 1, 0.04f), "EmptyPotion", 2.4f);
                    Size(empty, 66, 66);
                    Frame(empty.transform, new Color(1, 1, 1, 0.08f), 1);
                    Icon(empty.transform, Icons.Flask, new Color(1, 1, 1, 0.1f), 36);
                    Tip(empty, "Empty potion slot");
                    continue;
                }
                bool sel = slot == selectedPotion;
                var pb = Btn(pots.transform, null, sel ? new Color(0.55f, 0.42f, 0.15f) : new Color(0.12f, 0.09f, 0.16f), Do(() => ClickPotion(slot)), 28, true);
                ((Image)pb.targetGraphic).pixelsPerUnitMultiplier = 2.4f;
                Size(pb, 66, 66);
                Frame(pb.transform, sel ? Gold : new Color(1, 1, 1, 0.14f), sel ? 2 : 1);
                var pg = Box(pb.transform, new Color(PotionColor(pot).r, PotionColor(pot).g, PotionColor(pot).b, 0.25f), "Glow"); pg.sprite = Tex.Glow; pg.raycastTarget = false;
                Place(pg.rectTransform, 0.5f, 0.45f, 70, 70);
                PotionImage(pb.transform, pot, 60);
                Tip(pb, "<b>" + pot.Name + "</b>\n" + pot.Text + "\n<color=#8f8a86>Click to drink" + (pot.NeedsTarget ? ", then choose a target." : ".") + "</color>");
                var x = Btn(pb.transform, null, new Color(0.45f, 0.12f, 0.12f), Do(() => { run.DiscardPotion(slot); selectedPotion = -1; }));
                ((Image)x.targetGraphic).sprite = Tex.Disc; ((Image)x.targetGraphic).type = Image.Type.Simple;
                var xrt = (RectTransform)x.transform; xrt.anchorMin = xrt.anchorMax = new Vector2(1, 1); xrt.sizeDelta = new Vector2(22, 22); xrt.anchoredPosition = new Vector2(-2, -2);
                Icon(x.transform, Icons.Cross, Color.white, 11);
                Tip(x, "Discard this potion");
            }
            Divider(row.transform);

            // Relics.
            var relics = HRow(row.transform, 6, TextAnchor.MiddleLeft);
            relics.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            foreach (var r in run.Relics)
            {
                var badge = RelicBadge(relics.transform, r, 56);
                Size(badge, 56, 56);
                Tip(badge, "<b>" + r.Name + "</b>  <color=#8f8a86>" + r.Rarity + " relic</color>\n" + r.Text);
            }

            // Deck and pause.
            var deck = Btn(row.transform, null, new Color(0.17f, 0.12f, 0.22f), Do(() => pileView = "deck"));
            Size(deck, 112, 62);
            Frame(deck.transform, new Color(1, 1, 1, 0.12f), 1);
            var back = Art("back_0");
            var mini = CardBackImage(deck.transform, back, 1); var mrt = mini.rectTransform;
            mrt.anchorMin = mrt.anchorMax = new Vector2(0, 0.5f); mrt.sizeDelta = new Vector2(34, 47); mrt.anchoredPosition = new Vector2(30, 0); mrt.localEulerAngles = new Vector3(0, 0, -8);
            var dc = Label(deck.transform, "<b>" + run.Deck.Count + "</b>", 28, TextMain, TextAnchor.MiddleLeft);
            Stretch(dc.rectTransform, 60, 0, 4, 0);
            Tip(deck, "<b>Your deck</b>\nClick to see every card you own.");

            var pause = Btn(row.transform, null, new Color(0.17f, 0.12f, 0.22f), Do(() => { paused = true; pausePage = "menu"; }));
            Size(pause, 62, 62);
            Frame(pause.transform, new Color(1, 1, 1, 0.12f), 1);
            Icon(pause.transform, Icons.Pause, new Color(0.92f, 0.86f, 0.75f), 28);
            Tip(pause, "<b>Pause</b>  <color=#8f8a86>[Esc]</color>");
        }

        static void Divider(Transform row)
        {
            var d = Box(row, new Color(1, 1, 1, 0.1f), "Divider"); d.raycastTarget = false;
            Size(d, 2, 52);
        }

        /// <summary>A round portrait medallion cropped to the character's face.</summary>
        static void Portrait(RectTransform holder, CharacterDef ch, float size)
        {
            Color cc = new Color(ch.R, ch.G, ch.B);
            var glow = Box(holder, new Color(cc.r, cc.g, cc.b, 0.4f), "Glow"); glow.sprite = Tex.Glow; glow.raycastTarget = false;
            Place(glow.rectTransform, 0.5f, 0.5f, size * 1.45f, size * 1.45f);
            var disc = Box(holder, Color.Lerp(cc, Color.black, 0.6f), "Disc"); disc.sprite = Tex.Disc; disc.raycastTarget = false;
            Stretch(disc.rectTransform, 3, 3, 3, 3);
            disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var art = Art(ch.Id);
            if (art != null)
            {
                float h = size * art.rect.height / art.rect.width;
                var face = Box(disc.transform, Color.white, "Face"); face.sprite = art; face.raycastTarget = false;
                var frt = face.rectTransform; frt.anchorMin = frt.anchorMax = new Vector2(0.5f, 0.5f); frt.sizeDelta = new Vector2(size * 1.15f, h * 1.15f);
                frt.anchoredPosition = new Vector2(0, -h * 0.17f);
            }
            else Icon(disc.transform, Icons.Skull, new Color(1, 1, 1, 0.5f), size * 0.6f);
            Icon(holder, Icons.Ring, Gold, size);
        }

        // ========================== Pause ==========================

        void BuildPause()
        {
            if (pausePage == "book") { BuildCardBook(() => pausePage = "menu"); return; }
            if (pausePage == "help") { BuildHelp(() => pausePage = "menu"); return; }
            if (pausePage == "settings") { BuildSettings(() => pausePage = "menu"); return; }

            var dim = Box(root, new Color(0.02f, 0.01f, 0.04f, 0.82f), "Pause");
            Stretch(dim.rectTransform);
            var vg = Box(dim.transform, new Color(0, 0, 0, 0.6f), "Vignette"); vg.sprite = Tex.Vignette; vg.raycastTarget = false;
            Stretch(vg.rectTransform);

            var panel = RBox(dim.transform, new Color(0.07f, 0.05f, 0.1f, 0.97f), "Panel", 1.2f);
            var prt = panel.rectTransform; prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            Frame(panel.transform, GoldDim, 2);
            var halo = Box(panel.transform, new Color(0.9f, 0.4f, 0.3f, 0.12f), "Halo"); halo.sprite = Tex.Glow; halo.raycastTarget = false;
            Stretch(halo.rectTransform, -160, -160, -160, -160); halo.transform.SetAsFirstSibling();

            var col = VCol(panel.transform, 16, TextAnchor.MiddleCenter, 30);
            Stretch((RectTransform)col.transform);

            if (pausePage == "confirm")
            {
                prt.sizeDelta = new Vector2(640, 420);
                Size(Title(col.transform, "Iwan ang Laban?", 46), 560, 70);
                Size(Label(col.transform, "Babalik ka sa main menu.\nMawawala ang kasalukuyang takbo.", 24, TextDim), 560, 80);
                var yes = MenuButton(col.transform, "OO, UMALIS", Do(() => { run = null; paused = false; page = Page.MainMenu; plan.Clear(); }));
                Size(yes, 460, 70);
                var no = MenuButton(col.transform, "HINDI", Do(() => pausePage = "menu"));
                Size(no, 460, 70);
                return;
            }

            prt.sizeDelta = new Vector2(640, 780);
            var head = Title(col.transform, "N A K A H I N T O", 50);
            Size(head, 560, 76);
            Size(Label(col.transform, run.Character.Name + "  ·  " + ActName(run.Act), 22, TextDim), 560, 34);
            var orn = Box(col.transform, GoldDim, "Line"); orn.raycastTarget = false; Size(orn, 380, 2);
            PauseButton(col.transform, Icons.Play, "ITULOY", Do(() => paused = false));
            PauseButton(col.transform, Icons.Book, "AKLAT NG BARAHA", Do(() => { pausePage = "book"; bookScrollPos = 1f; }));
            PauseButton(col.transform, null, "PAANO MAGLARO", Do(() => { pausePage = "help"; helpTab = 0; }));
            PauseButton(col.transform, Icons.Gear, "MGA SETTING", Do(() => pausePage = "settings"));
            PauseButton(col.transform, Icons.Door, "BUMALIK SA MENU", Do(() => pausePage = "confirm"));
            PauseButton(col.transform, Icons.Cross, "UMALIS SA LARO", Quit, true);
        }

        /// <summary>A pause-menu row: an icon medallion on the left, the label beside it, a soft hover highlight.</summary>
        static void PauseButton(Transform parent, Sprite icon, string title, Action onClick, bool danger = false)
        {
            var b = Btn(parent, null, danger ? new Color(0.24f, 0.08f, 0.09f, 0.95f) : new Color(0.15f, 0.1f, 0.18f, 0.95f), onClick);
            var cb = b.colors;
            cb.normalColor = new Color(0.78f, 0.76f, 0.8f, 1f); cb.highlightedColor = Color.white; cb.selectedColor = cb.normalColor; cb.pressedColor = new Color(0.65f, 0.6f, 0.6f, 1f); cb.fadeDuration = 0.1f;
            b.colors = cb;
            Size(b, 480, 74);
            Frame(b.transform, danger ? new Color(0.9f, 0.4f, 0.35f, 0.55f) : GoldDim, 1.5f);

            var med = Box(b.transform, new Color(0.06f, 0.04f, 0.08f, 1f), "Medallion"); med.sprite = Tex.Disc; med.raycastTarget = false;
            var mrt = med.rectTransform; mrt.anchorMin = mrt.anchorMax = new Vector2(0, 0.5f); mrt.sizeDelta = new Vector2(54, 54); mrt.anchoredPosition = new Vector2(44, 0);
            var glow = Box(med.transform, new Color(1f, 0.75f, 0.35f, 0.18f), "Glow"); glow.sprite = Tex.Glow; glow.raycastTarget = false;
            Stretch(glow.rectTransform, -14, -14, -14, -14);
            Icon(med.transform, Icons.Ring, danger ? new Color(0.95f, 0.45f, 0.4f) : Gold, 54);
            if (icon != null) Icon(med.transform, icon, danger ? new Color(1f, 0.6f, 0.55f) : Gold, 24);
            else { var q = Label(med.transform, "<b>?</b>", 30, Gold); Stretch(q.rectTransform, 0, 0, 0, 2); }

            var t = Label(b.transform, "<b>" + title + "</b>", 28, TextMain, TextAnchor.MiddleLeft);
            Stretch(t.rectTransform, 92, 0, 20, 0);
        }

        void TogglePause()
        {
            if (paused) { if (pausePage == "menu") paused = false; else pausePage = "menu"; }
            else { paused = true; pausePage = "menu"; }
            Refresh();
        }
    }
}
