// Plays thousands of runs with a simple bot to catch crashes and check balance. Not part of the Unity project.
// Build: mcs -out:sim.exe Tools/Simulator/Simulator.cs Assets/Tapik/Scripts/Core/*.cs
using System;
using System.Collections.Generic;
using System.Linq;
using Tapik.Core;

static class Sim
{
    static Rng bot;

    static int Main(string[] args)
    {
        int runs = args.Length > 0 ? int.Parse(args[0]) : 600;
        bot = new Rng(12345);
        var wins = new Dictionary<string, int>(); var acts = new Dictionary<string, List<int>>();
        var deaths = new Dictionary<string, int>();
        int crashes = 0;
        var econGained = new List<int>(); var econSpent = new List<int>(); var econLeft = new List<int>(); var econShops = new List<int>(); var econActs = new List<int>();
        for (int i = 0; i < runs; i++)
        {
            var ch = CharacterDB.All[i % CharacterDB.All.Count];
            var run = new Run();
            try
            {
                run.Start(ch, i % 6 == 5 ? 5 : 0, 1000 + i);
                int steps = 0, prevB = run.Barya, gained = 0, spent = 0, shops = 0; Screen prevS = run.Screen;
                while (run.Screen != Screen.GameOver && run.Screen != Screen.Victory)
                {
                    if (++steps > 20000) throw new Exception("Run stuck on " + run.Screen);
                    Step(run);
                    int d = run.Barya - prevB; if (d > 0) gained += d; else spent -= d; prevB = run.Barya;
                    if (run.Screen == Screen.Merchant && prevS != Screen.Merchant) shops++;
                    prevS = run.Screen;
                }
                econGained.Add(gained); econSpent.Add(spent); econLeft.Add(run.Barya); econShops.Add(shops); econActs.Add(run.Act);
                if (!wins.ContainsKey(ch.Id)) { wins[ch.Id] = 0; acts[ch.Id] = new List<int>(); }
                if (run.Screen == Screen.Victory) wins[ch.Id]++;
                acts[ch.Id].Add(run.Act);
                if (run.Screen == Screen.GameOver && run.Combat != null)
                {
                    string killer = string.Join("+", run.Combat.Enemies.Where(e => !e.Dead).Select(e => e.Name).ToArray());
                    deaths[killer] = (deaths.ContainsKey(killer) ? deaths[killer] : 0) + 1;
                }
            }
            catch (Exception ex)
            {
                crashes++;
                if (crashes <= 5) Console.WriteLine("CRASH (" + ch.Id + ", seed " + (1000 + i) + ", screen " + run.Screen + "): " + ex);
            }
        }
        Console.WriteLine("Runs: " + runs + "  crashes: " + crashes);
        foreach (var k in wins.Keys)
            Console.WriteLine(string.Format("{0,-12} wins {1,3}  avg act reached {2:0.00}", k, wins[k], acts[k].Average()));
        Console.WriteLine(string.Format("Barya per run: earned {0:0} (plus 99 at start), spent {1:0} ({2:0}%), left at the end {3:0}; merchants visited {4:0.0}; runs with no merchant {5:0}%",
            econGained.Average(), econSpent.Average(), 100.0 * econSpent.Sum() / Math.Max(1, econGained.Sum() + 99.0 * econGained.Count), econLeft.Average(), econShops.Average(), 100.0 * econShops.Count(s => s == 0) / econShops.Count));
        Console.WriteLine("Top killers: " + string.Join(", ", deaths.OrderByDescending(kv => kv.Value).Take(8).Select(kv => kv.Key + "=" + kv.Value).ToArray()));
        int saveBad = SaveCheck(Math.Min(runs, 300));
        return crashes == 0 && saveBad == 0 ? 0 : 1;
    }

    static List<CardInstance> PickChoice(ChoiceRequest c)
    {
        int n = c.Max == 0 ? 0 : bot.Range(c.Min, c.Max);
        var opts = new List<CardInstance>(c.Options);
        bot.Shuffle(opts);
        return opts.Take(n).ToList();
    }

    static void Step(Run run)
    {
        if (run.Choice != null) { run.ResolveDeckChoice(PickChoice(run.Choice)); return; }
        switch (run.Screen)
        {
            case Screen.Boon: run.ChooseBoon(bot.Pick(run.Boons)); break;
            case Screen.Map:
                {
                    var nodes = run.AvailableNodes();
                    if (run.Current != null && run.Current.Type == NodeType.Boss) throw new Exception("On map after boss");
                    run.EnterNode(bot.Pick(nodes));
                    break;
                }
            case Screen.Combat:
                {
                    var c = run.Combat;
                    if (c.Pending != null) { run.ResolveCombatChoice(PickChoice(c.Pending)); return; }
                    if (c.Turn > 300) throw new Exception("Combat too long");
                    for (int s = 0; s < 3; s++)
                        if (run.Potions[s] != null && run.Player.Hp < run.Player.MaxHp / 3) { run.UsePotion(s, c.Alive.FirstOrDefault()); return; }
                    string why;
                    var playable = c.Hand.Where(h => c.CanPlay(h, out why)).ToList();
                    if (playable.Count == 0) { run.EndTurn(); return; }
                    // prefer attacks when no enemy attacks; else defense first
                    bool threat = c.AnyEnemyIntendsAttack() && run.Player.Block < c.Alive.Sum(e => e.Intent != null && e.Intent.IsAttack ? c.PreviewEnemyHit(e) * e.Intent.Hits : 0);
                    var pick = playable.OrderBy(h => threat ? (h.Def.Type == CardType.Defense ? 0 : 1) : (h.Def.Type == CardType.Attack ? 0 : 1)).First();
                    var target = c.Alive.OrderBy(e => e.Hp).First();
                    run.PlayCard(pick, target);
                    break;
                }
            case Screen.Rewards:
                foreach (var r in run.Rewards.ToList())
                {
                    if (r.Claimed) continue;
                    if (r.Kind == RewardKind.BossRelic) run.ChooseBossRelic(r, bot.Pick(r.RelicChoices));
                    else if (r.Kind == RewardKind.Potion && !run.CanTakePotion) continue;
                    else run.ClaimReward(r);
                    if (run.Choice != null) return;
                }
                run.LeaveRewards();
                break;
            case Screen.Rest:
                if (run.CampShopAvailable && bot.Chance(0.85)) { run.VisitCampShop(); break; }
                if (run.Player.Hp < run.Player.MaxHp * 0.6 || !run.Deck.Any(d => d.CanUpgrade)) run.RestHeal(); else run.RestUpgrade();
                break;
            case Screen.Merchant:
                {
                    var affordable = run.Shop.Where(s => !s.Sold && s.Price <= run.Barya && (s.Kind != ShopKind.Potion || run.CanTakePotion)).ToList();
                    if (affordable.Count > 0 && bot.Chance(0.7)) run.Buy(bot.Pick(affordable));
                    else if (!run.ShopRemovalUsed && run.Barya >= run.RemovalPrice && bot.Chance(0.5)) run.BuyRemoval();
                    else if (run.CanBuyUpgrade && bot.Chance(0.4)) run.BuyUpgrade();
                    else run.ReturnToMap();
                    break;
                }
            case Screen.Treasure:
                run.OpenChest();
                if (run.CanOpenLocked && bot.Chance(0.6)) run.OpenLockedChest();
                run.ReturnToMap(); break;
            case Screen.Sanctuary:
                if (run.CurrentIsHomeSanctuary || bot.Chance(0.3)) run.SanctuaryAccept(); else run.ReturnToMap();
                break;
            case Screen.Event:
                if (run.Event.Resolved) { run.ReturnToMap(); break; }
                run.ChooseEventOption(bot.Pick(run.Event.Options.Where(o => o.Enabled).ToList()));
                break;
        }
    }

    // ---------------- Save / load check ----------------
    // Plays the same seed twice: straight through, and reloading from Run.Checkpoint every time it changes
    // (as if the player quit and came back at every possible moment). Both must end in exactly the same state.

    static string Fingerprint(Run r)
    {
        return r.Screen + " act " + r.Act + " floors " + r.FloorsCleared + " hp " + r.Player.Hp + "/" + r.Player.MaxHp + " barya " + r.Barya
            + " deck " + string.Join(",", r.Deck.Select(c => c.Def.Id + (c.Upgraded ? "+" : "")).ToArray())
            + " relics " + string.Join(",", r.Relics.Select(x => x.Id).ToArray());
    }

    static string PlayOnce(CharacterDef ch, int dark, int seed, bool reload, out int reloads)
    {
        bot = new Rng(seed * 31 + 7);
        reloads = 0;
        var run = new Run();
        run.Start(ch, dark, seed);
        string last = run.Checkpoint;
        int steps = 0;
        while (run.Screen != Screen.GameOver && run.Screen != Screen.Victory)
        {
            if (++steps > 20000) return "STUCK on " + run.Screen;
            Step(run);
            if (reload && run.Checkpoint != null && run.Checkpoint != last)
            {
                last = run.Checkpoint;
                var loaded = Run.Load(last);
                if (loaded == null) return "LOAD FAILED at " + run.Screen;
                run = loaded; reloads++;
                last = run.Checkpoint;
            }
        }
        return Fingerprint(run);
    }

    static int SaveCheck(int count)
    {
        int bad = 0, total = 0;
        for (int i = 0; i < count; i++)
        {
            var ch = CharacterDB.All[i % CharacterDB.All.Count];
            int dark = i % 6 == 5 ? 5 : 0, seed = 5000 + i, n;
            string a = PlayOnce(ch, dark, seed, false, out n), b = PlayOnce(ch, dark, seed, true, out n);
            total += n;
            if (a != b)
            {
                bad++;
                if (bad <= 3) Console.WriteLine("SAVE MISMATCH (" + ch.Id + ", seed " + seed + ")\n  plain:  " + a + "\n  reload: " + b);
            }
        }
        Console.WriteLine("Save/load: " + count + " runs replayed with " + total + " reloads, " + bad + " mismatches");
        return bad;
    }
}
