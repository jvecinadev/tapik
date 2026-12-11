// Main menu, character select backdrop and the Card Book (Aklat ng Baraha).
// There are no art assets for these screens: the night sky, blood moon, balete treeline,
// fog and fireflies are all drawn from textures generated in code.
using System;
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
        enum Page { MainMenu, CharacterSelect, CardBook, Help, Settings, Legacy }
        Page page = Page.MainMenu;

        // Card Book state
        string bookTab = "All";
        bool bookUpgraded;
        CardDef bookSelected;
        ScrollRect bookScroll; float bookScrollPos = 1f;

        static readonly Color Ink = new Color(0.035f, 0.025f, 0.06f);
        static readonly Color Ember = new Color(0.78f, 0.22f, 0.16f);
        static readonly Color MoonCol = new Color(0.97f, 0.9f, 0.74f);
        static readonly Color GoldDim = new Color(0.95f, 0.78f, 0.35f, 0.55f);

        void BuildMenuPage()
        {
            switch (page)
            {
                case Page.CardBook: BuildCardBook(); break;
                case Page.Help: BuildHelp(() => page = Page.MainMenu); break;
                case Page.Settings: BuildSettings(() => page = Page.MainMenu); break;
                case Page.Legacy: BuildLegacy(); break;
                case Page.CharacterSelect:
                    Backdrop(root, 0.55f);
                    BuildTitle();
                    var back = Btn(root, "‹ Back", new Color(0.3f, 0.2f, 0.25f, 0.9f), Do(() => page = Page.MainMenu), 26);
                    var brt = (RectTransform)back.transform;
                    brt.anchorMin = brt.anchorMax = new Vector2(0, 1); brt.pivot = new Vector2(0, 1);
                    brt.sizeDelta = new Vector2(170, 60); brt.anchoredPosition = new Vector2(30, -26);
                    Frame(back.transform, GoldDim, 1);
                    break;
                default: BuildMainMenu(); break;
            }
        }

        // ========================== Main menu ==========================

        static Sprite titleSprite;

        /// <summary>The "Tapik" wordmark from Resources/Branding (null if missing: the menu then sets the title as text).</summary>
        static Sprite TitleArt()
        {
            if (titleSprite != null) return titleSprite;
            var tex = Resources.Load<Texture2D>("Branding/tapik_title");
            if (tex == null) return null;
            titleSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100);
            return titleSprite;
        }

        // The menu follows the gothic branding: cold pewter on near-black, one garnet accent on the primary action.
        static readonly Color MenuPewter = new Color(0.78f, 0.79f, 0.84f);
        static readonly Color MenuPewterDim = new Color(0.55f, 0.56f, 0.62f, 0.5f);
        static readonly Color MenuGarnet = new Color(0.55f, 0.07f, 0.11f);

        // Main menu: the title, one clear primary action (MAGLARO, also Enter), four destinations as tiles,
        // quit tucked in a corner.
        void BuildMainMenu()
        {
            Backdrop(root, 0f);
            var shade = Box(root, new Color(0, 0, 0, 0.5f), "Shade"); shade.sprite = Tex.Vignette; shade.raycastTarget = false;
            Stretch(shade.rectTransform);

            // ---- Title ----
            var hold = MakeRect("Title", root);
            Place(hold, 0.5f, 0.75f, 800, 352);
            var art = TitleArt();
            if (art != null)
            {
                var ti = Icon(hold, art, Color.white, 800);
                ti.rectTransform.sizeDelta = new Vector2(800, 352);
                ti.preserveAspect = true;
                AddDrift(ti.rectTransform, null, new Vector2(0, 4), 0.3f, 0, 0);
            }
            else
            {
                var title = Label(hold, "<b>TAPIK</b>", 140, MenuPewter); Stretch(title.rectTransform, 0, 90, 0, 0);
                Glowing(title, new Color(0, 0, 0, 0.9f));
                var sub = Label(hold, "B A L I K   N G   K A D I L I M A N", 30, new Color(0.7f, 0.7f, 0.76f)); Stretch(sub.rectTransform, 0, 20, 0, 270);
            }

            // ---- Primary action: Continue when a run is saved, otherwise Play ----
            string saved = SaveSummary();
            var glow = Box(root, new Color(MenuGarnet.r, MenuGarnet.g, MenuGarnet.b, 0.5f), "PlayGlow"); glow.sprite = Tex.Glow; glow.raycastTarget = false;
            Place(glow.rectTransform, 0.5f, 0.49f, 760, 220);
            AddPulse(glow, 0.06f, 0.4f, 1.4f);
            var play = Btn(root, null, new Color(0.12f, 0.08f, 0.1f, 1f), saved != null ? Do(ContinueRun) : Do(() => page = Page.CharacterSelect));
            Place((RectTransform)play.transform, 0.5f, 0.49f, 520, saved != null ? 104 : 96);
            Frame(play.transform, MenuPewter, 2f);
            var inner = Box(play.transform, new Color(MenuGarnet.r, MenuGarnet.g, MenuGarnet.b, 0.35f), "Inner"); inner.sprite = Tex.Glow; inner.raycastTarget = false;
            Stretch(inner.rectTransform, 20, 6, 20, 6);
            var pl = Label(play.transform, saved != null
                ? "<b>IPAGPATULOY</b>\n<size=17><color=#b9b8c2>" + saved + "</color></size>"
                : "<b>MAGLARO</b>", saved != null ? 36 : 42, new Color(0.95f, 0.94f, 0.96f));
            Stretch(pl.rectTransform); Glowing(pl, new Color(0, 0, 0, 0.9f));
            var pIcon = Icon(play.transform, Icons.Play, MenuPewter, 26).rectTransform;
            pIcon.anchorMin = pIcon.anchorMax = new Vector2(0, 0.5f); pIcon.anchoredPosition = new Vector2(54, 0);
            var key = Label(play.transform, "Enter", 16, new Color(0.7f, 0.7f, 0.76f, 0.7f), TextAnchor.MiddleRight);
            Stretch(key.rectTransform, 0, 0, 22, 0);
            Tip(play, saved != null ? "<b>Ipagpatuloy ang takbo</b>\nPick up your saved run where you left it." : "<b>Bagong takbo</b>\nPick a character and descend.");

            if (saved != null)
            {
                var fresh = Btn(root, null, new Color(0.08f, 0.07f, 0.09f, 0.9f), Do(() => confirmNewRun = true));
                Place((RectTransform)fresh.transform, 0.5f, 0.405f, 300, 50);
                Frame(fresh.transform, MenuPewterDim, 1);
                var fl = Label(fresh.transform, "Bagong Takbo", 21, TextDim); Stretch(fl.rectTransform);
                Tip(fresh, "Start a new run. Your saved run will be lost.");
            }
            else
            {
                string record = Legacy.Runs > 0
                    ? "Takbo " + Legacy.Runs + "   ·   Panalo " + Legacy.Wins + "   ·   Pinakamataas na Act " + Legacy.Best
                    : "Unang takbo? Basahin ang <b>Paano Maglaro</b> sa ibaba.";
                var info = Label(root, record, 19, new Color(0.72f, 0.72f, 0.76f, 0.75f));
                Place(info.rectTransform, 0.5f, 0.41f, 1000, 30);
            }

            // ---- Destinations ----
            var line = Box(root, MenuPewterDim, "Rule"); line.raycastTarget = false;
            Place(line.rectTransform, 0.5f, 0.355f, 1060, 1);
            var row = HRow(root, 22, TextAnchor.MiddleCenter);
            Place((RectTransform)row.transform, 0.5f, 0.225f, 1120, 156);
            MenuTile(row.transform, Icons.Book, MenuPewter, "Aklat ng Baraha", "lahat ng baraha", Do(() => { page = Page.CardBook; bookScrollPos = 1f; }), false);
            MenuTile(row.transform, Icons.Thing("kaluluwa"), Color.white, "Pamana", Legacy.Souls + " Kaluluwa", Do(() => page = Page.Legacy), false);
            MenuTile(row.transform, null, MenuPewter, "Paano Maglaro", "gabay", Do(() => { page = Page.Help; helpTab = 0; }), !HelpSeen);
            MenuTile(row.transform, Icons.Gear, MenuPewter, "Mga Setting", "tunog, screen", Do(() => page = Page.Settings), false);

            // ---- Corners ----
            SoulChip(root, 1, 1, -30, -26);
            var quit = Btn(root, null, new Color(0.08f, 0.07f, 0.09f, 0.85f), Quit);
            var qrt = (RectTransform)quit.transform; qrt.anchorMin = qrt.anchorMax = new Vector2(0, 0); qrt.pivot = new Vector2(0, 0);
            qrt.sizeDelta = new Vector2(160, 50); qrt.anchoredPosition = new Vector2(26, 20);
            Frame(quit.transform, MenuPewterDim, 1);
            var qi = Icon(quit.transform, Icons.Door, TextDim, 20).rectTransform; qi.anchorMin = qi.anchorMax = new Vector2(0, 0.5f); qi.anchoredPosition = new Vector2(28, 0);
            var ql = Label(quit.transform, "Umalis", 21, TextDim, TextAnchor.MiddleLeft); Stretch(ql.rectTransform, 52, 0, 8, 0);
            var ver = Label(root, "v" + Application.version, 15, new Color(1, 1, 1, 0.25f));
            Place(ver.rectTransform, 0.5f, 0, 300, 30, 0, 22);

            if (confirmNewRun)
            {
                var dim = Box(root, new Color(0.01f, 0.01f, 0.02f, 0.85f), "Confirm"); Stretch(dim.rectTransform);
                var panel = RBox(dim.transform, new Color(0.07f, 0.06f, 0.09f, 0.98f), "Panel", 1.2f);
                Place(panel.rectTransform, 0.5f, 0.5f, 640, 380);
                Frame(panel.transform, MenuPewterDim, 1.5f);
                var col = VCol(panel.transform, 16, TextAnchor.MiddleCenter, 30); Stretch((RectTransform)col.transform);
                Size(Title(col.transform, "Bagong Takbo?", 44), 560, 64);
                Size(Label(col.transform, "Mabubura ang naka-save na takbo:\n<color=#c9c8d2>" + saved + "</color>", 22, TextDim), 560, 70);
                var yes = MenuButton(col.transform, "OO, MAGSIMULA", Do(() => { DeleteSave(); confirmNewRun = false; page = Page.CharacterSelect; }));
                Size(yes, 460, 66);
                var no = MenuButton(col.transform, "HINDI", Do(() => confirmNewRun = false));
                Size(no, 460, 66);
            }
        }

        /// <summary>A main-menu destination: icon over a two-line label, pewter frame that brightens on hover.</summary>
        void MenuTile(Transform parent, Sprite icon, Color iconCol, string title, string sub, Action onClick, bool isNew)
        {
            var b = Btn(parent, null, new Color(0.075f, 0.065f, 0.09f, 0.94f), onClick);
            var cb = b.colors; cb.highlightedColor = new Color(1.6f, 1.55f, 1.6f, 1f); b.colors = cb;
            Size(b, 262, 150);
            Frame(b.transform, MenuPewterDim, 1.5f);
            var ih = MakeRect("Icon", b.transform); Place(ih, 0.5f, 0.66f, 56, 56);
            if (icon != null) Icon(ih, icon, iconCol, 52);
            else { var q = Label(ih, "<b>?</b>", 46, iconCol); Stretch(q.rectTransform); }
            var t = Label(b.transform, "<b>" + title + "</b>\n<size=15><color=#9a98a2>" + sub + "</color></size>", 22, TextMain);
            Place(t.rectTransform, 0.5f, 0.24f, 250, 58);
            if (isNew)
            {
                var badge = RBox(b.transform, MenuGarnet, "New", 4f); badge.raycastTarget = false;
                var brt = badge.rectTransform; brt.anchorMin = brt.anchorMax = new Vector2(1, 1); brt.sizeDelta = new Vector2(70, 28); brt.anchoredPosition = new Vector2(-34, -2);
                var bl = Label(badge.transform, "<b>BAGO</b>", 15, Color.white); Stretch(bl.rectTransform);
                AddPulse(badge, 0.06f, 0f, 3f);
            }
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>A dark, gold-framed menu button: Filipino title only.</summary>
        static Button MenuButton(Transform parent, string title, Action onClick)
        {
            var b = Btn(parent, null, new Color(0.55f, 0.3f, 0.34f, 1f), onClick);
            var cb = b.colors;
            cb.normalColor = new Color(0.25f, 0.2f, 0.25f, 0.8f);
            cb.highlightedColor = new Color(0.8f, 0.6f, 0.6f, 0.95f);
            cb.selectedColor = cb.normalColor;
            cb.pressedColor = new Color(1f, 0.8f, 0.7f, 1f);
            cb.fadeDuration = 0.12f;
            b.colors = cb;
            Size(b, 520, 78);
            Frame(b.transform, GoldDim, 2);
            Diamond(b.transform, new Vector2(0.06f, 0.5f), 12, Gold);
            Diamond(b.transform, new Vector2(0.94f, 0.5f), 12, Gold);
            var t = Label(b.transform, "<b>" + title + "</b>", 34, TextMain);
            Stretch(t.rectTransform, 50, 4, 50, 4);
            return b;
        }

        static void Glowing(Text t, Color c)
        {
            var o = t.gameObject.AddComponent<Outline>(); o.effectColor = c; o.effectDistance = new Vector2(2, -2);
            var s = t.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, 0.8f); s.effectDistance = new Vector2(4, -6);
        }

        static void Frame(Transform parent, Color c, float w)
        {
            // On a rounded panel, draw a rounded outline that follows its corners.
            var host = parent.GetComponent<Image>();
            if (host != null && host.sprite == Icons.Rounded && host.type == Image.Type.Sliced)
            {
                float m = host.pixelsPerUnitMultiplier;
                var ring = Box(parent, c, "Frame"); ring.raycastTarget = false;
                ring.sprite = Icons.RoundedRing(Mathf.RoundToInt(w * m)); ring.type = Image.Type.Sliced; ring.pixelsPerUnitMultiplier = m;
                Stretch(ring.rectTransform);
                return;
            }
            for (int i = 0; i < 4; i++)
            {
                var e = Box(parent, c, "Edge"); e.raycastTarget = false;
                var rt = e.rectTransform;
                rt.anchorMin = new Vector2(i == 1 ? 1 : 0, i == 3 ? 1 : 0);
                rt.anchorMax = new Vector2(i == 0 ? 0 : 1, i == 2 ? 0 : 1);
                rt.offsetMin = new Vector2(i == 1 ? -w : 0, i == 3 ? -w : 0);
                rt.offsetMax = new Vector2(i == 0 ? w : 0, i == 2 ? w : 0);
            }
        }

        static void Diamond(Transform parent, Vector2 anchor, float size, Color c)
        {
            var d = Box(parent, c, "Diamond"); d.raycastTarget = false;
            var rt = d.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor; rt.sizeDelta = new Vector2(size, size);
            rt.localEulerAngles = new Vector3(0, 0, 45);
        }

        /// <summary>Two thin gold lines with a diamond between them, centred at (x, y) of the parent.</summary>
        static void Ornament(Transform parent, float x, float y, float width)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                var l = Box(parent, GoldDim, "OrnamentLine"); l.raycastTarget = false;
                var rt = l.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(x, y);
                rt.sizeDelta = new Vector2(width / 2 - 24, 2);
                rt.anchoredPosition = new Vector2(side * (width / 4 + 12), 0);
            }
            Diamond(parent, new Vector2(x, y), 14, Gold);
        }

        // ========================== Card Book ==========================

        static readonly string[] BookTabs = { "All", "Basic", "Starter", "Attack", "Utility", "Defense", "Curse & Token" };

        static int GroupOrder(CardDef d) { return "BSAUDCT".IndexOf(d.Code[0]); }

        static bool InTab(CardDef d, string tab)
        {
            switch (tab)
            {
                case "Basic": return d.Code[0] == 'B';
                case "Starter": return d.Code[0] == 'S';
                case "Attack": return d.Code[0] == 'A';
                case "Utility": return d.Code[0] == 'U';
                case "Defense": return d.Code[0] == 'D';
                case "Curse & Token": return d.Code[0] == 'C' || d.Code[0] == 'T';
            }
            return true;
        }

        void BuildCardBook(Action onBack = null)
        {
            Backdrop(root, 0.72f);

            // ---- Header ----
            var back = Btn(root, "‹ Back", new Color(0.3f, 0.2f, 0.25f, 0.9f), Do(onBack ?? (() => page = Page.MainMenu)), 26);
            var brt = (RectTransform)back.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(0, 1); brt.pivot = new Vector2(0, 1);
            brt.sizeDelta = new Vector2(170, 60); brt.anchoredPosition = new Vector2(30, -26);
            Frame(back.transform, GoldDim, 1);

            var all = CardDB.All.Values.OrderBy(GroupOrder).ThenBy(d => d.Code).ToList();
            var head = Label(root, "<b>A K L A T   N G   B A R A H A</b>", 46, Gold);
            Anchor(head.rectTransform, 0.2f, 0.9f, 0.8f, 0.98f);
            Glowing(head, new Color(0.45f, 0.1f, 0.06f, 0.9f));
            var count = Label(root, "Card Book  ·  " + all.Count + " cards", 22, TextDim);
            Anchor(count.rectTransform, 0.2f, 0.86f, 0.8f, 0.905f);

            // ---- Tabs ----
            var tabs = HRow(root, 10, TextAnchor.MiddleLeft);
            Anchor((RectTransform)tabs.transform, 0.02f, 0.785f, 0.98f, 0.85f);
            foreach (var tab in BookTabs)
            {
                var tb = tab;
                int n = all.Count(d => InTab(d, tb));
                bool on = bookTab == tb;
                var b = Btn(tabs.transform, tb + "  <size=16>" + n + "</size>", on ? new Color(0.55f, 0.38f, 0.16f) : new Color(0.18f, 0.13f, 0.18f, 0.9f),
                    Do(() => { bookTab = tb; bookScrollPos = 1f; }), 22);
                Size(b, tb.Length > 8 ? 210 : 150, 54);
                if (on) Frame(b.transform, Gold, 2);
            }
            var spacer = MakeRect("Spacer", tabs.transform);
            spacer.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var up = Btn(tabs.transform, bookUpgraded ? "Upgraded: <b>ON</b>" : "Upgraded: OFF",
                bookUpgraded ? new Color(0.2f, 0.42f, 0.25f) : new Color(0.18f, 0.13f, 0.18f, 0.9f), Do(() => bookUpgraded = !bookUpgraded), 22);
            Size(up, 230, 54);

            // ---- Grid ----
            var shown = all.Where(d => InTab(d, bookTab)).ToList();
            if (bookSelected == null || !shown.Contains(bookSelected)) bookSelected = shown.FirstOrDefault();

            var gridBg = Box(root, new Color(0, 0, 0, 0.35f), "GridArea");
            Anchor(gridBg.rectTransform, 0.02f, 0.03f, 0.645f, 0.77f);
            RectTransform content;
            var sr = Scroll(gridBg.transform, out content);
            Stretch((RectTransform)sr.transform, 8, 8, 8, 8);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(176, 258); grid.spacing = new Vector2(14, 16);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.padding = new RectOffset(8, 8, 10, 10);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            foreach (var d in shown)
            {
                var def = d;
                var k = new CardInstance(def, bookUpgraded && def.Upgradable);
                CardView(content, k, 176, 258, k.BaseCost, true, def == bookSelected, Do(() => bookSelected = def));
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            sr.verticalNormalizedPosition = bookScrollPos;
            bookScroll = sr;

            // ---- Detail panel ----
            var panel = Box(root, new Color(0.08f, 0.06f, 0.1f, 0.92f), "Detail");
            Anchor(panel.rectTransform, 0.66f, 0.03f, 0.98f, 0.77f);
            Frame(panel.transform, GoldDim, 1);
            if (bookSelected != null) BuildCardDetail(panel.transform, bookSelected);
        }

        void BuildCardDetail(Transform panel, CardDef d)
        {
            bool showUp = bookUpgraded && d.Upgradable;
            var k = new CardInstance(d, showUp);

            var cv = CardView(panel, k, 250, 368, k.BaseCost, true, false, null);
            var crt = (RectTransform)cv.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 1); crt.pivot = new Vector2(0.5f, 1);
            crt.sizeDelta = new Vector2(250, 368); crt.anchoredPosition = new Vector2(0, -16);

            var info = Label(panel, CardStats(d, showUp), 21, TextMain, TextAnchor.UpperLeft, true);
            Stretch(info.rectTransform, 24, 16, 20, 400);
        }

        static string CardStats(CardDef d, bool showUp)
        {
            var s = new System.Text.StringBuilder();
            string gold = Hex(Gold), dim = Hex(TextDim), green = "#9be7a0";
            s.Append("<size=30><b>").Append(d.Name).Append(showUp ? "+" : "").Append("</b></size>\n");
            string rarity = d.Rarity == Rarity.Special ? (d.Code[0] == 'S' ? "Starter" : "Special") : d.Rarity.ToString();
            s.Append("<color=").Append(dim).Append(">").Append(d.Code).Append("  ·  ").Append(d.Type).Append("  ·  ").Append(rarity).Append("</color>\n\n");

            bool unplayable = (d.Flags & CardFlags.Unplayable) != 0;
            s.Append("<color=").Append(gold).Append(">Cost</color>  ").Append(unplayable ? "—" : d.Cost.ToString());
            if (!unplayable && d.UpCost != d.Cost) s.Append("  <color=").Append(green).Append(">(upgraded: ").Append(d.UpCost).Append(")</color>");
            s.Append("\n<color=").Append(gold).Append(">Target</color>  ")
             .Append(unplayable ? "—" : d.Target == TargetMode.Enemy ? "One enemy" : d.Text.Contains("ALL enemies") ? "All enemies" : "None / self").Append('\n');
            s.Append("<color=").Append(gold).Append(">Reward pool</color>  ").Append(CardDB.Pool.Contains(d) ? "Yes" : "No").Append('\n');
            var owner = CharacterDB.All.FirstOrDefault(c => c.StarterCard == d.Id);
            if (owner != null) s.Append("<color=").Append(gold).Append(">Starter card of</color>  ").Append(owner.Name).Append('\n');

            s.Append("\n<b>Effect</b>\n").Append(d.Text).Append('\n');
            if (!d.Upgradable) s.Append("<color=").Append(dim).Append(">Cannot be upgraded.</color>\n");
            else s.Append("<color=").Append(green).Append("><b>Upgraded (+)</b>\n").Append(d.UpText).Append("</color>\n");

            var notes = new List<string>();
            if ((d.Flags & CardFlags.Exhaust) != 0) notes.Add("Maubos: removed for the rest of combat once played.");
            if ((d.Flags & CardFlags.Retain) != 0) notes.Add("Itago: stays in your hand at the end of the turn.");
            if ((d.Flags & CardFlags.Ethereal) != 0) notes.Add("Mawawala: exhausted if it is still in your hand at the end of the turn.");
            if ((d.Flags & CardFlags.Innate) != 0) notes.Add("Una: always in your opening hand.");
            if (unplayable) notes.Add("Unplayable: cannot be played.");
            string both = d.Text + " " + d.UpText;
            if (both.Contains("Kalasag")) notes.Add("Kalasag: blocks incoming damage this round.");
            foreach (Status st in Enum.GetValues(typeof(Status)))
            {
                string nm = st == Status.NakaUgat ? "Naka-ugat" : st.ToString();
                if (both.Contains(nm)) notes.Add(StatusInfo.Describe(st));
            }
            if (notes.Count > 0)
                s.Append("\n<b>Keywords</b>\n<size=18><color=").Append(dim).Append(">").Append(string.Join("\n", notes.ToArray())).Append("</color></size>");
            return s.ToString();
        }

        // ========================== Backdrop ==========================

        /// <summary>Night sky, blood moon (half-swallowed by the Bakunawa), two balete treelines, fog and fireflies.
        /// <paramref name="shade"/> darkens everything for screens that need readable content on top.</summary>
        void Backdrop(Transform parent, float shade)
        {
            var sky = Box(parent, Color.white, "Sky"); sky.raycastTarget = false;
            sky.sprite = Tex.Sky; Stretch(sky.rectTransform);

            var rng = new System.Random(7);   // fixed seed: the sky looks the same after every Refresh
            for (int i = 0; i < 90; i++)
            {
                float sz = 2 + (float)rng.NextDouble() * 3;
                var st = Box(parent, new Color(1, 0.96f, 0.88f, 0.3f + (float)rng.NextDouble() * 0.6f), "Star"); st.raycastTarget = false;
                if (sz > 3.5f) { st.sprite = Tex.Glow; sz *= 2.2f; }
                var rt = st.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2((float)rng.NextDouble(), 0.42f + (float)rng.NextDouble() * 0.58f);
                rt.sizeDelta = new Vector2(sz, sz);
                AddDrift(rt, st, Vector2.zero, 0.4f + (float)rng.NextDouble() * 1.5f, (float)rng.NextDouble() * 6.28f, 0.7f);
            }

            // Blood moon with the Bakunawa's bite.
            var mp = new Vector2(0.78f, 0.76f);
            Glow(parent, mp, 640, new Color(0.9f, 0.35f, 0.25f, 0.22f), Tex.Glow);
            Glow(parent, mp, 330, new Color(1f, 0.85f, 0.6f, 0.35f), Tex.Glow);
            Glow(parent, mp, 220, MoonCol, Tex.Disc);
            var ring = Glow(parent, mp, 214, new Color(0.85f, 0.2f, 0.14f, 0.55f), Tex.Disc);
            ring.rectTransform.anchoredPosition = new Vector2(-82, 46);
            var bite = Glow(parent, mp, 204, new Color(0.075f, 0.04f, 0.1f), Tex.Disc);
            bite.rectTransform.anchoredPosition = new Vector2(-84, 48);

            // Far trees, fog, near trees with the balete.
            var far = Box(parent, new Color(0.13f, 0.06f, 0.14f), "FarTrees"); far.raycastTarget = false;
            far.sprite = Tex.TreesFar; Anchor(far.rectTransform, -0.02f, 0, 1.02f, 0.44f);
            for (int i = 0; i < 3; i++)
            {
                var fog = Glow(parent, new Vector2(0.2f + i * 0.33f, 0.2f), 0, new Color(0.6f, 0.38f, 0.55f, 0.13f), Tex.Glow);
                fog.rectTransform.sizeDelta = new Vector2(1300, 260);
                AddDrift(fog.rectTransform, null, new Vector2(160, 10), 0.06f + i * 0.02f, i * 2.1f, 0);
            }
            var near = Box(parent, Ink, "NearTrees"); near.raycastTarget = false;
            near.sprite = Tex.TreesNear; Anchor(near.rectTransform, -0.02f, -0.01f, 1.02f, 0.5f);

            // Alitaptap (fireflies).
            for (int i = 0; i < 28; i++)
            {
                float sz = 12 + (float)rng.NextDouble() * 16;
                var ff = Glow(parent, new Vector2((float)rng.NextDouble(), 0.04f + (float)rng.NextDouble() * 0.5f), sz,
                    new Color(1f, 0.86f, 0.42f, 0.9f), Tex.Glow);
                AddDrift(ff.rectTransform, ff, new Vector2(30 + (float)rng.NextDouble() * 90, 15 + (float)rng.NextDouble() * 45),
                    0.25f + (float)rng.NextDouble() * 0.5f, (float)rng.NextDouble() * 6.28f, 0.85f);
            }

            var vig = Box(parent, new Color(0, 0, 0, 0.85f), "Vignette"); vig.raycastTarget = false;
            vig.sprite = Tex.Vignette; Stretch(vig.rectTransform);
            if (shade > 0)
            {
                var sh = Box(parent, new Color(Ink.r, Ink.g, Ink.b, shade), "Shade");
                sh.raycastTarget = false; Stretch(sh.rectTransform);
            }
        }

        static Image Glow(Transform parent, Vector2 anchor, float size, Color c, Sprite sprite)
        {
            var g = Box(parent, c, "Glow"); g.raycastTarget = false; g.sprite = sprite;
            var rt = g.rectTransform; rt.anchorMin = rt.anchorMax = anchor; rt.sizeDelta = new Vector2(size, size);
            return g;
        }

        // ========================== Generated textures ==========================

        static class Tex
        {
            static Sprite sky, glow, disc, vignette, treesFar, treesNear;

            // Domain reload is off in this project (Enter Play Mode Options), so these statics survive between Play
            // sessions while the textures themselves are destroyed when Play stops. Always test with Unity's
            // overloaded == null (never ??), which treats a destroyed object as null, and regenerate.
            public static Sprite Sky { get { if (sky == null) sky = Gradient(new Color(0.02f, 0.015f, 0.05f), new Color(0.08f, 0.04f, 0.13f), new Color(0.2f, 0.06f, 0.14f), new Color(0.42f, 0.11f, 0.1f)); return sky; } }
            public static Sprite Glow { get { if (glow == null) glow = Radial(128, d => { float a = Mathf.Clamp01(1 - d); return a * a; }); return glow; } }
            public static Sprite Disc { get { if (disc == null) disc = Radial(256, d => Mathf.Clamp01((1 - d) * 90f)); return disc; } }
            public static Sprite Vignette { get { if (vignette == null) vignette = Radial(256, d => Mathf.SmoothStep(0, 1, Mathf.Clamp01((d - 0.55f) / 0.9f))); return vignette; } }
            public static Sprite TreesFar { get { if (treesFar == null) treesFar = Treeline(11, 46, false); return treesFar; } }
            public static Sprite TreesNear { get { if (treesNear == null) treesNear = Treeline(23, 24, true); return treesNear; } }

            static Sprite Make(Texture2D t)
            {
                t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear; t.Apply(false, true);
                return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100);
            }

            /// <summary>Vertical gradient; stops go from top to bottom.</summary>
            static Sprite Gradient(params Color[] stops)
            {
                var t = new Texture2D(1, 256, TextureFormat.RGBA32, false);
                for (int y = 0; y < 256; y++)
                {
                    float p = (1 - y / 255f) * (stops.Length - 1);
                    int i = Mathf.Min((int)p, stops.Length - 2);
                    t.SetPixel(0, y, Color.Lerp(stops[i], stops[i + 1], p - i));
                }
                return Make(t);
            }

            /// <summary>White square texture whose alpha is f(distance from centre), distance 0 at the centre and 1 at the edge midpoints.</summary>
            static Sprite Radial(int n, Func<float, float> f)
            {
                var px = new Color32[n * n];
                float h = (n - 1) / 2f;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x - h) / h, dy = (y - h) / h;
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(f(Mathf.Sqrt(dx * dx + dy * dy))) * 255));
                    }
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                t.SetPixels32(px);
                return Make(t);
            }

            /// <summary>A white forest silhouette (tint it with Image.color). The near layer has a great balete tree with hanging roots.</summary>
            static Sprite Treeline(int seed, int trees, bool balete)
            {
                const int W = 1024, H = 256;
                var rng = new System.Random(seed);
                var tx = new float[trees]; var th = new float[trees]; var tw = new float[trees];
                for (int i = 0; i < trees; i++)
                {
                    tx[i] = (float)rng.NextDouble();
                    th[i] = (balete ? 0.12f : 0.2f) + (float)rng.NextDouble() * (balete ? 0.3f : 0.45f);
                    tw[i] = 0.012f + (float)rng.NextDouble() * 0.035f;
                }
                const float bx = 0.16f, by = 0.74f, brx = 0.15f, bry = 0.2f;
                var rootX = new float[46]; var rootLen = new float[46];
                for (int i = 0; i < rootX.Length; i++)
                {
                    rootX[i] = bx - brx * 0.9f + (float)rng.NextDouble() * brx * 1.8f;
                    rootLen[i] = 0.12f + (float)rng.NextDouble() * 0.4f;
                }

                var px = new Color32[W * H];
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W;
                    float h = 0.12f + 0.07f * Mathf.PerlinNoise(u * 5f + seed, 0.3f);
                    for (int i = 0; i < trees; i++)
                    {
                        float d = Mathf.Abs(u - tx[i]) / tw[i];
                        if (d >= 1) continue;
                        float shape = i % 3 == 0 ? 1 - d : Mathf.Sqrt(1 - d * d);   // some pointed, most rounded
                        h = Mathf.Max(h, 0.1f + th[i] * shape + 0.035f * (Mathf.PerlinNoise(u * 120f, seed + i) - 0.5f));
                    }
                    for (int y = 0; y < H; y++)
                    {
                        float v = y / (float)H;
                        bool fill = v < h;
                        if (!fill && balete)
                        {
                            float dx = (u - bx) / brx, dy = (v - by) / bry;
                            float edge = 1 + 0.35f * (Mathf.PerlinNoise(u * 60f + 3, v * 60f) - 0.5f);
                            if (dx * dx + dy * dy < edge) fill = true;                                    // canopy
                            else if (v < by && Mathf.Abs(u - bx) < 0.022f + 0.06f * Mathf.Max(0, 0.3f - v)) fill = true;  // trunk with flared base
                            else if (Mathf.Abs(u - bx) < brx)
                            {
                                float rootTop = by - bry * 0.5f;
                                for (int r = 0; r < rootX.Length && !fill; r++)
                                {
                                    float rx = rootX[r] + 0.003f * Mathf.Sin(v * 40f + r);
                                    if (v < rootTop && v > rootTop - rootLen[r] && Mathf.Abs(u - rx) < 0.0014f) fill = true;  // hanging roots
                                }
                            }
                        }
                        if (fill) px[y * W + x] = new Color32(255, 255, 255, 255);
                    }
                }
                var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
                t.SetPixels32(px);
                return Make(t);
            }
        }
    }
}
