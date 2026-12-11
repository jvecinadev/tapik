// Enemy roster by Act with move patterns (GDD chapter 11).
using System;
using System.Collections.Generic;

namespace Tapik.Core
{
    public enum EnemyKind { Normal, Elite, Boss, Final }
    public enum Intent { Attack, Defend, Buff, Debuff, Summon, Unknown }

    public class Move
    {
        public string Name;
        public int Damage;
        public int Hits = 1;
        public readonly List<Intent> Intents = new List<Intent>();
        public string Note = "";
        public Action<Combat, Enemy> Fx;

        public bool IsAttack { get { return Damage > 0; } }

        public Move With(Intent intent, string note, Action<Combat, Enemy> fx)
        {
            if (!Intents.Contains(intent)) Intents.Add(intent);
            Note = Note.Length == 0 ? note : Note + ", " + note;
            Fx += fx;
            return this;
        }
    }

    public class EnemyDef
    {
        public string Id, Name;
        public int Hp, Act;
        public EnemyKind Kind;
        /// <summary>Picks the next move. Called at combat start and after every action.</summary>
        public Func<Combat, Enemy, Move> Next;
    }

    public class Enemy : Combatant
    {
        public EnemyDef Def;
        public Move Intent;
        public int Turn;        // number of actions taken
        public int Stolen;      // Barya stolen by Duwende
        public bool Minion;     // summoned; dies with its boss
        public readonly Dictionary<string, int> Mem = new Dictionary<string, int>();
        public int M(string k) { int v; return Mem.TryGetValue(k, out v) ? v : 0; }
        public bool BelowHalf { get { return Hp * 2 <= MaxHp; } }
        public bool IsBoss { get { return Def.Kind == EnemyKind.Boss || Def.Kind == EnemyKind.Final; } }
    }

    public static class EnemyDB
    {
        public static readonly Dictionary<string, EnemyDef> All = new Dictionary<string, EnemyDef>();
        public static EnemyDef Get(string id) { return All[id]; }

        // ---- move builders ----
        static Move Atk(string name, int dmg, int hits = 1)
        {
            var m = new Move { Name = name, Damage = dmg, Hits = hits };
            m.Intents.Add(Intent.Attack);
            return m;
        }
        static Move Do(string name) { return new Move { Name = name }; }

        static Move Block(this Move m, int n) { return m.With(Intent.Defend, "Kalasag " + n, (c, e) => c.EnemyBlock(e, n)); }
        static Move Buff(this Move m, Status s, int n) { return m.With(Intent.Buff, s + " " + n, (c, e) => c.EnemyBuff(e, s, n)); }
        static Move Debuff(this Move m, Status s, int n) { return m.With(Intent.Debuff, s + " " + n, (c, e) => c.DebuffPlayer(e, s, n)); }
        static Move HealSelf(this Move m, int n) { return m.With(Intent.Buff, "heal " + n, (c, e) => c.HealEnemy(e, n)); }
        static Move ToDiscard(this Move m, string card, int n) { return m.With(Intent.Debuff, n + " " + CardDB.Get(card).Name + " to discard", (c, e) => c.AddTempCards(card, n, false)); }
        static Move ToDraw(this Move m, string card, int n) { return m.With(Intent.Debuff, n + " " + CardDB.Get(card).Name + " to draw pile", (c, e) => c.AddTempCards(card, n, true)); }

        static Func<Combat, Enemy, Move> Loop(params Move[] moves) { return (c, e) => moves[e.Turn % moves.Length]; }

        static void Add(string id, string name, int hp, EnemyKind kind, int act, Func<Combat, Enemy, Move> next)
        {
            All[id] = new EnemyDef { Id = id, Name = name, Hp = hp, Kind = kind, Act = act, Next = next };
        }

        public static readonly Dictionary<int, List<string>> Normals = new Dictionary<int, List<string>>
        {
            { 1, new List<string> { "duwende", "bungisngis", "santelmo" } },
            { 2, new List<string> { "siyokoy", "mangkukulam", "tiyanak" } },
            { 3, new List<string> { "maligno", "alipin", "multo" } },
        };
        public static readonly Dictionary<int, List<string>> Elites = new Dictionary<int, List<string>>
        {
            { 1, new List<string> { "aswang", "white_lady" } },
            { 2, new List<string> { "manananggal", "engkanto" } },
            { 3, new List<string> { "bakunawa", "wakwak" } },
        };
        public static readonly Dictionary<int, string> Bosses = new Dictionary<int, string>
        {
            { 1, "balete" }, { 2, "diwata" }, { 3, "hari_ng_biringan" }
        };

        /// <summary>Normal fight: 1 to 3 enemies from the Act's pool, sized by an HP budget.</summary>
        public static List<EnemyDef> NormalEncounter(int act, int floor, Rng rng)
        {
            int[] early = { 0, 30, 50, 60 }, late = { 0, 60, 85, 100 };
            int budget = floor <= 4 ? early[act] + rng.Range(0, 15) : late[act] + rng.Range(0, 25);
            var list = new List<EnemyDef>();
            int total = 0;
            while (list.Count < 3 && total < budget)
            {
                var d = Get(rng.Pick(Normals[act]));
                if (list.Count > 0 && total + d.Hp > budget + 15) break;
                list.Add(d); total += d.Hp;
            }
            return list;
        }

        static EnemyDB()
        {
            var N = EnemyKind.Normal; var El = EnemyKind.Elite; var Bo = EnemyKind.Boss;

            // ================= Act I: Kagubatan =================
            Add("duwende", "Duwende", 20, N, 1, Loop(
                Atk("Tuktok", 6),
                Atk("Nakaw", 4).With(Intent.Debuff, "steals 10 Barya", (c, e) => c.StealBarya(e, 10))));
            {
                var tawa = Do("Tawa").Buff(Status.Lakas, 2);
                var hampas = Atk("Hampas", 9);
                Add("bungisngis", "Bungisngis", 40, N, 1, (c, e) => e.Turn == 0 ? tawa : hampas);
            }
            Add("santelmo", "Santelmo", 28, N, 1, Loop(
                Atk("Liyab", 5).Debuff(Status.Sugat, 2),
                Do("Lutang").Block(6)));
            {
                var ambush = Atk("Ambush", 14);
                var kagat = Atk("Kagat", 10).HealSelf(4);
                var ungol = Do("Ungol").Debuff(Status.Mahina, 2).Buff(Status.Lakas, 2);
                Add("aswang", "Aswang", 76, El, 1, (c, e) => e.Turn == 0 ? ambush : ((e.Turn - 1) % 2 == 0 ? kagat : ungol));
            }
            Add("white_lady", "White Lady", 68, El, 1, Loop(
                Do("Bulong").Debuff(Status.Hina, 2),
                Atk("Multo", 9, 2),
                Do("Lamig").Debuff(Status.Marupok, 1).Block(12)));
            {
                var lumaki = Do("Lumaki").Buff(Status.Lakas, 3);
                var pulupot = Atk("Pulupot", 8, 3).ToDiscard("kapit", 2);
                var hampas = Atk("Hampas ng Sanga", 14);
                var ugat = Do("Ugat").Debuff(Status.Mahina, 2).Block(10);
                Add("balete", "Balete", 140, Bo, 1, (c, e) =>
                {
                    int i = e.Turn % 3;
                    if (i == 0) return e.BelowHalf ? pulupot : lumaki;
                    return i == 1 ? hampas : ugat;
                });
            }

            // ================= Act II: Latian =================
            Add("siyokoy", "Siyokoy", 45, N, 2, Loop(
                Atk("Hila", 8).Debuff(Status.Marupok, 1),
                Do("Agos").Block(8)));
            Add("mangkukulam", "Mangkukulam", 36, N, 2, Loop(
                Do("Barang").Debuff(Status.Sugat, 3),
                Atk("Lason", 9),
                Do("Kulam").ToDiscard("kapit", 1)));
            Add("tiyanak", "Tiyanak", 30, N, 2, Loop(
                Do("Iyak").Debuff(Status.Hina, 2).ToDraw("hilo", 1),
                Atk("Kagat", 10)));
            Add("manananggal", "Manananggal", 90, El, 2, Loop(
                Atk("Sisid", 16),
                Do("Lipad").Block(12).HealSelf(8),
                Atk("Anino", 7, 2).Debuff(Status.Mahina, 2)));
            Add("engkanto", "Engkanto", 96, El, 2, Loop(
                Do("Ngiti").Buff(Status.Lakas, 1).Debuff(Status.Mahina, 2),   // +1 Lakas at the start of each loop
                Do("Sumpa").Debuff(Status.Hina, 3).Debuff(Status.Marupok, 1),
                Atk("Tuwa", 18)));
            {
                var lamig = Do("Lamig").Debuff(Status.Marupok, 2).Block(14);
                var alon = Atk("Alon", 12);
                var hatak = Atk("Hatak", 6, 3);
                var tawag = Do("Tawag ng Alon").With(Intent.Summon, "summons 2 Siyokoy", (c, e) =>
                {
                    c.Summon(Get("siyokoy")); c.Summon(Get("siyokoy"));
                });
                var daluyong = Atk("Daluyong", 24);
                var loop = new[] { lamig, alon, hatak };
                Add("diwata", "Diwata", 170, Bo, 2, (c, e) =>
                {
                    if (e.BelowHalf && e.M("summoned") == 0) { e.Mem["summoned"] = 1; return tawag; }
                    if (e.M("summoned") == 1)
                    {
                        int p2 = e.M("p2") + 1; e.Mem["p2"] = p2;
                        if (p2 % 4 == 0) return daluyong;
                    }
                    int l = e.M("loop"); e.Mem["loop"] = l + 1;
                    return loop[l % 3];
                });
            }

            // ================= Act III: Biringan =================
            Add("maligno", "Maligno", 55, N, 3, Loop(
                Do("Tukso").Debuff(Status.Mahina, 2).ToDiscard("kapit", 1),
                Atk("Hampas", 14),
                Do("Lakas").Buff(Status.Lakas, 3)));
            Add("alipin", "Alipin ng Engkanto", 48, N, 3, Loop(
                Atk("Sunod", 11),
                Do("Bantay").Block(10).Buff(Status.Lakas, 2)));
            Add("multo", "Multo", 34, N, 3, Loop(
                Atk("Lumipas", 8, 2),
                Do("Lumutang").With(Intent.Buff, "takes 1 damage per hit", (c, e) => e.Add(Status.Lumutang, 1))));
            Add("bakunawa", "Bakunawa", 140, El, 3, Loop(
                Atk("Alon", 12),
                Do("Lunok").With(Intent.Debuff, "exhausts a random card", (c, e) => c.ExhaustRandomCard()),
                Atk("Alon", 12),
                Atk("Kagat ng Buwan", 24)));
            Add("wakwak", "Wakwak", 105, El, 3, Loop(
                Atk("Lipad", 10).Debuff(Status.Hina, 1),
                Do("Gabi").ToDraw("hilo", 2),
                Atk("Tuka", 7, 3)));
            {
                var utos = Do("Utos").With(Intent.Summon, "summons 2 Alipin", (c, e) => { c.Summon(Get("alipin")); c.Summon(Get("alipin")); });
                var karangalan = Atk("Karangalan", 20);
                var karangalan2 = Atk("Karangalan", 26);
                var hatol = Do("Hatol").Debuff(Status.Mahina, 3).Debuff(Status.Hina, 3);
                Add("hari_ng_biringan", "Hari ng Biringan", 220, Bo, 3, (c, e) =>
                {
                    if (e.BelowHalf && e.M("enraged") == 0)
                    {
                        e.Mem["enraged"] = 1; e.Add(Status.Lakas, 4);
                        c.Log("Hari ng Biringan is enraged and gains 4 Lakas!");
                    }
                    int i = e.Turn % 3;
                    if (i == 0) return utos;
                    if (i == 1) return e.M("enraged") == 1 ? karangalan2 : karangalan;
                    return hatol;
                });
            }

            // ================= Event: Tagapag Bantay (60 HP elite-style fight) =================
            Add("tagapag_bantay", "Tagapag Bantay", 60, El, 0, Loop(
                Do("Bantay").Block(10),
                Atk("Hampas", 12),
                Do("Titig").Debuff(Status.Hina, 2)));

            // ================= Final: Hari ng Manindot =================
            // PLACEHOLDER: the GDD leaves this boss open (Open Question 5). Three phases, each adds a curse to your deck.
            {
                var tapik = Atk("Tapik", 12);
                var laro = Do("Laro").Debuff(Status.Hina, 2).Debuff(Status.Mahina, 2);
                var pusta = Do("Pusta").Block(15).Buff(Status.Lakas, 2);
                var sumpa = Atk("Sumpa", 8, 3);
                var gapos = Do("Gapos").ToDraw("hilo", 2);
                var hampas = Atk("Hampas", 22);
                var dilim = Atk("Dilim", 30);
                var bulong = Do("Bulong").Debuff(Status.Marupok, 3).Debuff(Status.Hina, 3);
                var huli = Atk("Huling Laro", 6, 5);
                Add("hari_ng_manindot", "Hari ng Manindot", 300, EnemyKind.Final, 4, (c, e) =>
                {
                    int phase = e.Hp * 3 > e.MaxHp * 2 ? 1 : (e.Hp * 3 > e.MaxHp ? 2 : 3);
                    if (phase > e.M("phase") && phase > 1)
                    {
                        e.Mem["phase"] = phase; e.Mem["loop"] = 0;
                        c.Log(phase == 2 ? "Phase Sumpa: a Sumpa curse is bound to your deck!" : "Phase Pag-asa: a Kapit curse is bound to your deck! The Hari gains 3 Lakas.");
                        c.AddPermanentCurse(phase == 2 ? "sumpa" : "kapit");
                        if (phase == 3) e.Add(Status.Lakas, 3);
                    }
                    if (e.M("phase") == 0) e.Mem["phase"] = 1;
                    int l = e.M("loop"); e.Mem["loop"] = l + 1;
                    if (e.M("phase") == 1) return new[] { tapik, laro, pusta }[l % 3];
                    if (e.M("phase") == 2) return new[] { sumpa, gapos, hampas }[l % 3];
                    return new[] { dilim, bulong, huli }[l % 3];
                });
            }
        }
    }
}
