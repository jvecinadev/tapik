// The Act map. Left: the map itself in a framed panel. Every node shows its state at a glance:
// where you are (your portrait), where you can go now (large, gold, pulsing, labelled), what is still
// reachable from there (clear), and what is already out of reach (faded), with the walked path in gold.
// Right: the journey panel, with the Act and floor progress, the next steps as big clickable rows, the boss
// waiting at the top, active blessings and curses, and a compact legend.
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
        static string NodeName(NodeType t)
        {
            switch (t)
            {
                case NodeType.Combat: return "Laban";
                case NodeType.Elite: return "Panganib";
                case NodeType.Event: return "Hiwaga";
                case NodeType.Rest: return "Biyaya";
                case NodeType.Merchant: return "Ermitanyo";
                case NodeType.Treasure: return "Kayamanan";
                case NodeType.Sanctuary: return "Dambana";
                case NodeType.Boss: return "Boss";
            }
            return "?";
        }

        static string NodeLine(NodeType t)
        {
            switch (t)
            {
                case NodeType.Combat: return "A fight. Win cards and Barya.";
                case NodeType.Elite: return "A hard fight. Wins give a relic.";
                case NodeType.Event: return "Something strange waits here.";
                case NodeType.Rest: return "Heal, or upgrade a card.";
                case NodeType.Merchant: return "Buy cards, relics and potions.";
                case NodeType.Treasure: return "A chest.";
                case NodeType.Sanctuary: return "A blessing, or a cursed gift.";
                case NodeType.Boss: return "The guardian of this Act.";
            }
            return "";
        }

        /// <summary>A node medallion: dark disc, type-coloured ring and icon.</summary>
        static void NodeMedal(Transform parent, NodeType t, float size, float alpha, Color ring)
        {
            Color col = NodeColor(t);
            var disc = Box(parent, new Color(col.r * 0.16f, col.g * 0.14f, col.b * 0.16f, 0.96f * Mathf.Max(alpha, 0.5f)), "Disc"); disc.sprite = Tex.Disc; disc.raycastTarget = false;
            Stretch(disc.rectTransform);
            var inner = Box(parent, new Color(col.r, col.g, col.b, 0.16f * alpha), "Inner"); inner.sprite = Tex.Glow; inner.raycastTarget = false;
            Stretch(inner.rectTransform, size * 0.1f, size * 0.1f, size * 0.1f, size * 0.1f);
            Icon(parent, Icons.Ring, new Color(ring.r, ring.g, ring.b, ring.a * alpha), size);
            var ns = NodeIcon(t);
            Color ic = new Color(col.r, col.g, col.b, alpha);
            if (ns != null) Icon(parent, ns, ic, size * 0.54f);
            else { var q = Label(parent, "<b>?</b>", (int)(size * 0.55f), ic); Stretch(q.rectTransform); }
        }

        void BuildMap(RectTransform body)
        {
            var available = run.Choice == null ? run.AvailableNodes() : new List<MapNode>();
            var all = run.Map.Rows.SelectMany(r => r).ToList();
            var boss = run.Map.Boss;

            // Everything still reachable from the choices you have now.
            var reach = new HashSet<MapNode>();
            var stack = new Stack<MapNode>(available);
            while (stack.Count > 0) { var n = stack.Pop(); if (reach.Add(n)) foreach (var m in n.Next) stack.Push(m); }

            BuildJourneyPanel(body, available);

            // ---- Map panel ----
            var panel = RBox(body, new Color(0.045f, 0.03f, 0.06f, 0.78f), "MapPanel", 1.2f);
            Anchor(panel.rectTransform, 0.0f, 0, 0.7f, 1);
            Frame(panel.transform, GoldDim, 1.5f);
            RectTransform content;
            var sr = Scroll(panel.transform, out content);
            Stretch((RectTransform)sr.transform, 6, 6, 6, 6);
            sr.scrollSensitivity = 40;

            const float W = 1180, rowH = 118, node = 64;
            float H = 16 * rowH + 260;
            content.anchorMin = content.anchorMax = new Vector2(0.5f, 1);
            content.sizeDelta = new Vector2(W, H);
            Func<MapNode, Vector2> pos = n => n.Type == NodeType.Boss ? new Vector2(W / 2, 90 + 15 * rowH + 90) : new Vector2(110 + n.X * (W - 220), 90 + (n.Floor - 1) * rowH);

            // Floor bands and numbers.
            int curFloor = run.Current == null ? 0 : run.Current.Floor;
            for (int f = 1; f <= 15; f++)
            {
                bool next = f == curFloor + 1;
                var band = Box(content, next ? new Color(1f, 0.85f, 0.45f, 0.06f) : new Color(1, 1, 1, f % 2 == 0 ? 0.018f : 0), "Band"); band.raycastTarget = false;
                PlaceAt(band.rectTransform, new Vector2(W / 2, 90 + (f - 1) * rowH), W, rowH);
                var fl = Label(content, f.ToString(), 20, next ? new Color(1f, 0.85f, 0.45f, 0.8f) : new Color(1, 1, 1, f <= curFloor ? 0.12f : 0.25f));
                PlaceAt(fl.rectTransform, new Vector2(34, 90 + (f - 1) * rowH), 50, 30);
            }

            // Paths: walked (gold), open now (bright), still possible (clear), out of reach (faint).
            foreach (var n in all)
                foreach (var m in n.Next)
                {
                    bool walked = n.Visited && m.Visited;
                    bool open = run.Current == n && available.Contains(m);
                    bool possible = reach.Contains(n) && reach.Contains(m);
                    Color c = walked ? Gold : open ? new Color(1f, 0.88f, 0.55f, 0.95f) : possible ? new Color(0.85f, 0.8f, 0.9f, 0.42f) : new Color(1, 1, 1, 0.07f);
                    float sz = walked ? 10 : open ? 11 : possible ? 7 : 5;
                    var dots = Dots2(content, pos(n), pos(m), node * 0.62f, m.Type == NodeType.Boss ? 110 : node * 0.62f, c, sz);
                    if (open) for (int i = 0; i < dots.Count; i++) AddPulse(dots[i], 0.25f, 0.5f, 5f);
                }

            // Nodes.
            foreach (var n in all) MapNodeView(content, n, pos(n), node, available.Contains(n), reach.Contains(n));

            // Boss at the top: the creature itself, waiting.
            BuildBossNode(content, boss, pos(boss), available.Contains(boss), reach.Contains(boss) || available.Count == 0 && run.Current != null && run.Current.Floor >= 15);

            // Start label under the first floor.
            if (run.Current == null)
            {
                var st = Label(content, "<b>SIMULA</b>  <size=18><color=#c9b48a>pick where to begin</color></size>", 24, Gold);
                PlaceAt(st.rectTransform, new Vector2(W / 2, 26), 600, 36);
            }

            Canvas.ForceUpdateCanvases();
            float focusY = run.Current == null ? 0 : (run.Current.Floor - 1) * rowH + 90;
            float viewH = ((RectTransform)sr.viewport).rect.height;
            // Content is laid out bottom-up from y = 0 at the bottom; normalized 0 = bottom.
            sr.verticalNormalizedPosition = H <= viewH ? 0 : Mathf.Clamp01((focusY - viewH * 0.3f) / (H - viewH));
        }

        List<Image> Dots2(Transform parent, Vector2 a, Vector2 b, float padA, float padB, Color c, float size)
        {
            var list = new List<Image>();
            Vector2 d = b - a; float len = d.magnitude;
            if (len < padA + padB + 1) return list;
            Vector2 dir = d / len;
            for (float s = padA; s <= len - padB; s += 17)
            {
                var dot = Box(parent, c, "Dot"); dot.sprite = Icons.Dot; dot.raycastTarget = false;
                PlaceAt(dot.rectTransform, a + dir * s, size, size);
                list.Add(dot);
            }
            return list;
        }

        void MapNodeView(RectTransform content, MapNode n, Vector2 p, float baseSize, bool can, bool reachable)
        {
            var nd = n;
            bool isCurrent = run.Current == n;
            Color col = NodeColor(n.Type);

            if (isCurrent)
            {
                float s = baseSize * 1.25f;
                var g = Box(content, new Color(1f, 0.8f, 0.4f, 0.35f), "Glow"); g.sprite = Tex.Glow; g.raycastTarget = false;
                PlaceAt(g.rectTransform, p, s * 2.2f, s * 2.2f);
                var holder = MakeRect("You", content); PlaceAt(holder, p, s, s);
                Portrait(holder, run.Character, s);
                var hit = Box(holder, new Color(0, 0, 0, 0), "Hit"); Stretch(hit.rectTransform);
                Tip(hit, "<b>Narito ka</b>  ·  you are here\n" + NodeTip(n));
                var you = Label(content, "<b>NARITO KA</b>", 16, Gold);
                PlaceAt(you.rectTransform, p + new Vector2(0, -s * 0.5f - 16), 200, 24);
                Glowing(you, new Color(0, 0, 0, 0.9f));
                return;
            }

            if (can)
            {
                float s = baseSize * 1.35f;
                var g = Box(content, new Color(col.r, col.g, col.b, 0.45f), "Glow"); g.sprite = Tex.Glow; g.raycastTarget = false;
                PlaceAt(g.rectTransform, p, s * 2.4f, s * 2.4f);
                AddPulse(g, 0.2f, 0.45f, 3.2f);
                var b = Btn(content, null, new Color(0, 0, 0, 0), Do(() => run.EnterNode(nd)));
                PlaceAt((RectTransform)b.transform, p, s, s);
                ((Image)b.targetGraphic).sprite = Tex.Disc; ((Image)b.targetGraphic).type = Image.Type.Simple;
                NodeMedal(b.transform, n.Type, s, 1, Gold);
                var ring2 = Icon(b.transform, Icons.Ring, new Color(1f, 0.9f, 0.6f, 0.9f), s * 1.18f);
                AddPulse(ring2, 0.08f, 0.6f, 3.2f);
                b.gameObject.AddComponent<CardHover>().Scale = 1.15f;
                var lbl = Label(content, "<b>" + NodeName(n.Type) + "</b>", 20, Color.Lerp(col, Color.white, 0.35f));
                PlaceAt(lbl.rectTransform, p + new Vector2(0, -s * 0.5f - 16), 220, 26);
                Glowing(lbl, new Color(0, 0, 0, 0.9f));
                Tip(b, NodeTip(n) + "\n<color=#f2c75a>Click to travel here.</color>");
                return;
            }

            // Not choosable now: visited, still reachable later, or out of reach.
            float size = n.Visited ? baseSize * 0.72f : reachable ? baseSize : baseSize * 0.78f;
            float alpha = n.Visited ? 0.45f : reachable ? 0.85f : 0.22f;
            var h = MakeRect("Node", content); PlaceAt(h, p, size, size);
            NodeMedal(h, n.Type, size, alpha, n.Visited ? Gold : Color.Lerp(col, Color.white, 0.2f));
            var tipBox = Box(h, new Color(0, 0, 0, 0), "Hit"); Stretch(tipBox.rectTransform);
            Tip(tipBox, NodeTip(n) + (n.Visited ? "\n<color=#8f8a86>Already visited.</color>" : reachable ? "\n<color=#8f8a86>Reachable from your next step.</color>" : "\n<color=#8f8a86>Out of reach from here.</color>"));
        }

        void BuildBossNode(RectTransform content, MapNode n, Vector2 p, bool can, bool reachable)
        {
            var def = EnemyDB.Get(EnemyDB.Bosses[run.Act]);
            var look = Icons.Creature(def.Id);
            float s = 190;
            var aura = Box(content, new Color(look.Glow.r, look.Glow.g, look.Glow.b, can ? 0.5f : 0.3f), "Aura"); aura.sprite = Tex.Glow; aura.raycastTarget = false;
            PlaceAt(aura.rectTransform, p, s * 2.2f, s * 1.9f);
            AddPulse(aura, 0.08f, 0.4f, 1.4f);

            var b = Btn(content, null, new Color(0, 0, 0, 0), can ? Do(() => run.EnterNode(n)) : null);
            PlaceAt((RectTransform)b.transform, p, s, s);
            var holder = (RectTransform)b.transform;
            var art = Art(def.Id);
            if (art != null) { var a = Icon(holder, art, Color.white, s); }
            else
            {
                var rim = Icon(holder, look.Silhouette, new Color(look.Glow.r, look.Glow.g, look.Glow.b, 0.9f), s * 1.04f);
                var body = Icon(holder, look.Silhouette, look.Body, s);
                foreach (var e in look.Eyes)
                {
                    var eg = Box(holder, new Color(look.Eye.r, look.Eye.g, look.Eye.b, 0.8f), "Eye"); eg.sprite = Tex.Glow; eg.raycastTarget = false;
                    var ert = eg.rectTransform; ert.anchorMin = ert.anchorMax = new Vector2((e.x + 1) / 2, (e.y + 1) / 2); ert.sizeDelta = new Vector2(e.z * s * 5, e.z * s * 5);
                    AddPulse(eg, 0.15f, 0.4f, 2.4f);
                }
            }
            if (can) b.gameObject.AddComponent<CardHover>().Scale = 1.08f;

            var plate = RBox(content, new Color(0.2f, 0.04f, 0.06f, 0.92f), "Plate", 2f); plate.raycastTarget = false;
            PlaceAt(plate.rectTransform, p + new Vector2(0, -s * 0.5f - 22), 360, 44);
            Frame(plate.transform, new Color(1f, 0.4f, 0.35f, 0.7f), 1.5f);
            var nm = Label(plate.transform, "<size=15><color=#e0a040>BOSS</color></size>  <b>" + def.Name + "</b>", 24, TextMain);
            Stretch(nm.rectTransform);
            Tip(b, NodeTip(n) + (can ? "\n<color=#f2c75a>Click to face the boss.</color>" : "\n<color=#8f8a86>Waits at the end of the Act.</color>"));
        }

        void BuildJourneyPanel(RectTransform body, List<MapNode> available)
        {
            var side = RBox(body, new Color(0.045f, 0.03f, 0.06f, 0.88f), "Journey", 1.2f);
            Anchor(side.rectTransform, 0.715f, 0, 1, 1);
            Frame(side.transform, GoldDim, 1.5f);
            var col = VCol(side.transform, 12, TextAnchor.UpperCenter, 22);
            Stretch((RectTransform)col.transform);
            float w = 470;

            // Act and progress.
            Size(Title(col.transform, ActName(run.Act), 34), w, 50);
            int floor = run.Current == null ? 0 : run.Current.Floor;
            var prog = HRow(col.transform, 4, TextAnchor.MiddleCenter);
            Size(prog, w, 22);
            for (int f = 1; f <= 16; f++)
            {
                bool done = f <= floor, bossPip = f == 16;
                var pip = RBox(prog.transform, bossPip ? new Color(0.75f, 0.15f, 0.18f, done ? 1 : 0.55f) : done ? Gold : new Color(1, 1, 1, f == floor + 1 ? 0.35f : 0.1f), "Pip", 6f);
                Size(pip, bossPip ? 34 : 22, bossPip ? 20 : 12);
            }
            Size(Label(col.transform, floor == 0 ? "Simula ng paglalakbay" : "Palapag " + floor + " / 15", 19, TextDim), w, 26);

            Line(col.transform, w);

            // Next steps.
            Size(Label(col.transform, "<b>SUSUNOD NA HAKBANG</b>  <size=16><color=#8f8a86>where to next</color></size>", 22, Gold, TextAnchor.MiddleLeft), w, 30);
            if (run.Choice != null)
                Size(Label(col.transform, "Finish your choice first.", 20, TextDim), w, 40);
            foreach (var n in available.Take(5))
            {
                var nd = n;
                Color c = NodeColor(n.Type);
                var row = Btn(col.transform, null, new Color(0.12f, 0.08f, 0.15f, 0.95f), Do(() => run.EnterNode(nd)));
                Size(row, w, 72);
                Frame(row.transform, new Color(c.r, c.g, c.b, 0.55f), 1.5f);
                var med = MakeRect("Medal", row.transform);
                med.anchorMin = med.anchorMax = new Vector2(0, 0.5f); med.sizeDelta = new Vector2(54, 54); med.anchoredPosition = new Vector2(40, 0);
                NodeMedal(med, n.Type, 54, 1, Gold);
                var t = Label(row.transform, "<b>" + (n.Type == NodeType.Boss ? EnemyDB.Get(EnemyDB.Bosses[run.Act]).Name : NodeName(n.Type)) + "</b>\n<size=17><color=#bfb3a3>" + NodeLine(n.Type) + (n.Type == NodeType.Rest && n.Floor == 15 ? " The hermit's stall is here too." : "") + "</color></size>", 24, Color.Lerp(c, Color.white, 0.45f), TextAnchor.MiddleLeft);
                Stretch(t.rectTransform, 80, 4, 30, 4);
                var arrow = Label(row.transform, "›", 40, new Color(1, 1, 1, 0.35f));
                var art = arrow.rectTransform; art.anchorMin = art.anchorMax = new Vector2(1, 0.5f); art.sizeDelta = new Vector2(30, 60); art.anchoredPosition = new Vector2(-20, 2);
                Tip(row, NodeTip(n));
            }

            // Blessings and curses in effect.
            if (run.Buff != null || run.Debuff != null)
            {
                Line(col.transform, w);
                if (run.Buff != null)
                {
                    var bd = CharacterDB.Get(run.Buff);
                    Stat(col.transform, Icons.ArrowUp, Good, bd.BuffName, "<b>" + bd.BuffName + "</b> (Sanctuary blessing)\n" + bd.BuffText, w, 20);
                }
                if (run.Debuff != null)
                {
                    var db = CharacterDB.Get(run.Debuff);
                    Stat(col.transform, Icons.ArrowDown, Danger, db.DebuffName + "  ·  " + run.DebuffCombats + " combats", "<b>" + db.DebuffName + "</b> (" + run.DebuffCombats + " more combats)\n" + db.DebuffText, w, 20);
                }
            }

            // Legend: compact two-column grid.
            var spacer = MakeRect("Spacer", col.transform);
            spacer.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            Line(col.transform, w);
            var grid = MakeRect("Legend", col.transform); Size(grid, w, 4 * 38);
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(w / 2 - 6, 34); gl.spacing = new Vector2(12, 4);
            foreach (NodeType t in Enum.GetValues(typeof(NodeType)))
            {
                var cell = MakeRect("Item", grid);
                var m = MakeRect("M", cell); m.anchorMin = m.anchorMax = new Vector2(0, 0.5f); m.sizeDelta = new Vector2(30, 30); m.anchoredPosition = new Vector2(16, 0);
                NodeMedal(m, t, 30, 1, Color.Lerp(NodeColor(t), Color.white, 0.2f));
                var l = Label(cell, NodeName(t), 18, TextMain, TextAnchor.MiddleLeft); Stretch(l.rectTransform, 40, 0, 0, 0);
                var hit = cell.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);
                Tip(hit, "<b>" + NodeName(t) + "</b>  <color=#8f8a86>" + new MapNode { Type = t }.Label + "</color>\n" + NodeLine(t));
            }
        }

        static void Line(Transform parent, float w)
        {
            var l = Box(parent, new Color(GoldDim.r, GoldDim.g, GoldDim.b, 0.35f), "Line"); l.raycastTarget = false;
            Size(l, w, 2);
        }
    }
}

namespace Tapik.UI
{
    /// <summary>Keeps an HP bar in step with its combatant every frame: the fill drops at once, a pale trail drains
    /// after it, the bar turns blue while Kalasag is up, and the Kalasag badge shows or hides itself.</summary>
    public class LiveHp : UnityEngine.MonoBehaviour
    {
        public Tapik.Core.Combatant Who;
        public UnityEngine.UI.Image Fill, Trail;
        public UnityEngine.UI.Text Text, ShieldText;
        public UnityEngine.GameObject Shield;
        float shown, trail, hold;
        int lastHp = int.MinValue, lastBlock = int.MinValue;

        float Frac { get { return Who.MaxHp <= 0 ? 0 : UnityEngine.Mathf.Clamp01((float)Who.Hp / Who.MaxHp); } }

        public void Snap() { shown = trail = Frac; lastHp = int.MinValue; Apply(); }

        void Update() { if (Who != null) Apply(); }

        void Apply()
        {
            float target = Frac;
            float dt = UnityEngine.Time.unscaledDeltaTime;
            if (target < shown) { shown = target; hold = 0.35f; }          // damage: drop now, trail waits
            else shown = UnityEngine.Mathf.MoveTowards(shown, target, dt * 1.5f);  // healing fills up
            if (hold > 0) hold -= dt;
            else trail = UnityEngine.Mathf.MoveTowards(trail, shown, dt * 0.8f);
            if (trail < shown) trail = shown;

            var f = Fill.rectTransform; f.anchorMin = UnityEngine.Vector2.zero; f.anchorMax = new UnityEngine.Vector2(shown, 1); f.offsetMin = f.offsetMax = UnityEngine.Vector2.zero;
            var tr = Trail.rectTransform; tr.anchorMin = UnityEngine.Vector2.zero; tr.anchorMax = new UnityEngine.Vector2(trail, 1); tr.offsetMin = tr.offsetMax = UnityEngine.Vector2.zero;
            Fill.color = Who.Block > 0 ? new UnityEngine.Color(0.35f, 0.55f, 0.9f) : new UnityEngine.Color(0.82f, 0.18f, 0.2f);

            if (Who.Hp != lastHp) { Text.text = "<b>" + UnityEngine.Mathf.Max(0, Who.Hp) + "/" + Who.MaxHp + "</b>"; lastHp = Who.Hp; }
            if (Who.Block != lastBlock)
            {
                Shield.SetActive(Who.Block > 0);
                ShieldText.text = "<b>" + Who.Block + "</b>";
                lastBlock = Who.Block;
            }
        }
    }
}

namespace Tapik.UI
{
    /// <summary>Runs an action every frame, for small labels that must follow the game state between rebuilds.</summary>
    public class LiveTick : UnityEngine.MonoBehaviour
    {
        public System.Action Tick;
        void Update() { if (Tick != null) Tick(); }
    }
}
