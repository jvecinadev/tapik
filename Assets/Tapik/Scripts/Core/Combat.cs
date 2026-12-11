// Turn-based card combat (GDD chapter 5).
using System;
using System.Collections.Generic;
using System.Linq;

namespace Tapik.Core
{
    public enum CombatKind { Normal, Elite, Boss, Guardian, Final }

    public enum CombatEventKind { EnemyAct, Attack, Hit, Block, Heal, Status, Death, Summon }

    /// <summary>A record of something that happened, in order, so a UI can replay it as animation.
    /// Rules never read these; the UI clears <see cref="Combat.Events"/> before an action and replays it after.</summary>
    public class CombatEvent
    {
        public CombatEventKind Kind;
        public Combatant Actor, Target;   // Actor may be null (cards, Sugat, relics)
        public int Amount, Blocked;       // HP lost / healed / Kalasag gained / stacks; Kalasag that absorbed a hit
        public Status Status;
    }

    public class Combat
    {
        public const int HandLimit = 10;
        public const int MaxEnemies = 4;   // boss + up to 3 summons

        public readonly Run Run;
        public readonly Rng R;
        public readonly CombatKind Kind;
        public Combatant Player { get { return Run.Player; } }
        public readonly List<Enemy> Enemies = new List<Enemy>();
        public readonly List<CardInstance> DrawPile = new List<CardInstance>();   // top = last element
        public readonly List<CardInstance> Hand = new List<CardInstance>();
        public readonly List<CardInstance> Discard = new List<CardInstance>();
        public readonly List<CardInstance> ExhaustPile = new List<CardInstance>();
        public readonly List<string> LogLines = new List<string>();

        public int Energy, Turn, BonusBarya;
        public bool Over, Won;
        public ChoiceRequest Pending;

        // per-turn / per-combat trackers
        int attacksThisTurn, cardsThisTurn;
        bool zeroCostDrawUsed, utilityFreeUsed, sugatTurnBonusUsed, sugatRelicUsed, asinUsed;
        int pendingBonusDamage;   // added to the first hit of the current Attack card
        bool halfDamageThisCard;

        public Combat(Run run, List<EnemyDef> defs, CombatKind kind)
        {
            Run = run; R = run.R; Kind = kind;
            foreach (var d in defs) SpawnEnemy(d, false);
        }

        public void Log(string s)
        {
            LogLines.Add(s);
            if (LogLines.Count > 60) LogLines.RemoveAt(0);
        }

        /// <summary>Replay log for the UI (capped, so headless runs that never clear it stay small).</summary>
        public readonly List<CombatEvent> Events = new List<CombatEvent>();

        void Emit(CombatEventKind kind, Combatant actor, Combatant target, int amount = 0, int blocked = 0, Status status = Status.Lakas)
        {
            if (Events.Count > 300) Events.RemoveRange(0, 100);
            Events.Add(new CombatEvent { Kind = kind, Actor = actor, Target = target, Amount = amount, Blocked = blocked, Status = status });
        }

        public IEnumerable<Enemy> Alive { get { return Enemies.Where(e => !e.Dead); } }
        bool Has(string relic) { return Run.HasRelic(relic); }
        bool CharIs(string id) { return Run.Character.Id == id; }

        Enemy SpawnEnemy(EnemyDef d, bool minion)
        {
            int hp = d.Hp;
            bool boss = d.Kind == EnemyKind.Boss || d.Kind == EnemyKind.Final;
            if (Run.Darkness >= 2) hp = hp * 110 / 100;
            if (Run.Darkness >= 5 && boss) hp = hp * 115 / 100;
            var e = new Enemy { Def = d, Name = d.Name, Hp = hp, MaxHp = hp, Minion = minion };
            if (Run.Darkness >= 5 && boss) e.Add(Status.Lakas, 2);
            Enemies.Add(e);
            return e;
        }

        // ======================= Flow =======================

        public void Start()
        {
            Player.Block = 0;
            Player.Statuses.Clear();
            foreach (var c in Run.Deck) DrawPile.Add(c.Clone());
            R.Shuffle(DrawPile);
            // Una (Innate) cards go on top.
            var innate = DrawPile.Where(c => c.Has(CardFlags.Innate)).ToList();
            foreach (var c in innate) { DrawPile.Remove(c); DrawPile.Add(c); }

            Log("Combat begins!");
            // ---- relics, sanctuary buffs and visitor debuffs ----
            if (Has("itim_na_kanin")) GainBlockRaw(4, "Itim na Kanin");
            if (Has("lubid_ng_tikbalang")) Player.Add(Status.Lakas, 1);
            if (Has("agimat") && Kind == CombatKind.Elite) Player.Add(Status.Lakas, 1);
            if (Has("perlas_ng_magindara")) Heal(2);
            if (Has("mutya_ng_kagubatan")) AddTempCards("hilo", 1, true);
            if (Run.Buff == "kapre") GainBlockRaw(8, "Usok at Yanig");
            if (Run.Debuff == "kapre") { Log("Nasasakal: lose 3 HP."); LoseHp(3); }
            foreach (var e in Enemies)
            {
                if (Has("salakot_ni_nuno")) e.Add(Status.Hina, 1);
                if (Has("korona_ng_diwata")) e.Add(Status.Lakas, 1);
                if (Run.Debuff == "nuno") e.Add(Status.Lakas, 1);
                e.Intent = e.Def.Next(this, e);
            }
            if (!Over) StartPlayerTurn();
        }

        void StartPlayerTurn()
        {
            Turn++;
            // Kalasag is removed, unless retained.
            Player.Block = CharIs("kapre") ? Math.Min(Player.Block, 10) : 0;
            Player.Clear(Status.Tinik);
            foreach (var c in Hand) c.FreeThisTurn = false;

            // Sugat ticks at the start of its owner's turn.
            int sugat = Player.Get(Status.Sugat);
            if (sugat > 0)
            {
                Log("Sugat: you lose " + sugat + " HP.");
                Player.Add(Status.Sugat, -1);
                LoseHp(sugat);
                if (Over) return;
            }

            attacksThisTurn = cardsThisTurn = 0;
            zeroCostDrawUsed = utilityFreeUsed = sugatTurnBonusUsed = false;

            Energy = 3 + Run.Relics.Count(r => r.Rarity == RelicRarity.Boss);
            if (Turn == 1 && Run.Debuff == "magindara") Energy -= 1;

            int draw = 5;
            if (Run.Buff == "tikbalang") draw += 1;
            if (Turn == 1)
            {
                if (Has("kandila")) draw += 1;
                if (Run.Buff == "sigbin") draw += 1;
                if (Run.Buff == "nuno") draw += 2;
            }
            Draw(draw);
            if (Turn == 1 && Has("buntot_ng_sigbin"))
                for (int i = 0; i < 2; i++) AddToHand(new CardInstance(CardDB.Get("kuko")));
            Log("--- Turn " + Turn + " ---");
        }

        public void EndTurn()
        {
            if (Over || Pending != null) return;
            // End of turn: Sumpa hurts, Itago stays, Mawawala exhausts, the rest is discarded.
            foreach (var c in Hand.ToList())
            {
                if (c.Def.Id == "sumpa") { Log("Sumpa: lose 2 HP."); LoseHp(2); if (Over) return; }
                c.FreeThisTurn = false;
                if (c.Has(CardFlags.Ethereal)) { Hand.Remove(c); ExhaustPile.Add(c); }
                else if (!c.Has(CardFlags.Retain)) { Hand.Remove(c); Discard.Add(c); }
            }
            Player.Decay(Status.Hina); Player.Decay(Status.Mahina); Player.Decay(Status.Marupok);
            Player.Clear(Status.NakaUgat);

            // ---- enemy turn, left to right ----
            foreach (var e in Enemies.ToList())
            {
                if (e.Dead || Over) continue;
                e.Block = 0;
                e.Clear(Status.Lumutang);
                int s = e.Get(Status.Sugat);
                if (s > 0)
                {
                    e.Add(Status.Sugat, -1);
                    DamageEnemy(e, s, true, false, "Sugat");
                    if (e.Dead || Over) continue;
                }
                if (e.Get(Status.Stun) > 0)
                {
                    e.Clear(Status.Stun);
                    Log(e.Name + " is stunned and skips its action.");
                }
                else
                {
                    Emit(CombatEventKind.EnemyAct, e, null);
                    ExecuteMove(e, e.Intent);
                }
                if (Over) return;
                e.Turn++;
                if (!e.Dead) e.Intent = e.Def.Next(this, e);
                e.Decay(Status.Hina); e.Decay(Status.Mahina); e.Decay(Status.Marupok);
            }
            if (!Over) StartPlayerTurn();
        }

        void ExecuteMove(Enemy e, Move m)
        {
            Log(e.Name + " uses " + m.Name + ".");
            if (m.IsAttack)
                for (int i = 0; i < m.Hits && !e.Dead && !Over; i++) EnemyAttack(e, m.Damage);
            if (e.Get(Status.Linlang) > 0 && m.IsAttack) e.Clear(Status.Linlang);
            if (!Over && !e.Dead && m.Fx != null) m.Fx(this, e);
        }

        // ======================= Player actions =======================

        public int CostOf(CardInstance c)
        {
            if (c.Has(CardFlags.Unplayable)) return -1;
            int cost = c.BaseCost;
            if (c.FreeThisTurn) cost = 0;
            if (CharIs("nuno") && c.Def.Type == CardType.Utility && !utilityFreeUsed) cost = 0;
            if (Run.Debuff == "tikbalang" && cardsThisTurn == 0) cost += 1;
            return cost;
        }

        public bool CanPlay(CardInstance c, out string reason)
        {
            reason = null;
            if (Over) { reason = "Combat is over."; return false; }
            if (Pending != null) { reason = "Finish your choice first."; return false; }
            if (!Hand.Contains(c)) { reason = "Not in hand."; return false; }
            if (c.Has(CardFlags.Unplayable)) { reason = "Unplayable."; return false; }
            if (c.Def.Type == CardType.Attack && Player.Get(Status.NakaUgat) > 0) { reason = "Naka-ugat: no Attacks this turn."; return false; }
            if (c.Def.Type == CardType.Utility && Turn == 1 && Run.Debuff == "sigbin") { reason = "Kagat ng Dilim: no Utility cards on the first turn."; return false; }
            if (CostOf(c) > Energy) { reason = "Not enough Energy."; return false; }
            return true;
        }

        public bool PlayCard(CardInstance card, Enemy target)
        {
            string why;
            if (!CanPlay(card, out why)) { Log(why); return false; }
            if (card.Def.Target == TargetMode.Enemy && (target == null || target.Dead)) target = Alive.FirstOrDefault();
            if (card.Def.Target == TargetMode.Enemy && target == null) return false;

            int cost = CostOf(card);
            Energy -= cost;
            Hand.Remove(card);
            bool isAttack = card.Def.Type == CardType.Attack;
            if (isAttack)
            {
                pendingBonusDamage = 0;
                if (Has("asin") && !asinUsed) { pendingBonusDamage += 6; asinUsed = true; }
                if (Run.Buff == "sigbin" && attacksThisTurn == 0) pendingBonusDamage += 3;
                halfDamageThisCard = Run.Debuff == "mambabarang" && attacksThisTurn == 0;
            }
            if (CharIs("nuno") && card.Def.Type == CardType.Utility) utilityFreeUsed = true;
            cardsThisTurn++;
            Log("You play " + card.Name + ".");

            if (card.Def.Effect != null) card.Def.Effect(this, card, target);
            pendingBonusDamage = 0; halfDamageThisCard = false;
            card.FreeThisTurn = false;

            if (card.Has(CardFlags.Exhaust)) ExhaustPile.Add(card); else Discard.Add(card);

            if (Over) return true;
            if (isAttack)
            {
                attacksThisTurn++;
                if (attacksThisTurn == 3)
                {
                    if (CharIs("tikbalang")) { Energy += 1; Log("Ratsada: +1 Energy."); }
                    if (Has("pamaypay")) GainBlockRaw(4, "Pamaypay");
                }
            }
            if (card.Def.Type == CardType.Defense && CharIs("magindara")) Heal(1);
            if (cost == 0 && CharIs("sigbin") && !zeroCostDrawUsed) { zeroCostDrawUsed = true; Draw(1); }
            return true;
        }

        public bool UsePotion(int slot, Enemy target)
        {
            if (Over || Pending != null) return false;
            var p = Run.Potions[slot];
            if (p == null) return false;
            if (p.NeedsTarget && (target == null || target.Dead)) target = Alive.FirstOrDefault();
            Run.Potions[slot] = null;
            Log("You drink " + p.Name + ".");
            switch (p.Id)
            {
                case "salabat": Heal(15); break;
                case "lambanog": Player.Add(Status.Lakas, 2); break;
                case "tawas":
                    foreach (var s in Player.Statuses.Keys.ToList()) if (StatusInfo.IsDebuff(s)) Player.Clear(s);
                    GainBlock(8); break;
                case "langis_ng_niyog": GainBlock(12); break;
                case "gayuma": Apply(target, Status.Hina, 3); Apply(target, Status.Mahina, 3); break;
            }
            return true;
        }

        public void ResolveChoice(List<CardInstance> picked)
        {
            var p = Pending;
            if (p == null) return;
            Pending = null;
            if (p.OnDone != null) p.OnDone(picked ?? new List<CardInstance>());
        }

        // ======================= Card effect API =======================

        public void Ask(string prompt, List<CardInstance> from, int min, int max, Action<List<CardInstance>> onDone)
        {
            Pending = new ChoiceRequest { Prompt = prompt, Options = new List<CardInstance>(from), Min = Math.Min(min, from.Count), Max = Math.Min(max, from.Count), OnDone = onDone };
        }

        public int CalcAttack(Combatant src, Combatant dst, int baseDamage)
        {
            double d = baseDamage + src.Get(Status.Lakas);
            if (src.Get(Status.Hina) > 0) d *= 0.75;
            if (dst != null && dst.Get(Status.Mahina) > 0) d *= 1.5;
            return Math.Max(0, (int)Math.Floor(d + 1e-9));
        }

        /// <summary>One hit of a player Attack card. Returns the HP damage actually dealt.</summary>
        public int Hit(Enemy t, int dmg, bool ignoreBlock = false)
        {
            if (t == null || t.Dead) t = Alive.FirstOrDefault();
            if (t == null) return 0;
            int d = CalcAttack(Player, t, dmg + pendingBonusDamage);
            pendingBonusDamage = 0;
            if (halfDamageThisCard) d /= 2;
            return DamageEnemy(t, d, ignoreBlock, true, null);
        }

        public void HitAll(int dmg)
        {
            int bonus = pendingBonusDamage;
            foreach (var e in Alive.ToList())
            {
                pendingBonusDamage = bonus;
                Hit(e, dmg);
            }
            pendingBonusDamage = 0;
        }

        int DamageEnemy(Enemy e, int d, bool ignoreBlock, bool isAttack, string source)
        {
            if (e.Dead) return 0;
            if (isAttack && e.Get(Status.Lumutang) > 0) d = Math.Min(d, 1);
            int absorbed = 0;
            if (!ignoreBlock)
            {
                absorbed = Math.Min(e.Block, d);
                e.Block -= absorbed; d -= absorbed;
            }
            int lost = Math.Min(d, e.Hp);
            e.Hp -= d;
            if (e.Hp < 0) e.Hp = 0;
            Log((source != null ? source + ": " : "") + e.Name + " takes " + lost + " damage.");
            Emit(CombatEventKind.Hit, null, e, lost, absorbed);
            if (e.Dead) { Emit(CombatEventKind.Death, null, e); OnEnemyDeath(e); }
            return lost;
        }

        void OnEnemyDeath(Enemy e)
        {
            Log(e.Name + " is defeated!");
            if (e.Stolen > 0) { Run.Barya += e.Stolen; Log("You recover " + e.Stolen + " Barya."); e.Stolen = 0; }
            if (e.IsBoss)
                foreach (var m in Enemies.Where(x => x.Minion && !x.Dead)) { m.Hp = 0; Log(m.Name + " flees."); }
            CheckVictory();
        }

        void CheckVictory()
        {
            if (Over || Alive.Any()) return;
            Over = true; Won = true; Pending = null;
            Log("Victory!");
            if (Has("yosi_ng_kapre")) Heal(6);
            if (Run.Buff == "magindara") Heal(3);
        }

        public void GainBlock(int n)
        {
            double b = n + Player.Get(Status.Liksi);
            if (Player.Get(Status.Marupok) > 0) b *= 0.75;
            GainBlockRaw(Math.Max(0, (int)Math.Floor(b + 1e-9)), null);
        }

        void GainBlockRaw(int n, string source)
        {
            Player.Block += n;
            Log((source != null ? source + ": " : "") + "You gain " + n + " Kalasag.");
            if (n > 0) Emit(CombatEventKind.Block, null, Player, n);
        }

        public void Heal(int n)
        {
            if (Run.Debuff == "magindara") n /= 2;
            int before = Player.Hp;
            Player.Hp = Math.Min(Player.MaxHp, Player.Hp + n);
            if (Player.Hp > before) { Log("You heal " + (Player.Hp - before) + " HP."); Emit(CombatEventKind.Heal, null, Player, Player.Hp - before); }
        }

        /// <summary>HP loss that ignores Kalasag (self-damage, Sugat, curses).</summary>
        public void LoseHp(int n)
        {
            if (n > 0) Emit(CombatEventKind.Hit, null, Player, n);
            Player.Hp -= n;
            CheckPlayerDeath();
        }

        void CheckPlayerDeath()
        {
            if (Player.Hp > 0 || Over) return;
            if (Run.TryAntingAnting()) { Log("Anting-anting shatters and saves you!"); return; }
            Player.Hp = 0;
            Over = true; Won = false; Pending = null;
            Log("You have fallen...");
        }

        public void Draw(int n)
        {
            for (int i = 0; i < n; i++)
            {
                if (DrawPile.Count == 0)
                {
                    if (Discard.Count == 0) return;
                    DrawPile.AddRange(Discard); Discard.Clear();
                    R.Shuffle(DrawPile);
                }
                var c = DrawPile[DrawPile.Count - 1];
                DrawPile.RemoveAt(DrawPile.Count - 1);
                AddToHand(c);
            }
        }

        public void AddToHand(CardInstance c)
        {
            if (Hand.Count >= HandLimit) { Discard.Add(c); Log("Hand is full: " + c.Name + " is discarded."); }
            else Hand.Add(c);
        }

        public List<CardInstance> PeekTop(int n)
        {
            if (DrawPile.Count < n && Discard.Count > 0)
            {
                // reshuffle the discard under the remaining draw pile
                var rest = new List<CardInstance>(Discard); Discard.Clear();
                R.Shuffle(rest);
                DrawPile.InsertRange(0, rest);
            }
            var top = new List<CardInstance>();
            for (int i = DrawPile.Count - 1; i >= 0 && top.Count < n; i--) top.Add(DrawPile[i]);
            return top;
        }

        public void Apply(Enemy t, Status s, int n)
        {
            if (t == null || t.Dead) t = Alive.FirstOrDefault();
            if (t == null) return;
            if (s == Status.Stun && t.IsBoss) { Log(t.Name + " is immune to Stun."); return; }
            if (s == Status.Sugat) n = SugatAmount(n);
            t.Add(s, n);
            Log(t.Name + " gains " + n + " " + s + ".");
            Emit(CombatEventKind.Status, null, t, n, 0, s);
        }

        public void ApplyAll(Status s, int n)
        {
            foreach (var e in Alive.ToList()) Apply(e, s, n);
        }

        int SugatAmount(int n)
        {
            if (CharIs("mambabarang") && !sugatTurnBonusUsed) { sugatTurnBonusUsed = true; n += 1; }
            if (Has("pulang_sinulid") && !sugatRelicUsed) { sugatRelicUsed = true; n += 3; }
            if (Run.Buff == "mambabarang") n = n * 3 / 2;
            return n;
        }

        public void RemoveBuffs(Enemy t)
        {
            if (t == null) return;
            foreach (var s in t.Statuses.Keys.ToList()) if (StatusInfo.IsBuff(s)) t.Clear(s);
            Log(t.Name + " loses its buffs.");
        }

        public void RemoveOnePlayerDebuff()
        {
            var s = Player.Statuses.Keys.Where(StatusInfo.IsDebuff).ToList();
            if (s.Count == 0) return;
            Player.Clear(s[0]);
            Log("Removed " + s[0] + ".");
        }

        public bool AnyEnemyIntendsAttack() { return Alive.Any(e => e.Intent != null && e.Intent.IsAttack); }

        // ======================= Enemy effect API =======================

        public int PreviewEnemyHit(Enemy e) { return e.Intent == null ? 0 : CalcAttack(e, Player, e.Intent.Damage); }

        public string IntentText(Enemy e)
        {
            var m = e.Intent;
            if (m == null) return "?";
            var parts = new List<string>();
            if (m.IsAttack) parts.Add("Attack " + PreviewEnemyHit(e) + (m.Hits > 1 ? " x" + m.Hits : ""));
            if (m.Note.Length > 0) parts.Add(m.Note);
            return m.Name + ": " + string.Join(", ", parts.ToArray());
        }

        void EnemyAttack(Enemy e, int dmg)
        {
            if (e.Get(Status.Linlang) > 0)
            {
                var others = Alive.Where(x => x != e).ToList();
                if (others.Count == 0) { Log(e.Name + "'s attack is misdirected and hits nothing."); return; }
                var o = R.Pick(others);
                Log(e.Name + "'s attack is misdirected at " + o.Name + "!");
                Emit(CombatEventKind.Attack, e, o);   // the lunge; the Hit event that follows carries the damage
                DamageEnemy(o, CalcAttack(e, o, dmg), false, true, null);
                return;
            }
            int d = CalcAttack(e, Player, dmg);
            int absorbed = Math.Min(Player.Block, d);
            Player.Block -= absorbed; d -= absorbed;
            if (d > 0) Log(e.Name + " hits you for " + d + ".");
            else Log("Your Kalasag absorbs the hit.");
            Emit(CombatEventKind.Attack, e, Player, d, absorbed);
            Player.Hp -= d;
            CheckPlayerDeath();
            int thorns = Player.Get(Status.Tinik);
            if (thorns > 0 && !e.Dead) DamageEnemy(e, thorns, false, false, "Kulam Doll");
        }

        public void EnemyBlock(Enemy e, int n)
        {
            if (e.Get(Status.Marupok) > 0) n = n * 3 / 4;
            e.Block += n;
            if (n > 0) Emit(CombatEventKind.Block, e, e, n);
        }

        public void EnemyBuff(Enemy e, Status s, int n) { e.Add(s, n); Emit(CombatEventKind.Status, e, e, n, 0, s); }
        public void HealEnemy(Enemy e, int n)
        {
            int before = e.Hp;
            e.Hp = Math.Min(e.MaxHp, e.Hp + n);
            if (e.Hp > before) Emit(CombatEventKind.Heal, e, e, e.Hp - before);
        }

        public void DebuffPlayer(Enemy src, Status s, int n)
        {
            Player.Add(s, n);
            Emit(CombatEventKind.Status, src, Player, n, 0, s);
            Log("You gain " + n + " " + s + ".");
            if (Has("bawang") && src != null && !src.Dead && StatusInfo.IsDebuff(s))
                DamageEnemy(src, 3, false, false, "Bawang");
        }

        public void AddTempCards(string id, int n, bool toDrawPile)
        {
            for (int i = 0; i < n; i++)
            {
                var c = new CardInstance(CardDB.Get(id));
                if (toDrawPile) DrawPile.Insert(R.Int(DrawPile.Count + 1), c); else Discard.Add(c);
            }
        }

        public void AddPermanentCurse(string id)
        {
            Run.Deck.Add(new CardInstance(CardDB.Get(id)));
            Discard.Add(new CardInstance(CardDB.Get(id)));
        }

        public void Summon(EnemyDef d)
        {
            if (Alive.Count() >= MaxEnemies) return;
            var e = SpawnEnemy(d, true);
            if (Run.Debuff == "nuno") e.Add(Status.Lakas, 1);
            e.Intent = d.Next(this, e);
            Log(d.Name + " appears!");
            Emit(CombatEventKind.Summon, null, e);
        }

        public void StealBarya(Enemy e, int n)
        {
            int taken = Math.Min(n, Run.Barya);
            Run.Barya -= taken; e.Stolen += taken;
            if (taken > 0) Log(e.Name + " steals " + taken + " Barya!");
        }

        /// <summary>Bakunawa's Lunok. The hand is usually empty on the enemy turn, so it falls back to the draw pile.</summary>
        public void ExhaustRandomCard()
        {
            var from = Hand.Count > 0 ? Hand : DrawPile;
            if (from.Count == 0) return;
            var c = from[R.Int(from.Count)];
            from.Remove(c); ExhaustPile.Add(c);
            Log("Bakunawa swallows " + c.Name + "!");
        }
    }
}
