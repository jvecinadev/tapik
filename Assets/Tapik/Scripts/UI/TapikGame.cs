// Tapik: Balik ng Kadiliman — playable UI.
// Press Play in ANY scene: this component creates itself, the camera, the Canvas and the EventSystem.
// All rules live in Scripts/Core; this file only draws the state and forwards clicks.
// Other parts of this class: TapikGame.Menu.cs (menus, Card Book, backdrop), TapikGame.Fx.cs (tooltips, feedback, keys).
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
    public partial class TapikGame : MonoBehaviour
    {
        /// <summary>Set to false if you place TapikGame in a scene yourself and do not want it in every scene.</summary>
        public static bool AutoStart = true;
        public static TapikGame Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (AutoStart && Instance == null) new GameObject("Tapik Game").AddComponent<TapikGame>();
        }

        Run run;
        RectTransform root;
        int darkness;
        CardInstance selectedCard;
        int selectedPotion = -1;
        readonly List<CardInstance> picked = new List<CardInstance>();
        ChoiceRequest pickedFor;
        string pileView;             // "deck", "draw", "discard", "exhaust" or null
        bool showLog;
        ScrollRect overlayScroll; float overlayPos = 1f;

        static readonly Color Shadow = new Color(0.04f, 0.03f, 0.06f, 0.86f);

        // ========================== Setup ==========================

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SetupScene();
            Refresh();
        }

        void SetupScene()
        {
            if (Camera.main == null)
            {
                var cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Bg;
                cam.orthographic = true;
                DontDestroyOnLoad(cam.gameObject);
            }

            var canvasGo = new GameObject("Tapik Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            root = (RectTransform)canvasGo.transform;
            BuildFxLayer();

            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                // Works with both the old Input Manager and the new Input System package.
                var newInput = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
                if (newInput != null) es.AddComponent(newInput); else es.AddComponent<StandaloneInputModule>();
                DontDestroyOnLoad(es);
            }
        }

        Action Do(Action a) { return () => { a(); Refresh(); }; }

        // ========================== Refresh ==========================

        void Refresh()
        {
            if (overlayScroll != null) overlayPos = overlayScroll.verticalNormalizedPosition;
            overlayScroll = null;
            if (bookScroll != null) bookScrollPos = bookScroll.verticalNormalizedPosition;
            bookScroll = null;
            ClearAnimations();
            HideTip();
            for (int i = root.childCount - 1; i >= 0; i--)
                if (root.GetChild(i) != fx) Destroy(root.GetChild(i).gameObject);

            Stretch(Box(root, Bg, "Background").rectTransform);

            if (run == null || run.Screen == Tapik.Core.Screen.CharacterSelect) { BuildMenuPage(); fx.SetAsLastSibling(); return; }

            var s = run.Screen;
            Backdrop(root, s == Tapik.Core.Screen.Combat ? 0.38f : s == Tapik.Core.Screen.Map ? 0.62f : 0.5f);
            var body = Stretch(MakeRect("Body", root), 24, 20, 24, 104);
            BuildTopBar();

            switch (s)
            {
                case Tapik.Core.Screen.Boon: BuildBoon(body); break;
                case Tapik.Core.Screen.Map: BuildMap(body); break;
                case Tapik.Core.Screen.Combat: BuildCombat(body); break;
                case Tapik.Core.Screen.Rewards: BuildRewards(body); break;
                case Tapik.Core.Screen.Rest: BuildRest(body); break;
                case Tapik.Core.Screen.Merchant: BuildMerchant(body); break;
                case Tapik.Core.Screen.Treasure: BuildTreasure(body); break;
                case Tapik.Core.Screen.Sanctuary: BuildSanctuary(body); break;
                case Tapik.Core.Screen.Event: BuildEvent(body); break;
                case Tapik.Core.Screen.GameOver: BuildEnd(body, false); break;
                case Tapik.Core.Screen.Victory: BuildEnd(body, true); break;
            }

            if (!string.IsNullOrEmpty(run.Notice)) { Toast(run.Notice); run.Notice = null; }

            var choice = run.Choice ?? (s == Tapik.Core.Screen.Combat && run.Combat != null ? run.Combat.Pending : null);
            if (choice != null) BuildChoice(choice);
            else if (pileView != null) BuildPile();
            fx.SetAsLastSibling();
        }

        // ========================== Shared widgets ==========================

        static void Place(RectTransform rt, float ax, float ay, float w, float h, float x = 0, float y = 0)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, y);
        }

        /// <summary>A gold Barya coin.</summary>
        static RectTransform Coin(Transform parent, float size)
        {
            var c = Box(parent, Gold, "Coin"); c.sprite = Tex.Disc; c.raycastTarget = false;
            c.rectTransform.sizeDelta = new Vector2(size, size);
            var ring = Icon(c.transform, Icons.Ring, new Color(0.62f, 0.42f, 0.1f), size * 0.8f);
            var gem = Icon(c.transform, Icons.Gem, new Color(0.62f, 0.42f, 0.1f), size * 0.42f);
            return c.rectTransform;
        }

        /// <summary>A compact icon + value chip (HP, Barya...). Hover shows <paramref name="tip"/>.</summary>
        static Image Stat(Transform parent, Sprite icon, Color iconCol, string value, string tip, float width, int size = 28)
        {
            var cell = RBox(parent, new Color(1, 1, 1, 0.06f), "Stat");
            Size(cell, width, 58);
            RectTransform ic = icon == null ? Coin(cell.transform, 36) : Icon(cell.transform, icon, iconCol, 36).rectTransform;
            ic.anchorMin = ic.anchorMax = new Vector2(0, 0.5f); ic.anchoredPosition = new Vector2(30, 0);
            var t = Label(cell.transform, "<b>" + value + "</b>", size, TextMain, TextAnchor.MiddleLeft);
            Stretch(t.rectTransform, 56, 0, 6, 0);
            Tip(cell, tip);
            return cell;
        }

        static Color PotionColor(PotionDef p)
        {
            int h = 0; foreach (char ch in p.Id) h = h * 31 + ch;
            return Color.HSVToRGB((Math.Abs(h) % 360) / 360f, 0.55f, 0.95f);
        }

        static Color RelicColor(RelicDef r)
        {
            switch (r.Rarity)
            {
                case RelicRarity.Starter: return Gold;
                case RelicRarity.Uncommon: return new Color(0.4f, 0.85f, 0.8f);
                case RelicRarity.Rare: return new Color(0.75f, 0.5f, 1f);
                case RelicRarity.Boss: return new Color(1f, 0.35f, 0.35f);
            }
            return new Color(0.85f, 0.85f, 0.9f);
        }

        static Text Title(Transform parent, string text, int size = 56)
        {
            var t = Label(parent, "<b>" + text + "</b>", size, Gold);
            Glowing(t, new Color(0.4f, 0.08f, 0.05f, 0.9f));
            return t;
        }

        /// <summary>A large, framed choice tile: big icon, title and a short line.</summary>
        static Button Tile(Transform parent, Sprite icon, Color iconCol, string title, string line, Color bg, Action onClick, float w, float h, bool enabled = true)
        {
            var b = Btn(parent, null, bg, onClick, 28, enabled);
            Size(b, w, h);
            Frame(b.transform, enabled ? GoldDim : new Color(1, 1, 1, 0.1f), 2);
            var col = VCol(b.transform, 8, TextAnchor.MiddleCenter, 14);
            Stretch((RectTransform)col.transform);
            if (icon != null)
            {
                var holder = MakeRect("IconHolder", col.transform); Size(holder, -1, h * 0.36f);
                var ic = Icon(holder, icon, enabled ? iconCol : iconCol * 0.5f, h * 0.34f);
                var glow = Box(holder, new Color(iconCol.r, iconCol.g, iconCol.b, 0.18f), "Glow"); glow.sprite = Tex.Glow; glow.raycastTarget = false;
                glow.rectTransform.sizeDelta = new Vector2(h * 0.7f, h * 0.7f); glow.transform.SetAsFirstSibling();
            }
            Size(Label(col.transform, "<b>" + title + "</b>", 32, enabled ? TextMain : TextDim), w - 30, 44);
            if (!string.IsNullOrEmpty(line)) Size(Label(col.transform, line, 21, enabled ? new Color(0.85f, 0.8f, 0.72f) : TextDim, TextAnchor.UpperCenter, true), w - 36, h * 0.3f);
            return b;
        }

        static Button GoButton(Transform parent, string label, Action onClick, float w = 300, float h = 74)
        {
            var b = Btn(parent, "<b>" + label + "</b>", new Color(0.24f, 0.42f, 0.28f), onClick, 30);
            Size(b, w, h); Frame(b.transform, GoldDim, 1);
            return b;
        }

        // ========================== Title / character select ==========================

        void BuildTitle()
        {
            var head = Title(root, "Piliin ang Iyong Diwa", 54);
            Anchor(head.rectTransform, 0, 0.88f, 1, 0.97f);
            var sub = Label(root, "Choose your character", 24, TextDim);
            Anchor(sub.rectTransform, 0, 0.845f, 1, 0.89f);

            // Character tiles: portrait, name, role and HP; details on hover.
            var row = HRow(root, 22, TextAnchor.MiddleCenter);
            Anchor((RectTransform)row.transform, 0.02f, 0.2f, 0.98f, 0.83f);
            foreach (var ch in CharacterDB.All)
            {
                var c = ch;
                var col = new Color(ch.R, ch.G, ch.B);
                var b = Btn(row.transform, null, new Color(col.r * 0.6f + 0.05f, col.g * 0.6f + 0.04f, col.b * 0.6f + 0.06f, 0.95f), Do(() =>
                {
                    run = new Run();
                    run.Start(c, darkness, Environment.TickCount);
                }));
                Size(b, 280, 640);
                Frame(b.transform, GoldDim, 2);
                b.gameObject.AddComponent<CardHover>().Scale = 1.04f;

                var portrait = Art(ch.Id);
                var slot = MakeRect("Portrait", b.transform);
                Anchor(slot, 0.05f, 0.27f, 0.95f, 0.97f);
                if (portrait != null) Stretch(ArtFrame(slot, portrait, Color.white).rectTransform);
                else Icon(slot, Icons.Skull, new Color(0, 0, 0, 0.5f), 160);

                var name = Label(b.transform, "<b>" + ch.Name + "</b>", 30, TextMain);
                Anchor(name.rectTransform, 0.03f, 0.19f, 0.97f, 0.26f);
                var role = Label(b.transform, ch.Role, 20, new Color(0.9f, 0.8f, 0.6f));
                Anchor(role.rectTransform, 0.03f, 0.145f, 0.97f, 0.19f);
                var hp = Stat(b.transform, Icons.Heart, Danger, ch.MaxHp.ToString(), "Max HP", 120, 24);
                Place(hp.rectTransform, 0.5f, 0.07f, 120, 50);

                var relic = RelicDB.Get(ch.StarterRelic); var card = CardDB.Get(ch.StarterCard);
                Tip(b, "<b><size=26>" + ch.Name + "</size></b>  <color=#d8c7a0>" + ch.Role + "</color>\n" +
                       "<color=#f2c75a>" + ch.Mechanic + ":</color> " + ch.MechanicText + "\n" +
                       "<color=#f2c75a>Relic, " + relic.Name + ":</color> " + relic.Text + "\n" +
                       "<color=#f2c75a>Card, " + card.Name + ":</color> " + card.Text);
            }

            // Darkness: pips 0..5, the current rule on hover and in one short line.
            var dl = HRow(root, 10, TextAnchor.MiddleCenter);
            Anchor((RectTransform)dl.transform, 0.2f, 0.09f, 0.8f, 0.16f);
            Size(Label(dl.transform, "<b>Antas ng Dilim</b>", 26, TextMain, TextAnchor.MiddleRight), 240, 50);
            for (int i = 0; i <= 5; i++)
            {
                int lvl = i;
                bool on = i <= darkness;
                var pip = Btn(dl.transform, i.ToString(), on ? new Color(0.55f + i * 0.06f, 0.18f, 0.16f) : new Color(0.18f, 0.14f, 0.2f, 0.9f), Do(() => darkness = lvl), 24);
                Size(pip, 54, 54);
                if (i == darkness) Frame(pip.transform, Gold, 2);
                Tip(pip, "<b>Darkness " + i + "</b>\n" + DarknessRules(i));
            }
            var dt = Label(root, DarknessText(darkness), 22, TextDim);
            Anchor(dt.rectTransform, 0.1f, 0.03f, 0.9f, 0.085f);
        }

        static string DarknessText(int d)
        {
            string[] t =
            {
                "Normal run.",
                "Elite fights appear more often.",
                "+ All enemies have 10% more HP.",
                "+ Start with 1 Kapit in your deck.",
                "+ Biyaya heals 20% instead of 30%.",
                "+ Bosses start with 2 Lakas and 15% more HP."
            };
            return t[d];
        }

        static string DarknessRules(int d)
        {
            var lines = new List<string>();
            for (int i = 0; i <= d; i++) lines.Add(DarknessText(i).TrimStart('+', ' '));
            return string.Join("\n", lines.ToArray());
        }

        // ========================== Top bar ==========================

        void BuildTopBar()
        {
            var barImg = Box(root, Shadow, "TopBar");
            var bar = barImg.rectTransform;
            bar.anchorMin = new Vector2(0, 1); bar.anchorMax = new Vector2(1, 1);
            bar.offsetMin = new Vector2(0, -84); bar.offsetMax = Vector2.zero;
            var line = Box(bar, GoldDim, "Line"); line.raycastTarget = false;
            var lrt = line.rectTransform; lrt.anchorMin = Vector2.zero; lrt.anchorMax = new Vector2(1, 0); lrt.offsetMax = new Vector2(0, 2);

            var row = HRow(bar, 14, TextAnchor.MiddleLeft, 12);
            Stretch((RectTransform)row.transform);

            var p = run.Player;
            string where = run.Act <= 3 ? ActName(run.Act) + (run.Current != null ? "  ·  Floor " + Math.Min(run.Current.Floor, 16) : "") : ActName(run.Act);
            var who = Label(row.transform, "<b>" + run.Character.Name + "</b>\n<size=18><color=#c9b48a>" + where + "</color></size>", 26, TextMain, TextAnchor.MiddleLeft);
            Size(who, 330, 70);

            Stat(row.transform, Icons.Heart, Danger, p.Hp + "/" + p.MaxHp, "<b>HP</b>\nAt 0 the run ends.", 160);
            Stat(row.transform, null, Gold, run.Barya.ToString(), "<b>Barya</b>\nCoins. Spend them at the Ermitanyo (merchant).", 130);

            // Potions
            var pots = HRow(row.transform, 8);
            Size(pots, 3 * 64 + 16 + 20, 70);
            for (int i = 0; i < run.Potions.Length; i++)
            {
                int slot = i;
                var pot = run.Potions[i];
                if (pot == null)
                {
                    var empty = RBox(pots.transform, new Color(1, 1, 1, 0.05f), "EmptyPotion");
                    Size(empty, 64, 64);
                    Icon(empty.transform, Icons.Flask, new Color(1, 1, 1, 0.12f), 40);
                    Tip(empty, "Empty potion slot");
                    continue;
                }
                var pb = Btn(pots.transform, null, slot == selectedPotion ? Gold : new Color(0.16f, 0.13f, 0.2f), Do(() => ClickPotion(slot)));
                Size(pb, 64, 64);
                Icon(pb.transform, Icons.Flask, PotionColor(pot), 44);
                Tip(pb, "<b>" + pot.Name + "</b>\n" + pot.Text + "\n<color=#8f8a86>Click to drink" + (pot.NeedsTarget ? ", then choose a target." : ".") + "</color>");
                var x = Btn(pb.transform, null, Danger, Do(() => { run.DiscardPotion(slot); selectedPotion = -1; }));
                var xrt = (RectTransform)x.transform; xrt.anchorMin = xrt.anchorMax = new Vector2(1, 1); xrt.sizeDelta = new Vector2(22, 22); xrt.anchoredPosition = new Vector2(-4, -4);
                Icon(x.transform, Icons.Cross, Color.white, 12);
                Tip(x, "Discard this potion");
            }

            // Relics
            var relics = HRow(row.transform, 4, TextAnchor.MiddleLeft);
            Size(relics, 560, 70);
            foreach (var r in run.Relics)
            {
                var cell = RBox(relics.transform, new Color(1, 1, 1, 0.05f), "Relic");
                Size(cell, 52, 58);
                Icon(cell.transform, Icons.Gem, RelicColor(r), 40);
                Tip(cell, "<b>" + r.Name + "</b>  <color=#8f8a86>" + r.Rarity + " relic</color>\n" + r.Text);
            }

            var spacer = MakeRect("Spacer", row.transform);
            spacer.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

            var deck = Btn(row.transform, null, new Color(0.22f, 0.17f, 0.28f), Do(() => pileView = "deck"));
            Size(deck, 120, 62);
            var dic = Icon(deck.transform, Icons.Cards, new Color(0.9f, 0.85f, 0.75f), 40).rectTransform;
            dic.anchorMin = dic.anchorMax = new Vector2(0, 0.5f); dic.anchoredPosition = new Vector2(32, 0);
            var dc = Label(deck.transform, "<b>" + run.Deck.Count + "</b>", 28, TextMain, TextAnchor.MiddleLeft);
            Stretch(dc.rectTransform, 60, 0, 4, 0);
            Tip(deck, "<b>Your deck</b>\nClick to see every card you own.");
        }

        void ClickPotion(int slot)
        {
            var pot = run.Potions[slot];
            bool inCombat = run.Screen == Tapik.Core.Screen.Combat && run.Combat != null && !run.Combat.Over;
            if (!inCombat) { Toast(pot.Name + " can only be used during your turn in combat."); return; }
            selectedCard = null;
            if (pot.NeedsTarget && run.Combat.Alive.Count() > 1) { selectedPotion = selectedPotion == slot ? -1 : slot; return; }
            run.UsePotion(slot, run.Combat.Alive.FirstOrDefault());
            selectedPotion = -1;
        }

        // ========================== Boon ==========================

        void BuildBoon(RectTransform body)
        {
            var t = Title(body, "Itim na Kanin");
            Anchor(t.rectTransform, 0, 0.84f, 1, 0.98f);
            var sub = Label(body, "To survive Manindot you must eat the forbidden black rice. Choose one blessing.", 26, TextMain);
            Anchor(sub.rectTransform, 0.1f, 0.76f, 0.9f, 0.84f);
            var row = HRow(body, 30, TextAnchor.MiddleCenter);
            Anchor((RectTransform)row.transform, 0, 0.12f, 1, 0.74f);
            foreach (var b in run.Boons)
            {
                var bb = b;
                Tile(row.transform, Icons.Gem, Gold, b.Name, b.Text, new Color(0.16f, 0.11f, 0.2f, 0.95f), Do(() => run.ChooseBoon(bb)), 440, 420);
            }
        }

        // ========================== Map ==========================

        static Color NodeColor(NodeType t)
        {
            switch (t)
            {
                case NodeType.Combat: return new Color(0.85f, 0.72f, 0.6f);
                case NodeType.Elite: return new Color(1f, 0.38f, 0.32f);
                case NodeType.Event: return new Color(0.55f, 0.65f, 1f);
                case NodeType.Rest: return new Color(1f, 0.62f, 0.25f);
                case NodeType.Merchant: return new Color(0.95f, 0.8f, 0.35f);
                case NodeType.Treasure: return new Color(1f, 0.88f, 0.4f);
                case NodeType.Sanctuary: return new Color(0.78f, 0.55f, 1f);
                case NodeType.Boss: return new Color(1f, 0.2f, 0.25f);
            }
            return Color.gray;
        }

        static Sprite NodeIcon(NodeType t)
        {
            switch (t)
            {
                case NodeType.Combat: return Icons.Swords;
                case NodeType.Elite: return Icons.HornedSkull;
                case NodeType.Rest: return Icons.Campfire;
                case NodeType.Merchant: return Icons.Bag;
                case NodeType.Treasure: return Icons.Chest;
                case NodeType.Sanctuary: return Icons.Shrine;
                case NodeType.Boss: return Icons.Skull;
            }
            return null;   // Event: drawn as "?"
        }

        string NodeTip(MapNode n)
        {
            switch (n.Type)
            {
                case NodeType.Combat: return "<b>Movement Path</b>\nA fight with the spirits of this land.";
                case NodeType.Elite: return "<b>Hazard Zone</b>\nA dangerous elite fight. Wins give a relic.";
                case NodeType.Event: return "<b>Event Space</b>\nSomething strange waits here.";
                case NodeType.Rest: return "<b>Biyaya</b>\nRest to heal " + run.RestHealAmount + " HP, or upgrade a card.";
                case NodeType.Merchant: return "<b>Ermitanyo</b>\nBuy cards, relics and potions with Barya.";
                case NodeType.Treasure: return "<b>Bonus Zone</b>\nA chest.";
                case NodeType.Sanctuary:
                    if (n.SanctuaryOwner == null) return "<b>Sanctuary</b>";
                    var o = CharacterDB.Get(n.SanctuaryOwner);
                    return n.SanctuaryOwner == run.Character.Id
                        ? "<b>Home Sanctuary</b>: " + o.SanctuaryName + "\nBlessing: " + o.BuffText
                        : "<b>Rival Sanctuary</b>: " + o.SanctuaryName + "\nA relic offering, with a curse: " + o.DebuffText;
                case NodeType.Boss: return "<b>BOSS: " + EnemyDB.Get(EnemyDB.Bosses[run.Act]).Name + "</b>\nThe guardian of this Act.";
            }
            return n.Label;
        }

        void BuildMap(RectTransform body)
        {
            // ---- Left: act title, legend, buffs ----
            var side = VCol(body, 8, TextAnchor.UpperLeft, 6);
            Anchor((RectTransform)side.transform, 0, 0, 0.17f, 1);
            Size(Title(side.transform, ActName(run.Act), 34), 300, 56);
            Size(Label(side.transform, "Choose a glowing path.", 20, TextDim, TextAnchor.MiddleLeft), 300, 34);
            foreach (NodeType t in Enum.GetValues(typeof(NodeType)))
            {
                var r = HRow(side.transform, 10, TextAnchor.MiddleLeft);
                Size(r, 300, 40);
                var holder = MakeRect("I", r.transform); Size(holder, 36, 36);
                var ns = NodeIcon(t);
                if (ns != null) Icon(holder, ns, NodeColor(t), 32);
                else Label(holder, "<b>?</b>", 30, NodeColor(t));
                Size(Label(r.transform, new MapNode { Type = t }.Label, 20, TextMain, TextAnchor.MiddleLeft), 230, 36);
            }
            if (run.Buff != null)
            {
                var bd = CharacterDB.Get(run.Buff);
                var chip = Stat(side.transform, Icons.ArrowUp, Good, bd.BuffName, "<b>" + bd.BuffName + "</b> (Sanctuary blessing)\n" + bd.BuffText, 290, 20);
            }
            if (run.Debuff != null)
            {
                var db = CharacterDB.Get(run.Debuff);
                Stat(side.transform, Icons.ArrowDown, Danger, db.DebuffName + " · " + run.DebuffCombats, "<b>" + db.DebuffName + "</b> (" + run.DebuffCombats + " more combats)\n" + db.DebuffText, 290, 20);
            }

            // ---- Scrollable map ----
            RectTransform content;
            var sr = Scroll(body, out content);
            Anchor((RectTransform)sr.transform, 0.18f, 0, 1, 1);
            const float W = 1240, rowH = 120, node = 70;
            float H = 17 * rowH + 120;
            content.anchorMin = content.anchorMax = new Vector2(0.5f, 1);
            content.sizeDelta = new Vector2(W, H);

            Func<MapNode, Vector2> pos = n => n.Type == NodeType.Boss ? new Vector2(W / 2, 60 + 16 * rowH) : new Vector2(60 + n.X * (W - 120), 60 + (n.Floor - 1) * rowH);
            var available = run.AvailableNodes();
            var all = run.Map.Rows.SelectMany(r => r).ToList();

            for (int f = 1; f <= 15; f++)
            {
                var fl = Label(content, f.ToString(), 18, new Color(1, 1, 1, 0.18f));
                PlaceAt(fl.rectTransform, new Vector2(14, 60 + (f - 1) * rowH), 40, 30);
            }

            // Dotted paths
            foreach (var n in all)
                foreach (var m in n.Next)
                {
                    bool walked = n.Visited && m.Visited;
                    bool open = run.Current == n && available.Contains(m);
                    Dots(content, pos(n), pos(m), node * 0.6f, m.Type == NodeType.Boss ? 80 : node * 0.6f,
                        walked ? Gold : open ? new Color(1f, 0.9f, 0.6f, 0.8f) : new Color(1, 1, 1, 0.16f), walked || open ? 9 : 6);
                }
            all.Add(run.Map.Boss);

            foreach (var n in all)
            {
                var nd = n;
                bool can = available.Contains(n) && run.Choice == null;
                bool isCurrent = run.Current == n;
                bool boss = n.Type == NodeType.Boss;
                float size = boss ? 150 : node;
                Color col = NodeColor(n.Type);
                Color tint = can || isCurrent ? col : n.Visited ? col * 0.45f : col * 0.7f;
                tint.a = 1;

                if (can)
                {
                    var g = Box(content, new Color(1f, 0.85f, 0.45f, 0.5f), "Glow"); g.sprite = Tex.Glow; g.raycastTarget = false;
                    PlaceAt(g.rectTransform, pos(n), size * 2f, size * 2f);
                    AddPulse(g, 0.18f, 0.5f, 3.2f);
                }
                var b = Btn(content, null, new Color(0.07f, 0.05f, 0.09f, 1), can ? Do(() => run.EnterNode(nd)) : null);
                var bi = b.GetComponent<Image>(); bi.sprite = Tex.Disc; bi.type = Image.Type.Simple;
                PlaceAt((RectTransform)b.transform, pos(n), size, size);
                Icon(b.transform, Icons.Ring, can ? Gold : isCurrent ? Gold : tint * 0.8f, size);
                var ns = NodeIcon(n.Type);
                if (ns != null) Icon(b.transform, ns, tint, size * 0.56f);
                else Label(b.transform, "<b>?</b>", (int)(size * 0.55f), tint);
                if (n.Visited && !isCurrent) Icon(b.transform, Tex.Disc, new Color(0, 0, 0, 0.35f), size * 0.9f);
                if (isCurrent)
                {
                    var marker = Icon(content, Icons.ArrowDown, Gold, 30);
                    PlaceAt(marker.rectTransform, pos(n) + new Vector2(0, size * 0.5f + 24), 30, 30);
                    AddDrift(marker.rectTransform, null, new Vector2(0, 6), 2.5f, 0, 0);
                }
                if (boss)
                {
                    var bn = Label(content, "<b>" + EnemyDB.Get(EnemyDB.Bosses[run.Act]).Name + "</b>", 28, col);
                    PlaceAt(bn.rectTransform, pos(n) + new Vector2(0, -size * 0.5f - 24), 500, 40);
                }
                Tip(b, NodeTip(n) + (can ? "\n<color=#f2c75a>Click to travel here.</color>" : ""));
            }

            Canvas.ForceUpdateCanvases();
            float curY = run.Current == null ? 0 : (run.Current.Floor - 1) * rowH;
            float viewH = ((RectTransform)sr.viewport).rect.height;
            sr.verticalNormalizedPosition = H <= viewH ? 0 : Mathf.Clamp01((curY - 200) / (H - viewH));
        }

        /// <summary>Dots from a to b, skipping the first <paramref name="padA"/> and last <paramref name="padB"/> units.</summary>
        static void Dots(Transform parent, Vector2 a, Vector2 b, float padA, float padB, Color c, float size)
        {
            Vector2 d = b - a; float len = d.magnitude;
            if (len < padA + padB + 1) return;
            Vector2 dir = d / len;
            for (float s = padA; s <= len - padB; s += 18)
            {
                var dot = Box(parent, c, "Dot"); dot.sprite = Icons.Dot; dot.raycastTarget = false;
                PlaceAt(dot.rectTransform, a + dir * s, size, size);
            }
        }

        static void PlaceAt(RectTransform rt, Vector2 center, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = center;
        }

        static string ActName(int act)
        {
            switch (act) { case 1: return "Act I: Kagubatan"; case 2: return "Act II: Latian"; case 3: return "Act III: Biringan"; }
            return "Tarangkahan ng Pag-asa";
        }

        // ========================== Combat ==========================

        void BuildCombat(RectTransform body)
        {
            var c = run.Combat;
            if (selectedCard != null && !c.Hand.Contains(selectedCard)) selectedCard = null;
            if (selectedPotion >= 0 && run.Potions[selectedPotion] == null) selectedPotion = -1;
            BeginTrack();
            bool targeting = (selectedCard != null && selectedCard.Def.Target == TargetMode.Enemy) || selectedPotion >= 0;
            var track = new List<KeyValuePair<Combatant, RectTransform>>();

            // ---- Battlefield ----
            var field = MakeRect("Field", body);
            Anchor(field, 0, 0.36f, 1, 1);

            var pSlot = MakeRect("Player", field);
            Anchor(pSlot, 0.02f, 0, 0.24f, 1);
            track.Add(new KeyValuePair<Combatant, RectTransform>(run.Player, BuildPlayerFigure(pSlot)));

            var eArea = MakeRect("Enemies", field);
            Anchor(eArea, 0.28f, 0, 0.98f, 1);
            var eRow = HRow(eArea, 20, TextAnchor.LowerCenter);
            Stretch((RectTransform)eRow.transform);
            foreach (var e in c.Alive.ToList())
                track.Add(new KeyValuePair<Combatant, RectTransform>(e, BuildEnemyFigure(eRow.transform, e, targeting)));

            // ---- Log (toggle) ----
            var logBtn = Btn(field, showLog ? "<b>Hide log</b>" : "<b>Log</b>", new Color(0.16f, 0.13f, 0.2f, 0.9f), Do(() => showLog = !showLog), 20);
            var lbr = (RectTransform)logBtn.transform; lbr.anchorMin = lbr.anchorMax = new Vector2(1, 1); lbr.pivot = new Vector2(1, 1);
            lbr.sizeDelta = new Vector2(120, 44); lbr.anchoredPosition = Vector2.zero;
            Tip(logBtn, "Show what happened this combat.");
            if (showLog)
            {
                var logImg = RBox(field, Shadow, "Log");
                var lrt = logImg.rectTransform; lrt.anchorMin = new Vector2(0.72f, 0.05f); lrt.anchorMax = new Vector2(1, 1); lrt.offsetMax = new Vector2(0, -52);
                var lines = c.LogLines.Skip(Math.Max(0, c.LogLines.Count - 16));
                var logT = Label(logImg.transform, string.Join("\n", lines.ToArray()), 18, TextDim, TextAnchor.LowerLeft, true);
                Stretch(logT.rectTransform, 14, 10, 14, 10);
            }

            // ---- Bottom: energy, piles, hand, end turn ----
            var bottom = MakeRect("Bottom", body);
            Anchor(bottom, 0, 0, 1, 0.35f);

            int maxEnergy = 3 + run.Relics.Count(r => r.Rarity == RelicRarity.Boss);
            var orb = MakeRect("Energy", bottom);
            Place(orb, 0.065f, 0.62f, 150, 150);
            var og = Box(orb, new Color(1f, 0.6f, 0.2f, c.Energy > 0 ? 0.45f : 0.1f), "Glow"); og.sprite = Tex.Glow; og.raycastTarget = false;
            Place(og.rectTransform, 0.5f, 0.5f, 210, 210);
            if (c.Energy > 0) AddPulse(og, 0.08f, 0.3f, 2.2f);
            var od = Box(orb, c.Energy > 0 ? new Color(0.98f, 0.66f, 0.22f) : new Color(0.35f, 0.3f, 0.3f), "Orb"); od.sprite = Tex.Disc;
            Place(od.rectTransform, 0.5f, 0.5f, 120, 120);
            Icon(od.transform, Icons.Ring, new Color(0.5f, 0.2f, 0.05f, 0.8f), 120);
            var et = Label(od.transform, "<b>" + c.Energy + "/" + maxEnergy + "</b>", 38, new Color(0.2f, 0.07f, 0.02f));
            Stretch(et.rectTransform);
            Tip(od, "<b>Energy</b>\nPlaying a card costs the number in its corner. Refills at the start of each turn.");

            PileButton(bottom, "draw", Icons.Card, c.DrawPile.Count, "<b>Draw pile</b>\nYou draw from here each turn.", 0.04f, 0.14f);
            PileButton(bottom, "discard", Icons.Cards, c.Discard.Count, "<b>Discard pile</b>\nPlayed cards go here. It is shuffled back into the draw pile when that runs out.", 0.905f, 0.14f);
            PileButton(bottom, "exhaust", Icons.Cross, c.ExhaustPile.Count, "<b>Maubos</b>\nExhausted cards are gone until the combat ends.", 0.97f, 0.14f);

            string why;
            bool anyPlayable = c.Hand.Any(h => c.CanPlay(h, out why));
            var end = Btn(bottom, "<b>End Turn</b>\n<size=16><color=#e8c9a8>[E]</color></size>", new Color(0.62f, 0.22f, 0.16f), Do(EndTurnClick), 30, c.Pending == null);
            Place((RectTransform)end.transform, 0.935f, 0.62f, 220, 92);
            Frame(end.transform, anyPlayable ? GoldDim : Gold, anyPlayable ? 1 : 3);
            if (!anyPlayable && c.Pending == null) AddPulse(end, 0.05f, 0, 4);
            Tip(end, "End your turn. Enemies then act as their intents show.");

            // Prompt
            if (targeting)
            {
                string what = selectedPotion >= 0 ? run.Potions[selectedPotion].Name : selectedCard.Name;
                var pr = Label(body, "<b>Choose a target for " + what + "</b>   <size=20><color=#bbb>Esc to cancel</color></size>", 28, Gold);
                Anchor(pr.rectTransform, 0.2f, 0.355f, 0.8f, 0.41f);
                Glowing(pr, new Color(0, 0, 0, 0.9f));
            }

            // Hand
            var hArea = MakeRect("Hand", bottom);
            Anchor(hArea, 0.13f, 0, 0.865f, 1);
            int count = c.Hand.Count;
            var hRow = HRow(hArea, count > 7 ? -40 : 10, TextAnchor.LowerCenter);
            Stretch((RectTransform)hRow.transform, 0, 6, 0, 0);
            for (int i = 0; i < c.Hand.Count; i++)
            {
                var k = c.Hand[i];
                bool playable = c.CanPlay(k, out why);
                var cv = CardView(hRow.transform, k, 195, 290, c.CostOf(k), playable, k == selectedCard, Do(() => ClickCard(k)));
                ((RectTransform)cv.transform).pivot = new Vector2(0.5f, 0);
                cv.GetComponent<CardHover>().Scale = 1.15f;
                if (i < 10)
                {
                    var key = Label(cv.transform, (i == 9 ? 0 : i + 1).ToString(), 16, new Color(1, 1, 1, 0.45f));
                    var krt = key.rectTransform; krt.anchorMin = krt.anchorMax = new Vector2(0.5f, 0); krt.sizeDelta = new Vector2(30, 20); krt.anchoredPosition = new Vector2(0, -10);
                }
                if (!playable && why != null) Tip(cv, "<color=#ff8a80>" + why + "</color>");
            }

            // Floating numbers for HP / Kalasag changes since the last frame drawn.
            Canvas.ForceUpdateCanvases();
            foreach (var kv in track) TrackHp(kv.Key, kv.Value);
        }

        void PileButton(RectTransform parent, string pile, Sprite icon, int n, string tip, float ax, float ay)
        {
            var b = Btn(parent, null, new Color(0.14f, 0.11f, 0.18f, 0.92f), Do(() => pileView = pile));
            Place((RectTransform)b.transform, ax, ay, pile == "exhaust" ? 84 : 112, 64);
            var ic = Icon(b.transform, icon, new Color(0.9f, 0.85f, 0.75f), 36).rectTransform;
            ic.anchorMin = ic.anchorMax = new Vector2(0, 0.5f); ic.anchoredPosition = new Vector2(28, 0);
            var t = Label(b.transform, "<b>" + n + "</b>", 26, TextMain, TextAnchor.MiddleLeft);
            Stretch(t.rectTransform, 52, 0, 4, 0);
            Tip(b, tip + "\n<color=#8f8a86>Click to view.</color>");
        }

        void EndTurnClick() { selectedCard = null; selectedPotion = -1; run.EndTurn(); }

        /// <summary>Portrait (or silhouette), HP bar, Kalasag and statuses. Returns the rect used for floating numbers.</summary>
        RectTransform BuildPlayerFigure(RectTransform slot)
        {
            var p = run.Player;
            var col = VCol(slot, 8, TextAnchor.LowerCenter);
            Stretch((RectTransform)col.transform);

            var fig = MakeRect("Figure", col.transform); Size(fig, 300, 360);
            var inner = Stretch(MakeRect("Float", fig));   // the layout owns fig's position; bob the child instead
            var art = Art(run.Character.Id);
            var glow = Box(inner, new Color(run.Character.R + 0.3f, run.Character.G + 0.3f, run.Character.B + 0.3f, 0.35f), "Aura"); glow.sprite = Tex.Glow; glow.raycastTarget = false;
            Place(glow.rectTransform, 0.5f, 0.5f, 420, 460);
            if (art != null)
            {
                var holder = MakeRect("Art", inner); Place(holder, 0.5f, 0.5f, 230, 345);
                Stretch(ArtFrame(holder, art, Color.white).rectTransform);
            }
            else Silhouette(inner, new Color(run.Character.R, run.Character.G, run.Character.B), new Color(1f, 0.9f, 0.6f), 1f, 0);
            AddDrift(inner, null, new Vector2(0, 4), 1.4f, 0, 0);

            var info = new List<string> { "<b>" + run.Character.Name + "</b>", "<color=#f2c75a>" + run.Character.Mechanic + ":</color> " + run.Character.MechanicText };
            if (run.Buff != null) info.Add("<color=#7fd18f>" + CharacterDB.Get(run.Buff).BuffName + ":</color> " + CharacterDB.Get(run.Buff).BuffText);
            if (run.Debuff != null) info.Add("<color=#e07070>" + CharacterDB.Get(run.Debuff).DebuffName + ":</color> " + CharacterDB.Get(run.Debuff).DebuffText);
            var hit = Box(fig, new Color(0, 0, 0, 0), "Hit"); Stretch(hit.rectTransform);
            Tip(hit, string.Join("\n", info.ToArray()));

            HpBar(col.transform, p, 280);
            StatusChips(col.transform, p, 300);
            return fig;
        }

        RectTransform BuildEnemyFigure(Transform parent, Enemy e, bool targeting)
        {
            var en = e;
            float scale = e.IsBoss ? 1.3f : e.Def.Kind == EnemyKind.Elite ? 1.12f : 1f;
            var slot = Btn(parent, null, targeting ? new Color(0.9f, 0.25f, 0.2f, 0.16f) : new Color(1, 1, 1, 0), targeting ? Do(() => ClickEnemy(en)) : null);
            Size(slot, 250 * Mathf.Min(scale, 1.15f), 560);
            if (targeting) { Frame(slot.transform, new Color(1f, 0.4f, 0.3f, 0.8f), 2); AddPulse(slot.GetComponent<Image>(), 0, 0.6f, 4); }
            var col = VCol(slot.transform, 6, TextAnchor.LowerCenter, 4);
            Stretch((RectTransform)col.transform);

            // Intent
            var intent = RBox(col.transform, Shadow, "Intent");
            Size(intent, 160, 58);
            var ir = HRow(intent.transform, 6, TextAnchor.MiddleCenter);
            Stretch((RectTransform)ir.transform);
            BuildIntent(ir.transform, e);
            Tip(intent, "<b>Intent</b>\n" + run.Combat.IntentText(e));

            string kind = e.Def.Kind == EnemyKind.Normal ? "" : "<size=16><color=#e0a040>" + (e.IsBoss ? "BOSS" : "ELITE") + "</color></size>\n";
            Size(Label(col.transform, kind + "<b>" + e.Name + "</b>", 24, TextMain), 260, e.Def.Kind == EnemyKind.Normal ? 34 : 52);

            var fig = MakeRect("Figure", col.transform); Size(fig, 240, 250 * Mathf.Min(scale, 1.15f));
            var inner = Stretch(MakeRect("Float", fig));   // the layout owns fig's position; bob the child instead
            var art = Art(e.Def.Id);
            if (art != null) { var h = MakeRect("Art", inner); Stretch(h, 10, 0, 10, 0); Stretch(ArtFrame(h, art, Color.white).rectTransform); }
            else
            {
                int hash = 0; foreach (char ch in e.Def.Id) hash = hash * 31 + ch;
                float hue = (Math.Abs(hash) % 100) / 100f;
                Color body = Color.HSVToRGB(hue, 0.45f, 0.16f);
                Color eyes = e.IsBoss ? new Color(1f, 0.2f, 0.2f) : e.Def.Kind == EnemyKind.Elite ? new Color(1f, 0.45f, 0.15f) : Color.HSVToRGB((hue + 0.15f) % 1, 0.6f, 1f);
                Silhouette(inner, body, eyes, scale, hash);
            }
            AddDrift(inner, null, new Vector2(0, 7), 1.1f + Math.Abs(e.GetHashCode() % 10) * 0.05f, e.GetHashCode() % 6, 0);
            Tip(fig.gameObject.AddComponent<Image>(), "<b>" + e.Name + "</b>" + (e.Minion ? "  <color=#8f8a86>(minion)</color>" : ""));
            fig.GetComponent<Image>().color = new Color(0, 0, 0, 0);

            HpBar(col.transform, e, 220);
            StatusChips(col.transform, e, 250);
            return fig;
        }

        /// <summary>A shadow spirit: aura, smoky body and glowing eyes. Placeholder until enemy art exists.</summary>
        static void Silhouette(RectTransform fig, Color body, Color eyes, float scale, int seed)
        {
            float s = 200 * scale;
            var aura = Box(fig, new Color(eyes.r, eyes.g, eyes.b, 0.22f), "Aura"); aura.sprite = Tex.Glow; aura.raycastTarget = false;
            Place(aura.rectTransform, 0.5f, 0.5f, s * 1.9f, s * 1.9f);
            var smoke = Box(fig, new Color(body.r, body.g, body.b, 0.9f), "Smoke"); smoke.sprite = Tex.Glow; smoke.raycastTarget = false;
            Place(smoke.rectTransform, 0.5f, 0.25f, s * 1.3f, s * 0.8f);
            var b = Box(fig, body, "Body"); b.sprite = Tex.Disc; b.raycastTarget = false;
            Place(b.rectTransform, 0.5f, 0.55f, s * 0.78f, s);
            float spread = 0.16f + (Math.Abs(seed) % 5) * 0.02f, ey = 0.62f + (Math.Abs(seed / 7) % 4) * 0.02f;
            for (int i = -1; i <= 1; i += 2)
            {
                var g = Box(fig, new Color(eyes.r, eyes.g, eyes.b, 0.75f), "EyeGlow"); g.sprite = Tex.Glow; g.raycastTarget = false;
                Place(g.rectTransform, 0.5f + i * spread * 0.5f, ey, s * 0.24f, s * 0.24f);
                var core = Box(fig, Color.Lerp(eyes, Color.white, 0.6f), "Eye"); core.sprite = Tex.Disc; core.raycastTarget = false;
                Place(core.rectTransform, 0.5f + i * spread * 0.5f, ey, s * 0.07f, s * 0.05f);
            }
        }

        void BuildIntent(Transform parent, Enemy e)
        {
            var m = e.Intent;
            if (m == null) { Size(Label(parent, "<b>?</b>", 30, TextMain), 30, 50); return; }
            if (m.IsAttack)
            {
                var hold = MakeRect("I", parent); Size(hold, 40, 40);
                Icon(hold, Icons.Sword, DamageCol, 38);
                int dmg = run.Combat.PreviewEnemyHit(e);
                Size(Label(parent, "<b>" + dmg + (m.Hits > 1 ? "×" + m.Hits : "") + "</b>", 28, DamageCol, TextAnchor.MiddleLeft), m.Hits > 1 ? 70 : 44, 50);
            }
            foreach (var it in m.Intents)
            {
                if (it == Intent.Attack) continue;
                Sprite sp = null; Color cc = TextMain;
                switch (it)
                {
                    case Intent.Defend: sp = Icons.Shield; cc = BlockCol; break;
                    case Intent.Buff: sp = Icons.ArrowUp; cc = Good; break;
                    case Intent.Debuff: sp = Icons.ArrowDown; cc = new Color(0.8f, 0.5f, 1f); break;
                    case Intent.Summon: sp = Icons.Plus; cc = Gold; break;
                }
                var hold = MakeRect("I", parent); Size(hold, 36, 36);
                if (sp != null) Icon(hold, sp, cc, 34); else Label(hold, "<b>?</b>", 30, TextMain);
            }
        }

        void HpBar(Transform parent, Combatant who, float width)
        {
            var holder = MakeRect("HpBar", parent); Size(holder, width + 40, 34);
            var bg = RBox(holder, new Color(0.2f, 0.05f, 0.06f, 0.95f), "Bg", 4f); bg.raycastTarget = false;
            Place(bg.rectTransform, 0.5f, 0.5f, width, 26, 14, 0);
            var fill = RBox(bg.transform, new Color(0.82f, 0.18f, 0.2f), "Fill", 4f); fill.raycastTarget = false;
            Anchor(fill.rectTransform, 0, 0, Mathf.Clamp01(who.MaxHp <= 0 ? 0 : (float)who.Hp / who.MaxHp), 1);
            if (who.Block > 0) { fill.color = new Color(0.35f, 0.55f, 0.9f); }
            var t = Label(bg.transform, "<b>" + who.Hp + "/" + who.MaxHp + "</b>", 19, Color.white);
            Stretch(t.rectTransform);
            t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            if (who.Block > 0)
            {
                var sh = Icon(holder, Icons.Shield, BlockCol, 46);
                sh.rectTransform.anchorMin = sh.rectTransform.anchorMax = new Vector2(0, 0.5f); sh.rectTransform.anchoredPosition = new Vector2(20, 0);
                var bt = Label(sh.transform, "<b>" + who.Block + "</b>", 20, new Color(0.05f, 0.1f, 0.25f));
                Stretch(bt.rectTransform, 0, 4, 0, 0);
                Tip(sh, "<b>Kalasag " + who.Block + "</b>\nBlocks that much damage.");
            }
        }

        void StatusChips(Transform parent, Combatant who, float width)
        {
            var row = HRow(parent, 5, TextAnchor.MiddleCenter);
            Size(row, width, 32);
            foreach (var kv in who.Statuses)
            {
                if (kv.Value <= 0) continue;
                bool debuff = StatusInfo.IsDebuff(kv.Key);
                string name = kv.Key == Status.NakaUgat ? "Ugat" : kv.Key.ToString();
                var chip = RBox(row.transform, debuff ? new Color(0.5f, 0.12f, 0.14f, 0.95f) : new Color(0.14f, 0.4f, 0.2f, 0.95f), "Status", 3f);
                Size(chip, 22 + name.Length * 9 + 18, 30);
                var t = Label(chip.transform, name + " <b>" + kv.Value + "</b>", 17, Color.white);
                Stretch(t.rectTransform);
                Tip(chip, StatusInfo.Describe(kv.Key) + "\n<color=#8f8a86>Stacks: " + kv.Value + "</color>");
            }
        }

        void ClickCard(CardInstance k)
        {
            var c = run.Combat;
            selectedPotion = -1;
            string why;
            if (!c.CanPlay(k, out why)) { Toast(why); return; }
            if (selectedCard == k) { selectedCard = null; return; }
            if (k.Def.Target == TargetMode.Enemy && c.Alive.Count() > 1) { selectedCard = k; return; }
            selectedCard = null;
            run.PlayCard(k, c.Alive.FirstOrDefault());
        }

        void ClickEnemy(Enemy e)
        {
            if (selectedPotion >= 0) { run.UsePotion(selectedPotion, e); selectedPotion = -1; return; }
            if (selectedCard != null) { var k = selectedCard; selectedCard = null; run.PlayCard(k, e); }
        }

        // ========================== Card view ==========================

        static Color TypeColor(CardType t)
        {
            switch (t)
            {
                case CardType.Attack: return new Color(0.55f, 0.18f, 0.17f);
                case CardType.Utility: return new Color(0.16f, 0.42f, 0.36f);
                case CardType.Defense: return new Color(0.18f, 0.3f, 0.58f);
                case CardType.Curse: return new Color(0.3f, 0.12f, 0.32f);
            }
            return new Color(0.3f, 0.3f, 0.3f);
        }

        static Button CardView(Transform parent, CardInstance card, float w, float h, int cost, bool playable, bool selected, Action onClick)
        {
            var b = Btn(parent, null, selected ? Gold : new Color(0.08f, 0.07f, 0.08f), onClick);
            Size(b, w, h);
            b.gameObject.AddComponent<CardHover>();
            var sprite = Art(card.Def.Code);
            if (sprite != null) { ArtCardFace(b.transform, card, sprite, cost, playable); return b; }
            var face = RBox(b.transform, playable ? TypeColor(card.Def.Type) : TypeColor(card.Def.Type) * 0.55f, "Face");
            face.raycastTarget = false;
            Stretch(face.rectTransform, 5, 5, 5, 5);

            var name = Label(face.transform, "<b>" + card.Name + "</b>", 22, card.Upgraded ? new Color(0.6f, 1f, 0.6f) : TextMain, TextAnchor.MiddleCenter, true);
            Anchor(name.rectTransform, 0.2f, 0.80f, 0.98f, 0.98f);
            if (!card.Has(CardFlags.Unplayable))
            {
                var orb = Box(face.transform, new Color(0.98f, 0.66f, 0.22f), "Cost"); orb.raycastTarget = false; orb.sprite = Tex.Disc;
                var ort = orb.rectTransform; ort.anchorMin = ort.anchorMax = new Vector2(0, 1); ort.pivot = new Vector2(0, 1);
                ort.sizeDelta = new Vector2(42, 42); ort.anchoredPosition = new Vector2(4, -4);
                bool changed = cost != card.BaseCost;
                var ct = Label(orb.transform, "<b>" + cost + "</b>", 26, changed ? new Color(0.1f, 0.45f, 0.1f) : new Color(0.2f, 0.07f, 0.02f));
                Stretch(ct.rectTransform);
            }
            string rarity = card.Def.Rarity == Rarity.Special ? (card.Def.Type == CardType.Curse || card.Def.Type == CardType.Status ? "" : "Starter") : card.Def.Rarity.ToString();
            var type = Label(face.transform, card.Def.Type + (rarity.Length > 0 ? " · " + rarity : ""), 16, new Color(1, 1, 1, 0.7f));
            Anchor(type.rectTransform, 0.02f, 0.72f, 0.98f, 0.80f);
            var art = RBox(face.transform, new Color(0, 0, 0, 0.25f), "ArtSlot"); art.raycastTarget = false;
            Anchor(art.rectTransform, 0.06f, 0.48f, 0.94f, 0.71f);
            Sprite glyph = card.Def.Type == CardType.Attack ? Icons.Sword : card.Def.Type == CardType.Defense ? Icons.Shield : card.Def.Type == CardType.Utility ? Icons.Gem : Icons.Skull;
            Icon(art.transform, glyph, new Color(1, 1, 1, 0.22f), h * 0.16f);
            var text = Label(face.transform, card.Text, 19, TextMain, TextAnchor.MiddleCenter, true);
            Anchor(text.rectTransform, 0.06f, 0.03f, 0.94f, 0.47f);
            return b;
        }

        // ========================== Card art ==========================
        // Sprites in Assets/Resources/CardArt, sliced and named by card code (A01, U05...) or character id (kapre...).

        static Dictionary<string, Sprite> artById;

        static Sprite Art(string id)
        {
            if (artById == null || (artById.Count > 0 && artById.Values.First() == null))
            {
                artById = new Dictionary<string, Sprite>();
                foreach (var s in Resources.LoadAll<Sprite>("CardArt")) artById[s.name] = s;
            }
            Sprite sp;
            return id != null && artById.TryGetValue(id, out sp) ? sp : null;
        }

        /// <summary>A rect inside parent that keeps the sprite's aspect ratio, showing the sprite. Children anchor to the art itself.</summary>
        static Image ArtFrame(Transform parent, Sprite sprite, Color tint)
        {
            var img = Box(parent, tint, "Art");
            img.sprite = sprite; img.raycastTarget = false;
            var fit = img.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = sprite.rect.width / sprite.rect.height;
            return img;
        }

        // The art already shows the name, type and base text. The game adds the cost (in the art's empty circle)
        // and, for upgraded cards, the upgraded text over the art's text box.
        static void ArtCardFace(Transform parent, CardInstance card, Sprite sprite, int cost, bool playable)
        {
            var art = ArtFrame(parent, sprite, playable ? Color.white : new Color(0.5f, 0.5f, 0.5f));
            Stretch(art.rectTransform, 5, 5, 5, 5);

            if (!card.Has(CardFlags.Unplayable))
            {
                var ct = Label(art.transform, "<b>" + cost + "</b>", 26, cost != card.BaseCost ? new Color(0.6f, 1f, 0.6f) : Color.white, TextAnchor.MiddleCenter, true);
                Anchor(ct.rectTransform, 0.005f, 0.765f, 0.13f, 0.855f);
                var sh = ct.gameObject.AddComponent<Outline>(); sh.effectColor = new Color(0, 0, 0, 0.8f);
            }
            if (card.Upgraded)
            {
                var box = RBox(art.transform, new Color(0.04f, 0.3f, 0.3f, 0.96f), "UpgradedText", 3f); box.raycastTarget = false;
                Anchor(box.rectTransform, 0.08f, 0.09f, 0.92f, 0.33f);
                var t = Label(box.transform, "<b>+</b> " + card.Text, 18, new Color(0.7f, 1f, 0.7f), TextAnchor.MiddleCenter, true);
                Stretch(t.rectTransform, 6, 4, 6, 4);
            }
        }

        // ========================== Choice overlay ==========================

        void BuildChoice(ChoiceRequest req)
        {
            if (pickedFor != req) { picked.Clear(); pickedFor = req; overlayPos = 1f; }
            var dim = Box(root, new Color(0.02f, 0.01f, 0.04f, 0.92f), "Overlay");
            Stretch(dim.rectTransform);
            var pr = Title(dim.transform, req.Prompt, 34);
            Anchor(pr.rectTransform, 0, 0.88f, 1, 0.98f);

            RectTransform content;
            var sr = Scroll(dim.transform, out content);
            Anchor((RectTransform)sr.transform, 0.04f, 0.14f, 0.96f, 0.87f);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(210, 310); grid.spacing = new Vector2(22, 22);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.padding = new RectOffset(16, 16, 16, 16);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            foreach (var o in req.Options)
            {
                var opt = o;
                var shown = req.PreviewUpgrade ? new CardInstance(o.Def, true) : o;
                bool sel = picked.Contains(o);
                CardView(content, shown, 210, 310, shown.BaseCost, true, sel, Do(() =>
                {
                    if (picked.Contains(opt)) picked.Remove(opt);
                    else
                    {
                        if (req.Max == 1) picked.Clear();
                        if (picked.Count < req.Max) picked.Add(opt);
                    }
                }));
            }

            bool ok = picked.Count >= req.Min && picked.Count <= req.Max;
            string label = picked.Count == 0 && req.Min == 0 ? "Skip" : "Confirm (" + picked.Count + "/" + req.Max + ")";
            var cb = GoButton(dim.transform, label, Do(() =>
            {
                var list = new List<CardInstance>(picked);
                picked.Clear(); pickedFor = null;
                if (run.Choice == req) run.ResolveDeckChoice(list);
                else run.ResolveCombatChoice(list);
            }), 320, 80);
            cb.interactable = ok;
            Anchor((RectTransform)cb.transform, 0.4f, 0.03f, 0.6f, 0.11f);

            Canvas.ForceUpdateCanvases();
            sr.verticalNormalizedPosition = overlayPos;
            overlayScroll = sr;
        }

        void BuildPile()
        {
            List<CardInstance> cards; string title;
            var c = run.Combat;
            switch (pileView)
            {
                case "draw": cards = c != null ? c.DrawPile.OrderBy(x => x.Def.Name).ToList() : new List<CardInstance>(); title = "Draw pile (shown in random order)"; break;
                case "discard": cards = c != null ? c.Discard.ToList() : new List<CardInstance>(); title = "Discard pile"; break;
                case "exhaust": cards = c != null ? c.ExhaustPile.ToList() : new List<CardInstance>(); title = "Maubos (exhausted)"; break;
                default: cards = run.Deck.ToList(); title = "Your deck: " + cards.Count + " cards"; break;
            }
            var dim = Box(root, new Color(0.02f, 0.01f, 0.04f, 0.93f), "Overlay");
            Stretch(dim.rectTransform);
            var pr = Title(dim.transform, title, 36);
            Anchor(pr.rectTransform, 0, 0.88f, 1, 0.98f);
            RectTransform content;
            var sr = Scroll(dim.transform, out content);
            Anchor((RectTransform)sr.transform, 0.04f, 0.14f, 0.96f, 0.87f);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(210, 310); grid.spacing = new Vector2(22, 22);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.padding = new RectOffset(16, 16, 16, 16);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            foreach (var k in cards) CardView(content, k, 210, 310, k.BaseCost, true, false, null);
            if (cards.Count == 0) { var e = Label(dim.transform, "Empty", 30, TextDim); Anchor(e.rectTransform, 0, 0.45f, 1, 0.55f); }
            var close = Btn(dim.transform, "<b>Close</b>  <size=16>[Esc]</size>", ButtonCol, Do(() => pileView = null), 28);
            Anchor((RectTransform)close.transform, 0.42f, 0.03f, 0.58f, 0.11f);
        }

        // ========================== Rewards ==========================

        void BuildRewards(RectTransform body)
        {
            var t = Title(body, "Tagumpay!");
            Anchor(t.rectTransform, 0, 0.86f, 1, 0.99f);
            var sub = Label(body, "Victory. Take your rewards.", 24, TextDim);
            Anchor(sub.rectTransform, 0, 0.81f, 1, 0.87f);

            var col = VCol(body, 14, TextAnchor.UpperCenter);
            Anchor((RectTransform)col.transform, 0.2f, 0.14f, 0.8f, 0.8f);
            foreach (var r in run.Rewards)
            {
                var rw = r;
                if (r.Kind == RewardKind.BossRelic && !r.Claimed)
                {
                    Size(Label(col.transform, "<b>Choose 1 boss relic</b>", 26, TextMain), -1, 40);
                    var row = HRow(col.transform, 18);
                    foreach (var rel in r.RelicChoices)
                    {
                        var rr = rel;
                        var tile = Tile(row.transform, Icons.Gem, RelicColor(rel), rel.Name, rel.Text, new Color(0.25f, 0.1f, 0.14f, 0.95f), Do(() => run.ChooseBossRelic(rw, rr)), 330, 300);
                    }
                    continue;
                }
                RewardRow(col.transform, r);
            }
            var go = GoButton(body, "Continue", Do(() => run.LeaveRewards()));
            Place((RectTransform)go.transform, 0.5f, 0.06f, 300, 74);
        }

        void RewardRow(Transform parent, Reward r)
        {
            var rw = r;
            var b = Btn(parent, null, new Color(0.15f, 0.11f, 0.19f, 0.95f), Do(() => run.ClaimReward(rw)), 28, !r.Claimed);
            Size(b, 640, 84);
            Frame(b.transform, r.Claimed ? new Color(1, 1, 1, 0.08f) : GoldDim, 1);
            RectTransform ic;
            string tip = null;
            switch (r.Kind)
            {
                case RewardKind.Barya: ic = Coin(b.transform, 50); break;
                case RewardKind.Potion: ic = Icon(b.transform, Icons.Flask, PotionColor(r.Potion), 52).rectTransform; tip = "<b>" + r.Potion.Name + "</b>\n" + r.Potion.Text; break;
                case RewardKind.Relic: ic = Icon(b.transform, Icons.Gem, RelicColor(r.Relic), 52).rectTransform; tip = "<b>" + r.Relic.Name + "</b>\n" + r.Relic.Text; break;
                case RewardKind.Cards: ic = Icon(b.transform, Icons.Cards, new Color(0.95f, 0.88f, 0.75f), 52).rectTransform; tip = "Pick one of " + (r.Cards != null ? r.Cards.Count : 3) + " cards, or skip."; break;
                default: ic = Icon(b.transform, Icons.Gem, RelicColor(r.Relic ?? new RelicDef { Rarity = RelicRarity.Boss }), 52).rectTransform; break;
            }
            ic.anchorMin = ic.anchorMax = new Vector2(0, 0.5f); ic.anchoredPosition = new Vector2(48, 0);
            string label = r.Kind == RewardKind.Potion ? r.Potion.Name : r.Kind == RewardKind.Relic ? r.Relic.Name : r.Label;
            var t = Label(b.transform, "<b>" + label + "</b>" + (r.Claimed ? "   <size=18><color=#8f8a86>taken</color></size>" : ""), 28, r.Claimed ? TextDim : TextMain, TextAnchor.MiddleLeft);
            Stretch(t.rectTransform, 96, 0, 12, 0);
            if (tip != null) Tip(b, tip);
        }

        // ========================== Biyaya (rest) ==========================

        void BuildRest(RectTransform body)
        {
            var t = Title(body, "Biyaya");
            Anchor(t.rectTransform, 0, 0.84f, 1, 0.98f);
            var sub = Label(body, "A place of blessing. Choose one.", 26, TextDim);
            Anchor(sub.rectTransform, 0, 0.78f, 1, 0.84f);
            var row = HRow(body, 50, TextAnchor.MiddleCenter);
            Anchor((RectTransform)row.transform, 0, 0.12f, 1, 0.76f);
            var p = run.Player;
            Tile(row.transform, Icons.Campfire, new Color(1f, 0.6f, 0.25f), "Pahinga", "Rest by the fire.\nHeal " + run.RestHealAmount + " HP  (" + p.Hp + " → " + Math.Min(p.MaxHp, p.Hp + run.RestHealAmount) + ")",
                new Color(0.22f, 0.12f, 0.1f, 0.95f), Do(() => run.RestHeal()), 440, 440);
            bool canUp = run.Deck.Any(k => k.CanUpgrade);
            Tile(row.transform, Icons.ArrowUp, new Color(0.5f, 1f, 0.6f), "Pagpapala", canUp ? "Bless a card.\nUpgrade 1 card in your deck." : "No card can be upgraded.",
                new Color(0.1f, 0.2f, 0.14f, 0.95f), Do(() => run.RestUpgrade()), 440, 440, canUp);
        }

        // ========================== Merchant ==========================

        void BuildMerchant(RectTransform body)
        {
            var head = HRow(body, 16, TextAnchor.MiddleCenter);
            Anchor((RectTransform)head.transform, 0, 0.88f, 1, 1);
            var hold = MakeRect("I", head.transform); Size(hold, 70, 70);
            Icon(hold, Icons.Bag, Gold, 64);
            Size(Title(head.transform, "Ermitanyo", 50), 340, 80);
            Size(Label(head.transform, "The old hermit trades his gifts for Barya.", 22, TextDim, TextAnchor.MiddleLeft), 480, 60);

            var cardRow = HRow(body, 22, TextAnchor.LowerCenter);
            Anchor((RectTransform)cardRow.transform, 0, 0.44f, 1, 0.87f);
            foreach (var it in run.Shop.Where(s => s.Kind == ShopKind.Card))
            {
                var item = it;
                var cc = VCol(cardRow.transform, 6);
                if (it.Sold) { Size(Label(cc.transform, "Sold", 26, TextDim), 190, 340); continue; }
                bool afford = run.Barya >= it.Price;
                CardView(cc.transform, it.Card, 190, 280, it.Card.BaseCost, afford, false, Do(() => run.Buy(item)));
                PriceTag(cc.transform, it.Price, afford);
            }

            var row2 = HRow(body, 18, TextAnchor.MiddleCenter);
            Anchor((RectTransform)row2.transform, 0, 0.13f, 1, 0.42f);
            foreach (var it in run.Shop.Where(s => s.Kind != ShopKind.Card))
            {
                var item = it;
                var cc = VCol(row2.transform, 6);
                bool afford = run.Barya >= it.Price && !it.Sold;
                Sprite icon = it.Kind == ShopKind.Relic ? Icons.Gem : Icons.Flask;
                Color ic = it.Kind == ShopKind.Relic ? RelicColor(it.Relic) : PotionColor(it.Potion);
                var tile = Tile(cc.transform, icon, ic, it.Name, null, new Color(0.15f, 0.11f, 0.19f, 0.95f), Do(() => run.Buy(item)), 190, 190, afford);
                Tip(tile, "<b>" + it.Name + "</b>\n" + (it.Kind == ShopKind.Relic ? it.Relic.Text : it.Potion.Text) + (it.Sold ? "\n<color=#8f8a86>Sold</color>" : ""));
                if (it.Sold) Size(Label(cc.transform, "Sold", 22, TextDim), 190, 40);
                else PriceTag(cc.transform, it.Price, run.Barya >= it.Price);
            }
            // Card removal
            var rc = VCol(row2.transform, 6);
            bool canRemove = !run.ShopRemovalUsed && run.Barya >= run.RemovalPrice;
            var rem = Tile(rc.transform, Icons.Cross, Danger, "Remove", null, new Color(0.22f, 0.09f, 0.1f, 0.95f), Do(() => run.BuyRemoval()), 190, 190, canRemove);
            Tip(rem, "<b>Card removal</b>\nRemove 1 card from your deck." + (run.ShopRemovalUsed ? "\n<color=#8f8a86>Already used here.</color>" : ""));
            if (run.ShopRemovalUsed) Size(Label(rc.transform, "Used", 22, TextDim), 190, 40);
            else PriceTag(rc.transform, run.RemovalPrice, run.Barya >= run.RemovalPrice);

            var leave = Btn(body, "<b>Leave</b>", ButtonCol, Do(() => run.ReturnToMap()), 28);
            Place((RectTransform)leave.transform, 0.5f, 0.05f, 240, 66);
            Frame(leave.transform, GoldDim, 1);
        }

        static void PriceTag(Transform parent, int price, bool afford)
        {
            var tag = RBox(parent, new Color(0.05f, 0.04f, 0.07f, 0.9f), "Price", 2.5f);
            Size(tag, 130, 40);
            var c = Coin(tag.transform, 28); c.anchorMin = c.anchorMax = new Vector2(0, 0.5f); c.anchoredPosition = new Vector2(24, 0);
            var t = Label(tag.transform, "<b>" + price + "</b>", 24, afford ? Gold : Danger, TextAnchor.MiddleLeft);
            Stretch(t.rectTransform, 46, 0, 6, 0);
        }

        // ========================== Treasure ==========================

        void BuildTreasure(RectTransform body)
        {
            var t = Title(body, "Bonus Zone");
            Anchor(t.rectTransform, 0, 0.84f, 1, 0.98f);
            if (!run.TreasureOpened)
            {
                var sub = Label(body, "A chest waits in the clearing.", 26, TextDim);
                Anchor(sub.rectTransform, 0, 0.78f, 1, 0.84f);
                var b = Tile(body, Icons.Chest, Gold, "Open", null, new Color(0.2f, 0.14f, 0.08f, 0.95f), Do(() => run.OpenChest()), 380, 380);
                Place((RectTransform)b.transform, 0.5f, 0.42f, 380, 380);
                b.GetComponent<Button>().gameObject.AddComponent<CardHover>().Scale = 1.05f;
            }
            else
            {
                var col = VCol(body, 18, TextAnchor.MiddleCenter);
                Anchor((RectTransform)col.transform, 0.2f, 0.18f, 0.8f, 0.8f);
                var hold = MakeRect("I", col.transform); Size(hold, 200, 200);
                if (run.TreasureRelic != null)
                {
                    Icon(hold, Icons.Gem, RelicColor(run.TreasureRelic), 160);
                    Size(Label(col.transform, "<b>" + run.TreasureRelic.Name + "</b>", 38, Gold), -1, 56);
                    Size(Label(col.transform, run.TreasureRelic.Text, 24, TextMain), 900, 70);
                }
                else
                {
                    Coin(hold, 150);
                    Size(Label(col.transform, "<b>+50 Barya</b>", 38, Gold), -1, 56);
                }
                GoButton(col.transform, "Continue", Do(() => run.ReturnToMap()));
            }
        }

        // ========================== Sanctuary ==========================

        void BuildSanctuary(RectTransform body)
        {
            var owner = CharacterDB.Get(run.Current.SanctuaryOwner);
            bool home = run.CurrentIsHomeSanctuary;
            var t = Title(body, owner.SanctuaryName);
            Anchor(t.rectTransform, 0, 0.84f, 1, 0.98f);
            var sub = Label(body, home ? "Your Home Sanctuary" : "A Rival Sanctuary of the " + owner.Name, 28, home ? Good : Danger);
            Anchor(sub.rectTransform, 0, 0.78f, 1, 0.84f);

            var row = HRow(body, 50, TextAnchor.MiddleCenter);
            Anchor((RectTransform)row.transform, 0, 0.14f, 1, 0.76f);
            if (home)
                Tile(row.transform, Icons.Shrine, Good, "Receive the blessing", owner.BuffName + ": " + owner.BuffText + "\n(until the Act ends)",
                    new Color(0.1f, 0.2f, 0.14f, 0.95f), Do(() => run.SanctuaryAccept()), 520, 440);
            else
                Tile(row.transform, Icons.Gem, new Color(1f, 0.45f, 0.4f), "Take the offering", "Gain a random relic.\nCurse for 3 combats: " + owner.DebuffName + ", " + owner.DebuffText,
                    new Color(0.22f, 0.09f, 0.1f, 0.95f), Do(() => run.SanctuaryAccept()), 520, 440);
            Tile(row.transform, Icons.ArrowDown, TextDim, "Leave", "Walk on.", new Color(0.14f, 0.12f, 0.17f, 0.95f), Do(() => run.ReturnToMap()), 300, 440);
        }

        // ========================== Events ==========================

        void BuildEvent(RectTransform body)
        {
            var ev = run.Event;
            var panel = RBox(body, Shadow, "Event");
            Anchor(panel.rectTransform, 0.18f, 0.06f, 0.82f, 0.96f);
            Frame(panel.transform, GoldDim, 1);
            var col = VCol(panel.transform, 20, TextAnchor.UpperCenter, 30);
            Stretch((RectTransform)col.transform);
            var hold = MakeRect("I", col.transform); Size(hold, 110, 110);
            var q = Label(hold, "<b>?</b>", 90, NodeColor(NodeType.Event)); Glowing(q, new Color(0, 0, 0, 0.8f));
            Size(Title(col.transform, ev.Title, 46), -1, 64);
            Size(Label(col.transform, ev.Text, 26, TextMain, TextAnchor.UpperCenter, true), 1060, 120);
            if (!ev.Resolved)
            {
                foreach (var o in ev.Options)
                {
                    var opt = o;
                    var b = Btn(col.transform, o.Label, new Color(0.2f, 0.15f, 0.27f, 0.95f), Do(() => run.ChooseEventOption(opt)), 24, o.Enabled);
                    Size(b, 960, 76);
                    if (o.Enabled) Frame(b.transform, GoldDim, 1);
                }
            }
            else
            {
                Size(Label(col.transform, ev.Result, 28, Gold, TextAnchor.UpperCenter, true), 1000, 90);
                GoButton(col.transform, "Continue", Do(() => run.ReturnToMap()));
            }
        }

        // ========================== End ==========================

        void BuildEnd(RectTransform body, bool won)
        {
            var col = VCol(body, 22, TextAnchor.MiddleCenter);
            Stretch((RectTransform)col.transform);
            var hold = MakeRect("I", col.transform); Size(hold, 180, 180);
            Icon(hold, won ? Icons.Shrine : Icons.Skull, won ? Gold : Danger, 160);
            var t = Label(col.transform, won ? "<b>The Gate Opens</b>" : "<b>Nilamon ng Dilim</b>", 72, won ? Gold : Danger);
            Glowing(t, new Color(0, 0, 0, 0.9f));
            Size(t, -1, 100);
            Size(Label(col.transform, won
                ? "You defeated the Hari ng Manindot and returned to the mortal world."
                : "The darkness swallowed you. Manindot keeps another soul.", 28, TextMain), -1, 50);

            var stats = HRow(col.transform, 14);
            Stat(stats.transform, Icons.Swords, NodeColor(NodeType.Combat), run.FloorsCleared.ToString(), "Floors climbed", 130);
            Stat(stats.transform, Icons.HornedSkull, NodeColor(NodeType.Elite), run.ElitesDefeated.ToString(), "Elites defeated", 130);
            Stat(stats.transform, Icons.Skull, NodeColor(NodeType.Boss), run.BossesDefeated.ToString(), "Bosses defeated", 130);
            Stat(stats.transform, Icons.Cards, TextMain, run.Deck.Count.ToString(), "Deck size", 130);
            Stat(stats.transform, Icons.Gem, Gold, run.Relics.Count.ToString(), "Relics", 130);
            Stat(stats.transform, Icons.Campfire, new Color(0.7f, 0.85f, 1f), run.Kaluluwa.ToString(), "<b>Kaluluwa earned</b>\nSouls from this run (meta progression is a GDD suggestion; not saved yet).", 140);

            var endRow = HRow(col.transform, 24);
            GoButton(endRow.transform, "New Run", Do(() => { run = null; page = Page.CharacterSelect; selectedCard = null; selectedPotion = -1; pileView = null; }), 320, 84);
            var mm = Btn(endRow.transform, "<b>Main Menu</b>", ButtonCol, Do(() => { run = null; page = Page.MainMenu; selectedCard = null; selectedPotion = -1; pileView = null; }), 30);
            Size(mm, 320, 84); Frame(mm.transform, GoldDim, 1);
        }
    }
}
