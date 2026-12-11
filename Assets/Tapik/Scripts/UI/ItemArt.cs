// Painted relic and potion art, generated in code. Each item is a stack of coloured signed-distance layers;
// the painter adds an ink outline, bevel lighting from the top-left, a specular glint and, for magical parts,
// a soft glow. Sprites are full colour: draw them with Color.white. Replace any of them by adding a sprite named
// after the item id to Assets/Resources/CardArt.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tapik.UI
{
    public static partial class Icons
    {
        class Layer
        {
            public Func<Vector2, float> D; public Color C; public float Gloss; public bool Glow, Flat;
        }

        static Layer Lay(Func<Vector2, float> d, Color c, float gloss = 0.35f) { return new Layer { D = d, C = c, Gloss = gloss }; }
        static Layer Glow(Func<Vector2, float> d, Color c) { return new Layer { D = d, C = c, Gloss = 0.2f, Glow = true }; }
        static Layer Ink(Func<Vector2, float> d, Color c) { return new Layer { D = d, C = c, Flat = true }; }

        static Color Rgb(float r, float g, float b, float a = 1) { return new Color(r, g, b, a); }

        /// <summary>Local coordinates of p in a frame centred at (cx, cy) and rotated by deg.</summary>
        static Vector2 Rot(Vector2 p, float cx, float cy, float deg)
        {
            float a = -deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            var q = p - new Vector2(cx, cy);
            return new Vector2(q.x * c - q.y * s, q.x * s + q.y * c);
        }

        static float RingSdf(Vector2 p, float cx, float cy, float r, float t) { return Mathf.Abs(Circle(p, cx, cy, r)) - t; }

        static Sprite Paint(string key, params Layer[] layers)
        {
            Sprite s;
            if (cache.TryGetValue(key, out s) && s != null) return s;
            const int n = 160;
            float px = 2f / n, e = px * 0.75f, stroke = 0.06f;
            var L = new Vector2(-0.62f, 0.78f);
            var outPx = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2((x + 0.5f) / n * 2 - 1, (y + 0.5f) / n * 2 - 1);
                    float r = 0, g = 0, b = 0, a = 0;

                    // Glow halo under everything: a low, ember-like bloom, never a bright cartoon halo.
                    foreach (var l in layers)
                    {
                        if (!l.Glow) continue;
                        float d = l.D(p);
                        if (d <= 0) continue;
                        float h = Mathf.Exp(-d * 9f) * 0.38f;
                        Over(ref r, ref g, ref b, ref a, Mute(l.C, 0.85f, 0.85f), h);
                    }

                    // Heavy ink outline, slightly rough like a brush line.
                    float dmin = 9;
                    foreach (var l in layers) if (!l.Flat) dmin = Mathf.Min(dmin, l.D(p));
                    float rough = (Hash(p * 23f) - 0.5f) * 0.012f;
                    float oc = Mathf.Clamp01(0.5f - (dmin - stroke + rough) / px);
                    Over(ref r, ref g, ref b, ref a, new Color(0.035f, 0.02f, 0.045f), oc * 0.97f);

                    // Layers, bottom to top, in a dark folk style: muted colour, deep shadow falling to the
                    // bottom-right, etched hatching in the shadow, a thin cold moonlight rim, film grain.
                    float grain = (Hash(p * 97f) - 0.5f) * 0.07f;
                    foreach (var l in layers)
                    {
                        float d = l.D(p);
                        float cov = Mathf.Clamp01(0.5f - d / px);
                        if (cov <= 0) continue;
                        Color c;
                        if (l.Flat) c = Mute(l.C, 0.7f, 0.85f);
                        else
                        {
                            var grad = new Vector2(l.D(p + new Vector2(e, 0)) - l.D(p - new Vector2(e, 0)), l.D(p + new Vector2(0, e)) - l.D(p - new Vector2(0, e)));
                            float gm = grad.magnitude;
                            Vector2 nrm = gm > 1e-6f ? grad / gm : Vector2.zero;
                            float rim = 1 - Mathf.Clamp01(-d / 0.18f);               // 1 at the edge, 0 deep inside
                            float lit = Vector2.Dot(nrm, L) * rim;
                            float shade = 0.6f + 0.36f * lit + 0.24f * p.y - 0.12f * p.x;
                            // Etched hatching where the form turns away from the light.
                            float dark = Mathf.Clamp01((0.62f - shade) * 3f);
                            float line = Mathf.Clamp01(1 - Mathf.Abs(Mathf.Repeat((p.x - p.y) * 30f, 1) - 0.5f) * 5f);
                            shade *= 1 - 0.3f * dark * line;
                            float inner = Mathf.Clamp01(-d / 0.035f);
                            shade *= Mathf.Lerp(0.6f, 1f, inner);
                            Color baseC = Mute(l.C, l.Glow ? 0.72f : 0.6f, l.Glow ? 0.92f : 0.88f);
                            float moon = Mathf.Pow(Mathf.Max(0, lit), 4) * 0.32f;           // cold rim light
                            float spec = l.Gloss * Mathf.Pow(Mathf.Max(0, lit), 14) * 0.45f;  // tight, dim glint
                            if (l.Glow) shade = Mathf.Lerp(shade, 1.05f, 0.55f);              // magic keeps its own light
                            c = new Color(Mathf.Clamp01(baseC.r * shade + moon * 0.62f + spec + grain),
                                          Mathf.Clamp01(baseC.g * shade + moon * 0.68f + spec + grain),
                                          Mathf.Clamp01(baseC.b * shade + moon * 0.9f + spec + grain), l.C.a);
                        }
                        Over(ref r, ref g, ref b, ref a, c, cov * c.a);
                    }
                    outPx[y * n + x] = new Color32((byte)(r * 255), (byte)(g * 255), (byte)(b * 255), (byte)(a * 255));
                }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
            t.SetPixels32(outPx); t.Apply(false, true);
            s = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100);
            cache[key] = s;
            return s;
        }

        /// <summary>Desaturates toward grey (sat 0..1) and scales brightness, for the muted dark palette.</summary>
        static Color Mute(Color c, float sat, float value)
        {
            float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            return new Color((lum + (c.r - lum) * sat) * value, (lum + (c.g - lum) * sat) * value, (lum + (c.b - lum) * sat) * value, c.a);
        }

        static float Hash(Vector2 p)
        {
            float h = Mathf.Sin(p.x * 12.9898f + p.y * 78.233f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        /// <summary>Straight-alpha "over" compositing into r, g, b, a.</summary>
        static void Over(ref float r, ref float g, ref float b, ref float a, Color c, float k)
        {
            if (k <= 0) return;
            float na = k + a * (1 - k);
            if (na <= 0) return;
            r = (c.r * k + r * a * (1 - k)) / na;
            g = (c.g * k + g * a * (1 - k)) / na;
            b = (c.b * k + b * a * (1 - k)) / na;
            a = na;
        }

        public static Sprite Pause { get { return Get("pause", p => Min(Box(p, -0.3f, 0, 0.16f, 0.62f, 0.07f), Box(p, 0.3f, 0, 0.16f, 0.62f, 0.07f))); } }
        public static Sprite Play { get { return Get("play", p => Tri(p, V(-0.45f, -0.65f), V(-0.45f, 0.65f), V(0.7f, 0))); } }
        public static Sprite Book { get { return Get("book", p => Min(Max(Box(p, -0.42f, 0, 0.4f, 0.66f, 0.08f), -Box(p, -0.42f, 0, 0.24f, 0.5f)), Max(Box(p, 0.42f, 0, 0.4f, 0.66f, 0.08f), -Box(p, 0.42f, 0, 0.24f, 0.5f)), Box(p, -0.42f, 0.14f, 0.16f, 0.07f), Box(p, 0.42f, 0.14f, 0.16f, 0.07f), Box(p, -0.42f, -0.16f, 0.16f, 0.07f), Box(p, 0.42f, -0.16f, 0.16f, 0.07f))); } }
        public static Sprite Gear
        {
            get
            {
                return Get("gear", p =>
                {
                    float teeth = 9;
                    for (int i = 0; i < 8; i++) teeth = Mathf.Min(teeth, Box(Rot(p, 0, 0, i * 45), 0, 0.68f, 0.15f, 0.17f, 0.03f));
                    return Mathf.Max(Mathf.Min(Circle(p, 0, 0, 0.58f), teeth), -Circle(p, 0, 0, 0.24f));
                });
            }
        }

        public static Sprite Door { get { return Get("door", p => Min(Max(Box(p, -0.22f, 0, 0.46f, 0.8f, 0.06f), -Box(p, -0.22f, 0, 0.28f, 0.62f)), Box(p, 0.3f, 0, 0.36f, 0.1f), Tri(p, V(0.5f, 0.32f), V(0.5f, -0.32f), V(0.92f, 0)))); } }

        // ========================== Relics ==========================

        public static Sprite Relic(string id)
        {
            switch (id)
            {
                case "bawang":
                    {
                        Func<Vector2, float> bulb = p => SMin(SMin(Ell(p, 0, -0.2f, 0.6f, 0.55f), Ell(p, -0.32f, -0.25f, 0.38f, 0.48f), 0.1f),
                            SMin(Ell(p, 0.32f, -0.25f, 0.38f, 0.48f), Tri(p, V(-0.13f, 0.2f), V(0.13f, 0.2f), V(0.02f, 0.88f)), 0.12f), 0.1f);
                        return Paint("relic_" + id,
                            Lay(p => Min(Seg(p, -0.25f, -0.72f, -0.35f, -0.9f, 0.025f), Seg(p, 0, -0.75f, 0, -0.95f, 0.025f), Seg(p, 0.22f, -0.72f, 0.33f, -0.9f, 0.025f)), Rgb(0.72f, 0.6f, 0.45f)),
                            Lay(bulb, Rgb(0.95f, 0.92f, 0.86f), 0.5f),
                            Ink(p => Max(bulb(p) + 0.04f, Ell(p, 0.12f, -0.15f, 0.25f, 0.5f)), Rgb(0.78f, 0.62f, 0.82f, 0.55f)),
                            Ink(p => Max(bulb(p) + 0.03f, Min(Seg(p, 0, 0.25f, 0.02f, -0.7f, 0.018f), Seg(p, -0.3f, 0.12f, -0.4f, -0.62f, 0.018f), Seg(p, 0.3f, 0.12f, 0.4f, -0.62f, 0.018f))), Rgb(0.62f, 0.52f, 0.5f, 0.8f)));
                    }
                case "yosi_ng_kapre":
                    return Paint("relic_" + id,
                        Lay(p => Min(Circle(p, 0.5f, 0.62f, 0.13f), Circle(p, 0.32f, 0.78f, 0.1f), Circle(p, 0.52f, 0.9f, 0.08f)), Rgb(0.75f, 0.75f, 0.82f, 0.7f), 0.1f),
                        Lay(p => Seg(p, -0.78f, -0.55f, 0.48f, 0.3f, 0.15f), Rgb(0.5f, 0.3f, 0.16f), 0.3f),
                        Lay(p => Seg(p, -0.38f, -0.28f, -0.22f, -0.17f, 0.165f), Rgb(0.88f, 0.68f, 0.25f), 0.6f),
                        Lay(p => Seg(p, 0.42f, 0.26f, 0.5f, 0.31f, 0.15f), Rgb(0.6f, 0.58f, 0.58f), 0.1f),
                        Glow(p => Circle(p, 0.55f, 0.35f, 0.1f), Rgb(1f, 0.45f, 0.1f)));
                case "lubid_ng_tikbalang":
                    {
                        Func<Vector2, float> rope = p => Min(RingSdf(p, -0.05f, 0.1f, 0.52f, 0.12f), RingSdf(p, -0.05f, 0.1f, 0.25f, 0.1f), Seg(p, 0.42f, -0.22f, 0.78f, -0.82f, 0.11f));
                        return Paint("relic_" + id,
                            Lay(rope, Rgb(0.78f, 0.62f, 0.36f), 0.25f),
                            Ink(p =>
                            {
                                float d = 9;
                                for (int i = 0; i < 18; i++)
                                {
                                    float a = i * Mathf.PI * 2 / 18, c = Mathf.Cos(a), s = Mathf.Sin(a);
                                    d = Mathf.Min(d, Seg(p, -0.05f + c * 0.43f, 0.1f + s * 0.43f, -0.05f + c * 0.6f + s * 0.06f, 0.1f + s * 0.6f - c * 0.06f, 0.016f));
                                }
                                return Max(rope(p) + 0.02f, d);
                            }, Rgb(0.45f, 0.32f, 0.16f, 0.9f)),
                            Lay(p => Circle(p, 0.8f, -0.86f, 0.1f), Rgb(0.88f, 0.75f, 0.5f)));
                    }
                case "buntot_ng_sigbin":
                    return Paint("relic_" + id,
                        Lay(p =>
                        {
                            float d = 9;
                            for (int i = 0; i < 12; i++)
                            {
                                float t = i / 11f, a = Mathf.Lerp(-2.4f, 1.1f, t);
                                d = SMin(d, Circle(p, -0.05f + Mathf.Cos(a) * 0.55f, -0.05f + Mathf.Sin(a) * 0.6f, Mathf.Lerp(0.2f, 0.07f, t)), 0.08f);
                            }
                            return d;
                        }, Rgb(0.32f, 0.26f, 0.32f), 0.3f),
                        Lay(p => Min(Tri(p, V(0.15f, 0.48f), V(0.35f, 0.5f), V(0.38f, 0.95f)), Tri(p, V(0.2f, 0.5f), V(0.42f, 0.42f), V(0.6f, 0.85f)), Tri(p, V(0.12f, 0.44f), V(0.3f, 0.52f), V(0.05f, 0.88f))), Rgb(0.18f, 0.14f, 0.2f)),
                        Lay(p => RingSdf(p, -0.4f, -0.52f, 0.17f, 0.05f), Rgb(0.85f, 0.2f, 0.22f), 0.6f));
                case "pulang_sinulid":
                    return Paint("relic_" + id,
                        Lay(p => Box(p, -0.12f, 0, 0.3f, 0.6f, 0.04f), Rgb(0.7f, 0.5f, 0.3f)),
                        Lay(p => Box(p, -0.12f, 0, 0.36f, 0.44f, 0.08f), Rgb(0.85f, 0.12f, 0.16f), 0.45f),
                        Ink(p => Max(Box(p, -0.12f, 0, 0.36f, 0.44f, 0.08f) + 0.02f, Mathf.Abs(Mathf.Repeat(p.y * 9 + p.x * 1.5f, 1) - 0.5f) * 0.11f - 0.012f), Rgb(0.55f, 0.04f, 0.08f, 0.8f)),
                        Lay(p => Box(p, -0.12f, 0.58f, 0.5f, 0.09f, 0.04f), Rgb(0.6f, 0.4f, 0.22f)),
                        Lay(p => Box(p, -0.12f, -0.58f, 0.5f, 0.09f, 0.04f), Rgb(0.6f, 0.4f, 0.22f)),
                        Lay(p => Seg(p, 0.55f, -0.82f, 0.82f, 0.5f, 0.035f), Rgb(0.85f, 0.88f, 0.95f), 0.9f),
                        Ink(p => Mathf.Abs(Circle(p, 0.42f, -0.1f, 0.3f)) - 0.02f + Mathf.Max(0, -p.x + 0.22f), Rgb(0.9f, 0.15f, 0.2f)));
                case "salakot_ni_nuno":
                    {
                        Func<Vector2, float> hat = p => SMin(Tri(p, V(-0.92f, -0.12f), V(0.92f, -0.12f), V(0, 0.55f)), Ell(p, 0, -0.14f, 0.92f, 0.12f), 0.05f);
                        return Paint("relic_" + id,
                            Ink(p => Mathf.Abs(Ell(p, 0, -0.3f, 0.45f, 0.4f)) - 0.025f + Mathf.Max(0, p.y + 0.2f), Rgb(0.35f, 0.2f, 0.1f)),
                            Lay(hat, Rgb(0.86f, 0.68f, 0.36f), 0.3f),
                            Ink(p => Max(hat(p) + 0.03f, Mathf.Abs(Mathf.Repeat((p - V(0, 0.55f)).magnitude * 7, 1) - 0.5f) * 0.14f - 0.014f), Rgb(0.55f, 0.38f, 0.16f, 0.85f)),
                            Lay(p => Circle(p, 0, 0.56f, 0.08f), Rgb(0.6f, 0.4f, 0.2f)));
                    }
                case "perlas_ng_magindara":
                    {
                        Func<Vector2, float> shell = p => Max(Ell(p, 0, -0.15f, 0.82f, 0.62f), p.y + 0.12f - 0.45f);
                        return Paint("relic_" + id,
                            Lay(p => Max(Ell(p, 0, 0.12f, 0.75f, 0.55f), -(p.y - 0.05f)), Rgb(0.75f, 0.45f, 0.55f)),
                            Lay(p => Max(shell(p), p.y - 0.05f), Rgb(0.95f, 0.65f, 0.7f), 0.4f),
                            Ink(p =>
                            {
                                float d = 9;
                                for (int i = -3; i <= 3; i++) d = Mathf.Min(d, Seg(p, 0, -0.68f, i * 0.24f, 0.0f, 0.016f));
                                return Max(Max(shell(p), p.y - 0.05f) + 0.03f, d);
                            }, Rgb(0.7f, 0.4f, 0.48f, 0.8f)),
                            Glow(p => Circle(p, 0, 0.12f, 0.3f), Rgb(0.95f, 0.95f, 1f)));
                    }
                case "itim_na_kanin":
                    return Paint("relic_" + id,
                        Lay(p => Ell(p, 0, 0.12f, 0.62f, 0.38f), Rgb(0.16f, 0.1f, 0.2f), 0.5f),
                        Ink(p =>
                        {
                            float d = 9;
                            for (int i = 0; i < 14; i++) d = Mathf.Min(d, EllR(p, -0.45f + (i * 37 % 90) / 100f, 0.0f + (i * 53 % 40) / 100f, 0.05f, 0.025f, i * 47));
                            return Max(Ell(p, 0, 0.12f, 0.62f, 0.38f), d);
                        }, Rgb(0.4f, 0.3f, 0.48f)),
                        Lay(p => Max(Circle(p, 0, 0.1f, 0.78f), p.y - 0.1f), Rgb(0.6f, 0.22f, 0.15f), 0.4f),
                        Lay(p => Box(p, 0, -0.74f, 0.3f, 0.07f, 0.03f), Rgb(0.45f, 0.16f, 0.1f)),
                        Ink(p => Mathf.Abs(Max(Circle(p, 0, 0.1f, 0.62f), p.y + 0.15f)) - 0.025f + Mathf.Max(0, Circle(p, 0, 0.1f, 0.74f)), Rgb(0.9f, 0.7f, 0.3f, 0.9f)));
                case "asin":
                    return Paint("relic_" + id,
                        Lay(p => SMin(Ell(p, -0.1f, -0.15f, 0.5f, 0.55f), Box(p, -0.1f, 0.42f, 0.24f, 0.12f, 0.04f), 0.1f), Rgb(0.72f, 0.4f, 0.24f), 0.3f),
                        Lay(p => Box(p, -0.1f, 0.55f, 0.32f, 0.06f, 0.03f), Rgb(0.6f, 0.32f, 0.18f)),
                        Ink(p => Mathf.Abs(Ell(p, -0.1f, -0.15f, 0.42f, 0.1f)) - 0.02f + Mathf.Max(0, Ell(p, -0.1f, -0.15f, 0.5f, 0.55f)), Rgb(0.95f, 0.8f, 0.55f)),
                        Lay(p => Max(Ell(p, 0.42f, -0.78f, 0.5f, 0.22f), -(p.y + 0.82f)), Rgb(0.95f, 0.97f, 1f), 0.6f),
                        Lay(p => Min(RotBox(p, 0.3f, -0.55f, 0.08f, 0.08f, 20, 0.01f), RotBox(p, 0.55f, -0.62f, 0.07f, 0.07f, -15, 0.01f), RotBox(p, 0.72f, -0.45f, 0.06f, 0.06f, 35, 0.01f)), Rgb(0.95f, 0.98f, 1f), 0.9f));
                case "agimat":
                    {
                        Func<Vector2, float> tri = p => Tri(p, V(-0.6f, -0.62f), V(0.6f, -0.62f), V(0, 0.42f));
                        return Paint("relic_" + id,
                            Ink(p => Min(Seg(p, 0, 0.42f, -0.42f, 0.95f, 0.025f), Seg(p, 0, 0.42f, 0.42f, 0.95f, 0.025f)), Rgb(0.45f, 0.3f, 0.15f)),
                            Lay(tri, Rgb(0.92f, 0.72f, 0.26f), 0.7f),
                            Lay(p => Tri(p, V(-0.42f, -0.5f), V(0.42f, -0.5f), V(0, 0.2f)), Rgb(0.28f, 0.15f, 0.1f)),
                            Lay(p => Ell(p, 0, -0.24f, 0.2f, 0.1f), Rgb(0.95f, 0.92f, 0.85f), 0.5f),
                            Glow(p => Circle(p, 0, -0.24f, 0.065f), Rgb(0.95f, 0.3f, 0.2f)),
                            Lay(p => RingSdf(p, 0, 0.47f, 0.07f, 0.025f), Rgb(0.92f, 0.72f, 0.26f), 0.7f));
                    }
                case "kandila":
                    return Paint("relic_" + id,
                        Lay(p => SMin(Ell(p, 0, -0.8f, 0.55f, 0.12f), Box(p, 0, -0.72f, 0.18f, 0.06f), 0.05f), Rgb(0.8f, 0.6f, 0.3f), 0.7f),
                        Lay(p => SMin(Box(p, 0, -0.25f, 0.22f, 0.48f, 0.03f), Min(Circle(p, -0.12f, 0.15f, 0.07f), Ell(p, -0.14f, 0.0f, 0.05f, 0.16f), Ell(p, 0.13f, 0.05f, 0.045f, 0.12f)), 0.04f), Rgb(0.96f, 0.9f, 0.75f), 0.4f),
                        Ink(p => Seg(p, 0, 0.23f, 0.02f, 0.36f, 0.02f), Rgb(0.15f, 0.1f, 0.08f)),
                        Glow(p => FlameSdf((p - V(0, 0.55f)) / 0.32f) * 0.32f, Rgb(1f, 0.62f, 0.15f)),
                        Glow(p => FlameSdf((p - V(0, 0.5f)) / 0.16f) * 0.16f, Rgb(1f, 0.95f, 0.65f)));
                case "pamaypay":
                    {
                        Func<Vector2, float> fan = p =>
                        {
                            var q = p - V(0, -0.65f);
                            return Max(Circle(p, 0, -0.65f, 1.35f), -Circle(p, 0, -0.65f, 0.3f), Vector2.Dot(q, new Vector2(-0.83f, -0.56f)), Vector2.Dot(q, new Vector2(0.83f, -0.56f)));
                        };
                        return Paint("relic_" + id,
                            Lay(fan, Rgb(0.82f, 0.25f, 0.28f), 0.35f),
                            Ink(p => Max(fan(p) + 0.03f, Mathf.Abs(Circle(p, 0, -0.65f, 1.05f)) - 0.05f), Rgb(0.95f, 0.75f, 0.3f)),
                            Ink(p =>
                            {
                                float d = 9;
                                for (int i = 0; i <= 8; i++) { float a = Mathf.Lerp(0.98f, 2.16f, i / 8f); d = Mathf.Min(d, Seg(p, 0, -0.65f, Mathf.Cos(a) * 1.33f, -0.65f + Mathf.Sin(a) * 1.33f, 0.018f)); }
                                return Max(fan(p) + 0.01f, d);
                            }, Rgb(0.4f, 0.1f, 0.12f, 0.85f)),
                            Lay(p => Circle(p, 0, -0.62f, 0.12f), Rgb(0.45f, 0.28f, 0.14f), 0.6f));
                    }
                case "tinapay":
                    {
                        Func<Vector2, float> loaf = p => Ell(p, 0, -0.08f, 0.82f, 0.5f);
                        return Paint("relic_" + id,
                            Lay(loaf, Rgb(0.82f, 0.55f, 0.26f), 0.4f),
                            Ink(p => Max(loaf(p) + 0.05f, Ell(p, 0, -0.45f, 0.9f, 0.35f)), Rgb(0.95f, 0.8f, 0.55f, 0.55f)),
                            Lay(p => Min(EllR(p, -0.4f, 0.1f, 0.18f, 0.06f, 60), EllR(p, 0, 0.18f, 0.2f, 0.06f, 60), EllR(p, 0.4f, 0.1f, 0.18f, 0.06f, 60)), Rgb(0.98f, 0.86f, 0.6f), 0.2f),
                            Ink(p => Min(Circle(p, -0.55f, -0.1f, 0.025f), Circle(p, 0.2f, -0.2f, 0.025f), Circle(p, 0.6f, -0.05f, 0.02f), Circle(p, -0.15f, -0.3f, 0.02f)), Rgb(0.98f, 0.95f, 0.85f)));
                    }
                case "anting_anting":
                    return Paint("relic_" + id,
                        Lay(p => RingSdf(p, 0, 0.78f, 0.12f, 0.045f), Rgb(0.8f, 0.6f, 0.28f), 0.7f),
                        Lay(p => Circle(p, 0, -0.08f, 0.7f), Rgb(0.78f, 0.56f, 0.25f), 0.65f),
                        Ink(p => RingSdf(p, 0, -0.08f, 0.56f, 0.03f), Rgb(0.4f, 0.25f, 0.1f)),
                        Ink(p =>
                        {
                            float d = 9;
                            for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6; d = Mathf.Min(d, Seg(p, Mathf.Cos(a) * 0.36f, -0.08f + Mathf.Sin(a) * 0.36f, Mathf.Cos(a) * 0.5f, -0.08f + Mathf.Sin(a) * 0.5f, 0.022f)); }
                            return d;
                        }, Rgb(0.5f, 0.32f, 0.12f)),
                        Lay(p => Tri(p, V(-0.27f, -0.28f), V(0.27f, -0.28f), V(0, 0.2f)), Rgb(0.95f, 0.8f, 0.4f), 0.8f),
                        Ink(p => Ell(p, 0, -0.12f, 0.1f, 0.05f), Rgb(0.3f, 0.15f, 0.05f)));
                case "mutya_ng_kagubatan":
                    {
                        Func<Vector2, float> gem = p => Min(Tri(p, V(-0.48f, 0.12f), V(0.48f, 0.12f), V(0, -0.72f)), Max(Box(p, 0, 0.27f, 0.48f, 0.15f), Tri(p, V(-0.75f, 0.12f), V(0.75f, 0.12f), V(0, 1.1f))));
                        return Paint("relic_" + id,
                            Lay(p => Min(EllR(p, -0.55f, -0.1f, 0.35f, 0.14f, 35), EllR(p, 0.55f, -0.1f, 0.35f, 0.14f, -35), EllR(p, -0.42f, -0.48f, 0.3f, 0.12f, 10), EllR(p, 0.42f, -0.48f, 0.3f, 0.12f, -10)), Rgb(0.25f, 0.55f, 0.22f), 0.4f),
                            Lay(gem, Rgb(0.2f, 0.6f, 0.42f), 0.9f),
                            Ink(p => Max(gem(p) + 0.02f, Min(Seg(p, -0.48f, 0.12f, 0.48f, 0.12f, 0.015f), Seg(p, -0.2f, 0.42f, -0.15f, 0.12f, 0.015f), Seg(p, 0.2f, 0.42f, 0.15f, 0.12f, 0.015f), Seg(p, -0.15f, 0.12f, 0, -0.72f, 0.015f), Seg(p, 0.15f, 0.12f, 0, -0.72f, 0.015f))), Rgb(0.05f, 0.4f, 0.2f, 0.7f)));
                    }
                case "korona_ng_diwata":
                    {
                        Func<Vector2, float> crown = p => SMin(Box(p, 0, -0.38f, 0.72f, 0.18f, 0.04f),
                            Min(Tri(p, V(-0.72f, -0.25f), V(-0.38f, -0.25f), V(-0.62f, 0.38f)), Tri(p, V(-0.45f, -0.25f), V(-0.1f, -0.25f), V(-0.3f, 0.5f)),
                                Tri(p, V(-0.2f, -0.25f), V(0.2f, -0.25f), V(0, 0.72f)), Tri(p, V(0.1f, -0.25f), V(0.45f, -0.25f), V(0.3f, 0.5f)), Tri(p, V(0.38f, -0.25f), V(0.72f, -0.25f), V(0.62f, 0.38f))), 0.03f);
                        return Paint("relic_" + id,
                            Lay(crown, Rgb(0.9f, 0.9f, 0.98f), 0.8f),
                            Lay(p => Min(Circle(p, -0.62f, 0.42f, 0.07f), Circle(p, -0.3f, 0.55f, 0.07f), Circle(p, 0.3f, 0.55f, 0.07f), Circle(p, 0.62f, 0.42f, 0.07f)), Rgb(0.95f, 0.95f, 1f), 0.9f),
                            Glow(p => Circle(p, 0, 0.78f, 0.1f), Rgb(0.5f, 0.85f, 1f)),
                            Glow(p => Ell(p, 0, -0.38f, 0.12f, 0.1f), Rgb(0.4f, 0.7f, 1f)),
                            Lay(p => Min(Ell(p, -0.42f, -0.38f, 0.07f, 0.06f), Ell(p, 0.42f, -0.38f, 0.07f, 0.06f)), Rgb(0.4f, 0.95f, 0.6f), 0.9f));
                    }
                case "tungkod_ng_ermitanyo":
                    return Paint("relic_" + id,
                        Lay(p => Seg(p, -0.55f, -0.92f, 0.08f, 0.6f, 0.07f), Rgb(0.5f, 0.32f, 0.18f), 0.3f),
                        Lay(p => Mathf.Max(RingSdf(p, 0.3f, 0.62f, 0.22f, 0.065f), -Mathf.Max(p.x - 0.3f, p.y - 0.62f)), Rgb(0.5f, 0.32f, 0.18f), 0.3f),
                        Lay(p => Seg(p, -0.32f, -0.5f, -0.2f, -0.28f, 0.1f), Rgb(0.55f, 0.18f, 0.2f), 0.3f),
                        Glow(p => Circle(p, 0.3f, 0.62f, 0.14f), Rgb(0.65f, 0.45f, 1f)));
            }
            return Paint("relic_unknown", Glow(p => Circle(p, 0, 0, 0.5f), Rgb(0.8f, 0.7f, 1f)));
        }

        // ========================== Potions ==========================

        public static Sprite Potion(string id)
        {
            Func<Vector2, float> glass; Color liquid; float level; Color glassCol = Rgb(0.75f, 0.88f, 0.98f, 0.38f);
            Func<Vector2, float> extra = null; Color extraCol = Color.white;
            switch (id)
            {
                case "salabat":       // ginger tea: round flask of amber
                    glass = p => SMin(Circle(p, 0, -0.28f, 0.56f), Box(p, 0, 0.38f, 0.15f, 0.25f, 0.03f), 0.08f);
                    liquid = Rgb(0.95f, 0.55f, 0.12f); level = 0.05f;
                    extra = p => Min(EllR(p, 0.55f, -0.75f, 0.22f, 0.08f, 20), Circle(p, 0.4f, -0.72f, 0.09f), Circle(p, 0.72f, -0.68f, 0.07f)); extraCol = Rgb(0.85f, 0.65f, 0.35f);
                    break;
                case "lambanog":      // coconut wine: tall bottle, clear
                    glass = p => SMin(Box(p, 0, -0.3f, 0.36f, 0.55f, 0.12f), Box(p, 0, 0.45f, 0.11f, 0.32f, 0.03f), 0.12f);
                    liquid = Rgb(0.85f, 0.93f, 1f, 0.85f); level = 0.1f; glassCol = Rgb(0.55f, 0.85f, 0.7f, 0.45f);
                    break;
                case "tawas":         // alum: faceted crystal bottle
                    glass = p => SMin(Max(Box(p, 0, -0.25f, 0.5f, 0.6f), Vector2.Dot(MirX(p) - V(0.5f, 0.05f), new Vector2(0.7f, 0.7f)), Vector2.Dot(MirX(p) - V(0.5f, -0.55f), new Vector2(0.7f, -0.7f))), Box(p, 0, 0.45f, 0.14f, 0.2f, 0.03f), 0.04f);
                    liquid = Rgb(0.7f, 0.95f, 1f); level = 0.15f;
                    break;
                case "langis_ng_niyog": // coconut oil: squat jar
                    glass = p => SMin(Ell(p, 0, -0.32f, 0.62f, 0.5f), Box(p, 0, 0.25f, 0.24f, 0.16f, 0.04f), 0.1f);
                    liquid = Rgb(0.98f, 0.85f, 0.35f); level = -0.05f;
                    extra = p => Min(Circle(p, -0.62f, -0.72f, 0.2f), Circle(p, -0.35f, -0.82f, 0.13f)); extraCol = Rgb(0.45f, 0.28f, 0.15f);
                    break;
                case "gayuma":        // love potion: heart vial
                    glass = p =>
                    {
                        var q = new Vector2(Mathf.Abs(p.x), p.y + 0.2f);
                        float heart = SMin(Circle(q, 0.26f, 0.12f, 0.32f), Tri(q, V(0, -0.65f), V(0.56f, 0.05f), V(0, 0.15f)), 0.06f);
                        return SMin(heart, Box(p, 0, 0.42f, 0.1f, 0.2f, 0.03f), 0.05f);
                    };
                    liquid = Rgb(0.62f, 0.12f, 0.22f); level = 0.15f;
                    break;
                default:
                    glass = p => SMin(Circle(p, 0, -0.28f, 0.55f), Box(p, 0, 0.38f, 0.15f, 0.25f, 0.03f), 0.08f);
                    liquid = Rgb(0.6f, 0.8f, 1f); level = 0f;
                    break;
            }
            var lay = new List<Layer>();
            if (extra != null) lay.Add(Lay(extra, extraCol));
            lay.Add(Lay(glass, glassCol, 0.9f));
            var g = glass; float lv = level; var liq = liquid;
            lay.Add(Glow(p => Max(g(p) + 0.07f, p.y - lv - 0.03f * Mathf.Sin(p.x * 9)), liq));
            lay.Add(Ink(p => Max(g(p) + 0.12f, Mathf.Abs(p.y - lv - 0.03f * Mathf.Sin(p.x * 9)) - 0.018f), Color.Lerp(liq, Color.white, 0.6f)));
            lay.Add(Ink(p => Max(g(p) + 0.1f, EllR(p, -0.25f, -0.15f, 0.06f, 0.24f, -15)), Rgb(1, 1, 1, 0.7f)));
            // Lip and cork above the neck.
            float top = -1;
            for (float y = 1; y > -1; y -= 0.01f) if (glass(new Vector2(0, y)) < 0) { top = y; break; }
            float tp = top;
            lay.Add(Lay(p => Box(p, 0, tp - 0.02f, 0.2f, 0.05f, 0.03f), Rgb(0.8f, 0.9f, 0.98f), 0.7f));
            lay.Add(Lay(p => Box(p, 0, tp + 0.11f, 0.12f, 0.1f, 0.04f), Rgb(0.62f, 0.42f, 0.24f), 0.2f));
            return Paint("potion_" + id, lay.ToArray());
        }
    }
}
