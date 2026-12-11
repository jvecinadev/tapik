// Tapik: Balik ng Kadiliman — core types shared by every system.
// This folder (Core) has NO UnityEngine dependency, so the rules can be tested outside Unity.
using System;
using System.Collections.Generic;

namespace Tapik.Core
{
    /// <summary>The single source of randomness. SplitMix64 rather than System.Random so its whole state is one
    /// number: a saved run stores <see cref="State"/> and continues exactly where it left off.</summary>
    public class Rng
    {
        ulong s;
        public Rng(int seed) { s = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL; }
        public ulong State { get { return s; } set { s = value; } }

        ulong NextU64()
        {
            unchecked
            {
                ulong z = (s += 0x9E3779B97F4A7C15UL);
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        public double Next() { return (NextU64() >> 11) * (1.0 / 9007199254740992.0); }
        public int Int(int maxExclusive) { return maxExclusive <= 0 ? 0 : (int)(Next() * maxExclusive); }
        public int Range(int minInclusive, int maxInclusive) { return minInclusive + Int(maxInclusive - minInclusive + 1); }
        public bool Chance(double p) { return Next() < p; }
        public T Pick<T>(IList<T> list) { return list[Int(list.Count)]; }
        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Int(i + 1);
                T t = list[i]; list[i] = list[j]; list[j] = t;
            }
        }
    }

    /// <summary>Status effects (GDD 5.5). Tinik, Linlang and Lumutang are helper statuses for specific cards/enemies.</summary>
    public enum Status
    {
        Lakas,      // Strength
        Liksi,      // Dexterity
        Hina,       // Weak
        Mahina,     // Vulnerable
        Marupok,    // Frail
        Sugat,      // Wound (poison)
        Stun,
        NakaUgat,   // Rooted
        Lumutang,   // Multo: takes only 1 damage per hit
        Tinik,      // Kulam Doll: attackers take damage this turn
        Linlang     // Engkanto's Misdirection: next attack is redirected
    }

    public static class StatusInfo
    {
        public static bool IsDebuff(Status s)
        {
            switch (s)
            {
                case Status.Hina: case Status.Mahina: case Status.Marupok:
                case Status.Sugat: case Status.Stun: case Status.NakaUgat: case Status.Linlang:
                    return true;
            }
            return false;
        }

        public static bool IsBuff(Status s)
        {
            switch (s)
            {
                case Status.Lakas: case Status.Liksi: case Status.Lumutang: case Status.Tinik:
                    return true;
            }
            return false;
        }

        public static string Describe(Status s)
        {
            switch (s)
            {
                case Status.Lakas: return "Lakas: +1 Attack damage per stack.";
                case Status.Liksi: return "Liksi: +1 Kalasag from cards per stack.";
                case Status.Hina: return "Hina: deals 25% less Attack damage.";
                case Status.Mahina: return "Mahina: takes 50% more Attack damage.";
                case Status.Marupok: return "Marupok: gains 25% less Kalasag.";
                case Status.Sugat: return "Sugat: loses HP at the start of its turn, then 1 stack.";
                case Status.Stun: return "Stun: skips its next action.";
                case Status.NakaUgat: return "Naka-ugat: cannot play Attack cards this turn.";
                case Status.Lumutang: return "Lumutang: takes only 1 damage from each hit.";
                case Status.Tinik: return "Tinik: attackers take this much damage.";
                case Status.Linlang: return "Linlang: its next Attack is redirected.";
            }
            return s.ToString();
        }
    }

    public class Combatant
    {
        public string Name;
        public int Hp, MaxHp, Block;
        public readonly Dictionary<Status, int> Statuses = new Dictionary<Status, int>();

        public bool Dead { get { return Hp <= 0; } }
        public int Get(Status s) { int v; return Statuses.TryGetValue(s, out v) ? v : 0; }
        public void Add(Status s, int n)
        {
            int v = Get(s) + n;
            if (v <= 0) Statuses.Remove(s); else Statuses[s] = v;
        }
        public void Clear(Status s) { Statuses.Remove(s); }
        public void Decay(Status s) { if (Get(s) > 0) Add(s, -1); }
        public bool HasAnyDebuff()
        {
            foreach (var kv in Statuses) if (StatusInfo.IsDebuff(kv.Key) && kv.Value > 0) return true;
            return false;
        }
    }

    /// <summary>A pending card choice that the UI (or the simulator) must answer.</summary>
    public class ChoiceRequest
    {
        public string Prompt;
        public List<CardInstance> Options = new List<CardInstance>();
        public int Min, Max;
        public bool PreviewUpgrade;   // show the upgraded text (used by upgrade choices)
        public Action<List<CardInstance>> OnDone;
    }
}
