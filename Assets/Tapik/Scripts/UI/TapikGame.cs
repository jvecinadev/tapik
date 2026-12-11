// Tapik: Balik ng Kadiliman — playable UI.
// Press Play in ANY scene: this component creates itself, the camera, the Canvas and the EventSystem.
// All rules live in Scripts/Core; this file only draws the state and forwards clicks.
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
        ScrollRect overlayScroll; float overlayPos = 1f;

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
            drifts.Clear();
            for (int i = root.childCount - 1; i >= 0; i--) Destroy(root.GetChild(i).gameObject);

            Stretch(Box(root, Bg, "Background").rectTransform);

            if (run == null || run.Screen == Tapik.Core.Screen.CharacterSelect) { BuildMenuPage(); return; }

            var body = Stretch(MakeRect("Body", root), 20, 20, 20, 145);
            BuildTopBar();

            switch (run.Screen)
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

            if (run.Screen != Tapik.Core.Screen.Combat && !string.IsNullOrEmpty(run.Notice))
            {
                var n = Label(root, run.Notice, 24, Gold, TextAnchor.MiddleCenter);
                var rt = n.rectTransform; rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1);
                rt.offsetMin = new Vector2(40, -140); rt.offsetMax = new Vector2(-40, -100);
            }

            var choice = run.Choice ?? (run.Screen == Tapik.Core.Screen.Combat && run.Combat != null ? run.Combat.Pending : null);
            if (choice != null) BuildChoice(choice);
            else if (pileView != null) BuildPile();
        }

        // ========================== Title / character select ==========================

        void BuildTitle()
        {
            var col = VCol(root, 18, TextAnchor.UpperCenter, 30);
            Stretch((RectTransform)col.transform);
            Size(Label(col.transform, "<b>Tapik: Balik ng Kadiliman</b>", 64, Gold), -1, 80);
            Size(Label(col.transform, "<i>“Ang dilim ang iyong sandata.”</i>  The darkness is your weapon.", 28, TextDim), -1, 40);

            var dl = HRow(col.transform, 16);
            Size(dl, -1, 60);
            Size(Label(dl.transform, "Antas ng Dilim (Darkness): " + darkness, 28, TextMain), 460, 50);
            Size(Btn(dl.transform, "-", ButtonCol, Do(() => darkness = Math.Max(0, darkness - 1))), 60, 50);
            Size(Btn(dl.transform, "+", ButtonCol, Do(() => darkness = Math.Min(5, darkness + 1))), 60, 50);
            Size(Label(dl.transform, DarknessText(darkness), 22, TextDim, TextAnchor.MiddleLeft), 760, 50);

            Size(Label(col.transform, "Choose your character", 30, TextMain), -1, 44);
            var gridRt = MakeRect("Grid", col.transform);
            var grid = gridRt.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(580, 330); grid.spacing = new Vector2(20, 20);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 3;
            grid.childAlignment = TextAnchor.UpperCenter;
            Size(gridRt, 1780, 690);

            foreach (var ch in CharacterDB.All)
            {
                var c = ch;
                var col2 = new Color(ch.R, ch.G, ch.B);
                var b = Btn(gridRt, null, col2, Do(() =>
                {
                    run = new Run();
                    run.Start(c, darkness, Environment.TickCount);
                }));
                var relic = RelicDB.Get(ch.StarterRelic); var card = CardDB.Get(ch.StarterCard);
                var t = Label(b.transform,
                    "<size=36><b>" + ch.Name + "</b></size>   <color=#d8c7a0>" + ch.Role + "</color>\n" +
                    "Max HP " + ch.MaxHp + "   Energy 3   Draw 5   Barya 99\n\n" +
                    "<b>" + ch.Mechanic + ":</b> " + ch.MechanicText + "\n" +
                    "<b>Relic — " + relic.Name + ":</b> " + relic.Text + "\n" +
                    "<b>Card — " + card.Name + " (" + card.Cost + "):</b> " + card.Text,
                    22, TextMain, TextAnchor.UpperLeft, true);
                var portrait = Art(ch.Id);
                if (portrait == null) { Stretch(t.rectTransform, 18, 14, 18, 14); continue; }
                var slot = MakeRect("Portrait", b.transform);
                slot.anchorMin = new Vector2(0, 0); slot.anchorMax = new Vector2(0, 1);
                slot.offsetMin = new Vector2(10, 10); slot.offsetMax = new Vector2(215, -10);
                Stretch(ArtFrame(slot, portrait, Color.white).rectTransform);
                Stretch(t.rectTransform, 228, 14, 14, 14);
            }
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

        // ========================== Top bar ==========================

        void BuildTopBar()
        {
            var barImg = Box(root, Panel, "TopBar");
            var bar = barImg.rectTransform;
            bar.anchorMin = new Vector2(0, 1); bar.anchorMax = new Vector2(1, 1);
            bar.offsetMin = new Vector2(0, -95); bar.offsetMax = Vector2.zero;
            var row = HRow(bar, 14, TextAnchor.MiddleLeft, 10);
            Stretch((RectTransform)row.transform);

            var p = run.Player;
            string floor = run.Act <= 3 ? "Act " + run.Act + (run.Current != null ? "  Floor " + Math.Min(run.Current.Floor, 16) : "") : "Tarangkahan";
            Size(Label(row.transform, "<b>" + run.Character.Name + "</b>\n<size=20>" + floor + "</size>", 26, TextMain, TextAnchor.MiddleLeft), 230, 75);
            Size(Label(row.transform, "<color=#e05050>HP</color> " + p.Hp + "/" + p.MaxHp, 28, TextMain, TextAnchor.MiddleLeft), 190, 75);
            Size(Label(row.transform, "<color=#f2c75a>Barya</color> " + run.Barya, 28, TextMain, TextAnchor.MiddleLeft), 170, 75);

            for (int i = 0; i < run.Potions.Length; i++)
            {
                int slot = i;
                var pot = run.Potions[i];
                var cell = HRow(row.transform, 2);
                Size(cell, 190, 70);
                if (pot == null) { Size(Box(cell.transform, PanelLight), 150, 60); continue; }
                var pb = Btn(cell.transform, pot.Name, slot == selectedPotion ? Gold : new Color(0.25f, 0.4f, 0.3f), Do(() => ClickPotion(slot)), 20);
                Size(pb, 150, 60);
                Size(Btn(cell.transform, "x", Danger, Do(() => { run.DiscardPotion(slot); selectedPotion = -1; }), 20), 34, 60);
            }

            var relicRow = HRow(row.transform, 6, TextAnchor.MiddleLeft);
            Size(relicRow, 640, 70);
            foreach (var r in run.Relics)
            {
                var rr = r;
                Size(Btn(relicRow.transform, r.Name, r.Rarity == RelicRarity.Boss ? new Color(0.5f, 0.2f, 0.25f) : new Color(0.35f, 0.3f, 0.15f),
                    Do(() => run.Notice = rr.Name + ": " + rr.Text), 18), 115, 60);
            }
            Size(Btn(row.transform, "Deck (" + run.Deck.Count + ")", ButtonCol, Do(() => pileView = "deck"), 24), 150, 70);
        }

        void ClickPotion(int slot)
        {
            var pot = run.Potions[slot];
            bool inCombat = run.Screen == Tapik.Core.Screen.Combat && run.Combat != null && !run.Combat.Over;
            if (!inCombat) { run.Notice = pot.Name + ": " + pot.Text + " (usable during your turn in combat)"; return; }
            selectedCard = null;
            if (pot.NeedsTarget && run.Combat.Alive.Count() > 1) { selectedPotion = selectedPotion == slot ? -1 : slot; return; }
            run.UsePotion(slot, run.Combat.Alive.FirstOrDefault());
            selectedPotion = -1;
        }

        // ========================== Boon ==========================

        void BuildBoon(RectTransform body)
        {
            var col = VCol(body, 24, TextAnchor.MiddleCenter);
            Stretch((RectTransform)col.transform);
            Size(Label(col.transform, "<b>The Starting Zone</b>", 48, Gold), -1, 70);
            Size(Label(col.transform, "To survive Manindot you must eat the forbidden Itim na Kanin.\nChoose one boon:", 28, TextMain), -1, 90);
            foreach (var b in run.Boons)
            {
                var bb = b;
                Size(Btn(col.transform, "<b>" + b.Name + "</b>\n<size=22>" + b.Text + "</size>", ButtonCol, Do(() => run.ChooseBoon(bb)), 30), 760, 120);
            }
        }

        // ========================== Map ==========================

        static Color NodeColor(NodeType t)
        {
            switch (t)
            {
                case NodeType.Combat: return new Color(0.45f, 0.32f, 0.25f);
                case NodeType.Elite: return new Color(0.65f, 0.18f, 0.18f);
                case NodeType.Event: return new Color(0.3f, 0.35f, 0.6f);
                case NodeType.Rest: return new Color(0.25f, 0.55f, 0.35f);
                case NodeType.Merchant: return new Color(0.6f, 0.5f, 0.2f);
                case NodeType.Treasure: return new Color(0.75f, 0.6f, 0.15f);
                case NodeType.Sanctuary: return new Color(0.45f, 0.25f, 0.55f);
                case NodeType.Boss: return new Color(0.5f, 0.05f, 0.1f);
            }
            return Color.gray;
        }

        void BuildMap(RectTransform body)
        {
            // Legend
            var legend = VCol(body, 8, TextAnchor.UpperLeft, 12);
            var lrt = (RectTransform)legend.transform; Anchor(lrt, 0, 0, 0.16f, 1);
            Size(Label(legend.transform, "<b>" + ActName(run.Act) + "</b>", 30, Gold, TextAnchor.MiddleLeft), 280, 50);
            foreach (NodeType t in Enum.GetValues(typeof(NodeType)))
            {
                var r = HRow(legend.transform, 8, TextAnchor.MiddleLeft);
                Size(Box(r.transform, NodeColor(t)), 30, 30);
                Size(Label(r.transform, new MapNode { Type = t }.Label, 22, TextMain, TextAnchor.MiddleLeft), 220, 34);
            }
            if (run.Buff != null) Size(Label(legend.transform, "<color=#7fd18f>Buff:</color> " + CharacterDB.Get(run.Buff).BuffName, 20, TextMain, TextAnchor.UpperLeft), 280, 60);
            if (run.Debuff != null) Size(Label(legend.transform, "<color=#e07070>Debuff:</color> " + CharacterDB.Get(run.Debuff).DebuffName + " (" + run.DebuffCombats + " combats)", 20, TextMain, TextAnchor.UpperLeft), 280, 60);
            Size(Label(legend.transform, "Click a glowing node to travel.", 20, TextDim, TextAnchor.UpperLeft), 280, 60);

            // Scrollable map
            RectTransform content;
            var sr = Scroll(body, out content);
            Anchor((RectTransform)sr.transform, 0.17f, 0, 1, 1);
            const float W = 1400, rowH = 140, nodeW = 170, nodeH = 74;
            float H = 17 * rowH + 60;
            content.anchorMin = content.anchorMax = new Vector2(0.5f, 1);
            content.sizeDelta = new Vector2(W, H);

            Func<MapNode, Vector2> pos = n => new Vector2(n.X * W, 50 + (n.Floor - 1) * rowH);
            var available = run.AvailableNodes();
            var all = run.Map.Rows.SelectMany(r => r).ToList();
            foreach (var n in all)
                foreach (var m in n.Next)
                {
                    bool walked = n.Visited && m.Visited;
                    Line(content, pos(n), pos(m), walked ? 6 : 3, walked ? Gold : new Color(1, 1, 1, 0.18f));
                }
            all.Add(run.Map.Boss);
            foreach (var n in all)
            {
                var node = n;
                bool can = available.Contains(n) && run.Choice == null;
                bool isCurrent = run.Current == n;
                Color c = NodeColor(n.Type);
                if (!can && !isCurrent) c = n.Visited ? c * 0.55f : c * 0.8f;
                c.a = 1;
                float w = n.Type == NodeType.Boss ? 320 : nodeW, h = n.Type == NodeType.Boss ? 100 : nodeH;
                if (can)
                {
                    var glow = Box(content, Gold, "Glow"); glow.raycastTarget = false;
                    PlaceAt(glow.rectTransform, pos(n), w + 12, h + 12);
                }
                string label = n.Type == NodeType.Boss ? "BOSS\n" + EnemyDB.Get(EnemyDB.Bosses[run.Act]).Name : n.Label;
                if (n.Type == NodeType.Sanctuary && n.SanctuaryOwner != null)
                    label = (n.SanctuaryOwner == run.Character.Id ? "Home" : "Rival") + " Sanctuary\n<size=16>" + CharacterDB.Get(n.SanctuaryOwner).SanctuaryName + "</size>";
                if (isCurrent) label = "<color=#f2c75a>" + label + "</color>";
                var b = Btn(content, label, c, can ? Do(() => run.EnterNode(node)) : null, 20);
                b.interactable = true;
                PlaceAt((RectTransform)b.transform, pos(n), w, h);
            }

            Canvas.ForceUpdateCanvases();
            float curY = run.Current == null ? 0 : (run.Current.Floor - 1) * rowH;
            float viewH = ((RectTransform)sr.viewport).rect.height;
            sr.verticalNormalizedPosition = H <= viewH ? 0 : Mathf.Clamp01((curY - 200) / (H - viewH));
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

            // ---- Player panel (left) ----
            var pImg = Box(body, Panel, "Player");
            Anchor(pImg.rectTransform, 0, 0.33f, 0.19f, 1);
            var pc = VCol(pImg.transform, 10, TextAnchor.UpperLeft, 16);
            Stretch((RectTransform)pc.transform);
            var p = run.Player;
            Size(Label(pc.transform, "<b>" + run.Character.Name + "</b>", 32, TextMain, TextAnchor.MiddleLeft), 320, 44);
            HpBar(pc.transform, p.Hp, p.MaxHp, 320);
            Size(Label(pc.transform, "HP " + p.Hp + "/" + p.MaxHp + (p.Block > 0 ? "   <color=#7fb2ff>Kalasag " + p.Block + "</color>" : ""), 26, TextMain, TextAnchor.MiddleLeft), 320, 36);
            Size(Label(pc.transform, "<color=#f2c75a><b>Energy " + c.Energy + "</b></color>", 40, TextMain, TextAnchor.MiddleLeft), 320, 56);
            Size(Label(pc.transform, StatusLine(p), 22, TextMain, TextAnchor.UpperLeft), 320, 60);
            var info = new List<string>();
            info.Add(run.Character.Mechanic + ": " + run.Character.MechanicText);
            if (run.Buff != null) info.Add("<color=#7fd18f>" + CharacterDB.Get(run.Buff).BuffName + ":</color> " + CharacterDB.Get(run.Buff).BuffText);
            if (run.Debuff != null) info.Add("<color=#e07070>" + CharacterDB.Get(run.Debuff).DebuffName + ":</color> " + CharacterDB.Get(run.Debuff).DebuffText);
            Size(Label(pc.transform, string.Join("\n", info.ToArray()), 18, TextDim, TextAnchor.UpperLeft, true), 320, 170);

            var piles = HRow(pc.transform, 6, TextAnchor.MiddleLeft);
            Size(Btn(piles.transform, "Draw " + c.DrawPile.Count, ButtonCol, Do(() => pileView = "draw"), 20), 100, 50);
            Size(Btn(piles.transform, "Discard " + c.Discard.Count, ButtonCol, Do(() => pileView = "discard"), 20), 110, 50);
            Size(Btn(piles.transform, "Maubos " + c.ExhaustPile.Count, ButtonCol, Do(() => pileView = "exhaust"), 20), 100, 50);
            Size(Btn(pc.transform, "<b>End Turn</b>", new Color(0.55f, 0.25f, 0.2f), Do(() => { selectedCard = null; selectedPotion = -1; run.EndTurn(); }), 32, c.Pending == null), 320, 80);

            // ---- Enemies (center) ----
            var eArea = MakeRect("Enemies", body);
            Anchor(eArea, 0.2f, 0.42f, 0.79f, 1);
            var eRow = HRow(eArea, 24, TextAnchor.MiddleCenter);
            Stretch((RectTransform)eRow.transform);
            bool targeting = (selectedCard != null && selectedCard.Def.Target == TargetMode.Enemy) || selectedPotion >= 0;
            foreach (var e in c.Alive.ToList())
            {
                var en = e;
                var b = Btn(eRow.transform, null, targeting ? new Color(0.45f, 0.2f, 0.2f) : Panel, targeting ? Do(() => ClickEnemy(en)) : null);
                Size(b, 270, 400);
                var ec = VCol(b.transform, 6, TextAnchor.UpperCenter, 12);
                Stretch((RectTransform)ec.transform);
                string kind = e.Def.Kind == EnemyKind.Normal ? "" : "<color=#e0a040>" + e.Def.Kind + (e.Minion ? " minion" : "") + "</color>\n";
                Size(Label(ec.transform, kind + "<b>" + e.Name + "</b>", 28, TextMain), 246, 70);
                bool atk = e.Intent != null && e.Intent.IsAttack;
                Size(Label(ec.transform, c.IntentText(e), 20, atk ? new Color(1f, 0.55f, 0.5f) : new Color(0.7f, 0.8f, 1f), TextAnchor.MiddleCenter, true), 246, 90);
                HpBar(ec.transform, e.Hp, e.MaxHp, 246);
                Size(Label(ec.transform, "HP " + e.Hp + "/" + e.MaxHp + (e.Block > 0 ? "  <color=#7fb2ff>Kalasag " + e.Block + "</color>" : ""), 22, TextMain), 246, 32);
                Size(Label(ec.transform, StatusLine(e), 20, TextMain, TextAnchor.UpperCenter, true), 246, 90);
            }

            // ---- Log (right) ----
            var logImg = Box(body, Panel, "Log");
            Anchor(logImg.rectTransform, 0.8f, 0.33f, 1, 1);
            var lines = c.LogLines.Skip(Math.Max(0, c.LogLines.Count - 16));
            var logT = Label(logImg.transform, string.Join("\n", lines.ToArray()), 18, TextDim, TextAnchor.LowerLeft, true);
            Stretch(logT.rectTransform, 12, 10, 12, 10);

            // ---- Prompt ----
            string prompt = selectedPotion >= 0 ? "Choose a target for " + run.Potions[selectedPotion].Name + "."
                : selectedCard != null ? "Choose a target for " + selectedCard.Name + ". (Click the card again to cancel.)"
                : "Click a card to play it.";
            var pr = Label(body, prompt, 24, Gold);
            Anchor(pr.rectTransform, 0.2f, 0.33f, 0.79f, 0.41f);

            // ---- Hand ----
            var hArea = MakeRect("Hand", body);
            Anchor(hArea, 0, 0, 1, 0.32f);
            int count = c.Hand.Count;
            var hRow = HRow(hArea, count > 8 ? -24 : 12, TextAnchor.MiddleCenter);
            Stretch((RectTransform)hRow.transform);
            foreach (var card in c.Hand.ToList())
            {
                var k = card;
                string why;
                bool playable = c.CanPlay(card, out why);
                int cost = c.CostOf(card);
                CardView(hRow.transform, card, 195, 290, cost, playable, card == selectedCard, Do(() => ClickCard(k)));
            }
        }

        void ClickCard(CardInstance k)
        {
            var c = run.Combat;
            selectedPotion = -1;
            string why;
            if (!c.CanPlay(k, out why)) { c.Log(why); return; }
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

        static void HpBar(Transform parent, int hp, int max, float width)
        {
            var bg = Box(parent, new Color(0.25f, 0.08f, 0.08f), "HpBar");
            Size(bg, width, 18);
            var fill = Box(bg.transform, new Color(0.8f, 0.2f, 0.2f), "Fill");
            Anchor(fill.rectTransform, 0, 0, Mathf.Clamp01(max <= 0 ? 0 : (float)hp / max), 1);
        }

        static string StatusLine(Combatant c)
        {
            var parts = new List<string>();
            foreach (var kv in c.Statuses)
            {
                if (kv.Value <= 0) continue;
                string col = StatusInfo.IsDebuff(kv.Key) ? "#ff8a80" : "#9be7a0";
                string name = kv.Key == Status.NakaUgat ? "Naka-ugat" : kv.Key.ToString();
                parts.Add("<color=" + col + ">" + name + " " + kv.Value + "</color>");
            }
            return string.Join("  ", parts.ToArray());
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
            var sprite = Art(card.Def.Code);
            if (sprite != null) { ArtCardFace(b.transform, card, sprite, cost, playable); return b; }
            var face = Box(b.transform, playable ? TypeColor(card.Def.Type) : TypeColor(card.Def.Type) * 0.55f, "Face");
            face.raycastTarget = false;
            Stretch(face.rectTransform, 5, 5, 5, 5);

            var name = Label(face.transform, "<b>" + card.Name + "</b>", 22, card.Upgraded ? new Color(0.6f, 1f, 0.6f) : TextMain, TextAnchor.MiddleCenter, true);
            Anchor(name.rectTransform, 0.2f, 0.80f, 0.98f, 0.98f);
            if (!card.Has(CardFlags.Unplayable))
            {
                var orb = Box(face.transform, new Color(0.1f, 0.08f, 0.12f), "Cost"); orb.raycastTarget = false;
                var ort = orb.rectTransform; ort.anchorMin = ort.anchorMax = new Vector2(0, 1); ort.pivot = new Vector2(0, 1);
                ort.sizeDelta = new Vector2(42, 42); ort.anchoredPosition = new Vector2(4, -4);
                bool changed = cost != card.BaseCost;
                var ct = Label(orb.transform, cost.ToString(), 28, changed ? new Color(0.6f, 1f, 0.6f) : Gold);
                Stretch(ct.rectTransform);
            }
            string rarity = card.Def.Rarity == Rarity.Special ? (card.Def.Type == CardType.Curse || card.Def.Type == CardType.Status ? "" : "Starter") : card.Def.Rarity.ToString();
            var type = Label(face.transform, card.Def.Type + (rarity.Length > 0 ? " · " + rarity : ""), 16, new Color(1, 1, 1, 0.7f));
            Anchor(type.rectTransform, 0.02f, 0.72f, 0.98f, 0.80f);
            var art = Box(face.transform, new Color(0, 0, 0, 0.25f), "ArtSlot"); art.raycastTarget = false;
            Anchor(art.rectTransform, 0.06f, 0.48f, 0.94f, 0.71f);
            var text = Label(face.transform, card.Text, 19, TextMain, TextAnchor.MiddleCenter, true);
            Anchor(text.rectTransform, 0.06f, 0.03f, 0.94f, 0.47f);
            return b;
        }

        // ========================== Card art ==========================
        // Sprites in Assets/Resources/CardArt, sliced and named by card code (A01, U05...) or character id (kapre...).

        static Dictionary<string, Sprite> artById;

        static Sprite Art(string id)
        {
            if (artById == null)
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
                var box = Box(art.transform, new Color(0.04f, 0.3f, 0.3f, 0.96f), "UpgradedText"); box.raycastTarget = false;
                Anchor(box.rectTransform, 0.08f, 0.09f, 0.92f, 0.33f);
                var t = Label(box.transform, "<b>+</b> " + card.Text, 18, new Color(0.7f, 1f, 0.7f), TextAnchor.MiddleCenter, true);
                Stretch(t.rectTransform, 6, 4, 6, 4);
            }
        }

        // ========================== Choice overlay ==========================

        void BuildChoice(ChoiceRequest req)
        {
            if (pickedFor != req) { picked.Clear(); pickedFor = req; overlayPos = 1f; }
            var dim = Box(root, new Color(0, 0, 0, 0.88f), "Overlay");
            Stretch(dim.rectTransform);
            var pr = Label(dim.transform, "<b>" + req.Prompt + "</b>", 34, Gold);
            Anchor(pr.rectTransform, 0, 0.88f, 1, 0.98f);

            RectTransform content;
            var sr = Scroll(dim.transform, out content);
            Anchor((RectTransform)sr.transform, 0.04f, 0.14f, 0.96f, 0.87f);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(210, 310); grid.spacing = new Vector2(18, 18);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.padding = new RectOffset(10, 10, 10, 10);
            var fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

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
            var cb = Btn(dim.transform, label, new Color(0.3f, 0.5f, 0.3f), Do(() =>
            {
                var list = new List<CardInstance>(picked);
                picked.Clear(); pickedFor = null;
                if (run.Choice == req) run.ResolveDeckChoice(list);
                else run.ResolveCombatChoice(list);
            }), 30, ok);
            var crt = (RectTransform)cb.transform; Anchor(crt, 0.4f, 0.03f, 0.6f, 0.11f);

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
                case "draw": cards = c != null ? c.DrawPile.OrderBy(x => x.Def.Name).ToList() : new List<CardInstance>(); title = "Draw pile (random order)"; break;
                case "discard": cards = c != null ? c.Discard.ToList() : new List<CardInstance>(); title = "Discard pile"; break;
                case "exhaust": cards = c != null ? c.ExhaustPile.ToList() : new List<CardInstance>(); title = "Maubos (exhausted)"; break;
                default: cards = run.Deck.ToList(); title = "Your deck (" + cards.Count + " cards)"; break;
            }
            var dim = Box(root, new Color(0, 0, 0, 0.9f), "Overlay");
            Stretch(dim.rectTransform);
            var pr = Label(dim.transform, "<b>" + title + "</b>", 34, Gold);
            Anchor(pr.rectTransform, 0, 0.88f, 1, 0.98f);
            RectTransform content;
            var sr = Scroll(dim.transform, out content);
            Anchor((RectTransform)sr.transform, 0.04f, 0.14f, 0.96f, 0.87f);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(210, 310); grid.spacing = new Vector2(18, 18);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.padding = new RectOffset(10, 10, 10, 10);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            foreach (var k in cards) CardView(content, k, 210, 310, k.BaseCost, true, false, null);
            var close = Btn(dim.transform, "Close", ButtonCol, Do(() => pileView = null), 30);
            Anchor((RectTransform)close.transform, 0.42f, 0.03f, 0.58f, 0.11f);
        }

        // ========================== Rewards ==========================

        void BuildRewards(RectTransform body)
        {
            var col = VCol(body, 16, TextAnchor.MiddleCenter);
            Stretch((RectTransform)col.transform);
            Size(Label(col.transform, "<b>Victory!</b>", 52, Gold), -1, 80);
            foreach (var r in run.Rewards)
            {
                var rw = r;
                if (r.Kind == RewardKind.BossRelic && !r.Claimed)
                {
                    Size(Label(col.transform, "Choose 1 boss relic:", 26, TextMain), -1, 40);
                    var row = HRow(col.transform, 16);
                    foreach (var rel in r.RelicChoices)
                    {
                        var rr = rel;
                        Size(Btn(row.transform, "<b>" + rel.Name + "</b>\n<size=18>" + rel.Text + "</size>", new Color(0.5f, 0.2f, 0.25f), Do(() => run.ChooseBossRelic(rw, rr)), 24), 420, 130);
                    }
                    continue;
                }
                string label = r.Claimed ? r.Label + "  (taken)" : r.Label;
                if (r.Kind == RewardKind.Relic && !r.Claimed) label += "\n<size=18>" + r.Relic.Text + "</size>";
                if (r.Kind == RewardKind.Potion && !r.Claimed) label += "\n<size=18>" + r.Potion.Text + "</size>";
                Size(Btn(col.transform, label, ButtonCol, Do(() => run.ClaimReward(rw)), 28, !r.Claimed), 760, 100);
            }
            Size(Btn(col.transform, "Continue", new Color(0.3f, 0.5f, 0.3f), Do(() => run.LeaveRewards()), 30), 360, 80);
        }

        // ========================== Biyaya (rest) ==========================

        void BuildRest(RectTransform body)
        {
            var col = VCol(body, 24, TextAnchor.MiddleCenter);
            Stretch((RectTransform)col.transform);
            Size(Label(col.transform, "<b>Biyaya</b>", 52, Gold), -1, 80);
            Size(Label(col.transform, "A place of blessing. Choose one.", 28, TextMain), -1, 50);
            var row = HRow(col.transform, 40);
            Size(Btn(row.transform, "<b>Pahinga</b>\n<size=22>Heal " + run.RestHealAmount + " HP</size>", new Color(0.25f, 0.5f, 0.35f), Do(() => run.RestHeal()), 34), 480, 200);
            bool canUp = run.Deck.Any(k => k.CanUpgrade);
            Size(Btn(row.transform, "<b>Pagpapala</b>\n<size=22>Upgrade 1 card</size>", new Color(0.4f, 0.35f, 0.15f), Do(() => run.RestUpgrade()), 34, canUp), 480, 200);
        }

        // ========================== Merchant ==========================

        void BuildMerchant(RectTransform body)
        {
            var col = VCol(body, 14, TextAnchor.UpperCenter, 10);
            Stretch((RectTransform)col.transform, 0, 0, 0, 30);
            Size(Label(col.transform, "<b>Kaloob ng Ermitanyo</b>   <size=24>The old hermit trades his gifts for Barya.</size>", 40, Gold), -1, 60);

            var cardRow = HRow(col.transform, 18);
            foreach (var it in run.Shop.Where(s => s.Kind == ShopKind.Card))
            {
                var item = it;
                var cc = VCol(cardRow.transform, 4);
                if (it.Sold) { Size(Label(cc.transform, "Sold", 26, TextDim), 190, 320); continue; }
                CardView(cc.transform, it.Card, 190, 280, it.Card.BaseCost, run.Barya >= it.Price, false, Do(() => run.Buy(item)));
                Size(Label(cc.transform, it.Price + " Barya", 22, run.Barya >= it.Price ? Gold : Danger), 190, 30);
            }

            var row2 = HRow(col.transform, 14);
            foreach (var it in run.Shop.Where(s => s.Kind != ShopKind.Card))
            {
                var item = it;
                string text = it.Kind == ShopKind.Relic ? it.Relic.Text : it.Potion.Text;
                string label = it.Sold ? it.Name + "\nSold" : "<b>" + it.Name + "</b> — " + it.Price + "\n<size=16>" + text + "</size>";
                Size(Btn(row2.transform, label, it.Kind == ShopKind.Relic ? new Color(0.35f, 0.3f, 0.15f) : new Color(0.25f, 0.4f, 0.3f), Do(() => run.Buy(item)), 20, !it.Sold && run.Barya >= it.Price), 280, 130);
            }

            var row3 = HRow(col.transform, 30);
            Size(Btn(row3.transform, run.ShopRemovalUsed ? "Card removal (used)" : "Remove a card — " + run.RemovalPrice + " Barya", new Color(0.45f, 0.2f, 0.2f),
                Do(() => run.BuyRemoval()), 24, !run.ShopRemovalUsed && run.Barya >= run.RemovalPrice), 440, 80);
            Size(Btn(row3.transform, "Leave", ButtonCol, Do(() => run.ReturnToMap()), 28), 260, 80);
        }

        // ========================== Treasure ==========================

        void BuildTreasure(RectTransform body)
        {
            var col = VCol(body, 24, TextAnchor.MiddleCenter);
            Stretch((RectTransform)col.transform);
            Size(Label(col.transform, "<b>Bonus Zone</b>", 52, Gold), -1, 80);
            if (!run.TreasureOpened)
            {
                Size(Label(col.transform, "A chest waits in the clearing.", 28, TextMain), -1, 50);
                Size(Btn(col.transform, "Open the chest", new Color(0.6f, 0.48f, 0.15f), Do(() => run.OpenChest()), 32), 420, 110);
            }
            else
            {
                string got = run.TreasureRelic != null ? "Inside: <b>" + run.TreasureRelic.Name + "</b>\n" + run.TreasureRelic.Text : "The chest held 50 Barya.";
                Size(Label(col.transform, got, 28, TextMain), 900, 110);
                Size(Btn(col.transform, "Continue", new Color(0.3f, 0.5f, 0.3f), Do(() => run.ReturnToMap()), 30), 360, 80);
            }
        }

        // ========================== Sanctuary ==========================

        void BuildSanctuary(RectTransform body)
        {
            var owner = CharacterDB.Get(run.Current.SanctuaryOwner);
            bool home = run.CurrentIsHomeSanctuary;
            var col = VCol(body, 22, TextAnchor.MiddleCenter);
            Stretch((RectTransform)col.transform);
            Size(Label(col.transform, "<b>" + owner.SanctuaryName + "</b>", 52, Gold), -1, 80);
            Size(Label(col.transform, (home ? "Your Home Sanctuary" : "A Rival Sanctuary of the " + owner.Name), 30, home ? Good : Danger), -1, 50);
            if (home)
            {
                Size(Label(col.transform, "<b>" + owner.BuffName + "</b> (rest of the Act): " + owner.BuffText + "\nOnly one Sanctuary buff can be active at a time.", 26, TextMain), 1100, 110);
                Size(Btn(col.transform, "Receive the blessing", new Color(0.25f, 0.5f, 0.35f), Do(() => run.SanctuaryAccept()), 30), 460, 100);
            }
            else
            {
                Size(Label(col.transform, "An offering rests on the altar. Taking it gives a random relic, but brings\n<b>" + owner.DebuffName + "</b> for your next 3 combats: " + owner.DebuffText + "\n<size=20><i>(Proposed rule from GDD ch. 8)</i></size>", 26, TextMain), 1200, 160);
                Size(Btn(col.transform, "Take the offering", new Color(0.5f, 0.22f, 0.22f), Do(() => run.SanctuaryAccept()), 30), 460, 100);
            }
            Size(Btn(col.transform, "Leave", ButtonCol, Do(() => run.ReturnToMap()), 28), 300, 80);
        }

        // ========================== Events ==========================

        void BuildEvent(RectTransform body)
        {
            var ev = run.Event;
            var col = VCol(body, 22, TextAnchor.MiddleCenter);
            Stretch((RectTransform)col.transform);
            Size(Label(col.transform, "<b>" + ev.Title + "</b>", 52, Gold), -1, 80);
            Size(Label(col.transform, ev.Text, 30, TextMain), 1200, 70);
            if (!ev.Resolved)
            {
                foreach (var o in ev.Options)
                {
                    var opt = o;
                    Size(Btn(col.transform, o.Label, ButtonCol, Do(() => run.ChooseEventOption(opt)), 26, o.Enabled), 900, 90);
                }
            }
            else
            {
                Size(Label(col.transform, ev.Result, 28, Gold), 1200, 60);
                Size(Btn(col.transform, "Continue", new Color(0.3f, 0.5f, 0.3f), Do(() => run.ReturnToMap()), 30), 360, 80);
            }
        }

        // ========================== End ==========================

        void BuildEnd(RectTransform body, bool won)
        {
            var col = VCol(body, 22, TextAnchor.MiddleCenter);
            Stretch((RectTransform)col.transform);
            Size(Label(col.transform, won ? "<b>The Gate Opens</b>" : "<b>Nilamon ng Dilim</b>", 64, won ? Gold : Danger), -1, 90);
            Size(Label(col.transform, won
                ? "You defeated the Hari ng Manindot and returned to the mortal world."
                : "Your HP reached 0. Manindot keeps another soul.", 30, TextMain), -1, 60);
            Size(Label(col.transform,
                "Floors climbed: " + run.FloorsCleared + "   Elites: " + run.ElitesDefeated + "   Bosses: " + run.BossesDefeated +
                "\nDeck size: " + run.Deck.Count + "   Relics: " + run.Relics.Count + "   Darkness: " + run.Darkness +
                "\n<color=#f2c75a>Kaluluwa earned: " + run.Kaluluwa + "</color> <size=18>(meta progression is a suggestion in the GDD)</size>", 26, TextMain), 1200, 140);
            if (run.Combat != null && !won)
            {
                var lines = run.Combat.LogLines.Skip(Math.Max(0, run.Combat.LogLines.Count - 6));
                Size(Label(col.transform, string.Join("\n", lines.ToArray()), 20, TextDim), 1000, 150);
            }
            var endRow = HRow(col.transform, 24);
            Size(Btn(endRow.transform, "New Run", new Color(0.3f, 0.5f, 0.3f), Do(() => { run = null; page = Page.CharacterSelect; selectedCard = null; selectedPotion = -1; pileView = null; }), 32), 360, 90);
            Size(Btn(endRow.transform, "Main Menu", ButtonCol, Do(() => { run = null; page = Page.MainMenu; selectedCard = null; selectedPotion = -1; pileView = null; }), 32), 360, 90);
        }
    }
}
