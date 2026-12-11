// A single run: character, deck, relics, map, events, merchant, rewards, Acts (GDD chapters 3, 6, 7, 8, 12, 13).
using System;
using System.Collections.Generic;
using System.Linq;

namespace Tapik.Core
{
    public enum Screen { CharacterSelect, Boon, Map, Combat, Rewards, Event, Rest, Merchant, Treasure, Sanctuary, GameOver, Victory }
    public enum RewardKind { Barya, Potion, Relic, Cards, BossRelic }

    public class Reward
    {
        public RewardKind Kind;
        public int Amount;
        public PotionDef Potion;
        public RelicDef Relic;
        public List<CardInstance> Cards;
        public List<RelicDef> RelicChoices;
        public bool Claimed;
        public string Note;               // why this reward was given (e.g. the flawless-fight bonus)

        public string Label
        {
            get
            {
                switch (Kind)
                {
                    case RewardKind.Barya: return Amount + " Barya" + (Note != null ? " · " + Note : "");
                    case RewardKind.Potion: return "Potion: " + Potion.Name;
                    case RewardKind.Relic: return "Relic: " + Relic.Name;
                    case RewardKind.Cards: return "Add a card to your deck";
                    case RewardKind.BossRelic: return "Choose a boss relic";
                }
                return "";
            }
        }
    }

    public class EventOption
    {
        public string Label;
        public bool Enabled = true;
        public Action Act;
    }

    public class EventScene
    {
        public string Title, Text, Result;
        public readonly List<EventOption> Options = new List<EventOption>();
        public bool Resolved { get { return Result != null; } }
    }

    public enum ShopKind { Card, Relic, Potion }

    public class ShopItem
    {
        public ShopKind Kind;
        public CardInstance Card;
        public RelicDef Relic;
        public PotionDef Potion;
        public int Price;
        public bool Sold;
        public bool Sale;          // today's discount (half price)
        public string Name { get { return Kind == ShopKind.Card ? Card.Name : Kind == ShopKind.Relic ? Relic.Name : Potion.Name; } }
    }

    public partial class Run
    {
        public Rng R;
        public int Seed, Darkness;
        public CharacterDef Character;
        public readonly Combatant Player = new Combatant();
        public int Barya, Removals;
        public readonly List<CardInstance> Deck = new List<CardInstance>();
        public readonly List<RelicDef> Relics = new List<RelicDef>();
        public readonly PotionDef[] Potions = new PotionDef[3];

        public int Act, FloorsCleared, ElitesDefeated, BossesDefeated;
        public MapData Map;
        public MapNode Current;
        public string Buff;            // active Home Sanctuary buff (character id) — ends with the Act
        public string Debuff;          // active visitor debuff (character id)
        public int DebuffCombats;      // combats left on the visitor debuff

        public Screen Screen = Screen.CharacterSelect;
        public Combat Combat;
        CombatKind combatKind;
        int combatStartHp;             // for the Walang Galos (flawless fight) bonus
        public int FlawlessFights, BaryaEarned;
        readonly List<int> seenEvents = new List<int>();
        public readonly List<Reward> Rewards = new List<Reward>();
        public ChoiceRequest Choice;   // deck-level choice (remove / upgrade / card reward)
        public List<BoonDef> Boons;
        public EventScene Event;
        public readonly List<ShopItem> Shop = new List<ShopItem>();
        public bool ShopRemovalUsed, ShopUpgradeUsed;
        public RelicDef TreasureRelic;
        public bool TreasureOpened;
        public string Notice;          // short message for the UI

        public bool HasRelic(string id) { return Relics.Any(r => r.Id == id); }

        // ======================= Run start =======================

        public void Start(CharacterDef ch, int darkness, int seed)
        {
            Seed = seed; R = new Rng(seed); Darkness = darkness; Character = ch;
            Player.Name = ch.Name; Player.MaxHp = Player.Hp = ch.MaxHp;
            Barya = 99;
            for (int i = 0; i < 5; i++) Deck.Add(new CardInstance(CardDB.Get("hataw")));
            for (int i = 0; i < 4; i++) Deck.Add(new CardInstance(CardDB.Get("sangga")));
            Deck.Add(new CardInstance(CardDB.Get(ch.StarterCard)));
            if (darkness >= 3) Deck.Add(new CardInstance(CardDB.Get("kapit")));
            Relics.Add(RelicDB.Get(ch.StarterRelic));
            Act = 1;
            Map = MapData.Generate(R, Act, ch.Id, Darkness);
            var pool = new List<BoonDef>(BoonDB.All);
            R.Shuffle(pool);
            Boons = pool.Take(3).ToList();
            Screen = Screen.Boon;
            MakeCheckpoint("boon");
        }

        /// <summary>Pamana (legacy): permanent bonuses bought with Kaluluwa between runs. The UI stores them and
        /// applies them right after Start; the rules here only add what they are given.</summary>
        public void ApplyLegacy(int barya, int maxHp, bool potion)
        {
            Barya += barya;
            Player.MaxHp += maxHp; Player.Hp += maxHp;
            if (potion) GainPotion(R.Pick(PotionDB.All));
            if (Screen == Screen.Boon) MakeCheckpoint("boon");
        }

        public void ChooseBoon(BoonDef b)
        {
            Screen = Screen.Map;
            switch (b.Id)
            {
                case "pagkain": Player.MaxHp += 8; Player.Hp += 8; break;
                case "barya": Barya += 100; break;
                case "bulong": AskRemoveCard(null); break;
                case "madilim":
                    GainRelic(RandomRelic(null));
                    Deck.Add(new CardInstance(CardDB.Get("kapit")));
                    break;
            }
            Notice = "You eat the Itim na Kanin. " + b.Name + ": " + b.Text;
            if (Choice == null) MakeCheckpoint(null);
        }

        // ======================= Map =======================

        public List<MapNode> AvailableNodes()
        {
            if (Screen != Screen.Map || Map == null) return new List<MapNode>();
            if (Current == null) return new List<MapNode>(Map.Rows[0]);
            return new List<MapNode>(Current.Next);
        }

        public void EnterNode(MapNode n)
        {
            if (!AvailableNodes().Contains(n) || Choice != null) return;
            MakeCheckpoint("node:" + n.Floor + ":" + n.Index);   // quitting inside the node replays it from here
            Current = n; n.Visited = true; Notice = null;
            campShopUsed = false; inCampShop = false;
            if (n.Type != NodeType.Boss) FloorsCleared++;
            switch (n.Type)
            {
                case NodeType.Combat: StartCombat(EnemyDB.NormalEncounter(Act, n.Floor, R), CombatKind.Normal); break;
                case NodeType.Elite: StartCombat(new List<EnemyDef> { EnemyDB.Get(R.Pick(EnemyDB.Elites[Act])) }, CombatKind.Elite); break;
                case NodeType.Boss: StartCombat(new List<EnemyDef> { EnemyDB.Get(EnemyDB.Bosses[Act]) }, CombatKind.Boss); break;
                case NodeType.Rest: Screen = Screen.Rest; break;
                case NodeType.Merchant: OpenShop(); break;
                case NodeType.Treasure:
                    TreasureRelic = RandomRelic(null); TreasureOpened = false; Screen = Screen.Treasure;
                    LockedRelic = RandomRelic(RelicRarity.Common); LockedOpened = false;
                    if (LockedRelic == TreasureRelic) LockedRelic = null;
                    break;
                case NodeType.Sanctuary: Screen = Screen.Sanctuary; break;
                case NodeType.Event: OpenEvent(); break;
            }
        }

        public void ReturnToMap()
        {
            if (Choice != null) return;
            if (inCampShop && Screen == Screen.Merchant) { inCampShop = false; Screen = Screen.Rest; return; }   // back to the fire
            Screen = Screen.Map; Event = null; Combat = null;
            MakeCheckpoint(null);
        }

        // ======================= Combat =======================

        public void StartCombat(List<EnemyDef> enemies, CombatKind kind)
        {
            combatKind = kind; combatStartHp = Player.Hp;
            Combat = new Combat(this, enemies, kind);
            Screen = Screen.Combat;
            Combat.Start();
            CheckCombatEnd();
        }

        public void PlayCard(CardInstance c, Enemy target) { if (Combat == null) return; Combat.PlayCard(c, target); CheckCombatEnd(); }
        public void EndTurn() { if (Combat == null) return; Combat.EndTurn(); CheckCombatEnd(); }
        public void UsePotion(int slot, Enemy target) { if (Combat == null) return; Combat.UsePotion(slot, target); CheckCombatEnd(); }
        public void ResolveCombatChoice(List<CardInstance> picked) { if (Combat == null) return; Combat.ResolveChoice(picked); CheckCombatEnd(); }

        public void DiscardPotion(int slot) { Potions[slot] = null; }

        void CheckCombatEnd()
        {
            if (Combat == null || !Combat.Over || Screen != Screen.Combat) return;
            if (!Combat.Won) { Screen = Screen.GameOver; return; }
            if (Debuff != null && --DebuffCombats <= 0) { Notice = "The visitor debuff has faded."; Debuff = null; }
            BuildRewards();
            if (combatKind == CombatKind.Final) { Screen = Screen.Victory; return; }
            Screen = Screen.Rewards;
        }

        void BuildRewards()
        {
            Rewards.Clear();
            int bonus = Combat.BonusBarya;
            switch (combatKind)
            {
                case CombatKind.Normal:
                    Rewards.Add(new Reward { Kind = RewardKind.Barya, Amount = R.Range(14, 24) + (Act - 1) * 6 + bonus });
                    if (R.Chance(0.40)) Rewards.Add(new Reward { Kind = RewardKind.Potion, Potion = R.Pick(PotionDB.All) });
                    Rewards.Add(new Reward { Kind = RewardKind.Cards, Cards = RollCards(3, 60, 37, 3) });
                    break;
                case CombatKind.Elite:
                    ElitesDefeated++;
                    Rewards.Add(new Reward { Kind = RewardKind.Barya, Amount = R.Range(32, 42) + (Act - 1) * 10 + bonus });
                    if (R.Chance(0.35)) Rewards.Add(new Reward { Kind = RewardKind.Potion, Potion = R.Pick(PotionDB.All) });
                    Rewards.Add(new Reward { Kind = RewardKind.Relic, Relic = RandomRelic(null) });
                    Rewards.Add(new Reward { Kind = RewardKind.Cards, Cards = RollCards(3, 50, 40, 10) });
                    break;
                case CombatKind.Guardian:
                    Rewards.Add(new Reward { Kind = RewardKind.Barya, Amount = 40 + bonus });
                    Rewards.Add(new Reward { Kind = RewardKind.Relic, Relic = RandomRelic(null) });
                    break;
                case CombatKind.Boss:
                    BossesDefeated++;
                    Rewards.Add(new Reward { Kind = RewardKind.Barya, Amount = R.Range(95, 105) + bonus });
                    var bossRelics = RelicDB.All.Values.Where(r => r.Rarity == RelicRarity.Boss && !HasRelic(r.Id)).ToList();
                    R.Shuffle(bossRelics);
                    if (bossRelics.Count > 0) Rewards.Add(new Reward { Kind = RewardKind.BossRelic, RelicChoices = bossRelics.Take(3).ToList() });
                    Rewards.Add(new Reward { Kind = RewardKind.Cards, Cards = RollCards(3, 0, 0, 100) });
                    break;
                case CombatKind.Final:
                    BossesDefeated++;
                    break;
            }
            // Walang Galos: winning a fight without losing HP pays a bonus, a reason to play tight.
            if ((combatKind == CombatKind.Normal || combatKind == CombatKind.Elite) && Player.Hp >= combatStartHp)
            {
                FlawlessFights++;
                Rewards.Add(new Reward { Kind = RewardKind.Barya, Amount = combatKind == CombatKind.Elite ? 30 : 15, Note = "Walang galos!" });
            }
            Rewards.RemoveAll(r => r.Kind == RewardKind.Relic && r.Relic == null);
        }

        public bool CanTakePotion { get { return Potions.Any(p => p == null); } }

        /// <summary>Barya for skipping a card reward: keeping the deck lean is worth something.</summary>
        public int SkipBarya { get { return 8 + 2 * Act; } }

        public void ClaimReward(Reward r)
        {
            if (r.Claimed || Choice != null) return;
            switch (r.Kind)
            {
                case RewardKind.Barya: Barya += r.Amount; BaryaEarned += r.Amount; r.Claimed = true; break;
                case RewardKind.Potion:
                    if (!GainPotion(r.Potion)) { Notice = "Your potion slots are full. Drink or discard one first."; return; }
                    r.Claimed = true; break;
                case RewardKind.Relic: GainRelic(r.Relic); r.Claimed = true; break;
                case RewardKind.Cards:
                    Choice = new ChoiceRequest
                    {
                        Prompt = "Choose a card to add to your deck, or skip it for " + SkipBarya + " Barya.", Options = r.Cards, Min = 0, Max = 1,
                        OnDone = picked =>
                        {
                            if (picked.Count == 0) { Barya += SkipBarya; r.Claimed = true; Notice = "You leave the cards and pocket " + SkipBarya + " Barya."; return; }
                            Deck.Add(picked[0]); r.Claimed = true;
                            Notice = picked[0].Name + " added to your deck.";
                        }
                    };
                    break;
                case RewardKind.BossRelic: break; // use ChooseBossRelic
            }
        }

        public void ChooseBossRelic(Reward r, RelicDef relic)
        {
            if (r.Claimed || r.Kind != RewardKind.BossRelic) return;
            GainRelic(relic); r.Claimed = true;
        }

        public void LeaveRewards()
        {
            if (Choice != null) return;
            if (combatKind == CombatKind.Boss) { NextAct(); return; }
            ReturnToMap();
        }

        void NextAct()
        {
            Act++;
            Combat = null;
            Buff = null;                       // owner buffs end with the Act
            Player.Hp = Player.MaxHp;          // HP is restored at the start of the next Act
            if (Act <= 3)
            {
                Map = MapData.Generate(R, Act, Character.Id, Darkness);
                Current = null;
                Screen = Screen.Map;
                Notice = "Act " + Act + " begins. Your HP is restored.";
                MakeCheckpoint(null);
            }
            else
            {
                Notice = "You reach the Tarangkahan ng Pag-asa.";
                MakeCheckpoint("final");
                StartCombat(new List<EnemyDef> { EnemyDB.Get("hari_ng_manindot") }, CombatKind.Final);
            }
        }

        public void ResolveDeckChoice(List<CardInstance> picked)
        {
            var c = Choice;
            if (c == null) return;
            if (picked == null) picked = new List<CardInstance>();
            if (picked.Count < c.Min || picked.Count > c.Max) return;
            Choice = null;
            if (c.OnDone != null) c.OnDone(picked);
            if (Screen == Screen.Map && Choice == null) MakeCheckpoint(null);
        }

        // ======================= Rewards helpers =======================

        public List<CardInstance> RollCards(int n, int common, int uncommon, int rare)
        {
            var result = new List<CardInstance>();
            int guard = 0;
            while (result.Count < n && guard++ < 100)
            {
                int roll = R.Int(common + uncommon + rare);
                var rarity = roll < common ? Rarity.Common : roll < common + uncommon ? Rarity.Uncommon : Rarity.Rare;
                var def = R.Pick(CardDB.PoolOf(rarity));
                if (result.Any(c => c.Def == def)) continue;
                result.Add(new CardInstance(def));
            }
            return result;
        }

        /// <summary>Random unowned relic. Pass a rarity to force it (falls back to any rarity).</summary>
        public RelicDef RandomRelic(RelicRarity? rarity)
        {
            var pool = RelicDB.All.Values.Where(r => !HasRelic(r.Id) && r.Rarity != RelicRarity.Starter && r.Rarity != RelicRarity.Boss).ToList();
            if (pool.Count == 0) return null;
            RelicRarity want;
            if (rarity.HasValue) want = rarity.Value;
            else { int roll = R.Int(100); want = roll < 50 ? RelicRarity.Common : roll < 83 ? RelicRarity.Uncommon : RelicRarity.Rare; }
            var exact = pool.Where(r => r.Rarity == want).ToList();
            return R.Pick(exact.Count > 0 ? exact : pool);
        }

        public void GainRelic(RelicDef r)
        {
            if (r == null) { Barya += 50; Notice = "No relics remain: you gain 50 Barya instead."; return; }
            if (HasRelic(r.Id)) return;
            Relics.Add(r);
            if (r.Id == "tinapay") { Player.MaxHp += 7; Player.Hp += 7; }
            Notice = "Relic gained: " + r.Name + ".";
        }

        public bool GainPotion(PotionDef p)
        {
            for (int i = 0; i < Potions.Length; i++)
                if (Potions[i] == null) { Potions[i] = p; return true; }
            return false;
        }

        public bool TryAntingAnting()
        {
            var a = Relics.FirstOrDefault(r => r.Id == "anting_anting");
            if (a == null) return false;
            Relics.Remove(a);
            Player.Hp = Math.Max(1, Player.MaxHp * 30 / 100);
            return true;
        }

        /// <summary>HP loss outside combat (events). Can end the run.</summary>
        public void LoseHp(int n)
        {
            Player.Hp -= n;
            if (Player.Hp <= 0 && !TryAntingAnting()) { Player.Hp = 0; Screen = Screen.GameOver; }
        }

        public void HealOutOfCombat(int n) { Player.Hp = Math.Min(Player.MaxHp, Player.Hp + n); }

        public void AskRemoveCard(Action after)
        {
            var removable = Deck.ToList();
            if (removable.Count == 0) return;
            Choice = new ChoiceRequest
            {
                Prompt = "Choose a card to remove from your deck.", Options = removable, Min = 1, Max = 1,
                OnDone = p => { Deck.Remove(p[0]); Notice = p[0].Name + " removed."; if (after != null) after(); }
            };
        }

        public bool AskUpgradeCard(Action after)
        {
            var up = Deck.Where(c => c.CanUpgrade).ToList();
            if (up.Count == 0) return false;
            Choice = new ChoiceRequest
            {
                Prompt = "Choose a card to upgrade.", Options = up, Min = 1, Max = 1, PreviewUpgrade = true,
                OnDone = p => { p[0].Upgraded = true; Notice = p[0].Name + " upgraded."; if (after != null) after(); }
            };
            return true;
        }

        // ======================= Biyaya (rest) =======================

        public int RestHealAmount { get { return Player.MaxHp * (Darkness >= 4 ? 20 : 30) / 100; } }

        public void RestHeal()
        {
            HealOutOfCombat(RestHealAmount);
            Notice = "Pahinga: you rest and heal.";
            ReturnToMap();
        }

        public void RestUpgrade()
        {
            AskUpgradeCard(null);
            Screen = Screen.Map;
        }

        // Kampo ng Ermitanyo: the rest before each boss (floor 15) also has the hermit's stall, so every Act ends
        // with a chance to spend Barya on the boss fight. Leaving the stall returns to the fire to rest or upgrade.
        bool campShopUsed, inCampShop;
        public bool CampShopAvailable { get { return Screen == Screen.Rest && Current != null && Current.Floor == 15 && !campShopUsed && Choice == null; } }
        public bool InCampShop { get { return inCampShop; } }

        public void VisitCampShop()
        {
            if (!CampShopAvailable) return;
            campShopUsed = true; inCampShop = true;
            OpenShop();
        }

        // ======================= Kaloob ng Ermitanyo (merchant) =======================

        float PriceMult { get { return HasRelic("tungkod_ng_ermitanyo") ? 1.5f : 1f; } }
        int Price(int p) { return (int)(p * PriceMult); }
        public int RemovalPrice { get { return Price(75 + 25 * Removals); } }

        void OpenShop()
        {
            Shop.Clear(); ShopRemovalUsed = false; ShopUpgradeUsed = false;
            var attacks = CardDB.Pool.Where(c => c.Type == CardType.Attack && c.Rarity != Rarity.Rare).ToList();
            var others = CardDB.Pool.Where(c => c.Type != CardType.Attack && c.Rarity != Rarity.Rare).ToList();
            var rares = CardDB.PoolOf(Rarity.Rare);
            R.Shuffle(attacks); R.Shuffle(others);
            var cards = new List<CardDef> { attacks[0], attacks[1], others[0], others[1], R.Pick(rares) };
            foreach (var d in cards)
            {
                int p = d.Rarity == Rarity.Common ? 50 : d.Rarity == Rarity.Uncommon ? 75 : 150;
                Shop.Add(new ShopItem { Kind = ShopKind.Card, Card = new CardInstance(d), Price = Price(p) });
            }
            var relics = RelicDB.All.Values.Where(r => !HasRelic(r.Id) && r.Rarity != RelicRarity.Starter && r.Rarity != RelicRarity.Boss).ToList();
            R.Shuffle(relics);
            foreach (var r in relics.Take(3))
            {
                int p = r.Rarity == RelicRarity.Common ? 140 : r.Rarity == RelicRarity.Uncommon ? 180 : 230;
                Shop.Add(new ShopItem { Kind = ShopKind.Relic, Relic = r, Price = Price(p) });
            }
            for (int i = 0; i < 3; i++) Shop.Add(new ShopItem { Kind = ShopKind.Potion, Potion = R.Pick(PotionDB.All), Price = Price(40) });

            // Tawad: one card or relic is half price today, so every visit is worth a look.
            var onSale = R.Pick(Shop.Where(s => s.Kind != ShopKind.Potion).ToList());
            onSale.Sale = true; onSale.Price /= 2;
            Screen = Screen.Merchant;
        }

        /// <summary>Hasa (sharpen): pay to upgrade one card, once per visit.</summary>
        public int UpgradePrice { get { return Price(60 + 15 * (Act - 1)); } }

        public bool CanBuyUpgrade { get { return !ShopUpgradeUsed && Barya >= UpgradePrice && Choice == null && Deck.Any(c => c.CanUpgrade); } }

        public void BuyUpgrade()
        {
            if (!CanBuyUpgrade) return;
            int price = UpgradePrice;
            AskUpgradeCard(() => { Barya -= price; ShopUpgradeUsed = true; });
        }

        public void Buy(ShopItem item)
        {
            if (item.Sold || Barya < item.Price || Choice != null) return;
            if (item.Kind == ShopKind.Potion && !CanTakePotion) { Notice = "Your potion slots are full."; return; }
            Barya -= item.Price; item.Sold = true;
            switch (item.Kind)
            {
                case ShopKind.Card: Deck.Add(item.Card); Notice = item.Card.Name + " added to your deck."; break;
                case ShopKind.Relic: GainRelic(item.Relic); break;
                case ShopKind.Potion: GainPotion(item.Potion); Notice = "Bought " + item.Potion.Name + "."; break;
            }
        }

        public void BuyRemoval()
        {
            if (ShopRemovalUsed || Barya < RemovalPrice || Choice != null) return;
            int price = RemovalPrice;
            AskRemoveCard(() => { Barya -= price; Removals++; ShopRemovalUsed = true; });
        }

        // ======================= Bonus zone (treasure) =======================

        public void OpenChest()
        {
            if (TreasureOpened) return;
            TreasureOpened = true;
            GainRelic(TreasureRelic);
        }

        // Nakakandadong baul: a second, locked chest at the treasure floor. Every path passes floor 8, so it is a
        // mid-Act use for Barya even on a route with no merchant. It holds a random Common relic (unseen until opened).
        public RelicDef LockedRelic;
        public bool LockedOpened;
        public int LockedChestPrice { get { return Price(90 + 20 * (Act - 1)); } }
        public bool LockedChestOffered { get { return Screen == Screen.Treasure && TreasureOpened && LockedRelic != null && (LockedOpened || !HasRelic(LockedRelic.Id)); } }
        public bool CanOpenLocked { get { return LockedChestOffered && !LockedOpened && Barya >= LockedChestPrice && Choice == null; } }

        public void OpenLockedChest()
        {
            if (!CanOpenLocked) return;
            Barya -= LockedChestPrice; LockedOpened = true;
            GainRelic(LockedRelic);
        }

        // ======================= Sanctuaries =======================

        public bool CurrentIsHomeSanctuary { get { return Current != null && Current.SanctuaryOwner == Character.Id; } }

        public void SanctuaryAccept()
        {
            var owner = CharacterDB.Get(Current.SanctuaryOwner);
            if (CurrentIsHomeSanctuary)
            {
                Buff = owner.Id;
                Notice = owner.BuffName + " is active for the rest of this Act.";
            }
            else
            {
                // Proposed rule (GDD ch. 8): take the offering, accept the debuff.
                GainRelic(RandomRelic(null));
                Debuff = owner.Id; DebuffCombats = 3;
                Notice = "You take the offering. " + owner.DebuffName + " for your next 3 combats.";
            }
            ReturnToMap();
        }

        // ======================= Events =======================

        void OpenEvent()
        {
            // Events you have not met this run come first, so a run rarely repeats one.
            const int EventCount = 8;
            var fresh = Enumerable.Range(0, EventCount).Where(i => !seenEvents.Contains(i)).ToList();
            if (fresh.Count == 0) { seenEvents.Clear(); fresh = Enumerable.Range(0, EventCount).ToList(); }
            int which = R.Pick(fresh);
            seenEvents.Add(which);
            var ev = new EventScene();
            if (which >= 3) { OpenMoreEvents(which, ev); Event = ev; Screen = Screen.Event; return; }
            if (which == 0)
            {
                ev.Title = "Pulupot ng Baging";
                ev.Text = "Thorned vines wrap around a hidden chest.";
                ev.Options.Add(new EventOption { Label = "Hack through: lose 8 HP, gain 70 Barya.", Act = () => { Barya += 70; ev.Result = "The thorns bite, but the chest gives up its coins."; LoseHp(8); } });
                ev.Options.Add(new EventOption { Label = "Struggle free: add 1 Kapit, gain a random relic.", Act = () => { Deck.Add(new CardInstance(CardDB.Get("kapit"))); GainRelic(RandomRelic(null)); ev.Result = "You tear free with a relic, but a vine clings to you."; } });
                ev.Options.Add(new EventOption { Label = "Leave.", Act = () => ev.Result = "You leave the chest to the vines." });
            }
            else if (which == 1)
            {
                ev.Title = "Lumalamong Kumunoy";
                ev.Text = "Glittering treasure sinks slowly into the mire.";
                ev.Options.Add(new EventOption { Label = "Reach deep: lose 12 HP, gain an uncommon relic.", Act = () => { GainRelic(RandomRelic(RelicRarity.Uncommon)); ev.Result = "The mire pulls at you, but you pull out a relic."; LoseHp(12); } });
                ev.Options.Add(new EventOption { Label = "Reach shallow: gain 30 Barya.", Act = () => { Barya += 30; ev.Result = "You grab a few coins before they sink."; } });
                ev.Options.Add(new EventOption { Label = "Walk around.", Act = () => ev.Result = "You walk around the mire." });
            }
            else
            {
                ev.Title = "Tagapag Bantay";
                ev.Text = "A silent guardian blocks the road.";
                ev.Options.Add(new EventOption
                {
                    Label = "Fight it (60 HP): gain a relic and 40 Barya.",
                    Act = () => { ev.Result = "fight"; StartCombat(new List<EnemyDef> { EnemyDB.Get("tagapag_bantay") }, CombatKind.Guardian); }
                });
                ev.Options.Add(new EventOption { Label = "Pay tribute: lose 50 Barya and pass.", Enabled = Barya >= 50, Act = () => { Barya -= 50; ev.Result = "The guardian accepts your tribute and steps aside."; } });
                bool homeActive = Buff == Character.Id;
                ev.Options.Add(new EventOption
                {
                    Label = "Show your Home Sanctuary buff: pass freely and upgrade 1 card." + (homeActive ? "" : " (needs an active Home Sanctuary buff)"),
                    Enabled = homeActive,
                    Act = () => { ev.Result = "The guardian bows to your sanctuary's mark."; AskUpgradeCard(null); }
                });
            }
            Event = ev;
            Screen = Screen.Event;
        }

        void OpenMoreEvents(int which, EventScene ev)
        {
            switch (which)
            {
                case 3:
                    ev.Title = "Sugal ng Tikbalang";
                    ev.Text = "A Tikbalang squats by the road, flipping a coin. \"Taya ka?\" it grins.";
                    ev.Options.Add(new EventOption
                    {
                        Label = "Bet 40 Barya: an even chance to win 100.", Enabled = Barya >= 40,
                        Act = () =>
                        {
                            Barya -= 40;
                            if (R.Chance(0.5)) { Barya += 100; BaryaEarned += 100; ev.Result = "The coin lands your way. The Tikbalang laughs and pays 100 Barya."; }
                            else ev.Result = "The coin lands wrong. The Tikbalang gallops off with your 40 Barya.";
                        }
                    });
                    ev.Options.Add(new EventOption
                    {
                        Label = "Bet your blood: lose 6 HP, an even chance at a relic.",
                        Act = () =>
                        {
                            bool win = R.Chance(0.5);
                            ev.Result = win ? "You win. The Tikbalang tosses you a trinket." : "You lose. The Tikbalang licks the cut and leaves.";
                            if (win) GainRelic(RandomRelic(null));
                            LoseHp(6);
                        }
                    });
                    ev.Options.Add(new EventOption { Label = "Walk on.", Act = () => ev.Result = "You keep your coins and your blood." });
                    break;

                case 4:
                    ev.Title = "Ang Albularyo";
                    ev.Text = "An old healer tends a fire of herbs. She looks at your wounds, then at your coin pouch.";
                    ev.Options.Add(new EventOption
                    {
                        Label = "Hilot: pay 35 Barya, heal 20 HP.", Enabled = Barya >= 35,
                        Act = () => { Barya -= 35; HealOutOfCombat(20); ev.Result = "Her hands are rough and warm. The pain fades."; }
                    });
                    ev.Options.Add(new EventOption
                    {
                        Label = "Tawas: pay 60 Barya, remove a card from your deck.", Enabled = Barya >= 60 && Deck.Count > 0,
                        Act = () => { Barya -= 60; ev.Result = "She reads the wax and draws something out of you."; AskRemoveCard(null); }
                    });
                    ev.Options.Add(new EventOption { Label = "Thank her and go.", Act = () => ev.Result = "She nods and returns to her fire." });
                    break;

                case 5:
                    {
                        ev.Title = "Naligaw na Mangangalakal";
                        ev.Text = "A lost trader sits on his pack. \"Anything, for anything. I just want to go home.\"";
                        var sellable = Relics.Where(r => r.Rarity != RelicRarity.Starter && r.Rarity != RelicRarity.Boss).ToList();
                        ev.Options.Add(new EventOption
                        {
                            Label = "Buy a sealed bundle: 70 Barya for a random relic.", Enabled = Barya >= 70,
                            Act = () => { Barya -= 70; GainRelic(RandomRelic(null)); ev.Result = "You cut the twine. Something old and useful is inside."; }
                        });
                        ev.Options.Add(new EventOption
                        {
                            Label = sellable.Count > 0 ? "Sell " + sellable[sellable.Count - 1].Name + " for 120 Barya." : "Sell a relic for 120 Barya (you have none to sell).",
                            Enabled = sellable.Count > 0,
                            Act = () =>
                            {
                                var r = sellable[sellable.Count - 1];
                                Relics.Remove(r); Barya += 120; BaryaEarned += 120;
                                ev.Result = "He weighs " + r.Name + " in his hand and pays without haggling.";
                            }
                        });
                        ev.Options.Add(new EventOption { Label = "Point him home.", Act = () => ev.Result = "He thanks you and limps away." });
                        break;
                    }

                case 6:
                    ev.Title = "Batis ng Diwata";
                    ev.Text = "A spring glows under the roots. Coins shine at the bottom, offerings from others before you.";
                    ev.Options.Add(new EventOption { Label = "Drink: heal 12 HP.", Act = () => { HealOutOfCombat(12); ev.Result = "The water is cold and tastes of moonlight."; } });
                    ev.Options.Add(new EventOption
                    {
                        Label = "Offer 30 Barya: upgrade a card.", Enabled = Barya >= 30 && Deck.Any(c => c.CanUpgrade),
                        Act = () => { Barya -= 30; ev.Result = "The coins sink, and something in your deck sharpens."; AskUpgradeCard(null); }
                    });
                    ev.Options.Add(new EventOption
                    {
                        Label = "Bathe: +6 Max HP, but a Kapit clings to you.",
                        Act = () => { Player.MaxHp += 6; Player.Hp += 6; Deck.Add(new CardInstance(CardDB.Get("kapit"))); ev.Result = "You rise stronger. A cold hand stays on your shoulder."; }
                    });
                    break;

                default:
                    ev.Title = "Bulong sa Dilim";
                    ev.Text = "Something in the dark knows your name. It offers to teach you, for a price.";
                    ev.Options.Add(new EventOption
                    {
                        Label = "Listen: choose a rare card, lose 7 Max HP.",
                        Act = () =>
                        {
                            Player.MaxHp = Math.Max(1, Player.MaxHp - 7); Player.Hp = Math.Min(Player.Hp, Player.MaxHp);
                            ev.Result = "The whisper settles into your hands.";
                            Choice = new ChoiceRequest
                            {
                                Prompt = "Choose a rare card to learn.", Options = RollCards(3, 0, 0, 100), Min = 1, Max = 1,
                                OnDone = p => { Deck.Add(p[0]); Notice = p[0].Name + " added to your deck."; }
                            };
                        }
                    });
                    ev.Options.Add(new EventOption
                    {
                        Label = "Pay it 45 Barya instead: gain an uncommon relic.", Enabled = Barya >= 45,
                        Act = () => { Barya -= 45; GainRelic(RandomRelic(RelicRarity.Uncommon)); ev.Result = "The voice takes the coins and leaves a gift."; }
                    });
                    ev.Options.Add(new EventOption { Label = "Cover your ears.", Act = () => ev.Result = "The whisper fades." });
                    break;
            }
        }

        public void ChooseEventOption(EventOption o)
        {
            if (Event == null || Event.Resolved || !o.Enabled || Choice != null) return;
            o.Act();
        }

        // ======================= Scoring (Kaluluwa suggestion) =======================

        public int Kaluluwa { get { return FloorsCleared * 2 + ElitesDefeated * 5 + BossesDefeated * 25 + (Screen == Screen.Victory ? 50 : 0) + BaryaSouls; } }

        /// <summary>Barya still in the purse when the run ends is offered to the dead: 1 Kaluluwa per 25. Spending it during
        /// the run is always worth more, but leftover coins are never simply wasted.</summary>
        public const int BaryaPerSoul = 25;
        public int BaryaSouls { get { return Barya / BaryaPerSoul; } }
    }
}
