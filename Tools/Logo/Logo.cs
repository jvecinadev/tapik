using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

public static class TapikLogo
{
    static readonly Color Gold1 = Color.FromArgb(255, 250, 232, 170);
    static readonly Color Gold2 = Color.FromArgb(255, 226, 170, 72);
    static readonly Color Gold3 = Color.FromArgb(255, 132, 70, 22);
    static readonly Color InkC = Color.FromArgb(255, 14, 8, 18);
    static readonly Color Ember = Color.FromArgb(255, 200, 60, 36);
    static readonly Color Moon = Color.FromArgb(255, 244, 230, 196);

    // Text as a path with custom letter spacing (em units -> pixels).
    static GraphicsPath TextPath(string s, string font, float size, float tracking, FontStyle style)
    {
        var path = new GraphicsPath();
        var fam = new FontFamily(font);
        float x = 0;
        foreach (char ch in s)
        {
            if (ch == ' ') { x += size * 0.32f; continue; }
            var g = new GraphicsPath();
            g.AddString(ch.ToString(), fam, (int)style, size, new PointF(0, 0), StringFormat.GenericTypographic);
            var b = g.GetBounds();
            var m = new Matrix(); m.Translate(x - b.X, 0); g.Transform(m);
            path.AddPath(g, false);
            x += b.Width + tracking;
        }
        return path;
    }

    static void Center(GraphicsPath p, float cx, float cy)
    {
        var b = p.GetBounds();
        var m = new Matrix(); m.Translate(cx - (b.X + b.Width / 2), cy - (b.Y + b.Height / 2)); p.Transform(m);
    }

    // Soft glow: the shape stroked with ever wider, ever fainter pens.
    static void Glow(Graphics g, GraphicsPath p, Color c, float radius, int steps, float alpha)
    {
        for (int i = steps; i >= 1; i--)
        {
            float w = radius * i / steps;
            int a = (int)(alpha * 255 * (1 - (float)i / (steps + 1)) / steps * 2.2f);
            if (a <= 0) continue;
            using (var pen = new Pen(Color.FromArgb(Math.Min(255, a), c), w * 2) { LineJoin = LineJoin.Round })
                g.DrawPath(pen, p);
        }
    }

    static GraphicsPath Crescent(float cx, float cy, float r, float off)
    {
        // Lit disc minus a shadow disc of the same radius, offset up-right; built from two arcs.
        float bx = cx + off, by = cy - off * 0.45f;
        float d = (float)Math.Sqrt((bx - cx) * (bx - cx) + (by - cy) * (by - cy));
        float phi = (float)(Math.Atan2(by - cy, bx - cx) * 180 / Math.PI);
        float alpha = (float)(Math.Acos(d / 2 / r) * 180 / Math.PI);
        var p = new GraphicsPath();
        p.AddArc(cx - r, cy - r, r * 2, r * 2, phi + alpha, 360 - 2 * alpha);
        p.AddArc(bx - r, by - r, r * 2, r * 2, phi + 180 + alpha, -2 * alpha);
        p.CloseFigure();
        return p;
    }

    static void Tree(GraphicsPath p, float x, float baseY, float h, float w, int seed)
    {
        var rnd = new Random(seed);
        // A spire of stacked, drooping tiers: a dark balete/pine silhouette.
        int tiers = 6;
        for (int i = 0; i < tiers; i++)
        {
            float t0 = (float)i / tiers, t1 = (float)(i + 1) / tiers;
            float y0 = baseY - h * t0 * 0.92f, y1 = baseY - h * (t1 * 0.92f + 0.12f);
            float ww = w * (1 - t0 * 0.85f) * (0.9f + (float)rnd.NextDouble() * 0.2f);
            p.AddPolygon(new[] { new PointF(x - ww / 2, y0), new PointF(x + ww / 2, y0 - ww * 0.06f), new PointF(x + (float)(rnd.NextDouble() - 0.5) * ww * 0.12f, y1) });
        }
        p.AddRectangle(new RectangleF(x - w * 0.05f, baseY - h * 0.1f, w * 0.1f, h * 0.14f));
    }

    static void Embers(Graphics g, float cx, float cy, float wid, float hei, int n, int seed, float scale)
    {
        var rnd = new Random(seed);
        for (int i = 0; i < n; i++)
        {
            float x = cx + (float)(rnd.NextDouble() - 0.5) * wid;
            float y = cy + (float)(rnd.NextDouble() - 0.5) * hei;
            float r = (1.5f + (float)rnd.NextDouble() * 4f) * scale;
            int a = 80 + rnd.Next(150);
            var c = rnd.NextDouble() < 0.7 ? Color.FromArgb(a, 255, 150, 70) : Color.FromArgb(a, 255, 226, 150);
            using (var gb = new SolidBrush(Color.FromArgb(a / 9, c))) g.FillEllipse(gb, x - r * 3, y - r * 3, r * 6, r * 6);
            using (var b = new SolidBrush(c)) g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
        }
    }

    static void Diamond(Graphics g, float x, float y, float s, Brush b)
    {
        g.FillPolygon(b, new[] { new PointF(x, y - s), new PointF(x + s, y), new PointF(x, y + s), new PointF(x - s, y) });
    }

    /// <summary>The wordmark: moon and forest emblem behind TAPIK, the subtitle under an ornament.</summary>
    public static void Wordmark(string file, int W, int H, bool background)
    {
        float k = W / 2400f;
        using (var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);

            if (background)
            {
                using (var bg = new LinearGradientBrush(new Rectangle(0, 0, W, H), Color.FromArgb(255, 22, 14, 34), Color.FromArgb(255, 6, 4, 10), 90f))
                    g.FillRectangle(bg, 0, 0, W, H);
            }

            float cx = W / 2f, textY = H * 0.6f;
            var word = TextPath("TAPIK", "Castellar", 380 * k, 34 * k, FontStyle.Bold);
            Center(word, cx, textY);
            var wb = word.GetBounds();

            // ---- Moon emblem ----
            float mr = 240 * k, mx = cx + 30 * k, my = wb.Y - 120 * k;
            var halo = new GraphicsPath(); halo.AddEllipse(mx - mr * 1.9f, my - mr * 1.9f, mr * 3.8f, mr * 3.8f);
            using (var pb = new PathGradientBrush(halo) { CenterColor = Color.FromArgb(34, 255, 200, 140), SurroundColors = new[] { Color.FromArgb(0, 255, 180, 120) } })
                g.FillPath(pb, halo);
            var moon = Crescent(mx, my, mr, mr * 0.42f);
            Glow(g, moon, Color.FromArgb(255, 255, 214, 150), 26 * k, 12, 0.5f);
            using (var mb = new LinearGradientBrush(new RectangleF(mx - mr, my - mr, mr * 2, mr * 2), Moon, Color.FromArgb(255, 214, 160, 110), 60f))
                g.FillPath(mb, moon);

            // ---- Forest silhouette along the bottom of the moon ----
            var trees = new GraphicsPath();
            float ty = wb.Y + 60 * k;
            float[] tx = { -1.55f, -1.2f, -0.86f, -0.5f, -0.18f, 0.2f, 0.55f, 0.9f, 1.25f, 1.6f };
            float[] th = { 0.7f, 1.05f, 0.8f, 1.25f, 0.9f, 1.1f, 1.3f, 0.85f, 1.0f, 0.68f };
            for (int i = 0; i < tx.Length; i++) Tree(trees, cx + tx[i] * mr * 1.45f, ty, th[i] * mr * 1.0f, mr * 0.36f, i * 7 + 3);

            using (var tb = new LinearGradientBrush(new RectangleF(mx - mr * 2, ty - mr * 1.4f, mr * 4, mr * 1.6f), Color.FromArgb(255, 26, 14, 30), Color.FromArgb(255, 8, 5, 12), 90f))
                g.FillPath(tb, trees);
            // Two eyes in the trees: something watches.
            foreach (float ex in new[] { -0.08f, 0.08f })
            {
                float ex0 = mx + 0.66f * mr + ex * mr * 0.5f, ey0 = ty - mr * 0.42f;
                using (var eb = new SolidBrush(Color.FromArgb(60, 255, 90, 40))) g.FillEllipse(eb, ex0 - 14 * k, ey0 - 14 * k, 28 * k, 28 * k);
                using (var eb = new SolidBrush(Color.FromArgb(255, 255, 120, 60))) g.FillEllipse(eb, ex0 - 5 * k, ey0 - 3.2f * k, 10 * k, 6.4f * k);
            }

            // ---- TAPIK ----
            // Dark plate behind the word so it reads over the moon.
            Glow(g, word, Color.FromArgb(255, 6, 3, 8), 70 * k, 14, 0.9f);
            Glow(g, word, Ember, 34 * k, 12, 0.55f);
            using (var ink = new Pen(InkC, 22 * k) { LineJoin = LineJoin.Round }) g.DrawPath(ink, word);
            using (var fill = new LinearGradientBrush(new RectangleF(wb.X, wb.Y - 2, wb.Width, wb.Height + 4), Gold1, Gold3, 90f))
            {
                var blend = new ColorBlend(4);
                blend.Colors = new[] { Gold1, Gold2, Color.FromArgb(255, 186, 112, 40), Gold3 };
                blend.Positions = new[] { 0f, 0.45f, 0.62f, 1f };
                fill.InterpolationColors = blend;
                g.FillPath(fill, word);
            }
            // Engraved inner line and a cold rim of moonlight on top.
            using (var inner = new Pen(Color.FromArgb(120, 90, 44, 12), 3 * k)) g.DrawPath(inner, word);
            var top = (GraphicsPath)word.Clone();
            var up = new Matrix(); up.Translate(0, -5 * k); top.Transform(up);
            var clip = new Region(word); clip.Exclude(top);
            g.SetClip(clip, CombineMode.Replace);
            using (var shade = new SolidBrush(Color.FromArgb(110, 60, 20, 8))) g.FillRectangle(shade, wb);
            g.ResetClip();

            // ---- Ornament ----
            float oy = wb.Bottom + 70 * k;
            using (var gp = new Pen(Color.FromArgb(200, 226, 180, 96), 3 * k))
            {
                g.DrawLine(gp, cx - 560 * k, oy, cx - 40 * k, oy);
                g.DrawLine(gp, cx + 40 * k, oy, cx + 560 * k, oy);
            }
            using (var db = new SolidBrush(Gold2)) { Diamond(g, cx, oy, 20 * k, db); Diamond(g, cx - 580 * k, oy, 9 * k, db); Diamond(g, cx + 580 * k, oy, 9 * k, db); }
            using (var db = new SolidBrush(InkC)) Diamond(g, cx, oy, 8 * k, db);

            // ---- Subtitle ----
            var sub = TextPath("BALIK NG KADILIMAN", "Perpetua Titling MT", 74 * k, 22 * k, FontStyle.Regular);
            Center(sub, cx, oy + 90 * k);
            Glow(g, sub, Color.FromArgb(255, 6, 3, 8), 16 * k, 8, 0.9f);
            using (var sb = new SolidBrush(Color.FromArgb(255, 236, 160, 128))) g.FillPath(sb, sub);

            Embers(g, cx, textY - 60 * k, 1700 * k, 620 * k, 20, 11, k * 0.8f);

            bmp.Save(file, ImageFormat.Png);
        }
    }

    /// <summary>The app icon: the moon and forest in a gold-ringed medallion with a T monogram.</summary>
    public static void Icon(string file, int S)
    {
        float k = S / 1024f;
        using (var bmp = new Bitmap(S, S, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            float c = S / 2f, R = 480 * k;

            var disc = new GraphicsPath(); disc.AddEllipse(c - R, c - R, R * 2, R * 2);
            using (var bg = new PathGradientBrush(disc) { CenterPoint = new PointF(c, c - R * 0.3f), CenterColor = Color.FromArgb(255, 46, 24, 52), SurroundColors = new[] { Color.FromArgb(255, 8, 5, 12) } })
                g.FillPath(bg, disc);

            g.SetClip(disc);
            float mr = 250 * k, mx = c + 40 * k, my = c - 90 * k;
            var halo = new GraphicsPath(); halo.AddEllipse(mx - mr * 1.8f, my - mr * 1.8f, mr * 3.6f, mr * 3.6f);
            using (var pb = new PathGradientBrush(halo) { CenterColor = Color.FromArgb(40, 255, 200, 140), SurroundColors = new[] { Color.FromArgb(0, 255, 180, 120) } })
                g.FillPath(pb, halo);
            var moon = Crescent(mx, my, mr, mr * 0.42f);
            Glow(g, moon, Color.FromArgb(255, 255, 214, 150), 22 * k, 10, 0.5f);
            using (var mb = new LinearGradientBrush(new RectangleF(mx - mr, my - mr, mr * 2, mr * 2), Moon, Color.FromArgb(255, 214, 160, 110), 60f))
                g.FillPath(mb, moon);

            var trees = new GraphicsPath();
            float ty = c + R * 0.62f;
            float[] tx = { -1.7f, -1.25f, -0.8f, -0.3f, 0.25f, 0.75f, 1.2f, 1.65f };
            float[] th = { 1.0f, 1.45f, 1.1f, 1.7f, 1.25f, 1.55f, 1.05f, 1.3f };
            for (int i = 0; i < tx.Length; i++) Tree(trees, c + tx[i] * 220 * k, ty, th[i] * 220 * k, 100 * k, i * 5 + 2);
            trees.AddRectangle(new RectangleF(c - R, ty - 4, R * 2, R));
            using (var tb = new SolidBrush(Color.FromArgb(255, 10, 6, 14))) g.FillPath(tb, trees);
            foreach (float ex in new[] { -18f, 18f })
            {
                float ex0 = c + 250 * k + ex * k, ey0 = ty - 120 * k;
                using (var eb = new SolidBrush(Color.FromArgb(70, 255, 90, 40))) g.FillEllipse(eb, ex0 - 18 * k, ey0 - 18 * k, 36 * k, 36 * k);
                using (var eb = new SolidBrush(Color.FromArgb(255, 255, 130, 60))) g.FillEllipse(eb, ex0 - 7 * k, ey0 - 4.5f * k, 14 * k, 9 * k);
            }
            g.ResetClip();

            // Monogram.
            var t = TextPath("T", "Castellar", 420 * k, 0, FontStyle.Bold);
            Center(t, c - 70 * k, c + 60 * k);
            var tb2 = t.GetBounds();
            Glow(g, t, Color.FromArgb(255, 6, 3, 8), 40 * k, 10, 0.9f);
            using (var ink = new Pen(InkC, 16 * k) { LineJoin = LineJoin.Round }) g.DrawPath(ink, t);
            using (var fill = new LinearGradientBrush(new RectangleF(tb2.X, tb2.Y - 2, tb2.Width, tb2.Height + 4), Gold1, Gold3, 90f))
            {
                var blend = new ColorBlend(3); blend.Colors = new[] { Gold1, Gold2, Gold3 }; blend.Positions = new[] { 0f, 0.5f, 1f };
                fill.InterpolationColors = blend; g.FillPath(fill, t);
            }

            // Gold ring.
            using (var ring = new Pen(InkC, 40 * k)) g.DrawEllipse(ring, c - R, c - R, R * 2, R * 2);
            using (var ring = new LinearGradientBrush(new RectangleF(c - R, c - R, R * 2, R * 2), Gold1, Gold3, 60f))
            using (var rp = new Pen(ring, 22 * k)) g.DrawEllipse(rp, c - R, c - R, R * 2, R * 2);
            using (var thin = new Pen(Color.FromArgb(160, 226, 180, 96), 3 * k)) g.DrawEllipse(thin, c - R + 26 * k, c - R + 26 * k, (R - 26 * k) * 2, (R - 26 * k) * 2);
            using (var db = new SolidBrush(Gold2)) foreach (var a in new[] { 0, 90, 180, 270 })
            {
                double ra = a * Math.PI / 180;
                Diamond(g, c + (float)Math.Cos(ra) * R, c + (float)Math.Sin(ra) * R, 22 * k, db);
            }
            bmp.Save(file, ImageFormat.Png);
        }
    }
}
