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
            TapikAudio.Ensure(gameObject);
            Refresh();
            StartIntro();
        }

        void SetupScene()
        {
            QualitySettings.vSyncCount = 1;          // steady frame pacing for the UI motion
            Application.targetFrameRate = 60;        // used where vsync is unavailable
            SetupCameraAndCanvas();
        }

        void SetupCameraAndCanvas()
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

        Action Do(Action a) { return () => { if (busy) return; a(); if (!busy) Refresh(); }; }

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

            if (run == null || run.Screen == Tapik.Core.Screen.CharacterSelect)
            {
                paused = false; BuildMenuPage(); Watermark(false, null);
                Transition("menu:" + page, "", 1, 1);
                fx.SetAsLastSibling(); return;
            }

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

            Watermark(true, body);
            int overlayFrom = root.childCount;
            if (!string.IsNullOrEmpty(run.Notice)) { Toast(run.Notice); run.Notice = null; }

            var choice = run.Choice ?? (s == Tapik.Core.Screen.Combat && run.Combat != null ? run.Combat.Pending : null);
            if (choice != null) BuildChoice(choice);
            else if (pileView == "items") BuildItems();
            else if (pileView != null) BuildPile();
            if (paused) BuildPause();
            Transition(s + ":" + run.Act + ":" + (s == Tapik.Core.Screen.Map || run.Current == null ? 0 : run.Current.Floor), (choice != null ? "c" + choice.GetHashCode() : "") + (pileView ?? "") + (paused ? "p" + pausePage : ""), 1, overlayFrom);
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
            return Icon(parent, Icons.Thing("coin"), Color.white, size).rectTransform;
        }

        /// <summary>Three card backs fanned out, for "pick a card" rewards.</summary>
        static RectTransform MiniCardFan(Transform parent, float size)
        {
            var holder = MakeRect("Cards", parent); holder.sizeDelta = new Vector2(size, size);
            var back = Art("back_0");
            for (int i = -1; i <= 1; i++)
            {
                var img = CardBackImage(holder, back, 1); var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.1f);
                rt.sizeDelta = new Vector2(size * 0.48f, size * 0.67f); rt.anchoredPosition = new Vector2(i * size * 0.16f, -size * 0.3f);
                rt.localEulerAngles = new Vector3(0, 0, -i * 14);
            }
            return holder;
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
                    Legacy.ApplyTo(run);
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

        void ClickPotion(int slot)
        {
            var pot = run.Potions[slot];
            bool inCombat = run.Screen == Tapik.Core.Screen.Combat && run.Combat != null && !run.Combat.Over;
            if (!inCombat) { Toast(pot.Name + " can only be used during your turn in combat."); return; }
            if (resolving) return;
            selectedCard = null;
            if (pot.NeedsTarget && run.Combat.Alive.Count() > 1) { selectedPotion = selectedPotion == slot ? -1 : slot; return; }
            selectedPotion = -1;
            StartUsePotion(slot, run.Combat.Alive.FirstOrDefault());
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
                Tile(row.transform, Icons.ThingOr(b.Id, Icons.Gem), Color.white, b.Name, b.Text, new Color(0.16f, 0.11f, 0.2f, 0.95f), Do(() => run.ChooseBoon(bb)), 440, 420);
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

        /// <summary>Portrait (or silhouette), HP bar, Kalasag and statuses. Returns the rect used for floating numbers.</summary>
        RectTransform BuildPlayerFigure(RectTransform slot)
        {
            var p = run.Player;
            var col = VCol(slot, 8, TextAnchor.LowerCenter);
            Stretch((RectTransform)col.transform);

            var fig = MakeRect("Figure", col.transform); Size(fig, 300, 360);
            var inner = Stretch(MakeRect("Float", fig));   // the layout owns fig's position; bob the child instead
            var act = Stretch(MakeRect("Act", inner));     // lunges, shakes and pops move this one
            views[p] = new FighterView { Fig = fig, Act = act };
            var art = Art(run.Character.Id);
            Color cc = new Color(run.Character.R, run.Character.G, run.Character.B);
            var shadow = Box(fig, new Color(0, 0, 0, 0.55f), "Shadow"); shadow.sprite = Tex.Glow; shadow.raycastTarget = false;
            Place(shadow.rectTransform, 0.5f, 0.02f, 300, 60);
            shadow.transform.SetAsFirstSibling();
            var glow = Box(act, new Color(cc.r + 0.3f, cc.g + 0.3f, cc.b + 0.3f, 0.35f), "Aura"); glow.sprite = Tex.Glow; glow.raycastTarget = false;
            Place(glow.rectTransform, 0.5f, 0.5f, 420, 460);
            AddPulse(glow, 0.06f, 0.35f, 1.6f);
            var body = BattleArt(run.Character.Id);
            if (body != null)
            {
                // Full-body battle sprite: no frame, feet on the shadow, aspect kept, at most 400 tall / 380 wide.
                // Drawn as a rigged mesh: the arms bend and the body breathes (RiggedSprite / CharacterRig).
                var bodyGo = new GameObject("Body", typeof(RectTransform));
                bodyGo.transform.SetParent(act, false);
                var img = bodyGo.AddComponent<RiggedSprite>();
                img.sprite = body; img.Rig = CharacterRig.Get(run.Character.Id); img.raycastTarget = false;
                float aspect = body.rect.width / body.rect.height;
                float h = 400f, w = h * aspect;
                if (w > 380f) { w = 380f; h = w / aspect; }
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f);
                rt.sizeDelta = new Vector2(w, h); rt.anchoredPosition = new Vector2(0, 8);
                views[p].SetBody(rt, img);
            }
            else if (art != null)
            {
                var holder = MakeRect("Art", act); Place(holder, 0.5f, 0.5f, 230, 345);
                var rim = RBox(holder, new Color(Mathf.Min(1, cc.r + 0.45f), Mathf.Min(1, cc.g + 0.45f), Mathf.Min(1, cc.b + 0.45f), 0.9f), "Rim", 1.2f);
                Stretch(rim.rectTransform, -5, -5, -5, -5); rim.raycastTarget = false;
                var framed = ArtFrame(holder, art, Color.white);
                Stretch(framed.rectTransform);
                views[p].SetBody(holder, framed);
            }
            else Silhouette(act, cc, new Color(1f, 0.9f, 0.6f), 1f, 0);
            Embers(act, new Color(Mathf.Min(1, cc.r + 0.5f), Mathf.Min(1, cc.g + 0.5f), Mathf.Min(1, cc.b + 0.4f)), 5, 260, 330, 11);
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
            var act = Stretch(MakeRect("Act", inner));     // lunges, shakes and pops move this one
            views[e] = new FighterView { Fig = fig, Act = act };
            var art = Art(e.Def.Id);
            var look = Icons.Creature(e.Def.Id);
            var shadow = Box(fig, new Color(0, 0, 0, 0.6f), "Shadow"); shadow.sprite = Tex.Glow; shadow.raycastTarget = false;
            Place(shadow.rectTransform, 0.5f, 0.03f, 260 * scale, 56);
            shadow.transform.SetAsFirstSibling();
            if (art != null)
            {
                var h = MakeRect("Art", act); Stretch(h, 10, 0, 10, 0);
                var framed = ArtFrame(h, art, Color.white); Stretch(framed.rectTransform);
                views[e].SetBody(h, framed);
            }
            else
            {
                CreatureFigure(act, look, 270 * Mathf.Min(scale, 1.15f), e.Def.Kind != EnemyKind.Normal, e.GetHashCode());
                var frame = act.Find("Creature") as RectTransform;
                var cbody = frame != null ? frame.Find("Body") : null;
                views[e].SetBody(frame, cbody != null ? cbody.GetComponent<Image>() : null);
            }
            bool floaty = look.Ghostly || e.Def.Id == "manananggal" || e.Def.Id == "wakwak" || e.Def.Id == "santelmo";
            AddDrift(inner, null, new Vector2(floaty ? 4 : 0, floaty ? 14 : 5), 1.1f + Math.Abs(e.GetHashCode() % 10) * 0.05f, e.GetHashCode() % 6, 0);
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

        /// <summary>HP bar with Kalasag badge. It reads the combatant every frame (LiveHp), so damage shows the
        /// moment it lands during an animation, with a pale trail that drains after the hit.</summary>
        void HpBar(Transform parent, Combatant who, float width)
        {
            var holder = MakeRect("HpBar", parent); Size(holder, width + 40, 34);
            var bg = RBox(holder, new Color(0.16f, 0.04f, 0.05f, 0.95f), "Bg", 4f); bg.raycastTarget = false;
            Place(bg.rectTransform, 0.5f, 0.5f, width, 26, 14, 0);
            Frame(bg.transform, new Color(0, 0, 0, 0.7f), 1);
            var trail = RBox(bg.transform, new Color(1f, 0.85f, 0.7f, 0.85f), "Trail", 4f); trail.raycastTarget = false;
            var fill = RBox(bg.transform, new Color(0.82f, 0.18f, 0.2f), "Fill", 4f); fill.raycastTarget = false;
            var shine = Box(fill.transform, new Color(1, 1, 1, 0.12f), "Shine"); shine.raycastTarget = false;
            Anchor(shine.rectTransform, 0, 0.55f, 1, 0.92f);
            var t = Label(bg.transform, "", 19, Color.white);
            Stretch(t.rectTransform);
            t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);

            var sh = Icon(holder, Icons.Shield, BlockCol, 46);
            sh.rectTransform.anchorMin = sh.rectTransform.anchorMax = new Vector2(0, 0.5f); sh.rectTransform.anchoredPosition = new Vector2(20, 0);
            var bt = Label(sh.transform, "", 20, new Color(0.05f, 0.1f, 0.25f));
            Stretch(bt.rectTransform, 0, 4, 0, 0);
            Tip(sh, "<b>Kalasag</b>\nBlocks that much damage.");

            var live = holder.gameObject.AddComponent<LiveHp>();
            live.Who = who; live.Fill = fill; live.Trail = trail; live.Text = t; live.Shield = sh.gameObject; live.ShieldText = bt;
            live.Snap();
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

        /// <summary>Card size for choice and pile grids: big when there are few to read, still large when many.</summary>
        static Vector2 CardCell(int count) { return count <= 5 ? new Vector2(300, 446) : count <= 12 ? new Vector2(262, 390) : new Vector2(240, 356); }

        // ========================== Choice overlay ==========================

        void BuildChoice(ChoiceRequest req)
        {
            if (pickedFor != req) { picked.Clear(); pickedFor = req; overlayPos = 1f; }
            var dim = Box(root, new Color(0.02f, 0.01f, 0.04f, 0.94f), "Overlay");
            Stretch(dim.rectTransform);
            var vg = Box(dim.transform, new Color(0, 0, 0, 0.6f), "Vignette"); vg.sprite = Tex.Vignette; vg.raycastTarget = false;
            Stretch(vg.rectTransform);

            // Prompt: the question as a title, the rule in a quieter line under it.
            bool paidSkip = req.Prompt != null && req.Prompt.Contains("skip it for");
            string head = req.Prompt, hint;
            if (paidSkip) { head = "Pumili ng Bagong Baraha"; hint = "Choose a card to add to your deck, or skip it for " + run.SkipBarya + " Barya."; }
            else if (req.PreviewUpgrade) { head = "Pumili ng Babasbasan"; hint = req.Prompt + "  Green text shows what the upgrade changes."; }
            else hint = req.Max > 1 ? "Choose up to " + req.Max + "." : req.Min == 0 ? "Optional." : "";
            var pr = Title(dim.transform, head, 48);
            Anchor(pr.rectTransform, 0, 0.885f, 1, 0.975f);
            if (!string.IsNullOrEmpty(hint))
            {
                var hl = Label(dim.transform, hint, 22, TextDim);
                Anchor(hl.rectTransform, 0.1f, 0.84f, 0.9f, 0.89f);
            }

            bool popNow = req != poppedFor; poppedFor = req; int popIndex = 0;
            bool few = req.Options.Count <= 5;
            Transform content; Vector2 cell;
            ScrollRect sr = null;
            if (few)
            {
                // A handful of options: large cards in one centred row, the chosen one lifted and lit.
                cell = req.Options.Count <= 3 ? new Vector2(350, 520) : new Vector2(300, 446);
                var row = HRow(dim.transform, req.Options.Count <= 3 ? 60 : 36, TextAnchor.MiddleCenter);
                Anchor((RectTransform)row.transform, 0, 0.17f, 1, 0.83f);
                content = row.transform;
            }
            else
            {
                RectTransform rc;
                sr = Scroll(dim.transform, out rc);
                Anchor((RectTransform)sr.transform, 0.04f, 0.15f, 0.96f, 0.83f);
                var grid = rc.gameObject.AddComponent<GridLayoutGroup>();
                cell = CardCell(req.Options.Count); grid.cellSize = cell; grid.spacing = new Vector2(28, 28);
                grid.childAlignment = TextAnchor.UpperCenter;
                grid.padding = new RectOffset(16, 16, 26, 16);
                rc.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                content = rc;
            }

            foreach (var o in req.Options)
            {
                var opt = o;
                var shown = req.PreviewUpgrade ? new CardInstance(o.Def, true) : o;
                bool sel = picked.Contains(o);
                Transform parent = content;
                if (few)
                {
                    // Holder in the layout; the card inside can move (lift) without fighting the layout.
                    var slot = MakeRect("Slot", content); Size(slot, cell.x, cell.y + 40);
                    if (sel)
                    {
                        var g = Box(slot, new Color(1f, 0.82f, 0.35f, 0.42f), "Chosen"); g.sprite = Tex.Glow; g.raycastTarget = false;
                        Place(g.rectTransform, 0.5f, 0.5f, cell.x * 1.6f, cell.y * 1.35f, 0, 22);
                        var tag = RBox(slot, Gold, "Tag", 3f); tag.raycastTarget = false;
                        Place(tag.rectTransform, 0.5f, 0, 150, 32, 0, 4);
                        var tl = Label(tag.transform, "<b>NAPILI</b>", 17, new Color(0.15f, 0.08f, 0.02f)); Stretch(tl.rectTransform);
                    }
                    var inner = MakeRect("Card", slot); Place(inner, 0.5f, 0.5f, cell.x, cell.y, 0, sel ? 34 : 14);
                    parent = inner;
                }
                var choiceCard = CardView(parent, shown, cell.x, cell.y, shown.BaseCost, true, sel, Do(() =>
                {
                    if (picked.Contains(opt)) picked.Remove(opt);
                    else
                    {
                        if (req.Max == 1) picked.Clear();
                        if (picked.Count < req.Max) picked.Add(opt);
                    }
                }));
                if (few) Stretch((RectTransform)choiceCard.transform);
                if (popNow) (few ? parent.parent : choiceCard.transform).gameObject.AddComponent<PopIn>().Delay = 0.05f + popIndex * 0.08f;
                popIndex++;
            }

            // Actions: skip (if allowed) and confirm are separate, so neither is ambiguous.
            bool ok = picked.Count >= req.Min && picked.Count <= req.Max && picked.Count > 0;
            var actions = HRow(dim.transform, 28, TextAnchor.MiddleCenter);
            Anchor((RectTransform)actions.transform, 0, 0.025f, 1, 0.125f);
            System.Action resolve = () =>
            {
                var list = new List<CardInstance>(picked);
                picked.Clear(); pickedFor = null;
                if (run.Choice == req) run.ResolveDeckChoice(list);
                else run.ResolveCombatChoice(list);
            };
            if (req.Min == 0)
            {
                var skip = Btn(actions.transform, paidSkip ? "<b>Laktawan</b>   <size=20><color=#f2c75a>+" + run.SkipBarya + " Barya</color></size>" : "<b>Laktawan</b>", ButtonCol,
                               Do(() => { picked.Clear(); resolve(); }), 26);
                Size(skip, 300, 74);
                Frame(skip.transform, GoldDim, 1);
                if (paidSkip) Tip(skip, "Keep your deck lean and take " + run.SkipBarya + " Barya instead.");
            }
            string confirm = req.Max > 1 ? "Kumpirmahin (" + picked.Count + "/" + req.Max + ")" : paidSkip ? "Kunin ang Baraha" : "Kumpirmahin";
            var cb = GoButton(actions.transform, confirm, Do(resolve), 340, 74);
            cb.interactable = ok;
            if (!ok) Tip(cb, req.Max > 1 ? "Select " + Mathf.Max(1, req.Min) + " or more cards." : "Click a card to select it.");
            else AddPulse(cb, 0.035f, 0, 2.2f);   // ready: draw the eye to confirm

            if (sr != null)
            {
                Canvas.ForceUpdateCanvases();
                sr.verticalNormalizedPosition = overlayPos;
                overlayScroll = sr;
            }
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
            grid.cellSize = CardCell(cards.Count); grid.spacing = new Vector2(26, 26);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.padding = new RectOffset(16, 16, 16, 16);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            foreach (var k in cards) CardView(content, k, grid.cellSize.x, grid.cellSize.y, k.BaseCost, true, false, null);
            if (cards.Count == 0) { var e = Label(dim.transform, "Empty", 30, TextDim); Anchor(e.rectTransform, 0, 0.45f, 1, 0.55f); }
            var close = Btn(dim.transform, "<b>Close</b>  <size=16>[Esc]</size>", ButtonCol, Do(() => pileView = null), 28);
            Anchor((RectTransform)close.transform, 0.42f, 0.03f, 0.58f, 0.11f);
        }

        // ========================== Biyaya (rest) ==========================

        void BuildRest(RectTransform body)
        {
            var t = Title(body, "Biyaya");
            Anchor(t.rectTransform, 0, 0.84f, 1, 0.98f);
            var sub = Label(body, run.CampShopAvailable ? "The last fire before the boss. Visit the hermit if you like, then choose one blessing." : "A place of blessing. Choose one.", 26, TextDim);
            Anchor(sub.rectTransform, 0, 0.78f, 1, 0.84f);
            var row = HRow(body, 50, TextAnchor.MiddleCenter);
            Anchor((RectTransform)row.transform, 0, 0.12f, 1, 0.76f);
            var p = run.Player;
            Tile(row.transform, Icons.Thing("campfire"), Color.white, "Pahinga", "Rest by the fire.\nHeal " + run.RestHealAmount + " HP  (" + p.Hp + " → " + Math.Min(p.MaxHp, p.Hp + run.RestHealAmount) + ")",
                new Color(0.22f, 0.12f, 0.1f, 0.95f), Do(() => run.RestHeal()), 440, 440);
            bool canUp = run.Deck.Any(k => k.CanUpgrade);
            Tile(row.transform, Icons.Thing("pagpapala"), Color.white, "Pagpapala", canUp ? "Bless a card.\nUpgrade 1 card in your deck." : "No card can be upgraded.",
                new Color(0.1f, 0.2f, 0.14f, 0.95f), Do(() => run.RestUpgrade()), 440, 440, canUp);
            if (run.CampShopAvailable)
                Tile(row.transform, Icons.Thing("bayong"), Color.white, "Ermitanyo", "The hermit keeps a stall by the fire.\nSpend your Barya before the boss, then come back to rest.",
                    new Color(0.24f, 0.18f, 0.08f, 0.95f), Do(() => run.VisitCampShop()), 440, 440);
        }

        // ========================== Merchant ==========================

        void BuildMerchant(RectTransform body)
        {
            var head = HRow(body, 16, TextAnchor.MiddleCenter);
            Anchor((RectTransform)head.transform, 0, 0.88f, 1, 1);
            var hold = MakeRect("I", head.transform); Size(hold, 70, 70);
            Icon(hold, Icons.Thing("bayong"), Color.white, 72);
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
                CardView(cc.transform, it.Card, 222, 330, it.Card.BaseCost, afford, false, Do(() => run.Buy(item)));
                PriceTag(cc.transform, it.Price, afford, it.Sale);
            }

            var row2 = HRow(body, 18, TextAnchor.MiddleCenter);
            Anchor((RectTransform)row2.transform, 0, 0.13f, 1, 0.42f);
            foreach (var it in run.Shop.Where(s => s.Kind != ShopKind.Card))
            {
                var item = it;
                var cc = VCol(row2.transform, 6);
                bool afford = run.Barya >= it.Price && !it.Sold;
                Sprite icon = it.Kind == ShopKind.Relic ? RelicSprite(it.Relic) : PotionSprite(it.Potion);
                Color ic = Color.white;
                var tile = Tile(cc.transform, icon, ic, it.Name, null, new Color(0.15f, 0.11f, 0.19f, 0.95f), Do(() => run.Buy(item)), 190, 190, afford);
                Tip(tile, "<b>" + it.Name + "</b>\n" + (it.Kind == ShopKind.Relic ? it.Relic.Text : it.Potion.Text) + (it.Sold ? "\n<color=#8f8a86>Sold</color>" : ""));
                if (it.Sold) Size(Label(cc.transform, "Sold", 22, TextDim), 190, 40);
                else PriceTag(cc.transform, it.Price, run.Barya >= it.Price, it.Sale);
            }
            // Card removal
            var rc = VCol(row2.transform, 6);
            bool canRemove = !run.ShopRemovalUsed && run.Barya >= run.RemovalPrice;
            var rem = Tile(rc.transform, Icons.Thing("remove"), Color.white, "Remove", null, new Color(0.22f, 0.09f, 0.1f, 0.95f), Do(() => run.BuyRemoval()), 190, 190, canRemove);
            Tip(rem, "<b>Card removal</b>\nRemove 1 card from your deck." + (run.ShopRemovalUsed ? "\n<color=#8f8a86>Already used here.</color>" : ""));
            if (run.ShopRemovalUsed) Size(Label(rc.transform, "Used", 22, TextDim), 190, 40);
            else PriceTag(rc.transform, run.RemovalPrice, run.Barya >= run.RemovalPrice);

            // Hasa: pay to upgrade a card
            var hc = VCol(row2.transform, 6);
            bool anyUp = run.Deck.Any(d => d.CanUpgrade);
            var hasa = Tile(hc.transform, Icons.Thing("pagpapala"), Color.white, "Hasa", null, new Color(0.1f, 0.16f, 0.12f, 0.95f), Do(() => run.BuyUpgrade()), 190, 190, run.CanBuyUpgrade);
            Tip(hasa, "<b>Hasa</b>  ·  sharpen\nUpgrade 1 card in your deck." + (run.ShopUpgradeUsed ? "\n<color=#8f8a86>Already used here.</color>" : !anyUp ? "\n<color=#8f8a86>No card can be upgraded.</color>" : ""));
            if (run.ShopUpgradeUsed) Size(Label(hc.transform, "Used", 22, TextDim), 190, 40);
            else PriceTag(hc.transform, run.UpgradePrice, run.Barya >= run.UpgradePrice);

            var leave = Btn(body, run.InCampShop ? "<b>Bumalik sa Apoy</b>" : "<b>Leave</b>", ButtonCol, Do(() => run.ReturnToMap()), 28);
            Place((RectTransform)leave.transform, 0.5f, 0.05f, 240, 66);
            Frame(leave.transform, GoldDim, 1);
        }

        static void PriceTag(Transform parent, int price, bool afford, bool sale = false)
        {
            var tag = RBox(parent, sale ? new Color(0.32f, 0.08f, 0.06f, 0.95f) : new Color(0.05f, 0.04f, 0.07f, 0.9f), "Price", 2.5f);
            if (sale) { Frame(tag.transform, new Color(1f, 0.55f, 0.4f, 0.8f), 1.5f); var badge = Label(tag.transform, "<b>TAWAD -50%</b>", 15, new Color(1f, 0.75f, 0.6f), TextAnchor.MiddleRight); Stretch(badge.rectTransform, 0, 0, 10, 0); }
            Size(tag, sale ? 210 : 130, 40);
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
                var b = Tile(body, Icons.Thing("chest"), Color.white, "Open", null, new Color(0.2f, 0.14f, 0.08f, 0.95f), Do(() => run.OpenChest()), 380, 380);
                Place((RectTransform)b.transform, 0.5f, 0.42f, 380, 380);
                b.GetComponent<Button>().gameObject.AddComponent<CardHover>().Scale = 1.05f;
            }
            else
            {
                var col = VCol(body, 18, TextAnchor.MiddleCenter);
                Anchor((RectTransform)col.transform, 0.2f, 0.06f, 0.8f, 0.84f);
                var hold = MakeRect("I", col.transform); Size(hold, 200, 200);
                if (run.TreasureRelic != null)
                {
                    Icon(hold, RelicSprite(run.TreasureRelic), Color.white, 210);
                    Size(Label(col.transform, "<b>" + run.TreasureRelic.Name + "</b>", 38, Gold), -1, 56);
                    Size(Label(col.transform, run.TreasureRelic.Text, 24, TextMain), 900, 70);
                }
                else
                {
                    Icon(hold, Icons.Thing("barya"), Color.white, 200);
                    Size(Label(col.transform, "<b>+50 Barya</b>", 38, Gold), -1, 56);
                }
                if (run.LockedChestOffered)
                {
                    var lk = RBox(col.transform, new Color(0.08f, 0.06f, 0.1f, 0.95f), "Locked", 1.4f);
                    Size(lk, 900, 128);
                    Frame(lk.transform, run.LockedOpened ? new Color(0.5f, 0.85f, 0.55f, 0.6f) : GoldDim, 1.5f);
                    var li = Icon(lk.transform, run.LockedOpened ? RelicSprite(run.LockedRelic) : Icons.Thing("chest"), run.LockedOpened ? Color.white : new Color(0.6f, 0.55f, 0.6f), 96).rectTransform;
                    li.anchorMin = li.anchorMax = new Vector2(0, 0.5f); li.anchoredPosition = new Vector2(70, 0);
                    string txt = run.LockedOpened
                        ? "<b>" + run.LockedRelic.Name + "</b>\n<size=18><color=#cfc6b8>" + run.LockedRelic.Text + "</color></size>"
                        : "<b>Nakakandadong Baul</b>\n<size=18><color=#cfc6b8>A second chest, locked. The hermit left the key, for a price. Inside: a random common relic.</color></size>";
                    var lt = Label(lk.transform, txt, 24, TextMain, TextAnchor.MiddleLeft);
                    Stretch(lt.rectTransform, 130, 0, run.LockedOpened ? 20 : 250, 0);
                    if (!run.LockedOpened)
                    {
                        bool can = run.CanOpenLocked;
                        var ob = Btn(lk.transform, null, can ? new Color(0.42f, 0.3f, 0.1f) : new Color(0.16f, 0.15f, 0.17f), Do(() => run.OpenLockedChest()), 24, can);
                        var ort = (RectTransform)ob.transform; ort.anchorMin = ort.anchorMax = new Vector2(1, 0.5f); ort.pivot = new Vector2(1, 0.5f);
                        ort.sizeDelta = new Vector2(210, 64); ort.anchoredPosition = new Vector2(-22, 0);
                        var cr = Coin(ob.transform, 30); cr.anchorMin = cr.anchorMax = new Vector2(0, 0.5f); cr.anchoredPosition = new Vector2(34, 0);
                        var ol = Label(ob.transform, "<b>Buksan  " + run.LockedChestPrice + "</b>", 24, can ? Color.white : TextDim, TextAnchor.MiddleLeft);
                        Stretch(ol.rectTransform, 58, 0, 6, 0);
                        Tip(ob, can ? "Pay " + run.LockedChestPrice + " Barya to open it." : "You need " + run.LockedChestPrice + " Barya.");
                    }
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
                Tile(row.transform, Icons.Thing("dambana"), Color.white, "Receive the blessing", owner.BuffName + ": " + owner.BuffText + "\n(until the Act ends)",
                    new Color(0.1f, 0.2f, 0.14f, 0.95f), Do(() => run.SanctuaryAccept()), 520, 440);
            else
                Tile(row.transform, Icons.Thing("alay"), Color.white, "Take the offering", "Gain a random relic.\nCurse for 3 combats: " + owner.DebuffName + ", " + owner.DebuffText,
                    new Color(0.22f, 0.09f, 0.1f, 0.95f), Do(() => run.SanctuaryAccept()), 520, 440);
            Tile(row.transform, Icons.Thing("lakad"), Color.white, "Leave", "Walk on.", new Color(0.14f, 0.12f, 0.17f, 0.95f), Do(() => run.ReturnToMap()), 300, 440);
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
            Icon(hold, Icons.Thing(won ? "araw" : "skull"), Color.white, 190);
            var t = Label(col.transform, won ? "<b>The Gate Opens</b>" : "<b>Nilamon ng Dilim</b>", 72, won ? Gold : Danger);
            Glowing(t, new Color(0, 0, 0, 0.9f));
            Size(t, -1, 100);
            Size(Label(col.transform, won
                ? "You defeated the Hari ng Manindot and returned to the mortal world."
                : "The darkness swallowed you. Manindot keeps another soul.", 28, TextMain), -1, 50);

            var stats = HRow(col.transform, 14);
            Stat(stats.transform, Icons.Swords, NodeColor(NodeType.Combat), run.FloorsCleared.ToString(), "Floors climbed", 130);
            Stat(stats.transform, Icons.HornedSkull, NodeColor(NodeType.Elite), run.ElitesDefeated.ToString(), "Elites defeated", 130);
            Stat(stats.transform, Icons.Thing("skull"), Color.white, run.BossesDefeated.ToString(), "Bosses defeated", 130);
            Stat(stats.transform, Icons.Cards, TextMain, run.Deck.Count.ToString(), "Deck size", 130);
            Stat(stats.transform, Icons.Relic("agimat"), Color.white, run.Relics.Count.ToString(), "Relics", 130);
            Stat(stats.transform, Icons.Thing("coin"), Color.white, run.FlawlessFights.ToString(), "<b>Walang galos</b>\nFights won without losing HP.", 130);

            // Souls banked into the Pamana: the reason to start another run.
            BankIfFinished(won);
            var bank = RBox(col.transform, new Color(0.06f, 0.07f, 0.13f, 0.92f), "Bank", 2f);
            Size(bank, 760, run.BaryaSouls > 0 ? 120 : 92);
            Frame(bank.transform, new Color(0.55f, 0.75f, 1f, 0.55f), 1.5f);
            var bi = Icon(bank.transform, Icons.Thing("kaluluwa"), Color.white, 74).rectTransform;
            bi.anchorMin = bi.anchorMax = new Vector2(0, 0.5f); bi.anchoredPosition = new Vector2(56, 0);
            var bt = Label(bank.transform, "<b>+" + run.Kaluluwa + " Kaluluwa</b>" + (lastRunRecord ? "   <color=#f2c75a><b>BAGONG REKORD!</b></color>" : "")
                + (run.BaryaSouls > 0 ? "\n<size=19><color=#f2c75a>Kasama ang +" + run.BaryaSouls + " mula sa " + run.Barya + " naiwang Barya</color></size>" : "")
                + "\n<size=19><color=#9fb4d8>Kabuuan: " + Legacy.Souls + "  ·  spend them on Pamana for permanent bonuses</color></size>", 32, new Color(0.86f, 0.93f, 1f), TextAnchor.MiddleLeft);
            Stretch(bt.rectTransform, 110, 0, 20, 0);
            if (lastRunRecord) AddPulse(bank, 0.02f, 0f, 2.5f);

            var endRow = HRow(col.transform, 24);
            GoButton(endRow.transform, "New Run", Do(() => { run = null; page = Page.CharacterSelect; selectedCard = null; selectedPotion = -1; pileView = null; }), 320, 84);
            var mm = Btn(endRow.transform, "<b>Main Menu</b>", ButtonCol, Do(() => { run = null; page = Page.MainMenu; selectedCard = null; selectedPotion = -1; pileView = null; }), 30);
            Size(mm, 320, 84); Frame(mm.transform, GoldDim, 1);
            var pam = Btn(endRow.transform, "<b>Pamana</b>", new Color(0.16f, 0.22f, 0.36f, 0.95f), Do(() => { run = null; page = Page.Legacy; selectedCard = null; selectedPotion = -1; pileView = null; }), 30);
            Size(pam, 260, 84); Frame(pam.transform, new Color(0.55f, 0.75f, 1f, 0.6f), 1);
        }
    }
}
