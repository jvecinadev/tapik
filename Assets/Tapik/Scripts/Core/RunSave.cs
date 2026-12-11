// Saving and resuming a run. Pure C#: the UI stores the text (a file in persistentDataPath); Core only makes it.
//
// A run is checkpointed at safe points, roguelike style:
//   - on the map, between nodes (resume: back on the map, same state);
//   - just before entering a node (resume: the node is entered again from its start, and because the random
//     state is restored too, it is the very same fight, shop or event: quitting never rerolls anything);
//   - before the final fight, and on the Itim na Kanin (boon) choice at the start.
// Mid-node progress (a half-finished fight, a shop visit) is therefore replayed from the node's start.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Tapik.Core
{
    public partial class Run
    {
        const int SaveVersion = 1;

        /// <summary>The latest checkpoint as text, or null when there is nothing to save (run over). The UI writes it to
        /// disk whenever it changes.</summary>
        public string Checkpoint { get; private set; }

        /// <summary>A one-line summary of the checkpoint for the Continue button.</summary>
        public static string Describe(string save)
        {
            var d = Parse(save);
            if (d == null) return null;
            string ch; d.TryGetValue("char", out ch);
            var c = ch != null ? CharacterDB.Get(ch) : null;
            string act, hp, max, fl;
            d.TryGetValue("act", out act); d.TryGetValue("hp", out hp); d.TryGetValue("maxhp", out max); d.TryGetValue("floors", out fl);
            return (c != null ? c.Name : "?") + "|" + act + "|" + hp + "/" + max + "|" + fl;
        }

        void MakeCheckpoint(string resume)
        {
            if (Screen == Screen.GameOver || Screen == Screen.Victory) { Checkpoint = null; return; }
            Checkpoint = Serialize(resume);
        }

        static string Esc(string s) { return s ?? ""; }
        static string F(float f) { return f.ToString("R", CultureInfo.InvariantCulture); }

        string Serialize(string resume)
        {
            var sb = new StringBuilder();
            Action<string, string> w = (k, v) => sb.Append(k).Append('=').Append(v).Append('\n');
            w("v", SaveVersion.ToString());
            w("resume", Esc(resume));
            w("seed", Seed.ToString());
            w("rng", R.State.ToString(CultureInfo.InvariantCulture));
            w("dark", Darkness.ToString());
            w("char", Character.Id);
            w("hp", Player.Hp.ToString()); w("maxhp", Player.MaxHp.ToString());
            w("barya", Barya.ToString()); w("removals", Removals.ToString());
            w("deck", string.Join(",", Deck.Select(c => c.Def.Id + (c.Upgraded ? "+" : "")).ToArray()));
            w("relics", string.Join(",", Relics.Select(r => r.Id).ToArray()));
            w("potions", string.Join(",", Potions.Select(p => p == null ? "" : p.Id).ToArray()));
            w("act", Act.ToString()); w("floors", FloorsCleared.ToString());
            w("elites", ElitesDefeated.ToString()); w("bosses", BossesDefeated.ToString());
            w("flawless", FlawlessFights.ToString()); w("earned", BaryaEarned.ToString());
            w("buff", Esc(Buff)); w("debuff", Esc(Debuff)); w("debuffn", DebuffCombats.ToString());
            w("seen", string.Join(",", seenEvents.Select(i => i.ToString()).ToArray()));
            w("boons", Boons != null ? string.Join(",", Boons.Select(b => b.Id).ToArray()) : "");
            if (Map != null)
            {
                // Each node: floor,index,x,type,owner,visited,next indices (in the next row) separated by ';'.
                foreach (var row in Map.Rows)
                    foreach (var n in row)
                        w("node", string.Format("{0},{1},{2},{3},{4},{5},{6}", n.Floor, n.Index, F(n.X), (int)n.Type, Esc(n.SanctuaryOwner),
                            n.Visited ? 1 : 0, string.Join(";", n.Next.Where(x => x != Map.Boss).Select(x => x.Index.ToString()).ToArray())));
                w("cur", Current == null ? "" : Current.Floor + ":" + Current.Index);
            }
            return sb.ToString();
        }

        static Dictionary<string, string> Parse(string save)
        {
            if (string.IsNullOrEmpty(save)) return null;
            var d = new Dictionary<string, string>();
            foreach (var line in save.Split('\n'))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq), v = line.Substring(eq + 1);
                if (k == "node") continue;   // read separately, there are many
                d[k] = v;
            }
            string ver;
            if (!d.TryGetValue("v", out ver) || ver != SaveVersion.ToString()) return null;
            return d;
        }

        static int I(Dictionary<string, string> d, string k) { string v; int r; return d.TryGetValue(k, out v) && int.TryParse(v, out r) ? r : 0; }
        static string S(Dictionary<string, string> d, string k) { string v; return d.TryGetValue(k, out v) && v.Length > 0 ? v : null; }
        static string[] L(Dictionary<string, string> d, string k) { string v; return d.TryGetValue(k, out v) && v.Length > 0 ? v.Split(',') : new string[0]; }

        /// <summary>Rebuilds a run from a checkpoint and resumes it (re-entering the node it was saved at, if any).
        /// Returns null if the text is missing, from another version, or refers to content that no longer exists.</summary>
        public static Run Load(string save)
        {
            try
            {
                var d = Parse(save);
                if (d == null) return null;
                var run = new Run();
                run.Seed = I(d, "seed");
                run.R = new Rng(run.Seed);
                run.R.State = ulong.Parse(d["rng"], CultureInfo.InvariantCulture);
                run.Darkness = I(d, "dark");
                run.Character = CharacterDB.Get(d["char"]);
                if (run.Character == null) return null;
                run.Player.Name = run.Character.Name;
                run.Player.MaxHp = I(d, "maxhp"); run.Player.Hp = I(d, "hp");
                run.Barya = I(d, "barya"); run.Removals = I(d, "removals");
                foreach (var c in L(d, "deck"))
                {
                    bool up = c.EndsWith("+");
                    run.Deck.Add(new CardInstance(CardDB.Get(up ? c.Substring(0, c.Length - 1) : c), up));
                }
                foreach (var r in L(d, "relics")) run.Relics.Add(RelicDB.Get(r));
                string pots; d.TryGetValue("potions", out pots);
                var ps = (pots ?? "").Split(',');
                for (int i = 0; i < run.Potions.Length && i < ps.Length; i++)
                    run.Potions[i] = ps[i].Length == 0 ? null : PotionDB.All.First(p => p.Id == ps[i]);
                run.Act = I(d, "act"); run.FloorsCleared = I(d, "floors");
                run.ElitesDefeated = I(d, "elites"); run.BossesDefeated = I(d, "bosses");
                run.FlawlessFights = I(d, "flawless"); run.BaryaEarned = I(d, "earned");
                run.Buff = S(d, "buff"); run.Debuff = S(d, "debuff"); run.DebuffCombats = I(d, "debuffn");
                foreach (var e in L(d, "seen")) run.seenEvents.Add(int.Parse(e));
                var boons = L(d, "boons");
                if (boons.Length > 0) run.Boons = boons.Select(id => BoonDB.All.First(b => b.Id == id)).ToList();

                // Map.
                var nodeLines = save.Split('\n').Where(l => l.StartsWith("node=")).Select(l => l.Substring(5)).ToList();
                if (nodeLines.Count > 0)
                {
                    var map = new MapData();
                    var links = new List<KeyValuePair<MapNode, string>>();
                    foreach (var nl in nodeLines)
                    {
                        var p = nl.Split(',');
                        var n = new MapNode
                        {
                            Floor = int.Parse(p[0]), Index = int.Parse(p[1]), X = float.Parse(p[2], CultureInfo.InvariantCulture),
                            Type = (NodeType)int.Parse(p[3]), SanctuaryOwner = p[4].Length > 0 ? p[4] : null, Visited = p[5] == "1"
                        };
                        while (map.Rows.Count < n.Floor) map.Rows.Add(new List<MapNode>());
                        map.Rows[n.Floor - 1].Add(n);
                        links.Add(new KeyValuePair<MapNode, string>(n, p[6]));
                    }
                    map.Boss = new MapNode { Floor = MapData.Floors + 1, Index = 0, X = 0.5f, Type = NodeType.Boss };
                    foreach (var kv in links)
                    {
                        var n = kv.Key;
                        if (n.Floor == MapData.Floors) { n.Next.Add(map.Boss); continue; }
                        if (kv.Value.Length == 0) continue;
                        var nextRow = map.Rows[n.Floor];
                        foreach (var ix in kv.Value.Split(';')) n.Next.Add(nextRow.First(x => x.Index == int.Parse(ix)));
                    }
                    run.Map = map;
                    string cur = S(d, "cur");
                    if (cur != null)
                    {
                        var cp = cur.Split(':');
                        int cf = int.Parse(cp[0]), ci = int.Parse(cp[1]);
                        run.Current = cf > MapData.Floors ? map.Boss : map.Rows[cf - 1].First(x => x.Index == ci);
                    }
                }

                // Resume.
                string resume = S(d, "resume");
                run.Screen = Screen.Map;
                if (resume == "boon") { run.Screen = Screen.Boon; run.Checkpoint = save; }
                else if (resume == "final")
                {
                    run.Checkpoint = save;
                    run.Notice = "You reach the Tarangkahan ng Pag-asa.";
                    run.StartCombat(new List<EnemyDef> { EnemyDB.Get("hari_ng_manindot") }, CombatKind.Final);
                }
                else if (resume != null && resume.StartsWith("node:"))
                {
                    var np = resume.Split(':');
                    int f = int.Parse(np[1]), ix = int.Parse(np[2]);
                    var node = f > MapData.Floors ? run.Map.Boss : run.Map.Rows[f - 1].First(x => x.Index == ix);
                    run.EnterNode(node);
                    if (run.Current != node) return null;   // the save did not match its map
                }
                else run.Checkpoint = save;
                return run;
            }
            catch (Exception) { return null; }
        }
    }
}
