// Characters (ch. 4), Sanctuaries (ch. 8), Relics and Potions (ch. 10), Starting boons (6.3).
using System.Collections.Generic;

namespace Tapik.Core
{
    public class CharacterDef
    {
        public string Id, Name, Role, Mechanic, MechanicText, StarterRelic, StarterCard;
        public int MaxHp;
        public string SanctuaryName, BuffName, BuffText, DebuffName, DebuffText;
        public float R, G, B; // theme color for the UI
    }

    public static class CharacterDB
    {
        public static readonly List<CharacterDef> All = new List<CharacterDef>();
        public static CharacterDef Get(string id) { return All.Find(c => c.Id == id); }

        static CharacterDB()
        {
            All.Add(new CharacterDef
            {
                Id = "kapre", Name = "Kapre", Role = "Tank", MaxHp = 90,
                Mechanic = "Makapal na Usok", MechanicText = "You keep up to 10 Kalasag at the start of your turn.",
                StarterRelic = "yosi_ng_kapre", StarterCard = "usok_ng_kapre",
                SanctuaryName = "Usok at Yanig", BuffName = "Makapal na Usok", BuffText = "Start each combat with 8 Kalasag.",
                DebuffName = "Nasasakal", DebuffText = "Lose 3 HP at the start of each combat.",
                R = 0.45f, G = 0.33f, B = 0.22f
            });
            All.Add(new CharacterDef
            {
                Id = "tikbalang", Name = "Tikbalang", Role = "Brawler", MaxHp = 80,
                Mechanic = "Ratsada", MechanicText = "The 3rd Attack card you play each turn refunds 1 Energy.",
                StarterRelic = "lubid_ng_tikbalang", StarterCard = "ratsada_ng_tikbalang",
                SanctuaryName = "Laro ng Gubat", BuffName = "Ligaw na Takbo", BuffText = "Draw 1 extra card each turn.",
                DebuffName = "Naligaw", DebuffText = "The first card you play each turn costs 1 more Energy.",
                R = 0.62f, G = 0.25f, B = 0.18f
            });
            All.Add(new CharacterDef
            {
                Id = "sigbin", Name = "Sigbin", Role = "Rogue", MaxHp = 70,
                Mechanic = "Anino", MechanicText = "The first 0-cost card you play each turn draws 1 card.",
                StarterRelic = "buntot_ng_sigbin", StarterCard = "biglang_sunggab",
                SanctuaryName = "Pag-patak ng Dilim", BuffName = "Anino ng Sigbin",
                BuffText = "Draw 1 extra card on each combat's first turn. The first Attack each turn deals 3 extra damage.",
                DebuffName = "Kagat ng Dilim", DebuffText = "You cannot play Utility cards on the first turn of each combat.",
                R = 0.25f, G = 0.22f, B = 0.38f
            });
            All.Add(new CharacterDef
            {
                Id = "mambabarang", Name = "Mambabarang", Role = "Wizard", MaxHp = 65,
                Mechanic = "Barang", MechanicText = "The first time you apply Sugat each turn, apply 1 extra Sugat.",
                StarterRelic = "pulang_sinulid", StarterCard = "bulong_ng_mambabarang",
                SanctuaryName = "Sumpa't Kalbaryo", BuffName = "Bigat ng Barang", BuffText = "Sugat you apply is increased by 50%.",
                DebuffName = "Sigaw ng Saklolo", DebuffText = "Your first Attack each turn deals half damage.",
                R = 0.45f, G = 0.15f, B = 0.35f
            });
            All.Add(new CharacterDef
            {
                Id = "nuno", Name = "Nuno sa Punso", Role = "Controller / Trickster", MaxHp = 72,
                Mechanic = "Tabi-tabi", MechanicText = "The first Utility card you play each turn costs 0.",
                StarterRelic = "salakot_ni_nuno", StarterCard = "tawag_ng_punso",
                SanctuaryName = "Tabi-tabi po!", BuffName = "Maligayang Bati", BuffText = "Start each combat with 2 extra cards in hand.",
                DebuffName = "Hindi Nagpaalam", DebuffText = "Enemies start each combat with 1 Lakas.",
                R = 0.30f, G = 0.42f, B = 0.20f
            });
            All.Add(new CharacterDef
            {
                Id = "magindara", Name = "Magindara", Role = "Caster / Support", MaxHp = 75,
                Mechanic = "Awit", MechanicText = "Whenever you play a Defense card, heal 1 HP.",
                StarterRelic = "perlas_ng_magindara", StarterCard = "awit_ng_alon",
                SanctuaryName = "Daluyong at Alon", BuffName = "Awit ng Alon", BuffText = "Heal 3 HP at the end of each combat.",
                DebuffName = "Nalulunod", DebuffText = "Healing is halved, and you gain 1 less Energy on the first turn.",
                R = 0.15f, G = 0.38f, B = 0.50f
            });
        }
    }

    public enum RelicRarity { Starter, Common, Uncommon, Rare, Boss }

    public class RelicDef { public string Id, Name, Text; public RelicRarity Rarity; }

    public static class RelicDB
    {
        public static readonly Dictionary<string, RelicDef> All = new Dictionary<string, RelicDef>();
        public static RelicDef Get(string id) { return All[id]; }
        static void Add(string id, string name, RelicRarity r, string text) { All[id] = new RelicDef { Id = id, Name = name, Rarity = r, Text = text }; }

        static RelicDB()
        {
            Add("yosi_ng_kapre", "Yosi ng Kapre", RelicRarity.Starter, "Heal 6 HP at the end of each combat.");
            Add("lubid_ng_tikbalang", "Lubid ng Tikbalang", RelicRarity.Starter, "Gain 1 Lakas at the start of each combat.");
            Add("buntot_ng_sigbin", "Buntot ng Sigbin", RelicRarity.Starter, "Start each combat with 2 Kuko in your hand.");
            Add("pulang_sinulid", "Pulang Sinulid", RelicRarity.Starter, "The first time you apply Sugat each combat, apply 3 extra.");
            Add("salakot_ni_nuno", "Salakot ni Nuno", RelicRarity.Starter, "Apply 1 Hina to ALL enemies at the start of each combat.");
            Add("perlas_ng_magindara", "Perlas ng Magindara", RelicRarity.Starter, "Heal 2 HP at the start of each combat.");

            Add("itim_na_kanin", "Itim na Kanin", RelicRarity.Common, "Start each combat with 4 Kalasag.");
            Add("bawang", "Bawang", RelicRarity.Common, "Enemies that apply a debuff to you take 3 damage.");
            Add("asin", "Asin", RelicRarity.Common, "The first Attack you play each combat deals 6 extra damage.");
            Add("agimat", "Agimat", RelicRarity.Common, "Gain 1 Lakas at the start of each Hazard zone (elite) combat.");
            Add("kandila", "Kandila", RelicRarity.Uncommon, "Draw 1 extra card on the first turn of each combat.");
            Add("pamaypay", "Pamaypay", RelicRarity.Uncommon, "Whenever you play 3 Attacks in one turn, gain 4 Kalasag.");
            Add("tinapay", "Tinapay", RelicRarity.Uncommon, "Raise Max HP by 7.");
            Add("anting_anting", "Anting-anting", RelicRarity.Rare, "When your HP would reach 0, heal to 30% of Max HP instead. Single use.");
            Add("mutya_ng_kagubatan", "Mutya ng Kagubatan", RelicRarity.Boss, "Gain 1 Energy at the start of each turn. Start each combat with 1 Hilo in your draw pile.");
            Add("korona_ng_diwata", "Korona ng Diwata", RelicRarity.Boss, "Gain 1 Energy at the start of each turn. Enemies start each combat with 1 Lakas.");
            Add("tungkod_ng_ermitanyo", "Tungkod ng Ermitanyo", RelicRarity.Boss, "Gain 1 Energy at the start of each turn. Merchant prices are 50% higher.");
        }
    }

    public class PotionDef { public string Id, Name, Text; public bool NeedsTarget; }

    public static class PotionDB
    {
        public static readonly List<PotionDef> All = new List<PotionDef>
        {
            new PotionDef { Id = "salabat", Name = "Salabat", Text = "Heal 15 HP." },
            new PotionDef { Id = "lambanog", Name = "Lambanog", Text = "Gain 2 Lakas for the rest of the combat." },
            new PotionDef { Id = "tawas", Name = "Tawas", Text = "Remove all debuffs. Gain 8 Kalasag." },
            new PotionDef { Id = "langis_ng_niyog", Name = "Langis ng Niyog", Text = "Gain 12 Kalasag." },
            new PotionDef { Id = "gayuma", Name = "Gayuma", Text = "Apply 3 Hina and 3 Mahina to an enemy.", NeedsTarget = true },
        };
    }

    public class BoonDef { public string Id, Name, Text; }

    public static class BoonDB
    {
        public static readonly List<BoonDef> All = new List<BoonDef>
        {
            new BoonDef { Id = "pagkain", Name = "Pagkain", Text = "Raise Max HP by 8." },
            new BoonDef { Id = "barya", Name = "Barya", Text = "Gain 100 Barya." },
            new BoonDef { Id = "bulong", Name = "Bulong ng Ermitanyo", Text = "Remove 1 card from your deck." },
            new BoonDef { Id = "madilim", Name = "Madilim na Biyaya", Text = "Gain a random relic. Add 1 Kapit to your deck." },
        };
    }
}
