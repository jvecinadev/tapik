// Painted art for everything that is not a relic or potion: boons (pagkain, barya, bulong, madilim), coins,
// the rest / merchant / shrine / treasure choices, the end screen, and the curse and status cards (Kapit, Sumpa,
// Hilo). Same painter as ItemArt.cs. Draw with Color.white.
using System;
using UnityEngine;

namespace Tapik.UI
{
    public static partial class Icons
    {
        static readonly Color GoldC = new Color(0.98f, 0.78f, 0.26f), GoldDark = new Color(0.78f, 0.52f, 0.12f);
        static readonly Color Wood = new Color(0.55f, 0.35f, 0.18f), WoodDark = new Color(0.38f, 0.22f, 0.1f);

        /// <summary>Painted art by name, or null if there is none.</summary>
        public static Sprite Thing(string id)
        {
            string k = "thing_" + id;
            switch (id)
            {
                // ---------------- Coins ----------------
                case "coin":
                    return Paint(k,
                        Lay(p => Circle(p, 0, 0, 0.86f), GoldC, 0.8f),
                        Ink(p => RingSdf(p, 0, 0, 0.66f, 0.035f), GoldDark),
                        Lay(p => Sun(p, 0, 0, 0.26f, 0.48f), Rgb(0.92f, 0.66f, 0.18f), 0.6f));
                case "barya":
                    {
                        Func<Vector2, float> stack = p =>
                        {
                            float d = 9;
                            for (int i = 0; i < 5; i++) d = Mathf.Min(d, Box(p, -0.42f, -0.78f + i * 0.14f, 0.36f, 0.06f, 0.05f));
                            return d;
                        };
                        return Paint(k,
                            Lay(stack, GoldDark, 0.6f),
                            Ink(p => Max(stack(p) + 0.01f, Mathf.Abs(Mathf.Repeat(p.y * 7.15f + 0.1f, 1) - 0.5f) * 0.14f - 0.012f), Rgb(0.55f, 0.35f, 0.08f)),
                            Lay(p => Ell(p, -0.42f, -0.13f, 0.36f, 0.09f), GoldC, 0.8f),
                            Lay(p => Min(EllR(p, 0.55f, -0.82f, 0.3f, 0.1f, 8), EllR(p, 0.05f, -0.88f, 0.28f, 0.08f, -5)), GoldDark, 0.6f),
                            Lay(p => Circle(p, 0.32f, -0.2f, 0.5f), GoldC, 0.85f),
                            Ink(p => RingSdf(p, 0.32f, -0.2f, 0.38f, 0.03f), GoldDark),
                            Lay(p => Sun(p, 0.32f, -0.2f, 0.15f, 0.28f), Rgb(0.92f, 0.66f, 0.18f), 0.6f),
                            Lay(p => Circle(p, -0.35f, 0.42f, 0.26f), GoldC, 0.85f),
                            Ink(p => RingSdf(p, -0.35f, 0.42f, 0.19f, 0.025f), GoldDark),
                            Ink(p => Min(Star(p, 0.72f, 0.45f, 0.12f), Star(p, -0.75f, 0.1f, 0.08f)), Rgb(1, 1, 0.85f)));
                    }

                // ---------------- Boons ----------------
                case "pagkain":
                    {
                        Func<Vector2, float> rice = p => Max(Min(SMin(Circle(p, -0.32f, -0.12f, 0.3f), Circle(p, -0.06f, -0.02f, 0.33f), 0.1f), Circle(p, 0.18f, -0.14f, 0.26f)), -(p.y + 0.36f));
                        return Paint(k,
                            Lay(p => EllR(p, 0, -0.4f, 0.96f, 0.4f, -6), Rgb(0.24f, 0.58f, 0.22f), 0.4f),
                            Ink(p => Max(EllR(p, 0, -0.4f, 0.96f, 0.4f, -6) + 0.03f, Min(Seg(p, -0.9f, -0.3f, 0.9f, -0.5f, 0.016f), Seg(p, -0.4f, -0.36f, -0.6f, -0.62f, 0.01f), Seg(p, 0.2f, -0.43f, 0.05f, -0.7f, 0.01f), Seg(p, -0.1f, -0.4f, -0.2f, -0.12f, 0.01f))), Rgb(0.5f, 0.82f, 0.4f)),
                            Lay(rice, Rgb(0.97f, 0.96f, 0.92f), 0.4f),
                            Ink(p =>
                            {
                                float d = 9;
                                for (int i = 0; i < 12; i++) d = Mathf.Min(d, EllR(p, -0.55f + (i * 37 % 80) / 100f, -0.3f + (i * 53 % 50) / 100f, 0.035f, 0.016f, i * 41));
                                return Max(rice(p) + 0.02f, d);
                            }, Rgb(0.82f, 0.8f, 0.76f)),
                            Lay(p => SMin(EllR(p, 0.42f, -0.46f, 0.36f, 0.14f, 12), Tri(p, V(0.75f, -0.38f), V(0.98f, -0.2f), V(0.95f, -0.52f)), 0.04f), Rgb(0.72f, 0.5f, 0.3f), 0.5f),
                            Ink(p => Max(EllR(p, 0.42f, -0.46f, 0.36f, 0.14f, 12) + 0.03f, Min(Seg(p, 0.2f, -0.6f, 0.3f, -0.36f, 0.018f), Seg(p, 0.36f, -0.6f, 0.46f, -0.34f, 0.018f), Seg(p, 0.52f, -0.56f, 0.6f, -0.33f, 0.018f))), Rgb(0.3f, 0.16f, 0.08f)),
                            Ink(p => Circle(p, 0.15f, -0.4f, 0.03f), Rgb(0.1f, 0.05f, 0.05f)),
                            Lay(p => Min(Circle(p, -0.7f, -0.42f, 0.12f), Circle(p, -0.52f, -0.52f, 0.1f)), Rgb(0.9f, 0.2f, 0.15f), 0.7f),
                            Ink(p => Min(Mathf.Abs(Circle(p, -0.2f, 0.55f, 0.16f)) - 0.025f + Mathf.Max(0, p.x + 0.2f), Mathf.Abs(Circle(p, -0.2f, 0.25f, 0.16f)) - 0.025f + Mathf.Max(0, -p.x - 0.2f),
                                                  Mathf.Abs(Circle(p, 0.15f, 0.62f, 0.13f)) - 0.022f + Mathf.Max(0, p.x - 0.15f)), Rgb(1, 1, 1, 0.55f)));
                    }
                case "bulong":
                    return Paint(k,
                        Lay(p => Box(p, -0.08f, -0.02f, 0.52f, 0.5f, 0.02f), Rgb(0.93f, 0.85f, 0.64f), 0.2f),
                        Ink(p => Min(Box(p, -0.12f, 0.25f, 0.35f, 0.018f), Box(p, -0.08f, 0.1f, 0.4f, 0.018f), Box(p, -0.14f, -0.05f, 0.33f, 0.018f), Box(p, -0.08f, -0.2f, 0.4f, 0.018f)), Rgb(0.45f, 0.35f, 0.25f, 0.8f)),
                        Lay(p => Box(p, -0.08f, 0.55f, 0.64f, 0.1f, 0.1f), Rgb(0.82f, 0.7f, 0.48f), 0.4f),
                        Lay(p => Box(p, -0.08f, -0.58f, 0.64f, 0.1f, 0.1f), Rgb(0.82f, 0.7f, 0.48f), 0.4f),
                        Lay(p => Circle(p, 0.22f, -0.38f, 0.15f), Rgb(0.78f, 0.12f, 0.12f), 0.6f),
                        Ink(p => Star(p, 0.22f, -0.38f, 0.07f), Rgb(0.5f, 0.05f, 0.05f)),
                        Lay(p => EllR(p, 0.55f, 0.35f, 0.11f, 0.48f, -32), Rgb(0.96f, 0.95f, 0.98f), 0.3f),
                        Ink(p => Seg(p, 0.3f, -0.08f, 0.8f, 0.76f, 0.014f), Rgb(0.55f, 0.55f, 0.6f)));
                case "madilim":
                    {
                        Func<Vector2, float> cup = p => SMin(Max(Circle(p, 0, 0.3f, 0.48f), p.y - 0.3f), Min(Box(p, 0, -0.32f, 0.07f, 0.32f), Ell(p, 0, -0.68f, 0.42f, 0.11f)), 0.08f);
                        return Paint(k,
                            Glow(p => Min(Circle(p, -0.15f, 0.55f, 0.2f), Circle(p, 0.15f, 0.72f, 0.18f), Circle(p, -0.05f, 0.88f, 0.12f)), Rgb(0.55f, 0.22f, 0.85f, 0.8f)),
                            Lay(cup, Rgb(0.26f, 0.2f, 0.3f), 0.7f),
                            Ink(p => Max(cup(p) + 0.03f, Mathf.Abs(p.y - 0.05f) - 0.025f), GoldDark),
                            Lay(p => Min(Circle(p, -0.25f, 0.0f, 0.05f), Circle(p, 0.25f, 0.0f, 0.05f), Circle(p, 0, -0.06f, 0.06f)), Rgb(0.8f, 0.15f, 0.25f), 0.9f),
                            Glow(p => Ell(p, 0, 0.3f, 0.46f, 0.08f), Rgb(0.72f, 0.3f, 1f)),
                            Lay(p => Ell(p, 0.0f, 0.68f, 0.13f, 0.07f), Rgb(0.95f, 0.9f, 1f), 0.4f),
                            Ink(p => Circle(p, 0.0f, 0.68f, 0.045f), Rgb(0.6f, 0.05f, 0.2f)));
                    }

                // ---------------- Places and choices ----------------
                case "campfire":
                    return Paint(k,
                        Lay(p => Min(Ell(p, -0.62f, -0.75f, 0.17f, 0.12f), Ell(p, -0.3f, -0.84f, 0.17f, 0.11f), Ell(p, 0.05f, -0.86f, 0.17f, 0.11f), Ell(p, 0.4f, -0.83f, 0.17f, 0.11f), Ell(p, 0.68f, -0.74f, 0.16f, 0.12f)), Rgb(0.5f, 0.48f, 0.5f), 0.4f),
                        Lay(p => Min(RotBox(p, 0, -0.6f, 0.62f, 0.09f, 20, 0.08f), RotBox(p, 0, -0.6f, 0.62f, 0.09f, -20, 0.08f)), Wood, 0.3f),
                        Ink(p => Min(RingSdf(p, -0.58f, -0.81f, 0.05f, 0.015f), RingSdf(p, 0.58f, -0.81f, 0.05f, 0.015f)), Rgb(0.85f, 0.65f, 0.4f)),
                        Glow(p => FlameSdf((p - V(0, 0.05f)) / 0.62f) * 0.62f, Rgb(1f, 0.45f, 0.08f)),
                        Glow(p => FlameSdf((p - V(0, -0.1f)) / 0.38f) * 0.38f, Rgb(1f, 0.78f, 0.2f)),
                        Glow(p => FlameSdf((p - V(0, -0.2f)) / 0.18f) * 0.18f, Rgb(1f, 0.97f, 0.75f)));
                case "pagpapala":
                    return Paint(k,
                        Lay(p => RotBox(p, 0, -0.05f, 0.4f, 0.6f, -6, 0.07f), Rgb(0.92f, 0.78f, 0.38f), 0.7f),
                        Lay(p => RotBox(p, 0, -0.05f, 0.32f, 0.52f, -6, 0.05f), Rgb(0.3f, 0.14f, 0.38f), 0.4f),
                        Lay(p => Star(p, 0.02f, 0.02f, 0.26f), Rgb(1f, 0.95f, 0.6f), 0.6f),
                        Ink(p => Min(Star(p, 0.62f, 0.6f, 0.13f), Star(p, -0.6f, 0.45f, 0.09f), Star(p, 0.55f, -0.55f, 0.08f)), Rgb(1, 0.97f, 0.8f)),
                        Lay(p => Min(Tri(p, V(-0.14f, 0.62f), V(0.14f, 0.62f), V(0, 0.9f)), Box(p, 0, 0.5f, 0.05f, 0.14f)), Rgb(0.5f, 1f, 0.6f), 0.5f));
                case "dambana":
                    return Paint(k,
                        Lay(p => Box(p, 0, -0.8f, 0.78f, 0.1f, 0.03f), Rgb(0.5f, 0.48f, 0.46f), 0.3f),
                        Lay(p => Box(p, 0, -0.2f, 0.55f, 0.52f, 0.02f), Rgb(0.2f, 0.1f, 0.1f)),
                        Glow(p => Ell(p, 0, -0.25f, 0.28f, 0.36f), Rgb(1f, 0.78f, 0.35f, 0.65f)),
                        Lay(p => Min(Box(p, -0.5f, -0.2f, 0.08f, 0.55f), Box(p, 0.5f, -0.2f, 0.08f, 0.55f)), Wood, 0.3f),
                        Lay(p => Box(p, 0, -0.62f, 0.62f, 0.07f, 0.02f), WoodDark),
                        Lay(p => SMin(Tri(p, V(-0.9f, 0.32f), V(0.9f, 0.32f), V(0, 0.82f)), Box(p, 0, 0.32f, 0.86f, 0.06f, 0.03f), 0.03f), Rgb(0.68f, 0.18f, 0.14f), 0.4f),
                        Ink(p => Max(Tri(p, V(-0.9f, 0.32f), V(0.9f, 0.32f), V(0, 0.82f)) + 0.05f, Mathf.Abs(Mathf.Repeat(p.x * 6, 1) - 0.5f) * 0.16f - 0.015f), Rgb(0.42f, 0.08f, 0.06f)),
                        Lay(p => Min(Box(p, -0.22f, -0.45f, 0.05f, 0.12f), Box(p, 0.22f, -0.45f, 0.05f, 0.12f)), Rgb(0.96f, 0.92f, 0.8f), 0.3f),
                        Glow(p => Min(FlameSdf((p - V(-0.22f, -0.24f)) / 0.1f) * 0.1f, FlameSdf((p - V(0.22f, -0.24f)) / 0.1f) * 0.1f), Rgb(1f, 0.75f, 0.25f)),
                        Glow(p => Circle(p, 0, -0.12f, 0.1f), Rgb(1f, 0.95f, 0.7f)));
                case "alay":
                    return Paint(k,
                        Glow(p => Min(Circle(p, 0.5f, 0.55f, 0.12f), Circle(p, 0.62f, 0.78f, 0.09f)), Rgb(0.75f, 0.72f, 0.8f, 0.55f)),
                        Ink(p => Seg(p, 0.45f, -0.3f, 0.52f, 0.42f, 0.02f), Rgb(0.4f, 0.2f, 0.1f)),
                        Glow(p => Circle(p, 0.52f, 0.43f, 0.035f), Rgb(1f, 0.45f, 0.15f)),
                        Lay(p => SMin(EllR(p, -0.42f, -0.18f, 0.12f, 0.4f, -55), EllR(p, -0.3f, -0.12f, 0.11f, 0.38f, -40), 0.03f), Rgb(0.98f, 0.85f, 0.25f), 0.5f),
                        Lay(p => Circle(p, 0.1f, -0.25f, 0.22f), Rgb(0.95f, 0.55f, 0.15f), 0.6f),
                        Lay(p => Circle(p, -0.1f, -0.4f, 0.17f), Rgb(0.65f, 0.18f, 0.25f), 0.6f),
                        Lay(p => Circle(p, 0.3f, -0.45f, 0.14f), Rgb(0.45f, 0.75f, 0.2f), 0.6f),
                        Lay(p => Max(Ell(p, 0, -0.55f, 0.85f, 0.28f), p.y + 0.5f), Rgb(0.82f, 0.62f, 0.32f), 0.3f),
                        Ink(p => Max(Max(Ell(p, 0, -0.55f, 0.85f, 0.28f), p.y + 0.5f) + 0.02f, Mathf.Abs(Mathf.Repeat(p.x * 5 + p.y * 2, 1) - 0.5f) * 0.2f - 0.02f), Rgb(0.55f, 0.38f, 0.15f)),
                        Lay(p => Mathf.Abs(Ell(p, 0, -0.5f, 0.85f, 0.1f)) - 0.035f, Rgb(0.65f, 0.45f, 0.2f), 0.3f));
                case "lakad":
                    return Paint(k,
                        Lay(p => Ell(p, 0, -0.85f, 0.9f, 0.18f), Rgb(0.22f, 0.4f, 0.2f), 0.2f),
                        Lay(p => Box(p, 0, -0.2f, 0.07f, 0.68f, 0.02f), Wood, 0.3f),
                        Lay(p => SMin(Box(p, 0.15f, 0.42f, 0.42f, 0.13f, 0.03f), Tri(p, V(0.55f, 0.58f), V(0.55f, 0.26f), V(0.78f, 0.42f)), 0.02f), Rgb(0.7f, 0.5f, 0.28f), 0.3f),
                        Lay(p => SMin(Box(p, -0.15f, 0.05f, 0.42f, 0.13f, 0.03f), Tri(p, V(-0.55f, 0.21f), V(-0.55f, -0.11f), V(-0.78f, 0.05f)), 0.02f), Rgb(0.62f, 0.42f, 0.22f), 0.3f),
                        Ink(p => Min(Box(p, 0.12f, 0.42f, 0.3f, 0.015f), Box(p, -0.12f, 0.05f, 0.3f, 0.015f)), WoodDark),
                        Lay(p => Min(Tri(p, V(-0.5f, -0.78f), V(-0.42f, -0.78f), V(-0.5f, -0.5f)), Tri(p, V(-0.42f, -0.78f), V(-0.34f, -0.78f), V(-0.3f, -0.55f)), Tri(p, V(0.4f, -0.78f), V(0.48f, -0.78f), V(0.45f, -0.52f))), Rgb(0.35f, 0.6f, 0.25f), 0.2f));
                case "bayong":
                    {
                        Func<Vector2, float> bag = p => Max(Box(p, 0, -0.3f, 0.62f, 0.55f, 0.06f), Vector2.Dot(V(Mathf.Abs(p.x), p.y) - V(0.62f, 0.25f), new Vector2(0.99f, 0.14f)));
                        return Paint(k,
                            Lay(p => Max(RingSdf(p, -0.25f, 0.25f, 0.3f, 0.05f), -(p.y - 0.25f)), Rgb(0.6f, 0.42f, 0.2f), 0.3f),
                            Lay(p => Max(RingSdf(p, 0.25f, 0.25f, 0.3f, 0.05f), -(p.y - 0.25f)), Rgb(0.6f, 0.42f, 0.2f), 0.3f),
                            Lay(bag, Rgb(0.86f, 0.7f, 0.42f), 0.3f),
                            Ink(p => Max(bag(p) + 0.03f, Mathf.Min(Mathf.Abs(Mathf.Repeat((p.x + p.y) * 5, 1) - 0.5f), Mathf.Abs(Mathf.Repeat((p.x - p.y) * 5, 1) - 0.5f)) * 0.2f - 0.018f), Rgb(0.62f, 0.46f, 0.22f)),
                            Lay(p => Max(bag(p) + 0.03f, Mathf.Abs(p.y + 0.15f) - 0.08f), Rgb(0.78f, 0.18f, 0.2f), 0.3f),
                            Lay(p => Max(bag(p) + 0.03f, Mathf.Abs(p.y + 0.42f) - 0.05f), Rgb(0.2f, 0.5f, 0.55f), 0.3f));
                    }
                case "remove":
                    {
                        Func<Vector2, float> zig = p => (p.x - 0.06f * (Mathf.Abs(Mathf.Repeat(p.y * 4, 1) - 0.5f) * 2 - 0.5f));
                        Func<Vector2, float> left = p => Max(RotBox(Rot(p, -0.1f, 0, 8), 0, 0, 0.42f, 0.62f, 0, 0.06f), zig(Rot(p, -0.1f, 0, 8)));
                        Func<Vector2, float> right = p => Max(RotBox(Rot(p, 0.12f, -0.05f, -10), 0, 0, 0.42f, 0.62f, 0, 0.06f), -zig(Rot(p, 0.12f, -0.05f, -10)) + 0.02f);
                        return Paint(k,
                            Lay(left, Rgb(0.32f, 0.2f, 0.42f), 0.4f),
                            Ink(p => Max(left(p) + 0.03f, RingSdf(Rot(p, -0.1f, 0, 8), 0, 0.1f, 0.25f, 0.03f)), Rgb(0.95f, 0.8f, 0.4f, 0.8f)),
                            Lay(right, Rgb(0.32f, 0.2f, 0.42f), 0.4f),
                            Ink(p => Max(right(p) + 0.03f, RingSdf(Rot(p, 0.12f, -0.05f, -10), 0, 0.1f, 0.25f, 0.03f)), Rgb(0.95f, 0.8f, 0.4f, 0.8f)),
                            Glow(p => Min(Circle(p, 0.0f, 0.3f, 0.05f), Circle(p, 0.02f, -0.2f, 0.04f), Circle(p, -0.02f, -0.55f, 0.035f)), Rgb(1f, 0.5f, 0.15f)));
                    }
                case "chest":
                    {
                        Func<Vector2, float> body = p => Box(p, 0, -0.38f, 0.78f, 0.38f, 0.04f);
                        Func<Vector2, float> lid = p => Max(Ell(p, 0, 0.0f, 0.78f, 0.42f), -p.y);
                        return Paint(k,
                            Glow(p => Ell(p, 0, 0.02f, 0.7f, 0.05f), Rgb(1f, 0.85f, 0.4f)),
                            Lay(body, Wood, 0.3f),
                            Lay(lid, Rgb(0.6f, 0.38f, 0.2f), 0.35f),
                            Ink(p => Max(Min(body(p), lid(p)) + 0.02f, Mathf.Abs(Mathf.Repeat(p.y * 5, 1) - 0.5f) * 0.2f - 0.01f), WoodDark),
                            Lay(p => Min(Max(Min(body(p), lid(p)), Mathf.Abs(p.x + 0.5f) - 0.07f), Max(Min(body(p), lid(p)), Mathf.Abs(p.x - 0.5f) - 0.07f)), GoldC, 0.8f),
                            Lay(p => Max(body(p), Mathf.Abs(p.y + 0.74f) - 0.05f), GoldDark, 0.6f),
                            Lay(p => Box(p, 0, -0.12f, 0.15f, 0.18f, 0.04f), GoldC, 0.9f),
                            Ink(p => Min(Circle(p, 0, -0.08f, 0.04f), Box(p, 0, -0.17f, 0.015f, 0.06f)), Rgb(0.2f, 0.1f, 0.05f)));
                    }
                case "skull":
                    {
                        Func<Vector2, float> sk = p => SMin(Circle(p, 0, 0.12f, 0.55f), Box(p, 0, -0.42f, 0.3f, 0.2f, 0.08f), 0.12f);
                        return Paint(k,
                            Lay(sk, Rgb(0.92f, 0.88f, 0.8f), 0.4f),
                            Lay(p => Min(Ell(p, -0.22f, 0.05f, 0.15f, 0.17f), Ell(p, 0.22f, 0.05f, 0.15f, 0.17f), Tri(p, V(-0.07f, -0.28f), V(0.07f, -0.28f), V(0, -0.14f))), Rgb(0.12f, 0.06f, 0.08f)),
                            Glow(p => Min(Circle(p, -0.22f, 0.04f, 0.05f), Circle(p, 0.22f, 0.04f, 0.05f)), Rgb(1f, 0.25f, 0.2f)),
                            Ink(p => Max(Box(p, 0, -0.5f, 0.24f, 0.1f), Mathf.Abs(Mathf.Repeat(p.x * 10 + 0.5f, 1) - 0.5f) * 0.1f - 0.012f), Rgb(0.35f, 0.3f, 0.28f)),
                            Ink(p => Max(sk(p) + 0.04f, Min(Seg(p, 0.15f, 0.62f, 0.28f, 0.4f, 0.015f), Seg(p, 0.28f, 0.4f, 0.22f, 0.3f, 0.015f))), Rgb(0.45f, 0.4f, 0.35f)));
                    }
                case "araw":
                    return Paint(k,
                        Lay(p => Sun(p, 0, 0, 0.42f, 0.82f), Rgb(1f, 0.72f, 0.22f), 0.5f),
                        Glow(p => Circle(p, 0, 0, 0.4f), Rgb(1f, 0.9f, 0.5f)),
                        Ink(p => Min(Ell(p, -0.14f, 0.06f, 0.06f, 0.03f), Ell(p, 0.14f, 0.06f, 0.06f, 0.03f), Mathf.Abs(Circle(p, 0, 0.0f, 0.2f)) - 0.02f + Mathf.Max(0, p.y + 0.05f)), Rgb(0.7f, 0.4f, 0.08f)));

                case "kaluluwa":
                    return Paint(k,
                        Glow(p => FlameSdf((p - V(0, 0.1f)) / 0.7f) * 0.7f, Rgb(0.35f, 0.65f, 1f)),
                        Glow(p => FlameSdf((p - V(0, -0.05f)) / 0.4f) * 0.4f, Rgb(0.7f, 0.9f, 1f)),
                        Ink(p => Min(Ell(p, -0.12f, -0.12f, 0.05f, 0.08f), Ell(p, 0.12f, -0.12f, 0.05f, 0.08f)), Rgb(0.1f, 0.2f, 0.45f)));

                // ---------------- Curse and status cards ----------------
                case "card_kapit":
                    {
                        Func<Vector2, float> hand = p => SMinAll(0.06f, Box(p, 0.05f, -0.8f, 0.2f, 0.35f, 0.08f), Ell(p, 0.02f, -0.28f, 0.32f, 0.27f),
                            Seg(p, -0.24f, -0.15f, -0.38f, 0.32f, 0.07f), Seg(p, -0.38f, 0.32f, -0.3f, 0.55f, 0.05f),
                            Seg(p, -0.06f, -0.05f, -0.1f, 0.5f, 0.07f), Seg(p, -0.1f, 0.5f, 0.0f, 0.75f, 0.05f),
                            Seg(p, 0.12f, -0.06f, 0.2f, 0.45f, 0.07f), Seg(p, 0.2f, 0.45f, 0.32f, 0.65f, 0.05f),
                            Seg(p, 0.28f, -0.15f, 0.46f, 0.22f, 0.06f), Seg(p, 0.46f, 0.22f, 0.56f, 0.4f, 0.045f),
                            Seg(p, 0.3f, -0.4f, 0.62f, -0.3f, 0.07f));
                        return Paint(k,
                            Ink(p => Circle(p, 0.05f, 0.05f, 0.85f), Rgb(0.45f, 0.15f, 0.55f, 0.3f)),
                            Lay(hand, Rgb(0.6f, 0.68f, 0.58f), 0.35f),
                            Lay(p => Min(Tri(p, V(-0.34f, 0.52f), V(-0.24f, 0.55f), V(-0.24f, 0.72f)), Tri(p, V(-0.04f, 0.72f), V(0.05f, 0.74f), V(0.08f, 0.92f)), Tri(p, V(0.28f, 0.62f), V(0.36f, 0.62f), V(0.42f, 0.8f)), Tri(p, V(0.52f, 0.38f), V(0.6f, 0.36f), V(0.68f, 0.52f)), Tri(p, V(0.62f, -0.36f), V(0.64f, -0.24f), V(0.8f, -0.28f))), Rgb(0.2f, 0.12f, 0.15f)),
                            Ink(p => Max(hand(p) + 0.03f, Min(Seg(p, 0.0f, -0.7f, -0.05f, -0.35f, 0.012f), Seg(p, 0.1f, -0.75f, 0.15f, -0.4f, 0.012f), Seg(p, -0.05f, -0.35f, -0.15f, -0.2f, 0.01f))), Rgb(0.35f, 0.25f, 0.45f)),
                            Lay(p => Box(p, 0.05f, -0.66f, 0.26f, 0.07f, 0.03f), Rgb(0.5f, 0.5f, 0.55f), 0.8f));
                    }
                case "card_sumpa":
                    {
                        Func<Vector2, float> doll = p => SMinAll(0.05f, Circle(p, 0, 0.45f, 0.3f), Box(p, 0, -0.12f, 0.22f, 0.32f, 0.1f),
                            Seg(p, -0.18f, 0.05f, -0.55f, -0.12f, 0.08f), Seg(p, 0.18f, 0.05f, 0.55f, 0.12f, 0.08f),
                            Seg(p, -0.1f, -0.4f, -0.2f, -0.85f, 0.09f), Seg(p, 0.1f, -0.4f, 0.22f, -0.85f, 0.09f));
                        return Paint(k,
                            Ink(p => Circle(p, 0, 0, 0.9f), Rgb(0.5f, 0.1f, 0.4f, 0.3f)),
                            Lay(doll, Rgb(0.72f, 0.58f, 0.4f), 0.2f),
                            Ink(p => Max(doll(p) + 0.03f, Mathf.Min(Mathf.Abs(Mathf.Repeat(p.x * 9, 1) - 0.5f), Mathf.Abs(Mathf.Repeat(p.y * 9, 1) - 0.5f)) * 0.11f - 0.008f), Rgb(0.55f, 0.42f, 0.28f, 0.7f)),
                            Ink(p => Min(Seg(p, -0.18f, 0.5f, -0.06f, 0.38f, 0.02f), Seg(p, -0.18f, 0.38f, -0.06f, 0.5f, 0.02f), Seg(p, 0.06f, 0.5f, 0.18f, 0.38f, 0.02f), Seg(p, 0.06f, 0.38f, 0.18f, 0.5f, 0.02f)), Rgb(0.15f, 0.05f, 0.08f)),
                            Ink(p => Max(Mathf.Abs(p.y - 0.27f) - 0.012f, Mathf.Abs(p.x) - 0.14f), Rgb(0.15f, 0.05f, 0.08f)),
                            Ink(p => Max(Mathf.Abs(p.y - 0.27f) - 0.04f, Mathf.Abs(Mathf.Repeat(p.x * 18, 1) - 0.5f) * 0.05f - 0.006f + Mathf.Max(0, Mathf.Abs(p.x) - 0.14f)), Rgb(0.15f, 0.05f, 0.08f)),
                            Lay(p => Box(p, 0, -0.08f, 0.23f, 0.06f, 0.02f), Rgb(0.7f, 0.12f, 0.15f), 0.3f),
                            Lay(p => Min(Seg(p, -0.1f, -0.05f, -0.55f, 0.55f, 0.018f), Seg(p, 0.12f, -0.25f, 0.62f, 0.2f, 0.018f), Seg(p, 0.05f, 0.5f, 0.45f, 0.85f, 0.018f)), Rgb(0.82f, 0.84f, 0.9f), 0.9f),
                            Lay(p => Min(Circle(p, -0.55f, 0.55f, 0.07f), Circle(p, 0.62f, 0.2f, 0.07f), Circle(p, 0.45f, 0.85f, 0.07f)), Rgb(0.9f, 0.15f, 0.2f), 0.8f));
                    }
                case "card_hilo":
                    return Paint(k,
                        Glow(p =>
                        {
                            float d = 9;
                            int n = 60;
                            Vector2 prev = Vector2.zero;
                            for (int i = 0; i <= n; i++)
                            {
                                float t = i / (float)n, a = t * Mathf.PI * 5.2f, r = 0.05f + t * 0.68f;
                                var q = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.9f);
                                if (i > 0) d = Mathf.Min(d, Seg(p, prev.x, prev.y, q.x, q.y, 0.03f + t * 0.06f));
                                prev = q;
                            }
                            return d;
                        }, Rgb(0.78f, 0.5f, 1f)),
                        Ink(p => Min(Star(p, 0.72f, 0.62f, 0.14f), Star(p, -0.78f, 0.5f, 0.11f), Star(p, 0.75f, -0.62f, 0.1f), Star(p, -0.62f, -0.72f, 0.12f)), Rgb(1f, 0.92f, 0.45f)));
            }
            return null;
        }

        public static Sprite ThingOr(string id, Sprite fallback) { var s = Thing(id); return s != null ? s : fallback; }

        /// <summary>A sun: a disc with pointed rays.</summary>
        static float Sun(Vector2 p, float cx, float cy, float r, float rays)
        {
            var q = p - V(cx, cy);
            float a = Mathf.Atan2(q.y, q.x);
            float spikes = r + (rays - r) * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 6)), 6);
            return Mathf.Min(q.magnitude - r, (q.magnitude - spikes) * 0.5f);
        }

        /// <summary>A four-pointed sparkle.</summary>
        static float Star(Vector2 p, float cx, float cy, float r)
        {
            var q = p - V(cx, cy);
            q = new Vector2(Mathf.Abs(q.x), Mathf.Abs(q.y));
            return (Mathf.Pow(q.x / r, 0.5f) + Mathf.Pow(q.y / r, 0.5f) - 1) * r * 0.5f;
        }
    }
}
