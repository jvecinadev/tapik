// "Paano Maglaro" (How to play): a tabbed guide reachable from the main menu and the pause menu.
// Rules text comes from Core where it exists (StatusInfo.Describe), so the guide cannot drift from the game.
using System;
using Tapik.Core;
using UnityEngine;
using UnityEngine.UI;
using static Tapik.UI.UIKit;

namespace Tapik.UI
{
    public partial class TapikGame
    {
        static readonly string[] HelpTabs = { "Layunin", "Ang Laban", "Mga Salita", "Ang Mapa", "Kontrol" };
        static readonly string[] HelpTabsEn = { "The goal", "Combat", "Keywords", "The map", "Controls" };
        int helpTab;

        const string HelpSeenKey = "tapik.helpSeen";
        static bool HelpSeen { get { return PlayerPrefs.GetInt(HelpSeenKey, 0) == 1; } }

        void BuildHelp(Action onBack)
        {
            if (!HelpSeen) { PlayerPrefs.SetInt(HelpSeenKey, 1); PlayerPrefs.Save(); }
            Backdrop(root, 0.6f);

            var title = Title(root, "Paano Maglaro", 52);
            Anchor(title.rectTransform, 0, 0.88f, 1, 0.97f);
            Ornament(root, 0.5f, 0.875f, 460);

            var back = Btn(root, "‹ Bumalik", new Color(0.3f, 0.2f, 0.25f, 0.9f), Do(onBack), 26);
            var brt = (RectTransform)back.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(0, 1); brt.pivot = new Vector2(0, 1);
            brt.sizeDelta = new Vector2(190, 60); brt.anchoredPosition = new Vector2(30, -26);
            Frame(back.transform, GoldDim, 1);

            // ---- Tabs ----
            var tabs = VCol(root, 10, TextAnchor.UpperCenter);
            Anchor((RectTransform)tabs.transform, 0.1f, 0.1f, 0.3f, 0.84f);
            for (int i = 0; i < HelpTabs.Length; i++)
            {
                int ti = i; bool on = i == helpTab;
                var b = Btn(tabs.transform, null, on ? new Color(0.36f, 0.2f, 0.16f, 0.98f) : new Color(0.1f, 0.07f, 0.12f, 0.92f), Do(() => helpTab = ti));
                Size(b, 360, 76);
                Frame(b.transform, on ? Gold : GoldDim, on ? 2 : 1);
                var t = Label(b.transform, "<b>" + HelpTabs[i] + "</b>\n<size=16><color=#a89c8c>" + HelpTabsEn[i] + "</color></size>", 26, on ? Gold : TextMain, TextAnchor.MiddleLeft);
                Stretch(t.rectTransform, 28, 4, 12, 4);
                if (on)
                {
                    var bar = Box(b.transform, Gold, "Bar"); bar.raycastTarget = false;
                    var r = bar.rectTransform; r.anchorMin = new Vector2(0, 0.18f); r.anchorMax = new Vector2(0, 0.82f); r.sizeDelta = new Vector2(5, 0); r.anchoredPosition = new Vector2(12, 0);
                }
            }

            // ---- Page ----
            var panel = RBox(root, new Color(0.055f, 0.04f, 0.075f, 0.94f), "HelpPanel", 1.2f);
            Anchor(panel.rectTransform, 0.32f, 0.1f, 0.9f, 0.84f);
            Frame(panel.transform, GoldDim, 1.5f);
            RectTransform content;
            var sr = Scroll(panel.transform, out content);
            Stretch((RectTransform)sr.transform, 8, 8, 8, 8);
            sr.scrollSensitivity = 40;
            var col = content.gameObject.AddComponent<VerticalLayoutGroup>();
            col.spacing = 14; col.padding = new RectOffset(40, 40, 32, 40);
            col.childControlWidth = true; col.childControlHeight = true; col.childForceExpandWidth = true; col.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            switch (helpTab)
            {
                case 0: HelpGoal(content); break;
                case 1: HelpCombat(content); break;
                case 2: HelpKeywords(content); break;
                case 3: HelpMap(content); break;
                default: HelpControls(content); break;
            }
        }

        // ---------- Building blocks ----------

        static void HHead(Transform p, string text)
        {
            var t = Label(p, "<b>" + text + "</b>", 30, Gold, TextAnchor.MiddleLeft);
            Glowing(t, new Color(0, 0, 0, 0.8f));
            t.gameObject.AddComponent<LayoutElement>().minHeight = 44;
        }

        static void HText(Transform p, string text)
        {
            var t = Label(p, RichCardText(text), 23, new Color(0.88f, 0.84f, 0.78f), TextAnchor.UpperLeft);
            t.lineSpacing = 1.15f;
        }

        /// <summary>An icon (or medallion) beside a bold name and its explanation.</summary>
        static RectTransform HRowItem(Transform p, string name, string text, Action<RectTransform> icon)
        {
            var row = RBox(p, new Color(1, 1, 1, 0.03f), "Item", 2f); row.raycastTarget = false;
            var le = row.gameObject.AddComponent<LayoutElement>(); le.minHeight = 78;
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 18; h.padding = new RectOffset(16, 16, 10, 10); h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            var ic = MakeRect("Icon", row.transform); Size(ic, 56, 56);
            if (icon != null) icon(ic);
            var t = Label(row.transform, "<b><color=#f2c75a>" + name + "</color></b>\n" + RichCardText(text), 21, new Color(0.86f, 0.82f, 0.76f), TextAnchor.MiddleLeft);
            t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            return row.rectTransform;
        }

        static Action<RectTransform> HIcon(Sprite s, Color c) { return r => { if (s != null) Icon(r, s, c, 52); }; }

        static void HSpace(Transform p, float h) { var s = MakeRect("Space", p); Size(s, -1, h); }

        // ---------- Pages ----------

        void HelpGoal(Transform p)
        {
            HHead(p, "Ibalik ang liwanag");
            HText(p, "Pumili ng isang bayani at tahakin ang tatlong Yugto: Kagubatan, Latian at Biringan. Bawat Yugto ay may 15 palapag at isang Boss sa dulo. Talunin ang lahat ng tatlong Boss at harapin ang Tarangkahan ng Pag-asa upang manalo.");
            HText(p, "<color=#a89c8c>Choose a hero and cross three Acts. Each Act has 15 floors and a Boss at the end. Beat all three Bosses and the final gate to win.</color>");
            HSpace(p, 6);
            HHead(p, "Iisang buhay");
            HText(p, "Hindi bumabalik ang HP sa pagitan ng mga laban. Kapag umabot sa 0 ang HP, tapos na ang takbo at magsisimula ka muli. Gamitin ang Biyaya (pahingahan) at mga potion nang matalino.");
            HText(p, "<color=#a89c8c>HP carries over between fights. At 0 HP the run ends. Rest sites and potions are your only healing, so spend them wisely.</color>");
            HSpace(p, 6);
            HHead(p, "Palakasin ang iyong baraha");
            HRowItem(p, "Mga Baraha", "After each fight, add one of three cards to your deck, or skip. A small, focused deck draws your best cards more often.", r => MiniCardFan(r, 56));
            HRowItem(p, "Relics", "Permanent charms that change the rules in your favour. Elites and Bosses drop them.", HIcon(Icons.Relic("agimat"), Color.white));
            HRowItem(p, "Potions", "One-use items. Click one in the top bar during a fight to drink or throw it.", HIcon(Icons.Potion("salabat"), Color.white));
            HRowItem(p, "Barya", "Coins from fights, events and chests. Win a fight without losing HP for a Walang Galos bonus, or skip a card reward for a few coins. Spend them at the Ermitanyo (one item is always half price), on Hasa upgrades, and in events. The last fire before every boss always has the hermit's stall. Barya left when the run ends becomes Kaluluwa (1 per 25), but spending it is worth more.", HIcon(Icons.Thing("coin"), Color.white));
            HRowItem(p, "Kaluluwa at Pamana", "Every run, won or lost, banks Kaluluwa. Spend it on the Pamana page in the main menu for permanent starting bonuses.", HIcon(Icons.Thing("kaluluwa"), Color.white));
        }

        void HelpCombat(Transform p)
        {
            HHead(p, "Magplano, saka lumaban");
            HText(p, "Sa bawat tira, pumili ng mga baraha mula sa iyong kamay. Hindi pa sila nangyayari: nakapila lang sila. Pindutin ang <b>Lumaban!</b> at sabay-sabay silang gagana, saka kikilos ang mga kalaban.");
            HText(p, "<color=#a89c8c>Each turn, click cards in your hand to queue them. Nothing happens yet. Press Lumaban! (Fight) and your queue plays out in order, then the enemies act.</color>");
            HSpace(p, 6);
            HRowItem(p, "Energy", "Every card costs Energy (the number on its gem). You get 3 Energy each turn (Boss relics add more). Unspent Energy is lost.", r => { var o = Box(r, new Color(1f, 0.62f, 0.2f), "Orb"); o.sprite = Tex.Disc; o.raycastTarget = false; Stretch(o.rectTransform, 4, 4, 4, 4); Icon(r, Icons.Ring, Gold, 54); var n = Label(r, "<b>3</b>", 28, new Color(0.25f, 0.1f, 0.02f)); Stretch(n.rectTransform); });
            HRowItem(p, "Pagtutok", "Attacks against one enemy ask for a target: click the card, then the enemy. Click a queued card again to take it back.", HIcon(Icons.Swords, new Color(0.9f, 0.8f, 0.7f)));
            HRowItem(p, "Balak ng Kalaban", "The icon above each enemy shows what it will do next: attack (with its damage), defend, buff or curse. Plan around it.", HIcon(Icons.HornedSkull, new Color(1f, 0.45f, 0.4f)));
            HRowItem(p, "Kalasag", "Blocks damage until the start of your next turn, then it is gone (the Kapre keeps up to 10). Match it to the damage the enemies show.", HIcon(Icons.Shield, BlockCol));
            HRowItem(p, "Bunton", "You draw 5 cards each turn (some heroes and relics draw more). Played and unplayed cards go to the discard pile; when the draw pile runs out it is shuffled back in. Click a pile to see it.", r => { var b = CardBackImage(r, Art("back_0"), 1); Place(b.rectTransform, 0.5f, 0.5f, 38, 54); });
        }

        void HelpKeywords(Transform p)
        {
            HHead(p, "Mga Lagay (Status)");
            Status[] good = { Status.Lakas, Status.Liksi };
            Status[] bad = { Status.Hina, Status.Mahina, Status.Marupok, Status.Sugat, Status.Stun };
            foreach (var s in good) StatusRow(p, s, new Color(0.6f, 0.9f, 0.62f));
            foreach (var s in bad) StatusRow(p, s, new Color(1f, 0.6f, 0.55f));
            HText(p, "<color=#a89c8c>Hina, Mahina and Marupok wear off by 1 at the end of their owner's turn. Sugat ticks at the start of it. Hover any status icon in a fight to read it.</color>");
            HSpace(p, 8);
            HHead(p, "Mga Tanda ng Baraha");
            HRowItem(p, "Maubos", "Removed for the rest of the fight once played (Exhaust).", HIcon(Icons.Cross, new Color(0.82f, 0.66f, 1f)));
            HRowItem(p, "Itago", "Stays in your hand at the end of the turn instead of being discarded (Retain).", HIcon(Icons.Shield, new Color(0.6f, 0.9f, 0.62f)));
            HRowItem(p, "Mawawala", "If it is still in your hand at the end of the turn, it is removed (Ethereal).", HIcon(Icons.Ring, new Color(0.82f, 0.66f, 1f)));
            HRowItem(p, "Sumpa at Lagay", "Curse and status cards clog your hand and cannot be played. Remove them at the Ermitanyo.", HIcon(Icons.Thing("card_sumpa"), Color.white));
        }

        static void StatusRow(Transform p, Status s, Color c)
        {
            string d = StatusInfo.Describe(s);
            int colon = d.IndexOf(':');
            string name = colon > 0 ? d.Substring(0, colon) : s.ToString();
            string text = colon > 0 ? d.Substring(colon + 1).Trim() : d;
            HRowItem(p, name, text, r =>
            {
                var disc = Box(r, new Color(c.r * 0.25f, c.g * 0.25f, c.b * 0.25f, 1), "Disc"); disc.sprite = Tex.Disc; disc.raycastTarget = false; Stretch(disc.rectTransform, 4, 4, 4, 4);
                Icon(r, Icons.Ring, c, 52);
                var l = Label(r, "<b>" + name.Substring(0, 1) + "</b>", 26, c); Stretch(l.rectTransform);
            });
        }

        void HelpMap(Transform p)
        {
            HHead(p, "Piliin ang iyong landas");
            HText(p, "Sa mapa, ang mga kumikinang na lugar ang maaari mong puntahan. Bawat hakbang ay pataas lamang, kaya isipin kung saan ka hahantong. Nasa kanan ang listahan ng mga susunod na hakbang.");
            HText(p, "<color=#a89c8c>Glowing nodes are where you can go next. Paths only lead upward, so plan a route: rest before the Boss, and visit elites when you are strong.</color>");
            HSpace(p, 6);
            foreach (NodeType t in Enum.GetValues(typeof(NodeType)))
            {
                var tt = t;
                HRowItem(p, NodeName(t) + "  <size=16><color=#8f8a86>" + new MapNode { Type = t }.Label + "</color></size>", NodeLine(t), r => NodeMedal(r, tt, 56, 1, Color.Lerp(NodeColor(tt), Color.white, 0.2f)));
            }
        }

        void HelpControls(Transform p)
        {
            HHead(p, "Mouse");
            HRowItem(p, "Click", "Queue a card, choose a target, pick a path, buy an item.", null);
            HRowItem(p, "Hover", "Hover almost anything (cards, statuses, relics, map nodes) to read what it does.", null);
            HSpace(p, 6);
            HHead(p, "Keyboard");
            KeyRow(p, "1 – 9", "Queue the card in that hand position.");
            KeyRow(p, "E  /  Enter", "Lumaban! (end your planning and fight).");
            KeyRow(p, "Backspace", "Take back the last queued card.");
            KeyRow(p, "Esc", "Cancel a selection, close a panel, or pause.");
            KeyRow(p, "F11", "Toggle fullscreen.");
        }

        static void KeyRow(Transform p, string key, string text)
        {
            HRowItem(p, key, text, r =>
            {
                var k = RBox(r, new Color(0.16f, 0.13f, 0.18f, 1), "Key", 3f); k.raycastTarget = false; Stretch(k.rectTransform, 0, 10, 0, 10);
                Frame(k.transform, GoldDim, 1.5f);
                var l = Label(k.transform, "<b>" + key.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)[0] + "</b>", 18, Gold, TextAnchor.MiddleCenter, true); Stretch(l.rectTransform, 3, 2, 3, 2);
            });
        }
    }
}
