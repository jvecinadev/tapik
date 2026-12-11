// Procedural enemy entities. Each creature of Philippine folklore in EnemyDB gets its own silhouette (a
// signed-distance shape in -1..1, feet near y = -0.95) plus colours and eye/mouth placement. TapikGame draws
// it with an aura, a rim light, inner shading, glowing eyes and embers. Replace with real art by adding a
// sprite named after the enemy id to Assets/Resources/CardArt.
using System.Collections.Generic;
using UnityEngine;

namespace Tapik.UI
{
    public class CreatureLook
    {
        public Sprite Silhouette;
        public Color Body, Glow, Eye;
        public Vector3[] Eyes;        // x, y in -1..1 sprite space; z = radius as a fraction of the sprite
        public Vector4 Mouth;         // x, y, width, height (width 0 = no mouth)
        public bool Ghostly;          // translucent, softly pulsing body
    }

    public static partial class Icons
    {
        static readonly Dictionary<string, CreatureLook> looks = new Dictionary<string, CreatureLook>();

        static Vector2 V(float x, float y) { return new Vector2(x, y); }
        static Vector2 MirX(Vector2 p) { return new Vector2(Mathf.Abs(p.x), p.y); }

        static float Ell(Vector2 p, float cx, float cy, float rx, float ry)
        {
            var q = new Vector2((p.x - cx) / rx, (p.y - cy) / ry);
            return (q.magnitude - 1) * Mathf.Min(rx, ry);
        }

        static float EllR(Vector2 p, float cx, float cy, float rx, float ry, float deg)
        {
            float a = -deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            var q = p - V(cx, cy);
            return Ell(V(q.x * c - q.y * s, q.x * s + q.y * c), 0, 0, rx, ry);
        }

        static float Tri(Vector2 p, Vector2 p0, Vector2 p1, Vector2 p2)
        {
            Vector2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
            Vector2 v0 = p - p0, v1 = p - p1, v2 = p - p2;
            Vector2 q0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 q1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 q2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(Vector2.Min(V(Vector2.Dot(q0, q0), s * (v0.x * e0.y - v0.y * e0.x)),
                                                V(Vector2.Dot(q1, q1), s * (v1.x * e1.y - v1.y * e1.x))),
                                                V(Vector2.Dot(q2, q2), s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        /// <summary>Cuts a shape off below a wavy line (tattered robes, ghost sheets). Combine with Max.</summary>
        static float Hem(Vector2 p, float y0, float amp, float freq) { return y0 + amp * Mathf.Sin(p.x * freq) - p.y; }

        static float SMinAll(float k, params float[] v) { float m = v[0]; for (int i = 1; i < v.Length; i++) m = SMin(m, v[i], k); return m; }

        static float Flame(Vector2 p) { return FlameSdf(p); }

        public static CreatureLook Creature(string id)
        {
            CreatureLook look;
            if (looks.TryGetValue(id, out look) && look.Silhouette != null) return look;
            look = BuildLook(id);
            looks[id] = look;
            return look;
        }

        static CreatureLook L(string id, System.Func<Vector2, float> sdf, Color body, Color glow, Color eye, Vector3[] eyes, Vector4 mouth = default(Vector4), bool ghost = false)
        {
            return new CreatureLook { Silhouette = Get("creature_" + id, sdf, 256), Body = body, Glow = glow, Eye = eye, Eyes = eyes, Mouth = mouth, Ghostly = ghost };
        }

        static Color C(float r, float g, float b) { return new Color(r, g, b); }
        static Vector3[] Pair(float x, float y, float r) { return new[] { new Vector3(-x, y, r), new Vector3(x, y, r) }; }

        static CreatureLook BuildLook(string id)
        {
            switch (id)
            {
                case "duwende":
                    return L(id, p => SMinAll(0.04f,
                            Tri(p, V(-0.36f, 0.0f), V(0.36f, 0.0f), V(0.2f, 0.82f)), Ell(p, 0, 0.0f, 0.44f, 0.07f),
                            Circle(p, 0, -0.14f, 0.27f), Tri(p, V(-0.26f, -0.2f), V(0.26f, -0.2f), V(0.02f, -0.62f)),
                            Ell(p, 0, -0.6f, 0.36f, 0.3f), Ell(p, -0.18f, -0.9f, 0.15f, 0.07f), Ell(p, 0.2f, -0.9f, 0.15f, 0.07f),
                            Seg(p, -0.3f, -0.45f, -0.5f, -0.7f, 0.07f), Seg(p, 0.3f, -0.45f, 0.52f, -0.62f, 0.07f)),
                        C(0.16f, 0.2f, 0.11f), C(0.6f, 0.85f, 0.3f), C(1f, 0.85f, 0.3f), Pair(0.1f, -0.1f, 0.06f));

                case "bungisngis":
                    return L(id, p =>
                        {
                            var m = MirX(p);
                            return SMinAll(0.08f, Circle(p, 0, 0.32f, 0.5f), Ell(p, 0, -0.4f, 0.7f, 0.5f), Circle(m, 0.48f, 0.38f, 0.13f),
                                Seg(m, 0.62f, -0.15f, 0.74f, -0.8f, 0.15f), Circle(m, 0.74f, -0.84f, 0.15f), Box(m, 0.3f, -0.86f, 0.18f, 0.12f, 0.06f));
                        },
                        C(0.24f, 0.15f, 0.09f), C(1f, 0.5f, 0.2f), C(1f, 0.78f, 0.3f), new[] { new Vector3(0, 0.42f, 0.11f) }, new Vector4(0, 0.12f, 0.5f, 0.09f));

                case "santelmo":
                    return L(id, p => SMinAll(0.06f, Flame((p - V(0, 0.18f)) / 1.2f) * 1.2f,
                            Flame((p - V(-0.58f, -0.15f)) / 0.45f) * 0.45f, Flame((p - V(0.58f, -0.3f)) / 0.4f) * 0.4f),
                        C(0.95f, 0.42f, 0.1f), C(1f, 0.6f, 0.15f), C(1f, 1f, 0.85f), Pair(0.15f, -0.25f, 0.07f), new Vector4(0, -0.47f, 0.2f, 0.06f), true);

                case "aswang":
                    return L(id, p => SMinAll(0.05f,
                            EllR(p, 0.1f, -0.2f, 0.55f, 0.36f, 20), Seg(p, -0.25f, 0.0f, -0.45f, 0.2f, 0.16f),
                            Ell(p, -0.5f, 0.25f, 0.26f, 0.2f), Ell(p, -0.75f, 0.17f, 0.18f, 0.1f),
                            Tri(p, V(-0.6f, 0.35f), V(-0.46f, 0.36f), V(-0.66f, 0.72f)), Tri(p, V(-0.42f, 0.38f), V(-0.3f, 0.34f), V(-0.3f, 0.72f)),
                            Seg(p, -0.3f, -0.35f, -0.45f, -0.92f, 0.08f), Seg(p, 0.4f, -0.35f, 0.52f, -0.65f, 0.12f), Seg(p, 0.52f, -0.65f, 0.44f, -0.93f, 0.07f),
                            Seg(p, -0.2f, -0.15f, -0.7f, -0.45f, 0.07f), Seg(p, -0.7f, -0.45f, -0.86f, -0.4f, 0.03f), Seg(p, -0.7f, -0.45f, -0.86f, -0.53f, 0.03f),
                            Tri(p, V(0, 0.1f), V(0.12f, 0.12f), V(0.03f, 0.34f)), Tri(p, V(0.2f, 0.05f), V(0.32f, 0.03f), V(0.26f, 0.27f)),
                            Tri(p, V(0.4f, -0.04f), V(0.52f, -0.08f), V(0.5f, 0.14f)), Seg(p, 0.62f, -0.25f, 0.92f, 0.05f, 0.05f)),
                        C(0.13f, 0.05f, 0.06f), C(0.85f, 0.15f, 0.15f), C(1f, 0.25f, 0.2f),
                        new[] { new Vector3(-0.58f, 0.3f, 0.045f), new Vector3(-0.44f, 0.31f, 0.045f) }, new Vector4(-0.78f, 0.1f, 0.16f, 0.04f));

                case "white_lady":
                    return L(id, p => SMinAll(0.05f, Circle(p, 0, 0.6f, 0.16f), Ell(p, 0, 0.35f, 0.24f, 0.42f), Seg(p, 0.15f, 0.5f, 0.42f, -0.1f, 0.07f),
                            Mathf.Max(Tri(p, V(0, 0.55f), V(-0.72f, -1.15f), V(0.72f, -1.15f)), Hem(p, -0.9f, 0.05f, 10)),
                            Seg(p, -0.17f, 0.3f, -0.5f, -0.2f, 0.05f), Seg(p, 0.17f, 0.3f, 0.48f, -0.15f, 0.05f)),
                        C(0.8f, 0.87f, 0.95f), C(0.6f, 0.85f, 1f), C(0.1f, 0.15f, 0.25f), Pair(0.055f, 0.61f, 0.035f), default(Vector4), true);

                case "balete":
                    return L(id, p =>
                        {
                            float ang = Mathf.Atan2(p.y - 0.5f, p.x);
                            float canopy = SMinAll(0.08f, Ell(p, 0, 0.48f, 0.8f, 0.36f), Circle(p, -0.56f, 0.52f, 0.28f), Circle(p, 0.56f, 0.52f, 0.28f),
                                Circle(p, -0.25f, 0.64f, 0.3f), Circle(p, 0.3f, 0.66f, 0.28f)) + 0.03f * Mathf.Sin(ang * 14);
                            float d = SMinAll(0.06f, canopy, Box(p, 0, -0.35f, 0.22f, 0.55f, 0.05f), Tri(p, V(-0.68f, -1f), V(0.68f, -1f), V(0, -0.2f)),
                                Seg(p, 0, 0.1f, -0.55f, 0.3f, 0.06f), Seg(p, 0, 0.15f, 0.55f, 0.32f, 0.06f));
                            foreach (float x in new[] { -0.78f, -0.64f, -0.5f, -0.36f, 0.36f, 0.5f, 0.64f, 0.78f })
                                d = Mathf.Min(d, Seg(p, x, 0.2f, x + 0.03f * Mathf.Sin(x * 20), -0.25f - 0.4f * Mathf.Abs(Mathf.Sin(x * 13)), 0.022f));
                            return d;
                        },
                        C(0.09f, 0.08f, 0.05f), C(0.5f, 0.9f, 0.4f), C(0.75f, 1f, 0.45f), Pair(0.1f, -0.08f, 0.06f), new Vector4(0, -0.35f, 0.22f, 0.07f));

                case "siyokoy":
                    return L(id, p =>
                        {
                            var m = MirX(p);
                            return SMinAll(0.05f, Ell(p, 0, 0.45f, 0.24f, 0.3f), Tri(p, V(-0.06f, 0.68f), V(0.1f, 0.7f), V(0.02f, 0.98f)),
                                Tri(m, V(0.22f, 0.5f), V(0.44f, 0.74f), V(0.25f, 0.3f)), Ell(p, 0, -0.08f, 0.33f, 0.42f),
                                Seg(m, 0.28f, 0.12f, 0.62f, -0.25f, 0.08f), Tri(m, V(0.6f, -0.16f), V(0.82f, -0.3f), V(0.58f, -0.44f)),
                                Seg(p, 0, -0.45f, 0.25f, -0.8f, 0.13f), Tri(p, V(0.18f, -0.75f), V(0.72f, -0.6f), V(0.5f, -1f)));
                        },
                        C(0.04f, 0.17f, 0.17f), C(0.2f, 0.9f, 0.8f), C(0.85f, 1f, 0.4f), Pair(0.1f, 0.5f, 0.055f), new Vector4(0, 0.3f, 0.14f, 0.035f));

                case "mangkukulam":
                    return L(id, p => SMinAll(0.05f, Mathf.Max(Tri(p, V(-0.05f, 0.75f), V(-0.66f, -1.15f), V(0.6f, -1.15f)), Hem(p, -0.9f, 0.05f, 8)),
                            Circle(p, -0.05f, 0.42f, 0.3f), Tri(p, V(-0.28f, 0.58f), V(0.14f, 0.66f), V(0.3f, 0.96f)),
                            Seg(p, 0.1f, 0.1f, 0.5f, 0.0f, 0.07f), Circle(p, 0.52f, 0.0f, 0.07f), Seg(p, 0.55f, -0.95f, 0.62f, 0.7f, 0.035f), Circle(p, 0.63f, 0.78f, 0.11f)),
                        C(0.09f, 0.04f, 0.11f), C(0.7f, 0.3f, 1f), C(0.85f, 0.5f, 1f),
                        new[] { new Vector3(-0.13f, 0.4f, 0.04f), new Vector3(0.02f, 0.41f, 0.04f), new Vector3(0.63f, 0.78f, 0.08f) });

                case "tiyanak":
                    return L(id, p =>
                        {
                            var m = MirX(p);
                            return SMinAll(0.05f, Circle(p, 0, 0.18f, 0.42f), Tri(m, V(0.18f, 0.5f), V(0.3f, 0.45f), V(0.4f, 0.8f)),
                                Ell(p, 0, -0.48f, 0.28f, 0.3f), Seg(m, 0.22f, -0.35f, 0.5f, -0.56f, 0.08f), Ell(m, 0.16f, -0.82f, 0.13f, 0.11f));
                        },
                        C(0.19f, 0.09f, 0.11f), C(1f, 0.3f, 0.3f), C(1f, 0.3f, 0.25f), Pair(0.16f, 0.22f, 0.08f), new Vector4(0, -0.03f, 0.26f, 0.06f));

                case "manananggal":
                    return L(id, p =>
                        {
                            var m = MirX(p);
                            float wing = Mathf.Max(Tri(m, V(0.12f, 0.25f), V(0.92f, 0.78f), V(0.88f, -0.36f)),
                                -Mathf.Min(Mathf.Min(Circle(m, 0.72f, -0.5f, 0.2f), Circle(m, 0.93f, -0.1f, 0.15f)), Circle(m, 0.93f, 0.3f, 0.12f)));
                            return SMinAll(0.04f, wing, Ell(p, 0, -0.05f, 0.2f, 0.33f), Circle(p, 0, 0.43f, 0.16f), Ell(p, 0, 0.32f, 0.22f, 0.3f),
                                Seg(m, 0.17f, 0.15f, 0.32f, -0.3f, 0.045f), Seg(p, -0.04f, -0.35f, -0.1f, -0.85f, 0.03f),
                                Seg(p, 0.05f, -0.35f, 0.12f, -0.75f, 0.025f), Seg(p, 0, -0.38f, 0.02f, -0.95f, 0.02f));
                        },
                        C(0.15f, 0.04f, 0.06f), C(1f, 0.15f, 0.2f), C(1f, 0.3f, 0.3f), Pair(0.06f, 0.45f, 0.04f));

                case "engkanto":
                    return L(id, p =>
                        {
                            var m = MirX(p);
                            return SMinAll(0.03f, Circle(p, 0, 0.55f, 0.14f), Seg(m, 0.06f, 0.65f, 0.32f, 0.95f, 0.03f), Seg(m, 0.2f, 0.8f, 0.4f, 0.78f, 0.025f),
                                Seg(m, 0.26f, 0.88f, 0.18f, 1f, 0.02f), Ell(p, 0, 0.32f, 0.32f, 0.1f),
                                Mathf.Max(Tri(p, V(0, 0.45f), V(-0.38f, -1.1f), V(0.38f, -1.1f)), -(p.y + 0.95f)), Seg(m, 0.3f, 0.3f, 0.42f, -0.35f, 0.05f));
                        },
                        C(0.09f, 0.11f, 0.05f), C(0.95f, 0.85f, 0.4f), C(1f, 0.9f, 0.45f), Pair(0.05f, 0.56f, 0.035f));

                case "diwata":
                    return L(id, p =>
                        {
                            var m = MirX(p);
                            return SMinAll(0.04f, Mathf.Max(Tri(p, V(0, 0.42f), V(-0.42f, -1.1f), V(0.42f, -1.1f)), -(p.y + 0.95f)),
                                Circle(p, 0, 0.55f, 0.14f), Ell(p, 0, 0.45f, 0.18f, 0.25f),
                                EllR(m, 0.48f, 0.35f, 0.42f, 0.24f, 35), EllR(m, 0.4f, -0.12f, 0.28f, 0.17f, -20));
                        },
                        C(0.7f, 0.92f, 0.78f), C(0.5f, 1f, 0.7f), C(0.15f, 0.3f, 0.2f), Pair(0.05f, 0.56f, 0.035f), default(Vector4), true);

                case "alipin":
                    return L(id, p => SMinAll(0.05f, Circle(p, -0.05f, 0.12f, 0.3f), Tri(p, V(-0.3f, 0.2f), V(0.15f, 0.3f), V(-0.22f, 0.56f)),
                            EllR(p, 0.05f, -0.42f, 0.38f, 0.48f, -10), Seg(p, -0.15f, -0.7f, -0.2f, -0.95f, 0.08f), Seg(p, 0.18f, -0.7f, 0.22f, -0.95f, 0.08f),
                            Seg(p, -0.1f, -0.15f, -0.5f, -0.35f, 0.07f), Mathf.Abs(Circle(p, -0.58f, -0.44f, 0.1f)) - 0.025f,
                            Mathf.Abs(Circle(p, -0.6f, -0.64f, 0.1f)) - 0.025f, Mathf.Abs(Circle(p, -0.58f, -0.84f, 0.1f)) - 0.025f),
                        C(0.12f, 0.11f, 0.12f), C(0.75f, 0.7f, 0.5f), C(1f, 0.85f, 0.45f),
                        new[] { new Vector3(-0.13f, 0.1f, 0.035f), new Vector3(0.02f, 0.11f, 0.035f) });

                case "multo":
                    return L(id, p =>
                        {
                            var m = MirX(p);
                            return SMinAll(0.06f, Mathf.Max(SMin(Circle(p, 0, 0.35f, 0.45f), Box(p, 0, -0.2f, 0.45f, 0.6f), 0.1f), Hem(p, -0.82f, 0.09f, 11)),
                                EllR(m, 0.5f, 0.0f, 0.14f, 0.26f, 25));
                        },
                        C(0.82f, 0.9f, 1f), C(0.5f, 0.8f, 1f), C(0.05f, 0.1f, 0.2f), Pair(0.15f, 0.38f, 0.075f), new Vector4(0, 0.12f, 0.12f, 0.1f), true);

                case "bakunawa":
                    return L(id, p =>
                        {
                            Vector2[] pts = { V(-0.85f, -0.75f), V(-0.35f, -0.88f), V(0.2f, -0.8f), V(0.62f, -0.5f), V(0.7f, -0.05f), V(0.4f, 0.2f), V(-0.1f, 0.3f) };
                            float d = 9;
                            for (int i = 0; i < pts.Length - 1; i++)
                                d = SMin(d, Seg(p, pts[i].x, pts[i].y, pts[i + 1].x, pts[i + 1].y, 0.07f + i * 0.025f), 0.04f);
                            return SMinAll(0.05f, d, Ell(p, -0.32f, 0.45f, 0.32f, 0.22f), Tri(p, V(-0.62f, 0.36f), V(-0.1f, 0.3f), V(-0.56f, 0.14f)),
                                Seg(p, -0.2f, 0.6f, 0.05f, 0.92f, 0.04f), Seg(p, -0.36f, 0.62f, -0.32f, 0.96f, 0.035f),
                                Tri(p, V(0.55f, -0.3f), V(0.88f, -0.2f), V(0.7f, -0.48f)), Tri(p, V(0.6f, 0.1f), V(0.85f, 0.3f), V(0.66f, -0.08f)),
                                Tri(p, V(0.0f, -0.75f), V(0.2f, -0.55f), V(0.3f, -0.78f)));
                        },
                        C(0.04f, 0.07f, 0.17f), C(0.3f, 0.5f, 1f), C(1f, 0.9f, 0.4f),
                        new[] { new Vector3(-0.44f, 0.52f, 0.055f), new Vector3(-0.22f, 0.54f, 0.045f) }, new Vector4(-0.45f, 0.27f, 0.22f, 0.05f));

                case "wakwak":
                    return L(id, p =>
                        {
                            var m = MirX(p);
                            float wing = Mathf.Max(Tri(m, V(0.15f, 0.15f), V(0.98f, 0.62f), V(0.75f, -0.45f)),
                                -Mathf.Min(Circle(m, 0.86f, -0.45f, 0.14f), Circle(m, 0.99f, -0.08f, 0.12f)));
                            return SMinAll(0.04f, wing, Ell(p, 0, -0.15f, 0.28f, 0.38f), Circle(p, 0, 0.35f, 0.18f),
                                Tri(p, V(-0.06f, 0.3f), V(0.06f, 0.3f), V(0, 0.05f)), Seg(m, 0.1f, -0.5f, 0.15f, -0.86f, 0.04f),
                                Seg(m, 0.15f, -0.86f, 0.26f, -0.94f, 0.025f));
                        },
                        C(0.06f, 0.05f, 0.07f), C(0.85f, 0.2f, 0.3f), C(1f, 0.3f, 0.3f), Pair(0.07f, 0.38f, 0.04f));

                case "hari_ng_biringan":
                    return L(id, p => SMinAll(0.03f, Mathf.Max(Tri(p, V(0, 0.45f), V(-0.72f, -1.15f), V(0.72f, -1.15f)), -(p.y + 0.95f)),
                            Ell(p, 0, 0.28f, 0.45f, 0.14f), Circle(p, 0, 0.5f, 0.16f), Box(p, 0, 0.7f, 0.17f, 0.05f),
                            Tri(p, V(-0.17f, 0.72f), V(-0.07f, 0.72f), V(-0.12f, 0.9f)), Tri(p, V(-0.05f, 0.72f), V(0.05f, 0.72f), V(0, 0.96f)),
                            Tri(p, V(0.07f, 0.72f), V(0.17f, 0.72f), V(0.12f, 0.9f)), Seg(p, 0.5f, -0.6f, 0.55f, 0.55f, 0.03f), Circle(p, 0.56f, 0.62f, 0.07f),
                            Seg(p, 0.3f, 0.2f, 0.52f, 0.05f, 0.06f)),
                        C(0.08f, 0.06f, 0.04f), C(1f, 0.8f, 0.3f), C(1f, 0.85f, 0.4f),
                        new[] { new Vector3(-0.055f, 0.51f, 0.035f), new Vector3(0.055f, 0.51f, 0.035f), new Vector3(0.56f, 0.62f, 0.06f) });

                case "tagapag_bantay":
                    return L(id, p =>
                        {
                            var m = MirX(p);
                            return SMinAll(0.03f, Box(p, 0, 0.55f, 0.18f, 0.16f, 0.04f), Box(p, 0, 0.05f, 0.42f, 0.36f, 0.08f), Circle(m, 0.45f, 0.3f, 0.17f),
                                Box(m, 0.6f, -0.1f, 0.13f, 0.38f, 0.06f), Box(m, 0.2f, -0.68f, 0.15f, 0.28f, 0.05f), Ell(p, -0.62f, -0.05f, 0.22f, 0.4f));
                        },
                        C(0.12f, 0.13f, 0.16f), C(0.4f, 0.8f, 1f), C(0.5f, 0.95f, 1f), Pair(0.07f, 0.57f, 0.045f));

                case "hari_ng_manindot":
                    return L(id, p =>
                        {
                            var m = MirX(p);
                            float d = SMinAll(0.06f, Mathf.Max(Ell(p, 0, -0.25f, 0.6f, 0.72f), Hem(p, -0.93f, 0.05f, 9)), Circle(p, 0, 0.42f, 0.28f),
                                Seg(m, 0.2f, 0.6f, 0.52f, 0.76f, 0.07f), Seg(m, 0.52f, 0.76f, 0.6f, 0.9f, 0.04f),
                                Seg(m, 0.45f, 0.1f, 0.86f, 0.33f, 0.06f), Seg(m, 0.5f, -0.1f, 0.9f, -0.1f, 0.06f), Seg(m, 0.48f, -0.35f, 0.84f, -0.62f, 0.06f));
                            for (float x = -0.2f; x <= 0.21f; x += 0.1f) d = Mathf.Min(d, Tri(p, V(x - 0.04f, 0.62f), V(x + 0.04f, 0.62f), V(x, 0.84f)));
                            return d;
                        },
                        C(0.07f, 0.01f, 0.03f), C(1f, 0.1f, 0.15f), C(1f, 0.3f, 0.25f),
                        new[] { new Vector3(-0.11f, 0.45f, 0.055f), new Vector3(0.11f, 0.45f, 0.055f), new Vector3(0, 0.58f, 0.045f) }, new Vector4(0, 0.3f, 0.2f, 0.05f));

                default:   // maligno and any unknown spirit: a shifting mass of shadow with many eyes
                    return L(id, p => SMinAll(0.18f, Circle(p, 0, 0.05f, 0.5f), Circle(p, -0.42f, 0.32f, 0.3f), Circle(p, 0.45f, 0.28f, 0.32f),
                            Circle(p, -0.35f, -0.42f, 0.36f), Circle(p, 0.38f, -0.48f, 0.33f), Circle(p, 0.05f, 0.6f, 0.28f),
                            Seg(p, -0.5f, -0.6f, -0.8f, -0.95f, 0.06f), Seg(p, 0.5f, -0.6f, 0.82f, -0.92f, 0.06f), Seg(p, 0, -0.5f, 0.05f, -0.98f, 0.08f)),
                        C(0.05f, 0.02f, 0.07f), C(0.6f, 0.2f, 0.8f), C(1f, 0.35f, 0.9f),
                        new[] { new Vector3(-0.2f, 0.25f, 0.065f), new Vector3(0.18f, 0.3f, 0.055f), new Vector3(0, 0.05f, 0.08f), new Vector3(-0.42f, 0.38f, 0.045f),
                                new Vector3(0.45f, 0.15f, 0.045f), new Vector3(-0.15f, -0.25f, 0.045f), new Vector3(0.3f, -0.35f, 0.055f) });
            }
        }

        /// <summary>A crescent slash for hit effects.</summary>
        public static Sprite Slash { get { return Get("slash", p => Mathf.Max(Circle(p, 0, 0, 0.92f), -Circle(p, 0.22f, -0.18f, 0.86f))); } }
    }
}
