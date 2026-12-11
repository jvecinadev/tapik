// Card rendering. The whole card frame is drawn in code: cost gem, name banner, illustration window, type plate,
// effect text and rarity gem. The illustration comes from Assets/Resources/CardArt (sprites named by card code,
// picture only). Starter cards show their character's portrait; cards with no art get a drawn emblem.
// Every card has its own colour: its type colour (or its character's colour for starters), shifted per card.
using System;
using System.Linq;
using System.Text.RegularExpressions;
using Tapik.Core;
using UnityEngine;
using UnityEngine.UI;
using static Tapik.UI.UIKit;

namespace Tapik.UI
{
    public partial class TapikGame
    {
        // ========================== Colours ==========================

        static Color TypeBase(CardType t)
        {
            switch (t)
            {
                case CardType.Attack: return new Color(0.78f, 0.2f, 0.16f);
                case CardType.Utility: return new Color(0.12f, 0.62f, 0.5f);
                case CardType.Defense: return new Color(0.2f, 0.42f, 0.85f);
                case CardType.Curse: return new Color(0.48f, 0.14f, 0.55f);
            }
            return new Color(0.45f, 0.45f, 0.52f);
        }

        static int Hash(string s) { int h = 17; foreach (char ch in s) h = h * 31 + ch; return h & 0x7fffffff; }

        static CharacterDef StarterOwner(CardDef d) { return d.Code[0] == 'S' ? CharacterDB.All.FirstOrDefault(c => c.StarterCard == d.Id) : null; }

        /// <summary>The card's own colour.</summary>
        static Color CardColor(CardDef d)
        {
            var owner = StarterOwner(d);
            Color c = owner != null ? new Color(owner.R, owner.G, owner.B) : TypeBase(d.Type);
            float h, s, v; Color.RGBToHSV(c, out h, out s, out v);
            h = (h + ((Hash(d.Id) % 9) - 4) * 0.014f + 1f) % 1f;
            s = Mathf.Clamp(owner != null ? s * 1.3f : s, 0.4f, 0.9f);
            v = Mathf.Clamp(v, 0.6f, 0.88f);
            return Color.HSVToRGB(h, s, v);
        }

        /// <summary>Trim colour by rarity: bronze, silver, azure, gold; starters use their character's colour.</summary>
        static Color RarityColor(CardDef d)
        {
            if (d.Type == CardType.Curse || d.Type == CardType.Status) return new Color(0.72f, 0.48f, 0.85f);
            switch (d.Rarity)
            {
                case Rarity.Basic: return new Color(0.82f, 0.56f, 0.33f);
                case Rarity.Common: return new Color(0.82f, 0.84f, 0.88f);
                case Rarity.Uncommon: return new Color(0.45f, 0.82f, 1f);
                case Rarity.Rare: return new Color(1f, 0.82f, 0.36f);
            }
            return Color.Lerp(CardColor(d), Color.white, 0.45f);
        }

        static string RarityName(CardDef d)
        {
            if (d.Type == CardType.Curse || d.Type == CardType.Status) return "";
            return d.Rarity == Rarity.Special ? "Starter" : d.Rarity.ToString();
        }

        // ========================== Card view ==========================

        static Button CardView(Transform parent, CardInstance card, float w, float h, int cost, bool playable, bool selected, Action onClick)
        {
            var d = card.Def;
            float s = w / 210f;
            Color col = CardColor(d), trim = RarityColor(d);
            Color dark = new Color(col.r * 0.2f, col.g * 0.2f, col.b * 0.2f, 1);
            Color deep = new Color(col.r * 0.36f, col.g * 0.36f, col.b * 0.36f, 1);

            var b = Btn(parent, null, selected ? Gold : new Color(0.03f, 0.025f, 0.04f), onClick);
            Size(b, w, h);
            b.gameObject.AddComponent<CardHover>();

            if (selected)
            {
                var sg = Box(b.transform, new Color(1f, 0.8f, 0.35f, 0.6f), "SelectGlow"); sg.sprite = Tex.Glow; sg.raycastTarget = false;
                Stretch(sg.rectTransform, -46 * s, -46 * s, -46 * s, -46 * s);
            }

            // Frame: metallic rim in the rarity colour, then the dark coloured body with a soft colour wash and sheen.
            var rim = RBox(b.transform, Color.Lerp(trim, deep, 0.3f), "Rim"); rim.raycastTarget = false;
            Stretch(rim.rectTransform, 3 * s, 3 * s, 3 * s, 3 * s);
            var body = RBox(b.transform, dark, "Body"); body.raycastTarget = false;
            Stretch(body.rectTransform, 6 * s, 6 * s, 6 * s, 6 * s);
            var wash = Box(body.transform, new Color(col.r, col.g, col.b, 0.6f), "Wash"); wash.sprite = Tex.Glow; wash.raycastTarget = false;
            Place(wash.rectTransform, 0.5f, 0.66f, w * 1.3f, h * 0.9f);
            var sheen = Box(body.transform, new Color(1, 1, 1, 0.08f), "Sheen"); sheen.sprite = Tex.Glow; sheen.raycastTarget = false;
            Place(sheen.rectTransform, 0.28f, 0.97f, w * 0.9f, h * 0.3f);
            foreach (var corner in new[] { new Vector2(0.04f, 0.025f), new Vector2(0.96f, 0.025f), new Vector2(0.04f, 0.975f), new Vector2(0.96f, 0.975f) })
                Diamond(body.transform, corner, 7 * s, new Color(trim.r, trim.g, trim.b, 0.8f));

            // Illustration window
            var frame = RBox(body.transform, trim, "ArtFrame", 4f); frame.raycastTarget = false;
            Anchor(frame.rectTransform, 0.06f, 0.445f, 0.94f, 0.862f);
            var window = Stretch(MakeRect("Window", frame.transform), 2.5f * s, 2.5f * s, 2.5f * s, 2.5f * s);
            // A stencil mask (not RectMask2D, which only clips axis-aligned rects) so the art stays inside when the card is tilted.
            var wmask = window.gameObject.AddComponent<Image>(); wmask.sprite = Icons.Rounded; wmask.type = Image.Type.Sliced; wmask.pixelsPerUnitMultiplier = 5f; wmask.raycastTarget = false;
            window.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            Stretch(Box(window, deep, "WindowBg").rectTransform).GetComponent<Image>().raycastTarget = false;
            Illustration(window, d, col, s);
            var vig = Box(window, new Color(0, 0, 0, 0.55f), "Fade"); vig.sprite = Tex.Glow; vig.raycastTarget = false;
            var vrt = vig.rectTransform; vrt.anchorMin = vrt.anchorMax = new Vector2(0.5f, 0); vrt.sizeDelta = new Vector2(w * 1.3f, 60 * s);

            // Name banner and cost gem
            var banner = RBox(body.transform, new Color(0, 0, 0, 0.55f), "Banner", 3f); banner.raycastTarget = false;
            Anchor(banner.rectTransform, 0.17f, 0.875f, 0.975f, 0.978f);
            var ul = Box(banner.transform, new Color(trim.r, trim.g, trim.b, 0.7f), "Underline"); ul.raycastTarget = false;
            var ulr = ul.rectTransform; ulr.anchorMin = new Vector2(0.06f, 0); ulr.anchorMax = new Vector2(0.94f, 0); ulr.sizeDelta = new Vector2(0, 1.5f * s);
            var nameT = Label(banner.transform, "<b>" + card.Name + "</b>", Mathf.RoundToInt(19 * s),
                card.Upgraded ? new Color(0.62f, 1f, 0.58f) : new Color(1f, 0.95f, 0.86f), TextAnchor.MiddleCenter, true);
            Stretch(nameT.rectTransform, 16 * s, 1, 5 * s, 1);
            nameT.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.75f);

            CostGem(body.transform, card, cost, s, trim);

            if (card.Upgraded)
            {
                var up = Box(body.transform, new Color(0.25f, 0.75f, 0.35f), "Upgraded"); up.sprite = Tex.Disc; up.raycastTarget = false;
                Place(up.rectTransform, 0.925f, 0.835f, 22 * s, 22 * s);
                Icon(up.transform, Icons.Plus, Color.white, 13 * s);
            }

            // Type plate
            var plate = RBox(body.transform, deep, "TypePlate", 3f); plate.raycastTarget = false;
            Anchor(plate.rectTransform, 0.2f, 0.383f, 0.8f, 0.44f);
            Frame(plate.transform, new Color(trim.r, trim.g, trim.b, 0.55f), 1);
            string rn = RarityName(d);
            var tt = Label(plate.transform, "<b>" + d.Type.ToString().ToUpperInvariant() + "</b>" + (rn.Length > 0 ? "  ·  " + rn : ""), Mathf.RoundToInt(12 * s), trim, TextAnchor.MiddleCenter, true);
            Stretch(tt.rectTransform, 4 * s, 0, 4 * s, 0);

            // Effect text
            var panel = RBox(body.transform, new Color(0.04f, 0.03f, 0.05f, 0.74f), "TextBox", 2.5f); panel.raycastTarget = false;
            Anchor(panel.rectTransform, 0.07f, 0.055f, 0.93f, 0.372f);
            var text = Label(panel.transform, CardTextFor(card), Mathf.RoundToInt(17 * s), new Color(0.95f, 0.92f, 0.86f), TextAnchor.MiddleCenter, true);
            Stretch(text.rectTransform, 7 * s, 4 * s, 7 * s, 4 * s);
            text.lineSpacing = 0.95f;

            // Rarity gem on the bottom edge
            var rgl = Box(b.transform, new Color(trim.r, trim.g, trim.b, 0.5f), "RarityGlow"); rgl.sprite = Tex.Glow; rgl.raycastTarget = false;
            Place(rgl.rectTransform, 0.5f, 0, 46 * s, 30 * s, 0, 7 * s);
            var rg = Icon(b.transform, d.Type == CardType.Curse ? Icons.Skull : d.Type == CardType.Status ? Icons.Ring : Icons.Gem, trim, 20 * s);
            Place(rg.rectTransform, 0.5f, 0, 20 * s, 20 * s, 0, 7 * s);

            if (!playable)
            {
                var dim = RBox(b.transform, new Color(0.02f, 0.01f, 0.03f, 0.5f), "Dim"); dim.raycastTarget = false;
                Stretch(dim.rectTransform, 3 * s, 3 * s, 3 * s, 3 * s);
            }
            return b;
        }

        static void CostGem(Transform body, CardInstance card, int cost, float s, Color trim)
        {
            var gem = MakeRect("Cost", body);
            Place(gem, 0.095f, 0.925f, 50 * s, 50 * s);
            if (card.Has(CardFlags.Unplayable))
            {
                var dd = Box(gem, new Color(0.12f, 0.06f, 0.14f), "Disc"); dd.sprite = Tex.Disc; dd.raycastTarget = false;
                Place(dd.rectTransform, 0.5f, 0.5f, 42 * s, 42 * s);
                Icon(gem, Icons.Cross, new Color(0.85f, 0.6f, 0.9f), 20 * s);
                return;
            }
            bool cheaper = cost < card.BaseCost || (card.Upgraded && card.Def.UpCost < card.Def.Cost && cost <= card.BaseCost), dearer = cost > card.BaseCost;
            Color core = cheaper ? new Color(0.45f, 0.95f, 0.45f) : dearer ? new Color(1f, 0.45f, 0.4f) : new Color(1f, 0.7f, 0.24f);
            var glow = Box(gem, new Color(core.r, core.g, core.b, 0.55f), "Glow"); glow.sprite = Tex.Glow; glow.raycastTarget = false;
            Place(glow.rectTransform, 0.5f, 0.5f, 84 * s, 84 * s);
            var outer = Box(gem, new Color(0.22f, 0.09f, 0.03f), "Outer"); outer.sprite = Tex.Disc; outer.raycastTarget = false;
            Place(outer.rectTransform, 0.5f, 0.5f, 46 * s, 46 * s);
            var inner = Box(gem, core, "Core"); inner.sprite = Tex.Disc; inner.raycastTarget = false;
            Place(inner.rectTransform, 0.5f, 0.5f, 38 * s, 38 * s);
            var hi = Box(gem, new Color(1, 1, 1, 0.5f), "Highlight"); hi.sprite = Tex.Glow; hi.raycastTarget = false;
            Place(hi.rectTransform, 0.4f, 0.64f, 22 * s, 16 * s);
            Icon(gem, Icons.Ring, trim, 50 * s);
            var n = Label(gem, "<b>" + cost + "</b>", Mathf.RoundToInt(26 * s), new Color(0.22f, 0.07f, 0.02f));
            Stretch(n.rectTransform);
            n.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 0.95f, 0.8f, 0.45f);
        }

        /// <summary>The picture in the card's window: its art, the character portrait for starters, or a drawn emblem.</summary>
        static void Illustration(RectTransform window, CardDef d, Color col, float s)
        {
            var art = Art(d.Code);
            bool portrait = false;
            var owner = StarterOwner(d);
            if (art == null && owner != null) { art = Art(owner.Id); portrait = art != null; }
            if (art == null) { Emblem(window, d, col, s); return; }

            var img = Box(window, Color.white, "Picture"); img.sprite = art; img.raycastTarget = false;
            // Portraits are tall: shift the crop up so the face, not the chest, fills the window.
            if (portrait) img.rectTransform.pivot = new Vector2(0.5f, 0.6f);
            var fit = img.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = art.rect.width / art.rect.height;
        }

        /// <summary>Drawn illustration for cards without art: colour field, light rays, glowing emblem and sparks.</summary>
        static void Emblem(RectTransform window, CardDef d, Color col, float s)
        {
            int hash = Hash(d.Id);
            Color light = Color.Lerp(col, Color.white, 0.55f);
            var bg = Box(window, new Color(col.r * 0.42f, col.g * 0.42f, col.b * 0.42f), "Field"); bg.raycastTarget = false;
            Stretch(bg.rectTransform);
            for (int i = 0; i < 12; i++)
            {
                var ray = Box(window, new Color(light.r, light.g, light.b, 0.09f), "Ray"); ray.sprite = Tex.Glow; ray.raycastTarget = false;
                Place(ray.rectTransform, 0.5f, 0.5f, 26 * s, 300 * s);
                ray.rectTransform.localEulerAngles = new Vector3(0, 0, i * 30 + hash % 30);
            }
            var core = Box(window, new Color(light.r, light.g, light.b, 0.6f), "Core"); core.sprite = Tex.Glow; core.raycastTarget = false;
            Place(core.rectTransform, 0.5f, 0.5f, 150 * s, 150 * s);
            var ring = Icon(window, Icons.Ring, new Color(light.r, light.g, light.b, 0.35f), 104 * s);
            Place(ring.rectTransform, 0.5f, 0.5f, 104 * s, 104 * s);

            // Curse and status cards have painted art (a grasping hand, a kulam doll, a dizzy spiral).
            var painted = Icons.Thing("card_" + d.Id);
            if (painted != null)
            {
                var ps = Icon(window, painted, new Color(0, 0, 0, 0.5f), 124 * s);
                Place(ps.rectTransform, 0.5f, 0.5f, 124 * s, 124 * s, 5 * s, -6 * s);
                var pi = Icon(window, painted, Color.white, 124 * s);
                Place(pi.rectTransform, 0.5f, 0.5f, 124 * s, 124 * s);
                return;
            }

            Sprite icon = EmblemIcon(d);
            var shadow = Icon(window, icon, new Color(0, 0, 0, 0.55f), 78 * s);
            Place(shadow.rectTransform, 0.5f, 0.5f, 78 * s, 78 * s, 4 * s, -5 * s);
            var main = Icon(window, icon, Color.Lerp(light, Color.white, 0.5f), 78 * s);
            Place(main.rectTransform, 0.5f, 0.5f, 78 * s, 78 * s);
            if (d.Id == "hilo")
            {
                var r2 = Icon(window, Icons.Ring, Color.Lerp(light, Color.white, 0.5f), 44 * s);
                Place(r2.rectTransform, 0.5f, 0.5f, 44 * s, 44 * s);
            }

            var rng = new System.Random(hash);
            for (int i = 0; i < 8; i++)
            {
                float sz = (5 + (float)rng.NextDouble() * 9) * s;
                var sp = Box(window, new Color(1f, 0.93f, 0.7f, 0.5f + (float)rng.NextDouble() * 0.4f), "Spark"); sp.sprite = Tex.Glow; sp.raycastTarget = false;
                Place(sp.rectTransform, 0.08f + (float)rng.NextDouble() * 0.84f, 0.1f + (float)rng.NextDouble() * 0.8f, sz * 2, sz * 2);
            }
        }

        static Sprite EmblemIcon(CardDef d)
        {
            switch (d.Id)
            {
                case "hataw": return Icons.Sword;
                case "sangga": return Icons.Shield;
                case "kapit": return Icons.Cross;
                case "hilo": return Icons.Ring;
                case "sumpa": return Icons.Skull;
                case "kuko": return Icons.Claw;
            }
            switch (d.Type)
            {
                case CardType.Attack: return Icons.Swords;
                case CardType.Defense: return Icons.Shield;
                case CardType.Utility: return Icons.Gem;
                case CardType.Curse: return Icons.Skull;
            }
            return Icons.Ring;
        }

        // ========================== Effect text ==========================

        static readonly string[][] Keywords =
        {
            new[] { "Kalasag", "#9cc4ff" }, new[] { "Energy", "#ffb347" }, new[] { "Barya", "#f2c75a" },
            new[] { "Maubos", "#d2a8ff" }, new[] { "Itago", "#9be7a0" }, new[] { "Mawawala", "#d2a8ff" }, new[] { "Unplayable", "#d2a8ff" },
            new[] { "Hina", "#ff9a8a" }, new[] { "Mahina", "#ff9a8a" }, new[] { "Marupok", "#ff9a8a" }, new[] { "Sugat", "#ff9a8a" },
            new[] { "Stun", "#ff9a8a" }, new[] { "Lakas", "#9be7a0" }, new[] { "Liksi", "#9be7a0" }, new[] { "HP", "#ff8080" },
        };

        static readonly Color UpgradeGreen = new Color(0.49f, 1f, 0.54f);

        /// <summary>Card text; on an upgraded card, every word the upgrade changed is bright green, and an upgrade
        /// that only lowers the cost says so, so an upgrade is always visible on the card itself.</summary>
        static string CardTextFor(CardInstance card)
        {
            var d = card.Def;
            if (!card.Upgraded) return RichCardText(card.Text);
            string cheaper = d.UpCost < d.Cost ? "<b><color=#7dff8a>Mas mura: " + d.Cost + " → " + d.UpCost + "</color></b>" : null;
            if (d.UpText == d.Text) return RichCardText(d.Text) + (cheaper != null ? "\n" + cheaper : "");

            // Longest common subsequence over words: words of the upgraded text outside it are the changes.
            var a = d.Text.Split(' '); var b = d.UpText.Split(' ');
            var L = new int[a.Length + 1, b.Length + 1];
            for (int i = a.Length - 1; i >= 0; i--)
                for (int j = b.Length - 1; j >= 0; j--)
                    L[i, j] = a[i] == b[j] ? L[i + 1, j + 1] + 1 : Math.Max(L[i + 1, j], L[i, j + 1]);
            var changed = new bool[b.Length];
            for (int i = 0, j = 0; j < b.Length;)
            {
                if (i < a.Length && a[i] == b[j]) { i++; j++; }
                else if (i < a.Length && L[i + 1, j] >= L[i, j + 1]) i++;
                else { changed[j] = true; j++; }
            }
            var sb = new System.Text.StringBuilder();
            for (int j = 0; j < b.Length; j++)
            {
                if (j > 0) sb.Append(' ');
                sb.Append(changed[j] ? "<b><color=#7dff8a>" + b[j] + "</color></b>" : RichCardText(b[j]));
            }
            return sb.ToString();
        }

        /// <summary>Numbers in bold gold, keywords in their colour.</summary>
        static string RichCardText(string t)
        {
            if (string.IsNullOrEmpty(t)) return "";
            t = Regex.Replace(t, @"\b(\d+)\b", "<b><color=#ffe08a>$1</color></b>");
            foreach (var k in Keywords)
                t = Regex.Replace(t, @"\b" + k[0] + @"\b", "<b><color=" + k[1] + ">" + k[0] + "</color></b>");
            return t;
        }

        // ========================== Art ==========================
        // Sprites in Assets/Resources/CardArt, sliced and named by card code (A01, U05...) or character id (kapre...).

        static System.Collections.Generic.Dictionary<string, Sprite> artById;

        static Sprite Art(string id)
        {
            if (artById == null || (artById.Count > 0 && artById.Values.First() == null))
            {
                artById = new System.Collections.Generic.Dictionary<string, Sprite>();
                foreach (var sp in Resources.LoadAll<Sprite>("CardArt")) artById[sp.name] = sp;
            }
            Sprite found;
            return id != null && artById.TryGetValue(id, out found) ? found : null;
        }

        /// <summary>The full-body combat sprite for a character, from Resources/Characters/&lt;id&gt; (null if none).</summary>
        static Sprite BattleArt(string id)
        {
            return id == null ? null : Resources.Load<Sprite>("Characters/" + id);
        }

        /// <summary>A rect inside parent that keeps the sprite's aspect ratio, showing the sprite. Children anchor to the art itself.</summary>
        static Image ArtFrame(Transform parent, Sprite sprite, Color tint)
        {
            var img = Box(parent, tint, "Art");
            img.sprite = sprite; img.raycastTarget = false;
            var fit = img.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = sprite.rect.width / sprite.rect.height;
            return img;
        }
    }
}
