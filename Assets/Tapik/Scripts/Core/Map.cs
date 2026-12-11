// Branching Act map (GDD chapter 6).
using System.Collections.Generic;
using System.Linq;

namespace Tapik.Core
{
    public enum NodeType { Combat, Elite, Event, Rest, Merchant, Treasure, Sanctuary, Boss }

    public class MapNode
    {
        public int Floor, Index;
        public float X;               // 0..1 horizontal position for drawing
        public NodeType Type;
        public string SanctuaryOwner; // character id for Sanctuary nodes
        public readonly List<MapNode> Next = new List<MapNode>();
        public bool Visited;

        public string Label
        {
            get
            {
                switch (Type)
                {
                    case NodeType.Combat: return "Movement Path";
                    case NodeType.Elite: return "Hazard Zone";
                    case NodeType.Event: return "Event Space";
                    case NodeType.Rest: return "Biyaya";
                    case NodeType.Merchant: return "Ermitanyo";
                    case NodeType.Treasure: return "Bonus Zone";
                    case NodeType.Sanctuary: return "Sanctuary";
                    case NodeType.Boss: return "Boss";
                }
                return Type.ToString();
            }
        }
    }

    public class MapData
    {
        public const int Floors = 15;
        public readonly List<List<MapNode>> Rows = new List<List<MapNode>>(); // Rows[0] = floor 1
        public MapNode Boss;

        public static MapData Generate(Rng rng, int act, string homeCharacter, int darkness)
        {
            var map = new MapData();
            for (int f = 1; f <= Floors; f++)
            {
                int count = rng.Range(3, 4);
                var row = new List<MapNode>();
                for (int i = 0; i < count; i++)
                {
                    float x = (i + 1f) / (count + 1f) + (float)(rng.Next() - 0.5) * 0.08f;
                    row.Add(new MapNode { Floor = f, Index = i, X = x, Type = RollType(rng, f, darkness, homeCharacter) });
                }
                map.Rows.Add(row);
            }

            // Fixed floors: 1 = combat, 8 = treasure, 15 = rest.
            foreach (var n in map.Rows[0]) { n.Type = NodeType.Combat; n.SanctuaryOwner = null; }
            foreach (var n in map.Rows[7]) { n.Type = NodeType.Treasure; n.SanctuaryOwner = null; }
            foreach (var n in map.Rows[14]) { n.Type = NodeType.Rest; n.SanctuaryOwner = null; }

            // Exactly one Home Sanctuary per Act (skippable).
            var floors = Enumerable.Range(2, 12).Where(f => f != 8).ToList(); // floors 2..13
            int hf = rng.Pick(floors);
            var home = rng.Pick(map.Rows[hf - 1]);
            home.Type = NodeType.Sanctuary; home.SanctuaryOwner = homeCharacter;

            // A merchant you can plan around: one on floor 6 (spend early Barya) and one on floor 12 (gear up for
            // the boss). Only one node per floor, so going there is still a choice of path.
            foreach (int mf in new[] { 6, 12 })
            {
                var row = map.Rows[mf - 1];
                if (row.Any(n => n.Type == NodeType.Merchant)) continue;
                var spot = rng.Pick(row.Where(n => n != home).ToList());
                spot.Type = NodeType.Merchant; spot.SanctuaryOwner = null;
            }

            // Non-crossing connections: a monotone "staircase" between each pair of rows.
            for (int f = 0; f < Floors - 1; f++)
            {
                var a = map.Rows[f]; var b = map.Rows[f + 1];
                int i = 0, j = 0;
                Link(a[0], b[0]);
                while (i < a.Count - 1 || j < b.Count - 1)
                {
                    int roll = rng.Int(3);
                    if (i == a.Count - 1) j++;
                    else if (j == b.Count - 1) i++;
                    else if (roll == 0) i++;
                    else if (roll == 1) j++;
                    else { i++; j++; }
                    Link(a[i], b[j]);
                }
            }

            map.Boss = new MapNode { Floor = Floors + 1, Index = 0, X = 0.5f, Type = NodeType.Boss };
            foreach (var n in map.Rows[Floors - 1]) Link(n, map.Boss);
            map.AssignRivals(rng, homeCharacter);
            return map;
        }

        static void Link(MapNode a, MapNode b) { if (!a.Next.Contains(b)) a.Next.Add(b); }

        static NodeType RollType(Rng rng, int floor, int darkness, string home)
        {
            // GDD 6.2 chances were combat 45, event 20, elite 11, rest 10, rival sanctuary 9, merchant 5. Merchants
            // were too rare for Barya to matter, so 5 points moved from combat to merchant (see README).
            double combat = 40, ev = 20, elite = 11, rest = 10, sanct = 9, shop = 10;
            if (darkness >= 1) { elite += 5; combat -= 5; }
            if (floor < 5) { combat += elite; elite = 0; }   // elites never before floor 5
            double total = combat + ev + elite + rest + sanct + shop;
            double r = rng.Next() * total;
            if ((r -= combat) < 0) return NodeType.Combat;
            if ((r -= ev) < 0) return NodeType.Event;
            if ((r -= elite) < 0) return NodeType.Elite;
            if ((r -= rest) < 0) return NodeType.Rest;
            if ((r -= sanct) < 0) return NodeType.Sanctuary;
            return NodeType.Merchant;
        }

        /// <summary>Assigns rival owners to rolled sanctuaries (anything that isn't the home one).</summary>
        public void AssignRivals(Rng rng, string home)
        {
            var rivals = CharacterDB.All.Where(c => c.Id != home).Select(c => c.Id).ToList();
            foreach (var row in Rows)
                foreach (var n in row)
                    if (n.Type == NodeType.Sanctuary && n.SanctuaryOwner == null) n.SanctuaryOwner = rng.Pick(rivals);
        }
    }
}
