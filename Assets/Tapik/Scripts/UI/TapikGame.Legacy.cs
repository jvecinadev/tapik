// Pamana (legacy): the meta progression that makes every run count.
// Each run banks its Kaluluwa (souls) when it ends, won or lost. Souls buy permanent starting bonuses on the
// Pamana page; records (runs, wins, best score) are kept beside them. Everything is saved in PlayerPrefs.
// Core only sees the result through Run.ApplyLegacy, so the simulator and the rules stay untouched.
using System;
using Tapik.Core;
using UnityEngine;
using UnityEngine.UI;
using static Tapik.UI.UIKit;

namespace Tapik.UI
{
    public static class Legacy
    {
        public class Perk
        {
            public string Id, Name, English, Text, Icon;
            public int[] Costs;
            public int Max { get { return Costs.Length; } }
            public int Level { get { return PlayerPrefs.GetInt("tapik.perk." + Id, 0); } set { PlayerPrefs.SetInt("tapik.perk." + Id, value); } }
            public int NextCost { get { return Level < Max ? Costs[Level] : 0; } }
        }

        public static readonly Perk[] Perks =
        {
            new Perk { Id = "supot", Name = "Supot ng Ninuno", English = "Ancestor's purse", Text = "Start each run with +20 Barya per level.", Icon = "barya", Costs = new[] { 25, 50, 90 } },
            new Perk { Id = "tibay", Name = "Tibay ng Loob", English = "Inner strength", Text = "Start each run with +4 Max HP per level.", Icon = "pagkain", Costs = new[] { 30, 60, 100 } },
            new Perk { Id = "baon", Name = "Baon", English = "Provisions", Text = "Start each run with a random potion.", Icon = "alay", Costs = new[] { 60 } },
        };

        static Perk Get(string id) { foreach (var p in Perks) if (p.Id == id) return p; return null; }

        public static int Souls { get { return PlayerPrefs.GetInt("tapik.souls", 0); } set { PlayerPrefs.SetInt("tapik.souls", Math.Max(0, value)); } }
        public static int Runs { get { return PlayerPrefs.GetInt("tapik.runs", 0); } }
        public static int Wins { get { return PlayerPrefs.GetInt("tapik.wins", 0); } }
        public static int Best { get { return PlayerPrefs.GetInt("tapik.best", 0); } }

        public static bool Buy(Perk p)
        {
            if (p.Level >= p.Max || Souls < p.NextCost) return false;
            Souls -= p.NextCost; p.Level++;
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>Applies the owned perks to a run that has just started.</summary>
        public static void ApplyTo(Run run)
        {
            run.ApplyLegacy(Get("supot").Level * 20, Get("tibay").Level * 4, Get("baon").Level > 0);
        }

        /// <summary>Banks a finished run. Returns true when it set a new best score.</summary>
        public static bool Bank(Run run, bool won)
        {
            int k = run.Kaluluwa;
            Souls += k;
            PlayerPrefs.SetInt("tapik.runs", Runs + 1);
            if (won) PlayerPrefs.SetInt("tapik.wins", Wins + 1);
            bool record = k > Best;
            if (record) PlayerPrefs.SetInt("tapik.best", k);
            PlayerPrefs.Save();
            return record;
        }
    }

    public partial class TapikGame
    {
        Run bankedRun;
        bool lastRunRecord;

        /// <summary>Called when the end screen is built: banks the run exactly once.</summary>
        void BankIfFinished(bool won)
        {
            if (bankedRun == run) return;
            bankedRun = run;
            lastRunRecord = Legacy.Bank(run, won);
        }

        /// <summary>The soul counter chip used on the main menu and the Pamana page.</summary>
        void SoulChip(Transform parent, float ax, float ay, float x, float y)
        {
            var chip = RBox(parent, new Color(0.06f, 0.05f, 0.1f, 0.9f), "Souls", 3f);
            var rt = chip.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(ax, ay); rt.pivot = new Vector2(ax, ay);
            rt.sizeDelta = new Vector2(250, 62); rt.anchoredPosition = new Vector2(x, y);
            Frame(chip.transform, new Color(0.55f, 0.75f, 1f, 0.5f), 1.5f);
            var ic = Icon(chip.transform, Icons.Thing("kaluluwa"), Color.white, 48).rectTransform;
            ic.anchorMin = ic.anchorMax = new Vector2(0, 0.5f); ic.anchoredPosition = new Vector2(34, 0);
            var t = Label(chip.transform, "<b>" + Legacy.Souls + "</b>  <size=17><color=#9fb4d8>Kaluluwa</color></size>", 28, new Color(0.85f, 0.92f, 1f), TextAnchor.MiddleLeft);
            Stretch(t.rectTransform, 66, 0, 10, 0);
            Tip(chip, "<b>Kaluluwa</b>  ·  souls\nEvery run banks its Kaluluwa, win or lose. Spend them on the Pamana page for permanent starting bonuses.");
        }

        void BuildLegacy()
        {
            Backdrop(root, 0.55f);
            var title = Title(root, "Pamana", 54);
            Anchor(title.rectTransform, 0, 0.86f, 1, 0.97f);
            var sub = Label(root, "Ang naiwan ng mga nauna sa iyo  ·  <color=#a89c8c>what those before you left behind</color>", 22, TextDim);
            Anchor(sub.rectTransform, 0, 0.82f, 1, 0.87f);
            Ornament(root, 0.5f, 0.815f, 460);

            var back = Btn(root, "‹ Bumalik", new Color(0.3f, 0.2f, 0.25f, 0.9f), Do(() => page = Page.MainMenu), 26);
            var brt = (RectTransform)back.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(0, 1); brt.pivot = new Vector2(0, 1);
            brt.sizeDelta = new Vector2(190, 60); brt.anchoredPosition = new Vector2(30, -26);
            Frame(back.transform, GoldDim, 1);
            SoulChip(root, 1, 1, -30, -26);

            // ---- Perks ----
            var row = HRow(root, 30, TextAnchor.MiddleCenter);
            Anchor((RectTransform)row.transform, 0.05f, 0.26f, 0.95f, 0.79f);
            foreach (var perk in Legacy.Perks)
            {
                var p = perk;
                bool maxed = p.Level >= p.Max, afford = Legacy.Souls >= p.NextCost;
                var card = RBox(row.transform, new Color(0.08f, 0.06f, 0.11f, 0.96f), "Perk", 1.2f);
                Size(card, 440, 520);
                Frame(card.transform, maxed ? Gold : GoldDim, maxed ? 2 : 1.5f);
                var col = VCol(card.transform, 12, TextAnchor.UpperCenter, 26);
                Stretch((RectTransform)col.transform);

                var art = MakeRect("Art", col.transform); Size(art, 170, 170);
                var glow = Box(art, new Color(1f, 0.8f, 0.45f, maxed ? 0.25f : 0.12f), "Glow"); glow.sprite = Tex.Glow; glow.raycastTarget = false; Stretch(glow.rectTransform, -30, -30, -30, -30);
                Icon(art, Icons.Thing(p.Icon), Color.white, 160);

                Size(Label(col.transform, "<b>" + p.Name + "</b>", 30, Gold), 400, 40);
                Size(Label(col.transform, p.English, 18, TextDim), 400, 24);
                Size(Label(col.transform, RichCardText(p.Text), 22, TextMain), 380, 64);

                // Level pips
                var pips = HRow(col.transform, 10, TextAnchor.MiddleCenter);
                Size(pips, 400, 26);
                for (int i = 0; i < p.Max; i++)
                {
                    var pip = Box(pips.transform, i < p.Level ? Gold : new Color(1, 1, 1, 0.12f), "Pip"); pip.sprite = Tex.Disc; pip.raycastTarget = false;
                    Size(pip, 22, 22);
                }

                var spacer = MakeRect("Spacer", col.transform); spacer.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
                if (maxed) Size(Label(col.transform, "<b>BUO NA</b>  <size=16><color=#a89c8c>complete</color></size>", 24, Gold), 380, 60);
                else
                {
                    var buy = Btn(col.transform, null, afford ? new Color(0.2f, 0.28f, 0.42f, 0.98f) : Disabled, Do(() =>
                    {
                        if (Legacy.Buy(p)) { TapikAudio.Play("relic"); Toast(p.Name + " " + (p.Level >= p.Max ? "complete." : "level " + p.Level + ".")); }
                    }), 26, afford);
                    Size(buy, 340, 66);
                    Frame(buy.transform, afford ? new Color(0.6f, 0.8f, 1f, 0.7f) : GoldDim, 1.5f);
                    var bi = Icon(buy.transform, Icons.Thing("kaluluwa"), Color.white, 40).rectTransform;
                    bi.anchorMin = bi.anchorMax = new Vector2(0, 0.5f); bi.anchoredPosition = new Vector2(44, 0);
                    var bt = Label(buy.transform, "<b>" + p.NextCost + "</b>  <size=18>" + (p.Level == 0 ? "Bilhin" : "Palakasin") + "</size>", 28, afford ? Color.white : TextDim, TextAnchor.MiddleCenter);
                    Stretch(bt.rectTransform, 50, 0, 0, 0);
                }
            }

            // ---- Records ----
            var rec = HRow(root, 40, TextAnchor.MiddleCenter);
            Anchor((RectTransform)rec.transform, 0.1f, 0.1f, 0.9f, 0.2f);
            Record(rec.transform, Legacy.Runs.ToString(), "Takbo", "runs played");
            Record(rec.transform, Legacy.Wins.ToString(), "Panalo", "victories");
            Record(rec.transform, Legacy.Best.ToString(), "Pinakamataas", "best Kaluluwa in one run");
        }

        static void Record(Transform parent, string value, string name, string en)
        {
            var c = VCol(parent, 2, TextAnchor.MiddleCenter);
            Size(c, 260, 100);
            Size(Label(c.transform, "<b>" + value + "</b>", 44, MoonCol), 260, 54);
            Size(Label(c.transform, name + "  <size=15><color=#8f8a86>" + en + "</color></size>", 20, TextDim), 260, 28);
        }
    }
}
