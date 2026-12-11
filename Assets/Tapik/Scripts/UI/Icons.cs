// Procedural icons, so the game needs no icon art. Each icon is a signed-distance shape (coordinates -1..1,
// y up) rasterized once into a white sprite; tint it with Image.color.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tapik.UI
{
    public static partial class Icons
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        // Domain reload is off in this project: runtime sprites are destroyed when Play stops but this static
        // cache survives. Unity's == null catches the destroyed ones and they are rebuilt.
        static Sprite Get(string key, Func<Vector2, float> sdf, int n = 128)
        {
            Sprite s;
            if (cache.TryGetValue(key, out s) && s != null) return s;
            var px = new Color32[n * n];
            float pixel = 2f / n;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2((x + 0.5f) / n * 2 - 1, (y + 0.5f) / n * 2 - 1);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - sdf(p) / pixel) * 255));
                }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
            t.SetPixels32(px); t.Apply(false, true);
            s = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100);
            cache[key] = s;
            return s;
        }

        /// <summary>A rounded rectangle for 9-sliced panels and buttons (Image.type = Sliced).</summary>
        public static Sprite Rounded
        {
            get
            {
                Sprite s;
                if (cache.TryGetValue("rounded", out s) && s != null) return s;
                const int n = 64; const float r = 18;
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = Mathf.Max(0, Mathf.Abs(x + 0.5f - n / 2f) - (n / 2f - r));
                        float dy = Mathf.Max(0, Mathf.Abs(y + 0.5f - n / 2f) - (n / 2f - r));
                        float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255));
                    }
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
                t.SetPixels32(px); t.Apply(false, true);
                s = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(r + 2, r + 2, r + 2, r + 2));
                cache["rounded"] = s;
                return s;
            }
        }

        /// <summary>The outline of <see cref="Rounded"/>, <paramref name="stroke"/> sprite pixels thick, for frames that follow its corners.</summary>
        public static Sprite RoundedRing(int stroke)
        {
            stroke = Mathf.Clamp(stroke, 1, 14);
            string key = "rring" + stroke;
            Sprite s;
            if (cache.TryGetValue(key, out s) && s != null) return s;
            const int n = 64; const float r = 18;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Abs(x + 0.5f - n / 2f) - (n / 2f - r));
                    float dy = Mathf.Max(0, Mathf.Abs(y + 0.5f - n / 2f) - (n / 2f - r));
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
                    float ring = Mathf.Abs(d + stroke / 2f) - stroke / 2f;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - ring) * 255));
                }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
            t.SetPixels32(px); t.Apply(false, true);
            s = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(r + 2, r + 2, r + 2, r + 2));
            cache[key] = s;
            return s;
        }

        // ---------- shape helpers ----------
        static float Circle(Vector2 p, float cx, float cy, float r) { return (p - new Vector2(cx, cy)).magnitude - r; }

        static float Box(Vector2 p, float cx, float cy, float hx, float hy, float round = 0)
        {
            var d = new Vector2(Mathf.Abs(p.x - cx) - hx + round, Mathf.Abs(p.y - cy) - hy + round);
            return new Vector2(Mathf.Max(d.x, 0), Mathf.Max(d.y, 0)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0) - round;
        }

        static float RotBox(Vector2 p, float cx, float cy, float hx, float hy, float deg, float round = 0)
        {
            float a = -deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            var q = p - new Vector2(cx, cy);
            return Box(new Vector2(q.x * c - q.y * s, q.x * s + q.y * c), 0, 0, hx, hy, round);
        }

        static float Seg(Vector2 p, float ax, float ay, float bx, float by, float r)
        {
            var a = new Vector2(ax, ay); var ba = new Vector2(bx, by) - a; var pa = p - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        static float Min(params float[] v) { float m = v[0]; for (int i = 1; i < v.Length; i++) m = Mathf.Min(m, v[i]); return m; }
        static float Max(params float[] v) { float m = v[0]; for (int i = 1; i < v.Length; i++) m = Mathf.Max(m, v[i]); return m; }
        static float SMin(float a, float b, float k) { float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k); return Mathf.Lerp(b, a, h) - k * h * (1 - h); }
        static Vector2 FlipX(Vector2 p) { return new Vector2(-p.x, p.y); }

        static float SwordSdf(Vector2 p)
        {
            return Min(Seg(p, -0.42f, -0.42f, 0.72f, 0.72f, 0.09f),
                       Seg(p, -0.64f, -0.2f, -0.2f, -0.64f, 0.08f),
                       Seg(p, -0.45f, -0.45f, -0.74f, -0.74f, 0.07f),
                       Circle(p, -0.8f, -0.8f, 0.11f));
        }

        static float SkullSdf(Vector2 p)
        {
            float head = SMin(Circle(p, 0, 0.14f, 0.6f), Box(p, 0, -0.5f, 0.34f, 0.24f, 0.08f), 0.12f);
            float holes = Min(Circle(p, -0.23f, 0.08f, 0.15f), Circle(p, 0.23f, 0.08f, 0.15f), RotBox(p, 0, -0.2f, 0.06f, 0.06f, 45),
                              Box(p, -0.12f, -0.62f, 0.025f, 0.13f), Box(p, 0.12f, -0.62f, 0.025f, 0.13f));
            return Mathf.Max(head, -holes);
        }

        static float FlameSdf(Vector2 p)
        {
            float vesica = Mathf.Max(Circle(p, 0.5f, -0.3f, 0.95f), Circle(p, -0.5f, -0.3f, 0.95f));
            return SMin(Circle(p, 0, -0.35f, 0.5f), Mathf.Max(vesica, -p.y - 0.2f), 0.1f);
        }

        static float ArrowSdf(Vector2 p)
        {
            float tri = Mathf.Max(0.02f - p.y, (Mathf.Abs(p.x) * 0.8f + (p.y - 0.85f) * 0.55f) / 0.971f);
            return Mathf.Min(Box(p, 0, -0.35f, 0.15f, 0.45f, 0.06f), tri);
        }

        // ---------- icons ----------
        public static Sprite Heart { get { return Get("heart", p => SMin(Min(Circle(p, -0.36f, 0.24f, 0.42f), Circle(p, 0.36f, 0.24f, 0.42f)), RotBox(p, 0, -0.26f, 0.46f, 0.46f, 45), 0.12f)); } }
        public static Sprite Shield { get { return Get("shield", p => Max(Circle(p, 0.6f, 0.3f, 1.3f), Circle(p, -0.6f, 0.3f, 1.3f), p.y - 0.8f)); } }
        public static Sprite Ring { get { return Get("ring", p => Mathf.Abs(p.magnitude - 0.86f) - 0.1f); } }
        public static Sprite Dot { get { return Get("dot", p => p.magnitude - 0.9f, 64); } }
        public static Sprite Sword { get { return Get("sword", SwordSdf); } }
        public static Sprite Swords { get { return Get("swords", p => Mathf.Min(SwordSdf(p), SwordSdf(FlipX(p)))); } }
        public static Sprite Skull { get { return Get("skull", SkullSdf); } }
        public static Sprite HornedSkull
        {
            get
            {
                return Get("hskull", p => Min(SkullSdf(p * 1.15f + new Vector2(0, 0.12f)) / 1.15f,
                    Seg(p, -0.38f, 0.42f, -0.78f, 0.92f, 0.08f), Seg(p, 0.38f, 0.42f, 0.78f, 0.92f, 0.08f)));
            }
        }
        public static Sprite Campfire
        {
            get
            {
                return Get("fire", p => Min(FlameSdf((p - new Vector2(0, 0.2f)) / 0.75f) * 0.75f,
                    Seg(p, -0.72f, -0.85f, 0.72f, -0.6f, 0.1f), Seg(p, -0.72f, -0.6f, 0.72f, -0.85f, 0.1f)));
            }
        }
        public static Sprite Bag { get { return Get("bag", p => Min(Circle(p, 0, -0.25f, 0.62f), Box(p, 0, 0.45f, 0.18f, 0.14f), Circle(p, -0.22f, 0.66f, 0.18f), Circle(p, 0.22f, 0.66f, 0.18f))); } }
        public static Sprite Chest
        {
            get
            {
                return Get("chest", p => Max(Min(Box(p, 0, -0.3f, 0.85f, 0.42f, 0.08f), Box(p, 0, 0.3f, 0.85f, 0.32f, 0.3f)),
                    -Box(p, 0, 0.08f, 0.9f, 0.035f), -Circle(p, 0, -0.12f, 0.1f)));
            }
        }
        public static Sprite Shrine
        {
            get
            {
                return Get("shrine", p => Min(Max(0.22f - p.y, (Mathf.Abs(p.x) * 0.7f + (p.y - 0.88f) * 0.75f) / 1.026f),
                    Box(p, 0, -0.8f, 0.85f, 0.09f), Box(p, -0.48f, -0.25f, 0.09f, 0.48f), Box(p, 0.48f, -0.25f, 0.09f, 0.48f), Box(p, 0, -0.25f, 0.09f, 0.48f)));
            }
        }
        public static Sprite ArrowUp { get { return Get("up", ArrowSdf); } }
        public static Sprite ArrowDown { get { return Get("down", p => ArrowSdf(new Vector2(p.x, -p.y))); } }
        public static Sprite Plus { get { return Get("plus", p => Mathf.Min(Box(p, 0, 0, 0.18f, 0.72f, 0.06f), Box(p, 0, 0, 0.72f, 0.18f, 0.06f))); } }
        public static Sprite Flask { get { return Get("flask", p => Min(Circle(p, 0, -0.3f, 0.56f), Box(p, 0, 0.4f, 0.17f, 0.32f), Box(p, 0, 0.74f, 0.28f, 0.08f, 0.04f))); } }
        public static Sprite Gem { get { return Get("gem", p => Mathf.Max(Mathf.Abs(p.x) * 0.95f + Mathf.Abs(p.y + 0.1f) * 0.8f - 0.72f, p.y - 0.45f)); } }
        public static Sprite Card { get { return Get("card", p => Box(p, 0, 0, 0.58f, 0.82f, 0.12f)); } }
        public static Sprite Cards
        {
            get
            {
                return Get("cards", p =>
                {
                    float a = RotBox(p, -0.2f, -0.02f, 0.44f, 0.64f, 12, 0.1f), b = RotBox(p, 0.2f, 0.04f, 0.44f, 0.64f, -8, 0.1f);
                    return Mathf.Min(Mathf.Max(a, -(b - 0.08f)), b);
                });
            }
        }
        public static Sprite Claw
        {
            get
            {
                return Get("claw", p => Min(Seg(p, -0.5f, 0.78f, -0.72f, -0.62f, 0.07f), Seg(p, -0.02f, 0.86f, -0.22f, -0.7f, 0.08f),
                                            Seg(p, 0.46f, 0.78f, 0.26f, -0.62f, 0.07f)));
            }
        }
        public static Sprite Cross { get { return Get("cross", p => Mathf.Min(RotBox(p, 0, 0, 0.14f, 0.75f, 45, 0.06f), RotBox(p, 0, 0, 0.14f, 0.75f, -45, 0.06f))); } }
    }
}
