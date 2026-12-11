// All cards from GDD V6 chapter 9 (basic, starter unique, 36 Manindot cards, curses/status/tokens).
using System;
using System.Collections.Generic;

namespace Tapik.Core
{
    public enum CardType { Attack, Utility, Defense, Curse, Status }
    public enum Rarity { Basic, Common, Uncommon, Rare, Special }
    public enum TargetMode { None, Enemy }

    [Flags]
    public enum CardFlags { None = 0, Exhaust = 1, Retain = 2, Innate = 4, Ethereal = 8, Unplayable = 16 }

    public delegate void CardEffect(Combat c, CardInstance card, Enemy target);

    public class CardDef
    {
        public string Id, Code, Name, Text, UpText;
        public CardType Type;
        public Rarity Rarity;
        public int Cost, UpCost;
        public CardFlags Flags;
        public TargetMode Target;
        public CardEffect Effect;
        public bool Upgradable = true;
    }

    public class CardInstance
    {
        static int nextUid = 1;
        public readonly int Uid;
        public CardDef Def;
        public bool Upgraded;
        public bool FreeThisTurn;   // Biringan's False Door

        public CardInstance(CardDef def, bool upgraded = false) { Def = def; Upgraded = upgraded; Uid = nextUid++; }
        public string Name { get { return Def.Name + (Upgraded ? "+" : ""); } }
        public int BaseCost { get { return Upgraded ? Def.UpCost : Def.Cost; } }
        public string Text { get { return Upgraded ? Def.UpText : Def.Text; } }
        public bool Has(CardFlags f) { return (Def.Flags & f) != 0; }
        public bool CanUpgrade { get { return !Upgraded && Def.Upgradable; } }
        public CardInstance Clone() { return new CardInstance(Def, Upgraded); }
    }

    public static class CardDB
    {
        public static readonly Dictionary<string, CardDef> All = new Dictionary<string, CardDef>();
        /// <summary>The shared Manindot reward pool (36 cards).</summary>
        public static readonly List<CardDef> Pool = new List<CardDef>();

        public static CardDef Get(string id)
        {
            CardDef d;
            if (!All.TryGetValue(id, out d)) throw new ArgumentException("Unknown card id: " + id);
            return d;
        }

        static int U(CardInstance k, int normal, int upgraded) { return k.Upgraded ? upgraded : normal; }

        static CardDef Add(string id, string code, string name, CardType type, int cost, Rarity rarity,
                           string text, string upText, CardEffect fx,
                           CardFlags flags = CardFlags.None, TargetMode target = TargetMode.None, int upCost = -1)
        {
            var d = new CardDef
            {
                Id = id, Code = code, Name = name, Type = type, Cost = cost, UpCost = upCost < 0 ? cost : upCost,
                Rarity = rarity, Text = text, UpText = upText, Effect = fx, Flags = flags, Target = target
            };
            All[id] = d;
            if (rarity == Rarity.Common || rarity == Rarity.Uncommon || rarity == Rarity.Rare) Pool.Add(d);
            return d;
        }

        public static List<CardDef> PoolOf(Rarity r) { return Pool.FindAll(d => d.Rarity == r); }

        static CardDB()
        {
            var A = CardType.Attack; var Ut = CardType.Utility; var D = CardType.Defense;
            var E = TargetMode.Enemy;
            var X = CardFlags.Exhaust; var R = CardFlags.Retain;

            // ---------- 9.1 Basic ----------
            Add("hataw", "B01", "Hataw", A, 1, Rarity.Basic, "Deal 6 damage.", "Deal 9 damage.",
                (c, k, t) => c.Hit(t, U(k, 6, 9)), target: E);
            Add("sangga", "B02", "Sangga", D, 1, Rarity.Basic, "Gain 5 Kalasag.", "Gain 8 Kalasag.",
                (c, k, t) => c.GainBlock(U(k, 5, 8)));

            // ---------- 4.1 Starter unique cards (upgrade values are placeholders: not in the GDD) ----------
            Add("usok_ng_kapre", "S01", "Usok ng Kapre", D, 2, Rarity.Special,
                "Gain 10 Kalasag. Apply 2 Hina to ALL enemies.", "Gain 13 Kalasag. Apply 2 Hina to ALL enemies.",
                (c, k, t) => { c.GainBlock(U(k, 10, 13)); c.ApplyAll(Status.Hina, 2); });
            Add("ratsada_ng_tikbalang", "S02", "Ratsada ng Tikbalang", A, 2, Rarity.Special,
                "Deal 5 damage 3 times.", "Deal 6 damage 3 times.",
                (c, k, t) => { for (int i = 0; i < 3; i++) c.Hit(t, U(k, 5, 6)); }, target: E);
            Add("biglang_sunggab", "S03", "Biglang Sunggab", A, 0, Rarity.Special,
                "Deal 3 damage. Apply 1 Hina.", "Deal 5 damage. Apply 1 Hina.",
                (c, k, t) => { c.Hit(t, U(k, 3, 5)); c.Apply(t, Status.Hina, 1); }, target: E);
            Add("bulong_ng_mambabarang", "S04", "Bulong ng Mambabarang", Ut, 1, Rarity.Special,
                "Apply 4 Sugat.", "Apply 6 Sugat.",
                (c, k, t) => c.Apply(t, Status.Sugat, U(k, 4, 6)), target: E);
            Add("tawag_ng_punso", "S05", "Tawag ng Punso", Ut, 1, Rarity.Special,
                "Apply 2 Hina and 1 Mahina. Draw 1 card.", "Apply 3 Hina and 2 Mahina. Draw 1 card.",
                (c, k, t) => { c.Apply(t, Status.Hina, U(k, 2, 3)); c.Apply(t, Status.Mahina, U(k, 1, 2)); c.Draw(1); }, target: E);
            Add("awit_ng_alon", "S06", "Awit ng Alon", D, 1, Rarity.Special,
                "Gain 6 Kalasag. Heal 2 HP.", "Gain 9 Kalasag. Heal 3 HP.",
                (c, k, t) => { c.GainBlock(U(k, 6, 9)); c.Heal(U(k, 2, 3)); });

            // ---------- Attack cards (14) ----------
            Add("a01", "A01", "Bungisngis' Laughter", A, 1, Rarity.Common,
                "Deal 5 damage. Apply 1 Hina.", "Deal 7 damage. Apply 2 Hina.",
                (c, k, t) => { c.Hit(t, U(k, 5, 7)); c.Apply(t, Status.Hina, U(k, 1, 2)); }, target: E);
            Add("a02", "A02", "Nuno's Wrath", A, 2, Rarity.Common,
                "Deal 10 damage. Apply 2 Mahina.", "Deal 13 damage. Apply 3 Mahina.",
                (c, k, t) => { c.Hit(t, U(k, 10, 13)); c.Apply(t, Status.Mahina, U(k, 2, 3)); }, target: E);
            Add("a03", "A03", "Sumpa ng Engkanto", A, 1, Rarity.Uncommon,
                "Deal 6 damage. If the enemy has a debuff, deal 4 more.", "Deal 8 damage. If it has a debuff, deal 5 more.",
                (c, k, t) =>
                {
                    bool debuffed = t != null && t.HasAnyDebuff();
                    c.Hit(t, U(k, 6, 8) + (debuffed ? U(k, 4, 5) : 0));
                }, target: E);
            Add("a04", "A04", "Kulam's Curse", A, 1, Rarity.Common,
                "Deal 3 damage. Apply 4 Sugat.", "Deal 4 damage. Apply 6 Sugat.",
                (c, k, t) => { c.Hit(t, U(k, 3, 4)); c.Apply(t, Status.Sugat, U(k, 4, 6)); }, target: E);
            Add("a05", "A05", "Santelmo", A, 2, Rarity.Uncommon,
                "Deal 10 damage. This damage ignores Kalasag.", "Deal 14 damage. This damage ignores Kalasag.",
                (c, k, t) => c.Hit(t, U(k, 10, 14), true), target: E);
            Add("a06", "A06", "Manananggal's Shadow", A, 1, Rarity.Rare,
                "Deal 14 damage. Lose 3 HP. Maubos.", "Deal 18 damage. Lose 3 HP. Maubos.",
                (c, k, t) => { c.Hit(t, U(k, 14, 18)); c.LoseHp(3); }, X, E);
            Add("a07", "A07", "Pugad ng Aswang", A, 2, Rarity.Uncommon,
                "Deal 8 damage. Heal HP equal to the unblocked damage. Maubos.", "Deal 11 damage. Heal HP equal to the unblocked damage. Maubos.",
                (c, k, t) => { int dealt = c.Hit(t, U(k, 8, 11)); c.Heal(dealt); }, X, E);
            Add("a08", "A08", "Kamatayan's Footsteps", A, 3, Rarity.Rare,
                "Deal 15 damage. If the enemy is below 50% HP, deal double damage.", "Deal 20 damage. If the enemy is below 50% HP, deal double damage.",
                (c, k, t) =>
                {
                    int dmg = U(k, 15, 20);
                    if (t != null && t.Hp * 2 < t.MaxHp) dmg *= 2;
                    c.Hit(t, dmg);
                }, target: E);
            Add("a09", "A09", "White Lady's Appearance", A, 2, Rarity.Uncommon,
                "Deal 8 damage. Apply 2 Hina to ALL enemies.", "Deal 11 damage. Apply 3 Hina to ALL enemies.",
                (c, k, t) => { c.Hit(t, U(k, 8, 11)); c.ApplyAll(Status.Hina, U(k, 2, 3)); }, target: E);
            Add("a10", "A10", "Mangkukulam's Hex", A, 1, Rarity.Uncommon,
                "Deal 4 damage. Apply 3 Mahina.", "Deal 6 damage. Apply 4 Mahina.",
                (c, k, t) => { c.Hit(t, U(k, 4, 6)); c.Apply(t, Status.Mahina, U(k, 3, 4)); }, target: E);
            Add("a11", "A11", "Manananggal's Dive", A, 2, Rarity.Common,
                "Deal 12 damage. Itago.", "Deal 16 damage. Itago.",
                (c, k, t) => c.Hit(t, U(k, 12, 16)), R, E);
            Add("a12", "A12", "Santelmo's Trail", A, 1, Rarity.Common,
                "Deal 3 damage 3 times.", "Deal 4 damage 3 times.",
                (c, k, t) => { for (int i = 0; i < 3; i++) c.Hit(t, U(k, 3, 4)); }, target: E);
            Add("a13", "A13", "Aswang's Screech", A, 2, Rarity.Rare,
                "Deal 12 damage to ALL enemies.", "Deal 16 damage to ALL enemies.",
                (c, k, t) => c.HitAll(U(k, 12, 16)));
            Add("a14", "A14", "Kamay ng Multo", A, 2, Rarity.Rare,
                "Deal 9 damage. Put a card from your discard pile on top of your draw pile.",
                "Deal 12 damage. Put a card from your discard pile on top of your draw pile.",
                (c, k, t) =>
                {
                    c.Hit(t, U(k, 9, 12));
                    if (c.Discard.Count > 0)
                        c.Ask("Kamay ng Multo: choose a card to put on top of your draw pile.", c.Discard, 1, 1,
                            picked => { foreach (var p in picked) { c.Discard.Remove(p); c.DrawPile.Add(p); } });
                }, target: E);

            // ---------- Utility cards (12) ----------
            Add("u01", "U01", "Balete's Grasp", Ut, 1, Rarity.Common,
                "Apply 2 Hina. Draw 1 card.", "Apply 3 Hina. Draw 1 card.",
                (c, k, t) => { c.Apply(t, Status.Hina, U(k, 2, 3)); c.Draw(1); }, target: E);
            Add("u02", "U02", "Diwata's Forbidden Grove", Ut, 2, Rarity.Rare,
                "Apply 3 Mahina and 2 Hina to ALL enemies. Maubos.", "Apply 3 Mahina and 2 Hina to ALL enemies. Maubos.",
                (c, k, t) => { c.ApplyAll(Status.Mahina, 3); c.ApplyAll(Status.Hina, 2); }, X, upCost: 1);
            Add("u03", "U03", "Duwende's Hoard", Ut, 0, Rarity.Uncommon,
                "Gain 1 Energy. Draw 2 cards. Gain 10 Barya after combat. Maubos.",
                "Gain 1 Energy. Draw 3 cards. Gain 10 Barya after combat. Maubos.",
                (c, k, t) => { c.Energy += 1; c.Draw(U(k, 2, 3)); c.BonusBarya += 10; }, X);
            Add("u04", "U04", "River of the Siyokoy", Ut, 1, Rarity.Uncommon,
                "Apply 1 Mahina to ALL enemies. Draw 1 card.", "Apply 2 Mahina to ALL enemies. Draw 1 card.",
                (c, k, t) => { c.ApplyAll(Status.Mahina, U(k, 1, 2)); c.Draw(1); });
            Add("u05", "U05", "Bulong ng Nuno", Ut, 1, Rarity.Common,
                "Draw 2 cards. Discard 1 card.", "Draw 3 cards. Discard 1 card.",
                (c, k, t) =>
                {
                    c.Draw(U(k, 2, 3));
                    if (c.Hand.Count > 0)
                        c.Ask("Bulong ng Nuno: choose 1 card to discard.", c.Hand, 1, 1,
                            picked => { foreach (var p in picked) { c.Hand.Remove(p); c.Discard.Add(p); } });
                });
            Add("u06", "U06", "Tali ng Tikbalang", Ut, 1, Rarity.Uncommon,
                "Apply 2 Mahina and 2 Marupok to an enemy.", "Apply 3 Mahina and 3 Marupok to an enemy.",
                (c, k, t) => { c.Apply(t, Status.Mahina, U(k, 2, 3)); c.Apply(t, Status.Marupok, U(k, 2, 3)); }, target: E);
            Add("u07", "U07", "Aswang's Bait", Ut, 0, Rarity.Common,
                "Lose 3 HP. Gain 1 Energy.", "Lose 3 HP. Gain 1 Energy. Draw 1 card.",
                (c, k, t) => { c.LoseHp(3); c.Energy += 1; if (k.Upgraded) c.Draw(1); });
            Add("u08", "U08", "Engkanto's Misdirection", Ut, 1, Rarity.Rare,
                "Choose an enemy. Its next Attack hits another enemy instead, or deals no damage if it is alone. Maubos.",
                "Choose an enemy. Its next Attack hits another enemy instead, or deals no damage if it is alone. Maubos.",
                (c, k, t) => c.Apply(t, Status.Linlang, 1), X, E, upCost: 0);
            Add("u09", "U09", "Duwende's Mischief", Ut, 1, Rarity.Uncommon,
                "Remove all buffs from an enemy. Apply 1 Hina. Draw 1 card.", "Remove all buffs from an enemy. Apply 2 Hina. Draw 1 card.",
                (c, k, t) => { c.RemoveBuffs(t); c.Apply(t, Status.Hina, U(k, 1, 2)); c.Draw(1); }, target: E);
            Add("u10", "U10", "Balete Snare", Ut, 2, Rarity.Uncommon,
                "Stun an enemy. Maubos.", "Stun an enemy. Maubos.",
                (c, k, t) => c.Apply(t, Status.Stun, 1), X, E, upCost: 1);
            Add("u11", "U11", "Biringan's False Door", Ut, 1, Rarity.Uncommon,
                "Put a card from your discard pile into your hand. It costs 0 this turn.",
                "Put a card from your discard pile into your hand. It costs 0 this turn.",
                (c, k, t) =>
                {
                    if (c.Discard.Count > 0)
                        c.Ask("Biringan's False Door: choose a card to return to your hand.", c.Discard, 1, 1,
                            picked => { foreach (var p in picked) { c.Discard.Remove(p); p.FreeThisTurn = true; c.AddToHand(p); } });
                }, upCost: 0);
            Add("u12", "U12", "Nuno's Curse", Ut, 1, Rarity.Common,
                "Apply 1 Mahina and 1 Hina.", "Apply 2 Mahina and 2 Hina.",
                (c, k, t) => { c.Apply(t, Status.Mahina, U(k, 1, 2)); c.Apply(t, Status.Hina, U(k, 1, 2)); }, target: E);

            // ---------- Defense cards (10) ----------
            Add("d01", "D01", "Tabi-Tabi Po", D, 1, Rarity.Common, "Gain 8 Kalasag.", "Gain 11 Kalasag.",
                (c, k, t) => c.GainBlock(U(k, 8, 11)));
            Add("d02", "D02", "White Lady's Road", D, 1, Rarity.Common, "Gain 5 Kalasag. Draw 1 card.", "Gain 8 Kalasag. Draw 1 card.",
                (c, k, t) => { c.GainBlock(U(k, 5, 8)); c.Draw(1); });
            Add("d03", "D03", "Biringan's Veil", D, 2, Rarity.Uncommon, "Gain 10 Kalasag. Itago.", "Gain 14 Kalasag. Itago.",
                (c, k, t) => c.GainBlock(U(k, 10, 14)), R);
            Add("d04", "D04", "Witch's Garden", D, 2, Rarity.Uncommon, "Heal 6 HP. Remove 1 debuff. Maubos.", "Heal 9 HP. Remove 1 debuff. Maubos.",
                (c, k, t) => { c.Heal(U(k, 6, 9)); c.RemoveOnePlayerDebuff(); }, X);
            Add("d05", "D05", "Kabyawan's Whisper", D, 1, Rarity.Common,
                "Gain 5 Kalasag. Look at the top 3 cards of your draw pile and discard any of them.",
                "Gain 8 Kalasag. Look at the top 3 cards of your draw pile and discard any of them.",
                (c, k, t) =>
                {
                    c.GainBlock(U(k, 5, 8));
                    var top = c.PeekTop(3);
                    if (top.Count > 0)
                        c.Ask("Kabyawan's Whisper: choose any cards to discard.", top, 0, top.Count,
                            picked => { foreach (var p in picked) { c.DrawPile.Remove(p); c.Discard.Add(p); } });
                });
            Add("d06", "D06", "Bantay ng Diwata", D, 2, Rarity.Rare, "Gain 12 Kalasag. Gain 1 Liksi.", "Gain 16 Kalasag. Gain 1 Liksi.",
                (c, k, t) => { c.GainBlock(U(k, 12, 16)); c.Player.Add(Status.Liksi, 1); });
            Add("d07", "D07", "Tikbalang's Path", D, 1, Rarity.Common, "Gain 5 Kalasag. Apply 1 Hina.", "Gain 8 Kalasag. Apply 2 Hina.",
                (c, k, t) => { c.GainBlock(U(k, 5, 8)); c.Apply(t, Status.Hina, U(k, 1, 2)); }, target: E);
            Add("d08", "D08", "Kulam Doll", D, 1, Rarity.Uncommon,
                "Gain 6 Kalasag. Enemies that attack you this turn take 3 damage.", "Gain 9 Kalasag. Attackers take 5 damage.",
                (c, k, t) => { c.GainBlock(U(k, 6, 9)); c.Player.Add(Status.Tinik, U(k, 3, 5)); });
            Add("d09", "D09", "Sukob sa Anino", D, 2, Rarity.Rare, "Double your current Kalasag.", "Double your current Kalasag.",
                (c, k, t) => { c.Player.Block *= 2; c.Log("Kalasag doubled to " + c.Player.Block + "."); }, upCost: 1);
            Add("d10", "D10", "Tabi-Tabi!", D, 1, Rarity.Common,
                "Gain 6 Kalasag. If an enemy intends to Attack, gain 4 more.", "Gain 8 Kalasag. If an enemy intends to Attack, gain 6 more.",
                (c, k, t) => c.GainBlock(U(k, 6, 8) + (c.AnyEnemyIntendsAttack() ? U(k, 4, 6) : 0)));

            // ---------- 5.6 Curse, status and token cards ----------
            var kapit = Add("kapit", "C01", "Kapit", CardType.Curse, 0, Rarity.Special, "Unplayable. Takes up a slot in your deck.", "", null, CardFlags.Unplayable);
            var hilo = Add("hilo", "C02", "Hilo", CardType.Status, 0, Rarity.Special, "Unplayable. Mawawala.", "", null, CardFlags.Unplayable | CardFlags.Ethereal);
            var sumpa = Add("sumpa", "C03", "Sumpa", CardType.Curse, 0, Rarity.Special, "Unplayable. If it is in your hand at the end of the turn, lose 2 HP.", "", null, CardFlags.Unplayable);
            var kuko = Add("kuko", "T01", "Kuko", A, 0, Rarity.Special, "Deal 4 damage. Maubos.", "", (c, k, t) => c.Hit(t, 4), X, E);
            kapit.Upgradable = hilo.Upgradable = sumpa.Upgradable = kuko.Upgradable = false;
        }
    }
}
