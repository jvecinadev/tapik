// Generates the gothic Tapik logo from the Mambabarang card art (Assets/Resources/CardArt/5.png).
// Run from PowerShell (Windows, .NET Framework System.Drawing):
//   Add-Type -TypeDefinition (Get-Content Tools\Logo\MambaLogo.cs -Raw) -ReferencedAssemblies System.Drawing
//   [MambaLogo]::Build("<project root>")
// Kept outside Assets so Unity does not compile it.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

public static class MambaLogo
{
    // ---------------- Pixel helpers ----------------

    static float[] ReadRgba(Bitmap b)
    {
        var data = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var bytes = new byte[data.Stride * b.Height];
        System.Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
        b.UnlockBits(data);
        var f = new float[b.Width * b.Height * 4];
        for (int y = 0; y < b.Height; y++)
            for (int x = 0; x < b.Width; x++)
            {
                int i = y * data.Stride + x * 4, o = (y * b.Width + x) * 4;
                f[o] = bytes[i + 2] / 255f; f[o + 1] = bytes[i + 1] / 255f; f[o + 2] = bytes[i] / 255f; f[o + 3] = bytes[i + 3] / 255f;
            }
        return f;
    }

    static Bitmap WriteRgba(float[] f, int w, int h)
    {
        var b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var data = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        var bytes = new byte[data.Stride * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * data.Stride + x * 4, o = (y * w + x) * 4;
                bytes[i + 2] = (byte)(Clamp(f[o]) * 255); bytes[i + 1] = (byte)(Clamp(f[o + 1]) * 255);
                bytes[i] = (byte)(Clamp(f[o + 2]) * 255); bytes[i + 3] = (byte)(Clamp(f[o + 3]) * 255);
            }
        System.Runtime.InteropServices.Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
        b.UnlockBits(data);
        return b;
    }

    static float Clamp(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

    /// <summary>Cuts the Mambabarang sprite out of its sheet (Unity rect: x 887, y 2331 from the bottom, 683x1049).</summary>
    public static Bitmap LoadPortrait(string root)
    {
        var sheet = (Bitmap)Image.FromFile(Path.Combine(root, @"Assets\Resources\CardArt\5.png"));
        int x = 887, w = 683, h = 1049, y = sheet.Height - 2331 - h;
        var b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(b)) g.DrawImage(sheet, new Rectangle(0, 0, w, h), new Rectangle(x, y, w, h), GraphicsUnit.Pixel);
        sheet.Dispose();
        return b;
    }

    /// <summary>Paints out the hand-lettered title in the top-left corner: white strokes (and their gold rim, by
    /// dilation) are refilled from the surrounding brushwork, onion-peel style, then given back a little grain.</summary>
    public static Bitmap RemoveTitle(Bitmap src)
    {
        int w = src.Width, h = src.Height;
        var f = ReadRgba(src);
        var mask = new bool[w * h];
        for (int y = 30; y < 215; y++)
            for (int x = 20; x < 410; x++)
            {
                int o = (y * w + x) * 4;
                float r = f[o], g = f[o + 1], b = f[o + 2];
                float mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
                float lum = 0.3f * r + 0.59f * g + 0.11f * b, sat = mx > 0 ? (mx - mn) / mx : 0;
                if (lum > 0.6f && sat < 0.35f) mask[y * w + x] = true;
            }
        // Dilate to take the gold rim and anti-aliasing with it.
        var grown = new bool[w * h];
        const int R = 8;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!mask[y * w + x]) continue;
                for (int dy = -R; dy <= R; dy++)
                    for (int dx = -R; dx <= R; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx < 0 || yy < 0 || xx >= w || yy >= h || dx * dx + dy * dy > R * R) continue;
                        grown[yy * w + xx] = true;
                    }
            }
        // Onion-peel fill from the edge of the hole inward.
        var known = new bool[w * h];
        for (int i = 0; i < w * h; i++) known[i] = !grown[i];
        bool any = true; int guard = 0;
        while (any && guard++ < 200)
        {
            any = false;
            var next = (bool[])known.Clone();
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    int i = y * w + x;
                    if (known[i]) continue;
                    float r = 0, g = 0, b = 0; int n = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int j = (y + dy) * w + x + dx;
                            if (!known[j]) continue;
                            r += f[j * 4]; g += f[j * 4 + 1]; b += f[j * 4 + 2]; n++;
                        }
                    if (n < 3) { any = true; continue; }
                    f[i * 4] = r / n; f[i * 4 + 1] = g / n; f[i * 4 + 2] = b / n;
                    next[i] = true; any = true;
                }
            known = next;
        }
        // Soften, then grain so the patch matches the painterly texture.
        var rnd = new Random(5);
        for (int pass = 0; pass < 6; pass++)
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    int i = y * w + x;
                    if (!grown[i]) continue;
                    for (int c = 0; c < 3; c++)
                        f[i * 4 + c] = (f[i * 4 + c] * 2 + f[(i - 1) * 4 + c] + f[(i + 1) * 4 + c] + f[(i - w) * 4 + c] + f[(i + w) * 4 + c]) / 6f;
                }
        for (int i = 0; i < w * h; i++)
        {
            if (!grown[i]) continue;
            float n = (float)(rnd.NextDouble() - 0.5) * 0.09f;
            for (int c = 0; c < 3; c++) f[i * 4 + c] += n;
        }
        return WriteRgba(f, w, h);
    }

    // ---------------- Shapes ----------------

    static GraphicsPath Poly(params PointF[] pts) { var p = new GraphicsPath(); p.AddPolygon(pts); return p; }

    static GraphicsPath Scaled(GraphicsPath p, float s, PointF c)
    {
        var q = (GraphicsPath)p.Clone();
        var m = new Matrix(); m.Translate(c.X, c.Y); m.Scale(s, s); m.Translate(-c.X, -c.Y);
        q.Transform(m);
        return q;
    }

    static GraphicsPath Moved(GraphicsPath p, float dx, float dy)
    {
        var q = (GraphicsPath)p.Clone(); var m = new Matrix(); m.Translate(dx, dy); q.Transform(m); return q;
    }

    static GraphicsPath TextPath(string s, string font, float size, float tracking, FontStyle style)
    {
        var path = new GraphicsPath();
        var fam = new FontFamily(font);
        float x = 0;
        foreach (char ch in s)
        {
            if (ch == ' ') { x += size * 0.3f; continue; }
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

    static void RadialGlow(Graphics g, float cx, float cy, float rx, float ry, Color c, int alpha)
    {
        var e = new GraphicsPath(); e.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2);
        using (var pb = new PathGradientBrush(e) { CenterColor = Color.FromArgb(alpha, c), SurroundColors = new[] { Color.FromArgb(0, c) } })
            g.FillPath(pb, e);
    }

    static LinearGradientBrush Metal(RectangleF r, Color[] cols, float[] pos)
    {
        var br = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), cols[0], cols[cols.Length - 1], 90f);
        var blend = new ColorBlend(cols.Length) { Colors = cols, Positions = pos };
        br.InterpolationColors = blend;
        return br;
    }

    static Graphics Prep(Bitmap b)
    {
        var g = Graphics.FromImage(b);
        g.SmoothingMode = SmoothingMode.HighQuality; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.Clear(Color.Transparent);
        return g;
    }


    // ---------------- Gothic palette ----------------

    static readonly Color Ink = Color.FromArgb(255, 6, 5, 8);
    /// <summary>Cold pewter: dull silver with dark bands, never a bright highlight.</summary>
    static readonly Color[] Pewter =
    {
        Color.FromArgb(255, 196, 198, 204), Color.FromArgb(255, 150, 152, 160), Color.FromArgb(255, 96, 98, 108),
        Color.FromArgb(255, 44, 44, 52), Color.FromArgb(255, 82, 84, 94), Color.FromArgb(255, 132, 134, 144), Color.FromArgb(255, 62, 62, 72)
    };
    static readonly float[] PewterPos = { 0f, 0.25f, 0.48f, 0.53f, 0.68f, 0.86f, 1f };
    static readonly Color Garnet = Color.FromArgb(255, 112, 14, 26);
    static readonly Color Moss = Color.FromArgb(255, 58, 120, 84);   // muted Mambabarang green, used only as faint light

    // ---------------- Portrait grade ----------------

    /// <summary>Gothic grade: most colour drained to a cold blue-grey, blacks crushed, the green magic and red lips
    /// kept faintly, and a heavy vignette so the face floats out of darkness.</summary>
    public static Bitmap Gothic(Bitmap src, float faceX, float faceY)
    {
        int w = src.Width, h = src.Height;
        var f = ReadRgba(src);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int o = (y * w + x) * 4;
                float r = f[o], g = f[o + 1], b = f[o + 2];
                float lum = 0.3f * r + 0.59f * g + 0.11f * b;
                bool magic = g > r * 1.35f && g > b * 1.5f && g > 0.45f;   // the bright green spell
                bool lips = r > g * 1.6f && r > b * 1.4f && r > 0.35f;
                float keep = magic ? 0.28f : lips ? 0.55f : 0.1f;
                // cold mono base
                float cr = lum * 0.9f, cg = lum * 0.96f, cb = lum * 1.08f;
                r = cr + (r - lum) * keep; g = cg + (g - lum) * keep; b = cb + (b - lum) * keep;
                if (magic) { g *= 0.85f; }
                // tone curve: crush shadows, soft shoulder
                r = Curve(r); g = Curve(g); b = Curve(b);
                // vignette around the face
                float dx = (x / (float)w - faceX) / 0.38f, dy = (y / (float)h - faceY) / 0.3f;
                float v = 1f - Math.Min(1f, (float)Math.Pow(dx * dx + dy * dy, 0.9) * 0.9f);
                v = 0.1f + 0.9f * v;
                f[o] = Clamp(r * v); f[o + 1] = Clamp(g * v); f[o + 2] = Clamp(b * v);
            }
        return WriteRgba(f, w, h);
    }

    static float Curve(float v)
    {
        v = Clamp((v - 0.1f) / 0.85f);
        return v * v * (3 - 2 * v) * 0.97f;   // smoothstep, capped below white
    }

    // ---------------- Shapes ----------------

    /// <summary>A lancet (equilateral pointed) arch: straight jambs from the base up to the spring line, two arcs to the apex.</summary>
    static GraphicsPath Lancet(float cx, float baseY, float w, float jamb)
    {
        float hw = w / 2, spring = baseY - jamb;
        var p = new GraphicsPath();
        p.AddLine(cx - hw, baseY, cx - hw, spring);
        p.AddArc(cx + hw - w, spring - w, w * 2, w * 2, 180, 60);   // centre on the right jamb
        p.AddArc(cx - hw - w, spring - w, w * 2, w * 2, 300, 60);   // centre on the left jamb
        p.AddLine(cx + hw, spring, cx + hw, baseY);
        p.CloseFigure();
        return p;
    }

    static float ApexY(float baseY, float w, float jamb) { return baseY - jamb - w * 0.866f; }

    static void Diamond(Graphics g, float x, float y, float rx, float ry, Color fill, float k)
    {
        var d = Poly(new PointF(x, y - ry), new PointF(x + rx, y), new PointF(x, y + ry), new PointF(x - rx, y));
        using (var ink = new Pen(Ink, 4 * k) { LineJoin = LineJoin.Miter }) g.DrawPath(ink, d);
        using (var b = new LinearGradientBrush(d.GetBounds(), Lighten(fill, 0.35f), fill, 70f)) g.FillPath(b, d);
        using (var edge = new Pen(Color.FromArgb(255, 150, 152, 160), 1.6f * k) { LineJoin = LineJoin.Miter }) g.DrawPath(edge, d);
    }

    static Color Lighten(Color c, float t)
    {
        return Color.FromArgb(c.A, (int)(c.R + (255 - c.R) * t), (int)(c.G + (255 - c.G) * t), (int)(c.B + (255 - c.B) * t));
    }

    /// <summary>A gothic finial: a tall thin spike with a cross-bar and a garnet set in it.</summary>
    static void Finial(Graphics g, float x, float y, float s, float k)
    {
        var spike = Poly(new PointF(x, y - s * 1.6f), new PointF(x + s * 0.16f, y - s * 0.3f), new PointF(x, y + s * 0.1f), new PointF(x - s * 0.16f, y - s * 0.3f));
        var bar = Poly(new PointF(x - s * 0.55f, y - s * 0.72f), new PointF(x, y - s * 0.62f), new PointF(x + s * 0.55f, y - s * 0.72f), new PointF(x, y - s * 0.82f));
        foreach (var p in new[] { spike, bar })
        {
            using (var ink = new Pen(Ink, 6 * k) { LineJoin = LineJoin.Miter }) g.DrawPath(ink, p);
            using (var m = Metal(p.GetBounds(), Pewter, PewterPos)) g.FillPath(m, p);
        }
        Diamond(g, x, y - s * 0.72f, s * 0.13f, s * 0.19f, Garnet, k);
    }

    /// <summary>Thorned crockets along the arch: small hooked points pointing outward.</summary>
    static void Thorns(Graphics g, float cx, float baseY, float w, float jamb, float k)
    {
        float hw = w / 2, spring = baseY - jamb;
        for (int side = -1; side <= 1; side += 2)
            for (int i = 1; i <= 4; i++)
            {
                // point on the arc: centre on the opposite jamb, angle from 0 to 60 degrees up from the spring line
                double a = Math.PI / 180 * (i * 12.5);
                float ocx = cx - side * hw;
                float px = ocx + side * (float)(Math.Cos(a) * w), py = spring - (float)(Math.Sin(a) * w);
                float nx = side * (float)Math.Cos(a), ny = -(float)Math.Sin(a);   // outward normal
                float tx = -ny * side, ty = nx * side;                         // tangent toward the apex
                float len = (22 - i * 2) * k, half = 6 * k;
                var t = Poly(new PointF(px - tx * half, py - ty * half),
                             new PointF(px + nx * len + tx * len * 0.55f, py + ny * len + ty * len * 0.55f),
                             new PointF(px + tx * half, py + ty * half));
                using (var ink = new Pen(Ink, 4 * k) { LineJoin = LineJoin.Miter }) g.DrawPath(ink, t);
                using (var m = Metal(t.GetBounds(), Pewter, PewterPos)) g.FillPath(m, t);
            }
    }

    static void Motes(Graphics g, Random rnd, float cx, float cy, float rx, float ry, int n, float k)
    {
        for (int i = 0; i < n; i++)
        {
            double a = rnd.NextDouble() * Math.PI * 2, d = Math.Sqrt(rnd.NextDouble());
            float x = cx + (float)(Math.Cos(a) * d) * rx, y = cy + (float)(Math.Sin(a) * d) * ry;
            float r = (1f + (float)rnd.NextDouble() * 2.2f) * k;
            int al = 40 + rnd.Next(80);
            var c = rnd.NextDouble() < 0.5 ? Color.FromArgb(al, 150, 200, 170) : Color.FromArgb(al, 190, 190, 200);
            using (var b = new SolidBrush(c)) g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
        }
    }

    // ---------------- Emblem ----------------

    /// <summary>The arch window with the portrait, iron frame, inner tracery line, thorns and finial.
    /// (cx, baseY) is the middle of the sill; w the arch width.</summary>
    static void Arch(Graphics g, Bitmap portrait, float cx, float baseY, float w, float jamb, float k, bool thorns, float zoom, float faceAt)
    {
        var arch = Lancet(cx, baseY, w, jamb);
        float apex = ApexY(baseY, w, jamb), hgt = baseY - apex;
        var pc = new PointF(cx, (apex + baseY) / 2);
        var outer = Scaled(arch, 1.09f, pc);

        // Faint cold light behind, and a deep shadow so it sits on any background.
        Glow(g, outer, Color.Black, 34 * k, 30, 0.9f);
        if (thorns) Thorns(g, cx, baseY + (1.09f - 1) * hgt / 2, w * 1.09f, jamb * 1.09f, k);
        using (var ink = new SolidBrush(Ink)) g.FillPath(ink, outer);

        // Portrait.
        var inner = Scaled(arch, 0.965f, pc);
        var st = g.Save();
        g.SetClip(inner);
        using (var dark = new SolidBrush(Color.FromArgb(255, 8, 10, 12))) g.FillPath(dark, inner);
        float pw = w * zoom, ph = pw * portrait.Height / portrait.Width;
        float px = cx - pw * 0.555f, py = (apex + hgt * faceAt) - ph * 0.27f;
        g.DrawImage(portrait, px, py, pw, ph);
        var ib = inner.GetBounds();
        using (var shade = new LinearGradientBrush(new RectangleF(ib.X, ib.Y - 1, ib.Width, ib.Height + 2), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(240, 4, 4, 6), 90f))
        {
            shade.Blend = new Blend { Positions = new[] { 0f, 0.5f, 1f }, Factors = new[] { 0.35f, 0f, 1f } };
            g.FillPath(shade, inner);
        }
        g.Restore(st);

        // Frame: wide pewter band, engraved groove, thin inner line.
        var bandPath = Scaled(arch, 1.03f, pc);
        using (var band = Metal(outer.GetBounds(), Pewter, PewterPos))
        using (var bp = new Pen(band, w * 0.05f) { LineJoin = LineJoin.Miter }) g.DrawPath(bp, bandPath);
        using (var groove = new Pen(Color.FromArgb(220, 14, 14, 18), 2.2f * k) { LineJoin = LineJoin.Miter }) g.DrawPath(groove, bandPath);
        using (var hl = new Pen(Color.FromArgb(90, 220, 222, 230), 1.6f * k) { LineJoin = LineJoin.Miter }) g.DrawPath(hl, Scaled(arch, 1.062f, pc));
        using (var dl = new Pen(Ink, 5 * k) { LineJoin = LineJoin.Miter }) g.DrawPath(dl, Scaled(arch, 0.965f, pc));
        using (var tr = new Pen(Color.FromArgb(110, 120, 124, 134), 1.5f * k) { LineJoin = LineJoin.Miter }) g.DrawPath(tr, Scaled(arch, 0.93f, pc));
        using (var ol = new Pen(Ink, 7 * k) { LineJoin = LineJoin.Miter }) g.DrawPath(ol, outer);

        // Finial at the apex, garnets at the spring line.
        Finial(g, cx, apex - hgt * 0.035f, 70 * k * (w / 760f / k), k);
        float springY = baseY - jamb;
        Diamond(g, cx - w * 0.535f, springY, 11 * k, 17 * k, Garnet, k);
        Diamond(g, cx + w * 0.535f, springY, 11 * k, 17 * k, Garnet, k);
    }

    // ---------------- Wordmark ----------------

    /// <summary>"Tapik" in blackletter: drop shadow, ink outline, pewter fill, a faint moss inner light, engraved edge.</summary>
    static RectangleF Wordmark(Graphics g, string text, float cx, float cy, float size, float k)
    {
        var word = TextPath(text, "Old English Text MT", size, size * 0.015f, FontStyle.Regular);
        Center(word, cx, cy);
        var wb = word.GetBounds();

        Glow(g, word, Color.Black, 44 * k, 30, 1f);
        using (var sh = new SolidBrush(Color.FromArgb(230, 0, 0, 0))) g.FillPath(sh, Moved(word, 5 * k, 8 * k));
        using (var ink = new Pen(Ink, 16 * k) { LineJoin = LineJoin.Round }) g.DrawPath(ink, word);
        using (var rim = new Pen(Color.FromArgb(255, 70, 72, 82), 6 * k) { LineJoin = LineJoin.Round }) g.DrawPath(rim, word);
        using (var ink2 = new Pen(Ink, 2.5f * k) { LineJoin = LineJoin.Round }) g.DrawPath(ink2, word);
        using (var fill = Metal(wb, Pewter, PewterPos)) g.FillPath(fill, word);

        // Lit top edge (subtle), dark lower edge.
        var st = g.Save();
        var hi = new Region(word); hi.Exclude(Moved(word, 0, 4 * k)); g.SetClip(hi, CombineMode.Replace);
        using (var b = new SolidBrush(Color.FromArgb(120, 230, 232, 240))) g.FillRectangle(b, wb);
        g.Restore(st);
        st = g.Save();
        var lo = new Region(word); lo.Exclude(Moved(word, 0, -4 * k)); g.SetClip(lo, CombineMode.Replace);
        using (var b = new SolidBrush(Color.FromArgb(170, 10, 10, 14))) g.FillRectangle(b, wb);
        g.Restore(st);
        // A cold moss sheen low in the letters.
        st = g.Save(); g.SetClip(word);
        using (var sheen = new LinearGradientBrush(new RectangleF(wb.X, wb.Y - 1, wb.Width, wb.Height + 2), Color.FromArgb(0, Moss), Color.FromArgb(70, Moss), 90f)) g.FillRectangle(sheen, wb);
        g.Restore(st);
        return wb;
    }

    /// <summary>Spaced capitals between two thin rules, each ending in a small cross of diamonds.</summary>
    static void Subtitle(Graphics g, string text, float cx, float cy, float size, float k, float lineLen = 230)
    {
        var t = TextPath(text, "Perpetua Titling MT", size, size * 0.32f, FontStyle.Regular);
        Center(t, cx, cy);
        var tb = t.GetBounds();
        using (var sh = new SolidBrush(Color.FromArgb(220, 0, 0, 0))) g.FillPath(sh, Moved(t, 2 * k, 3 * k));
        using (var ink = new Pen(Ink, 4 * k) { LineJoin = LineJoin.Round }) g.DrawPath(ink, t);
        using (var fill = new LinearGradientBrush(new RectangleF(tb.X, tb.Y - 1, tb.Width, tb.Height + 2), Color.FromArgb(255, 186, 188, 196), Color.FromArgb(255, 110, 112, 122), 90f)) g.FillPath(fill, t);

        float gap = 34 * k, len = lineLen * k;
        for (int side = -1; side <= 1; side += 2)
        {
            float x0 = side < 0 ? tb.Left - gap : tb.Right + gap, x1 = x0 + side * len;
            using (var ink = new Pen(Ink, 5 * k)) g.DrawLine(ink, x0, cy, x1, cy);
            using (var lb = new LinearGradientBrush(new PointF(x0, cy), new PointF(x1, cy), Color.FromArgb(220, 150, 152, 160), Color.FromArgb(0, 150, 152, 160)))
            using (var lp = new Pen(lb, 2 * k)) g.DrawLine(lp, x0, cy, x1, cy);
            Diamond(g, x0 + side * 4 * k, cy, 7 * k, 11 * k, Garnet, k);
        }
    }

    /// <summary>Fine noise over the whole image so dark gradients do not band in 8-bit.</summary>
    static void Dither(Bitmap b, int seed)
    {
        var f = ReadRgba(b); var rnd = new Random(seed);
        for (int i = 0; i < b.Width * b.Height; i++)
        {
            float n = (float)(rnd.NextDouble() + rnd.NextDouble() - 1) * (3f / 255f);
            f[i * 4] += n; f[i * 4 + 1] += n; f[i * 4 + 2] += n;
        }
        var o = WriteRgba(f, b.Width, b.Height);
        using (var g = Graphics.FromImage(b)) { g.CompositingMode = CompositingMode.SourceCopy; g.DrawImage(o, 0, 0, b.Width, b.Height); }
        o.Dispose();
    }

    // ---------------- Outputs ----------------

    /// <summary>Near-black backdrop with a faint cold-moss bloom behind the arch, computed per pixel with
    /// dither (GDI+'s radial gradient brush bands visibly in dark tones).</summary>
    static void Backdrop(Graphics g, int W, int H)
    {
        var f = new float[W * H * 4];
        var rnd = new Random(21);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float dx = (x - W * 0.5f) / (W * 0.5f), dy = (y - H * 0.4f) / (H * 0.62f);
                float d = (float)Math.Sqrt(dx * dx + dy * dy);
                float a = Clamp(1 - d); a = a * a * (3 - 2 * a);
                float b = Clamp(1 - d * 1.9f); b = b * b;
                float n = (float)(rnd.NextDouble() + rnd.NextDouble() - 1) * (2.5f / 255f);
                int o = (y * W + x) * 4;
                f[o] = 0.027f + a * 0.07f + b * 0.04f + n;
                f[o + 1] = 0.027f + a * 0.1f + b * 0.09f + n;
                f[o + 2] = 0.04f + a * 0.1f + b * 0.07f + n;
                f[o + 3] = 1;
            }
        using (var bg = WriteRgba(f, W, H)) g.DrawImage(bg, 0, 0, W, H);
    }

    /// <summary>Full logo: arch window with the Mambabarang portrait, "Tapik" in blackletter across the sill, subtitle below.</summary>
    public static void Logo(Bitmap portrait, string file, int W, bool background)
    {
        int H = (int)(W * 0.75f);
        float k = W / 2400f;
        using (var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb))
        using (var g = Prep(bmp))
        {
            if (background) Backdrop(g, W, H);
            float cx = W / 2f, aw = 760 * k, jamb = 430 * k, baseY = H * 0.71f;
            Arch(g, portrait, cx, baseY, aw, jamb, k, true, 2.15f, 0.36f);
            Motes(g, new Random(11), cx, H * 0.42f, aw * 1.1f, H * 0.4f, 40, k);
            var wb = Wordmark(g, "Tapik", cx, baseY - 10 * k, 430 * k, k);
            Subtitle(g, "BALIK NG KADILIMAN", cx, wb.Bottom + 78 * k, 62 * k, k);
            if (background) Dither(bmp, 7);
            bmp.Save(file, ImageFormat.Png);
        }
    }

    /// <summary>App icon: the arch alone on near-black (opaque, as stores expect).</summary>
    public static void Icon(Bitmap portrait, string file, int S)
    {
        float k = S / 1024f;
        using (var bmp = new Bitmap(S, S, PixelFormat.Format32bppArgb))
        using (var g = Prep(bmp))
        {
            Backdrop(g, S, S);
            float aw = 560 * k, jamb = 330 * k;
            float hgt = jamb + aw * 0.866f;
            Arch(g, portrait, S / 2f, S / 2f + hgt / 2 + 30 * k, aw, jamb, k, true, 2.6f, 0.47f);
            Motes(g, new Random(4), S / 2f, S / 2f, S * 0.42f, S * 0.42f, 24, k);
            Dither(bmp, 5);
            bmp.Save(file, ImageFormat.Png);
        }
    }

    /// <summary>Wordmark only ("Tapik" and the subtitle, no arch) on transparent, for the main menu title.</summary>
    public static void TitleOnly(string file, int W)
    {
        int H = (int)(W * 0.44f);
        float k = W / 1400f;
        using (var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb))
        using (var g = Prep(bmp))
        {
            var wb = Wordmark(g, "Tapik", W / 2f, H * 0.4f, 430 * k, k);
            Subtitle(g, "BALIK NG KADILIMAN", W / 2f, wb.Bottom + 70 * k, 56 * k, k, 120);
            bmp.Save(file, ImageFormat.Png);
        }
    }

    // ---------------- App icon: the emblem ----------------
    // A heraldic gothic shield (pointed lancet crown, tapering to a point) holding a close-up of the Mambabarang,
    // set on a bevelled pewter starburst, with a finial, garnets, glowing eyes and a "Tapik" banner. Built to read at
    // 48 px on a home screen: big face, strong silhouette, high contrast, but still the muted gothic palette.

    static readonly Color Emerald = Color.FromArgb(255, 92, 214, 140);

    /// <summary>Icon grade: like Gothic but lifted for small sizes. The face stays pale and cold, the green spell keeps
    /// more of its colour, the lips stay red, the background drops to black.</summary>
    public static Bitmap IconGrade(Bitmap src)
    {
        int w = src.Width, h = src.Height;
        var f = ReadRgba(src);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int o = (y * w + x) * 4;
                float r = f[o], g = f[o + 1], b = f[o + 2];
                float lum = 0.3f * r + 0.59f * g + 0.11f * b;
                bool magic = g > r * 1.35f && g > b * 1.5f && g > 0.4f;
                bool lips = r > g * 1.5f && r > b * 1.3f && r > 0.3f;
                bool gold = r > 0.45f && g > 0.35f && b < g * 0.6f && !magic;   // the yellow backdrop: kill it
                float keep = magic ? 0.62f : lips ? 0.85f : 0.08f;
                float cr = lum * 0.92f, cg = lum * 0.98f, cb = lum * 1.1f;
                r = cr + (r - lum) * keep; g = cg + (g - lum) * keep; b = cb + (b - lum) * keep;
                if (gold) { r *= 0.35f; g *= 0.35f; b *= 0.4f; }
                if (magic) { r *= 0.7f; b *= 1.05f; }
                r = Lift(r); g = Lift(g); b = Lift(b);
                float dx = (x / (float)w - 0.56f) / 0.36f, dy = (y / (float)h - 0.25f) / 0.24f;
                float v = 1f - Math.Min(1f, (float)Math.Pow(dx * dx + dy * dy, 1.4) * 0.8f);
                v = 0.05f + 0.95f * v;
                f[o] = Clamp(r * v); f[o + 1] = Clamp(g * v); f[o + 2] = Clamp(b * v);
            }
        return WriteRgba(f, w, h);
    }

    static float Lift(float v)
    {
        v = Clamp((v - 0.08f) / 0.68f);
        return (float)Math.Pow(v * v * (3 - 2 * v), 0.8) * 0.97f;
    }

    /// <summary>The shield outline: lancet crown, straight flanks, curved taper to a point. s = full height.</summary>
    static GraphicsPath Shield(float cx, float top, float s)
    {
        float hw = s * 0.39f;
        var p = new GraphicsPath();
        p.AddBezier(cx, top, cx + hw * 0.3f, top + s * 0.09f, cx + hw, top + s * 0.15f, cx + hw, top + s * 0.34f);
        p.AddLine(cx + hw, top + s * 0.34f, cx + hw, top + s * 0.56f);
        p.AddBezier(cx + hw, top + s * 0.56f, cx + hw, top + s * 0.79f, cx + hw * 0.5f, top + s * 0.91f, cx, top + s);
        p.AddBezier(cx, top + s, cx - hw * 0.5f, top + s * 0.91f, cx - hw, top + s * 0.79f, cx - hw, top + s * 0.56f);
        p.AddLine(cx - hw, top + s * 0.56f, cx - hw, top + s * 0.34f);
        p.AddBezier(cx - hw, top + s * 0.34f, cx - hw, top + s * 0.15f, cx - hw * 0.3f, top + s * 0.09f, cx, top);
        p.CloseFigure();
        return p;
    }

    /// <summary>Bevelled metal spikes radiating from (cx, cy): each spike is two triangles, lit and shaded,
    /// so it reads as a ridged blade. Long cardinal spikes, mid diagonals, short thin ones between.</summary>
    static void Starburst(Graphics g, float cx, float cy, float r, float k)
    {
        var lit = Color.FromArgb(255, 150, 152, 162); var shade = Color.FromArgb(255, 44, 44, 54);
        for (int tier = 2; tier >= 0; tier--)
            for (int i = 0; i < 16; i++)
            {
                int t = i % 4 == 0 ? 0 : i % 2 == 0 ? 1 : 2;
                if (t != tier) continue;
                double a = Math.PI * 2 * i / 16 - Math.PI / 2;
                float len = t == 0 ? r : t == 1 ? r * 0.8f : r * 0.62f;
                float half = (t == 0 ? 0.085f : t == 1 ? 0.07f : 0.04f) * r;
                float dx = (float)Math.Cos(a), dy = (float)Math.Sin(a), px = -dy, py = dx;
                var c = new PointF(cx + dx * r * 0.18f, cy + dy * r * 0.18f);
                var tip = new PointF(cx + dx * len, cy + dy * len);
                var mid = new PointF(cx + dx * len * 0.42f, cy + dy * len * 0.42f);
                var L = new PointF(mid.X + px * half, mid.Y + py * half);
                var R = new PointF(mid.X - px * half, mid.Y - py * half);
                var whole = Poly(c, L, tip, R);
                using (var ink = new Pen(Ink, 7 * k) { LineJoin = LineJoin.Miter, MiterLimit = 3 }) g.DrawPath(ink, whole);
                float fade = t == 2 ? 0.7f : 1f;
                using (var a1 = new SolidBrush(Mix(lit, Ink, 1 - fade))) g.FillPath(a1, Poly(c, L, tip));
                using (var a2 = new SolidBrush(Mix(shade, Ink, 1 - fade))) g.FillPath(a2, Poly(c, tip, R));
                using (var ridge = new Pen(Color.FromArgb(150, 215, 218, 228), 1.6f * k)) g.DrawLine(ridge, mid, tip);
            }
    }

    static Color Mix(Color a, Color b, float t)
    {
        return Color.FromArgb(255, (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    /// <summary>Soft glowing point (eye light): layered ellipses, colour core to white centre.</summary>
    static void Spark(Graphics g, float x, float y, float r, Color c)
    {
        for (int i = 12; i >= 1; i--)
        {
            float rr = r * i / 4f;
            int a = (int)(150f / (i * i) * 2.4f);
            using (var b = new SolidBrush(Color.FromArgb(Math.Min(255, a), c))) g.FillEllipse(b, x - rr, y - rr, rr * 2, rr * 2);
        }
        using (var b = new SolidBrush(Color.FromArgb(255, 235, 255, 240))) g.FillEllipse(b, x - r * 0.38f, y - r * 0.38f, r * 0.76f, r * 0.76f);
    }

    /// <summary>Swallow-tailed banner across the shield with "Tapik" in blackletter.</summary>
    static void Banner(Graphics g, float cx, float cy, float w, float h, float k)
    {
        float hw = w / 2, hh = h / 2, notch = h * 0.42f, tail = h * 0.55f;
        var p = Poly(new PointF(cx - hw, cy - hh), new PointF(cx + hw, cy - hh), new PointF(cx + hw - notch, cy), new PointF(cx + hw, cy + hh),
                     new PointF(cx - hw, cy + hh), new PointF(cx - hw + notch, cy));
        // folded tails behind
        var lt = Poly(new PointF(cx - hw + tail * 0.4f, cy - hh + h * 0.18f), new PointF(cx - hw - tail * 0.25f, cy + hh * 0.2f), new PointF(cx - hw + tail * 0.4f, cy + hh + h * 0.12f));
        var rt = Poly(new PointF(cx + hw - tail * 0.4f, cy - hh + h * 0.18f), new PointF(cx + hw + tail * 0.25f, cy + hh * 0.2f), new PointF(cx + hw - tail * 0.4f, cy + hh + h * 0.12f));
        Glow(g, p, Color.Black, 26 * k, 20, 0.95f);
        foreach (var t in new[] { lt, rt })
        {
            using (var ink = new Pen(Ink, 6 * k) { LineJoin = LineJoin.Miter }) g.DrawPath(ink, t);
            using (var b = new SolidBrush(Color.FromArgb(255, 58, 10, 18))) g.FillPath(b, t);
        }
        using (var ink = new Pen(Ink, 9 * k) { LineJoin = LineJoin.Miter }) g.DrawPath(ink, p);
        var pb = p.GetBounds();
        using (var fill = new LinearGradientBrush(new RectangleF(pb.X, pb.Y - 1, pb.Width, pb.Height + 2), Color.FromArgb(255, 132, 22, 36), Color.FromArgb(255, 54, 6, 14), 90f)) g.FillPath(fill, p);
        using (var edge = Metal(pb, Pewter, PewterPos))
        using (var ep = new Pen(edge, 5 * k) { LineJoin = LineJoin.Miter }) g.DrawPath(ep, Scaled(p, 0.985f, new PointF(cx, cy)));
        using (var inl = new Pen(Color.FromArgb(120, 20, 4, 8), 2 * k) { LineJoin = LineJoin.Miter }) g.DrawPath(inl, Scaled(p, 0.9f, new PointF(cx, cy)));

        var word = TextPath("Tapik", "Old English Text MT", h * 1.02f, h * 0.02f, FontStyle.Regular);
        Center(word, cx, cy + h * 0.02f);
        var wb = word.GetBounds();
        using (var sh = new SolidBrush(Color.FromArgb(200, 0, 0, 0))) g.FillPath(sh, Moved(word, 3 * k, 5 * k));
        using (var ink = new Pen(Ink, 9 * k) { LineJoin = LineJoin.Round }) g.DrawPath(ink, word);
        var bright = new[] { Color.FromArgb(255, 236, 236, 242), Color.FromArgb(255, 200, 202, 210), Color.FromArgb(255, 150, 152, 162), Color.FromArgb(255, 92, 94, 104), Color.FromArgb(255, 140, 142, 152), Color.FromArgb(255, 190, 192, 200), Color.FromArgb(255, 120, 122, 132) };
        using (var fill = Metal(wb, bright, PewterPos)) g.FillPath(fill, word);
    }

    /// <summary>The whole emblem centred at (cx, cy); u = scale (1 = the full 1024 icon layout).</summary>
    static void Emblem(Graphics g, Bitmap portrait, float cx, float cy, float u, bool burst)
    {
        float k = u;
        float s = 640 * u, top = cy - s * 0.5f + 30 * u, hw = s * 0.39f;
        var shield = Shield(cx, top, s);
        var pc = new PointF(cx, top + s * 0.5f);

        if (burst) Starburst(g, cx, top + s * 0.43f, 455 * u, k);
        var outer = Scaled(shield, 1.075f, pc);
        Glow(g, outer, Color.Black, 30 * k, 24, 0.9f);
        using (var ink = new SolidBrush(Ink)) g.FillPath(ink, outer);

        // Portrait: the face fills the upper half; eyes ~37% down the shield.
        var inner = Scaled(shield, 0.955f, pc);
        var st = g.Save();
        g.SetClip(inner);
        using (var dark = new SolidBrush(Color.FromArgb(255, 6, 8, 10))) g.FillPath(dark, inner);
        float scale = s * 0.36f / 108f;                      // face (~108 px wide in the art) = 36% of shield height
        float fx = 382, fy = 252;                              // face centre in the art
        float px = cx - fx * scale, py = top + s * 0.4f - fy * scale;
        g.DrawImage(portrait, px, py, portrait.Width * scale, portrait.Height * scale);
        var ib = inner.GetBounds();
        // emerald rim light from the upper right (the spell side), darkness rising from the bottom
        using (var rim = new LinearGradientBrush(new PointF(ib.Right + 2, ib.Top - 2), new PointF(ib.Left - 2, ib.Bottom + 2), Color.FromArgb(80, Emerald), Color.FromArgb(0, Emerald)))
        {
            rim.Blend = new Blend { Positions = new[] { 0f, 0.4f, 1f }, Factors = new[] { 0f, 1f, 1f } };
            rim.WrapMode = WrapMode.TileFlipXY;
            g.FillPath(rim, inner);
        }
        using (var shade = new LinearGradientBrush(new RectangleF(ib.X, ib.Y - 1, ib.Width, ib.Height + 2), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(250, 4, 3, 6), 90f))
        {
            shade.Blend = new Blend { Positions = new[] { 0f, 0.5f, 0.78f, 1f }, Factors = new[] { 0.25f, 0f, 0.85f, 1f } };
            g.FillPath(shade, inner);
        }
        // glowing eyes
        Spark(g, cx + (349 - fx) * scale, py + 226 * scale, 5.5f * k, Emerald);
        Spark(g, cx + (405.5f - fx) * scale, py + 249 * scale, 6.5f * k, Emerald);
        g.Restore(st);

        // Frame.
        var band = Scaled(shield, 1.015f, pc);
        using (var metal = Metal(outer.GetBounds(), Pewter, PewterPos))
        using (var bp = new Pen(metal, s * 0.05f) { LineJoin = LineJoin.Miter }) g.DrawPath(bp, band);
        using (var groove = new Pen(Color.FromArgb(230, 12, 12, 16), 2.4f * k) { LineJoin = LineJoin.Miter }) g.DrawPath(groove, band);
        using (var hl = new Pen(Color.FromArgb(110, 225, 228, 236), 2f * k) { LineJoin = LineJoin.Miter }) g.DrawPath(hl, Scaled(shield, 1.05f, pc));
        using (var dl = new Pen(Ink, 6 * k) { LineJoin = LineJoin.Miter }) g.DrawPath(dl, inner);
        using (var tr = new Pen(Color.FromArgb(130, 125, 130, 140), 1.8f * k) { LineJoin = LineJoin.Miter }) g.DrawPath(tr, Scaled(shield, 0.92f, pc));
        using (var ol = new Pen(Ink, 8 * k) { LineJoin = LineJoin.Miter }) g.DrawPath(ol, outer);

        // Crown finial, shoulder garnets, point garnet, banner.
        Finial(g, cx, top - s * 0.005f, 92 * u, k);
        Diamond(g, cx - hw * 1.04f, top + s * 0.34f, 16 * k, 25 * k, Garnet, k);
        Diamond(g, cx + hw * 1.04f, top + s * 0.34f, 16 * k, 25 * k, Garnet, k);
        Diamond(g, cx, top + s * 0.985f, 20 * k, 30 * k, Garnet, k);
        Banner(g, cx, top + s * 0.74f, s * 0.98f, s * 0.2f, k);
    }

    /// <summary>Full-bleed icon backdrop: ink black, a garnet-violet bloom behind the emblem, faint rays,
    /// a moss underlight; per pixel with dither so it never bands.</summary>
    static Bitmap IconBackdrop(int S)
    {
        var f = new float[S * S * 4];
        var rnd = new Random(33);
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float nx = (x - S * 0.5f) / (S * 0.5f), ny = (y - S * 0.47f) / (S * 0.5f);
                float d = (float)Math.Sqrt(nx * nx + ny * ny);
                float bloom = Clamp(1 - d * 0.95f); bloom = bloom * bloom * (3 - 2 * bloom);
                float core = Clamp(1 - d * 1.8f); core *= core;
                double th = Math.Atan2(ny, nx);
                float ray = (float)Math.Pow(Math.Abs(Math.Cos(th * 8)), 6) * Clamp(1 - d * 0.8f) * 0.35f;
                float moss = Clamp(1 - (float)Math.Sqrt(nx * nx * 0.6f + (ny - 0.95f) * (ny - 0.95f) * 2.2f)); moss *= moss;
                float n = (float)(rnd.NextDouble() + rnd.NextDouble() - 1) * (2.5f / 255f);
                int o = (y * S + x) * 4;
                f[o] = 0.02f + bloom * 0.16f + core * 0.12f + ray * 0.1f + moss * 0.02f + n;
                f[o + 1] = 0.018f + bloom * 0.025f + core * 0.03f + ray * 0.03f + moss * 0.1f + n;
                f[o + 2] = 0.03f + bloom * 0.07f + core * 0.08f + ray * 0.06f + moss * 0.06f + n;
                f[o + 3] = 1;
            }
        return WriteRgba(f, S, S);
    }

    /// <summary>Writes the app icon set:
    ///   tapik_app_icon.png      1024 square, full bleed (legacy launcher icon, store icon, default icon)
    ///   tapik_app_round.png     1024 round icon (transparent outside a pewter ring)
    ///   tapik_adaptive_bg.png   Android adaptive background layer (backdrop + starburst)
    ///   tapik_adaptive_fg.png   Android adaptive foreground (emblem inside the 66% safe circle, transparent)</summary>
    public static string AppIcons(string root)
    {
        const int S = 1024;
        string outDir = Path.Combine(root, @"Assets\Tapik\Art\AppIcon");
        Directory.CreateDirectory(outDir);
        var raw = LoadPortrait(root); var clean = RemoveTitle(raw); var p = IconGrade(clean);
        raw.Dispose(); clean.Dispose();

        using (var bmp = new Bitmap(S, S, PixelFormat.Format32bppArgb))
        using (var g = Prep(bmp))
        using (var bg = IconBackdrop(S))
        {
            g.DrawImage(bg, 0, 0, S, S);
            Emblem(g, p, S / 2f, S / 2f + 20, 1f, true);
            Motes(g, new Random(9), S / 2f, S / 2f, S * 0.46f, S * 0.46f, 30, 1.4f);
            Dither(bmp, 3);
            bmp.Save(Path.Combine(outDir, "tapik_app_icon.png"), ImageFormat.Png);
        }

        using (var bmp = new Bitmap(S, S, PixelFormat.Format32bppArgb))
        using (var g = Prep(bmp))
        using (var bg = IconBackdrop(S))
        {
            var circle = new GraphicsPath(); circle.AddEllipse(8, 8, S - 16, S - 16);
            g.SetClip(circle);
            g.DrawImage(bg, 0, 0, S, S);
            Emblem(g, p, S / 2f, S / 2f + 18, 0.86f, true);
            g.ResetClip();
            using (var m = Metal(circle.GetBounds(), Pewter, PewterPos))
            using (var ring = new Pen(m, 26)) g.DrawPath(ring, Scaled(circle, 0.985f, new PointF(S / 2f, S / 2f)));
            using (var ink = new Pen(Ink, 4)) { g.DrawPath(ink, circle); g.DrawPath(ink, Scaled(circle, 0.955f, new PointF(S / 2f, S / 2f))); }
            bmp.Save(Path.Combine(outDir, "tapik_app_round.png"), ImageFormat.Png);
        }

        using (var bmp = new Bitmap(S, S, PixelFormat.Format32bppArgb))
        using (var g = Prep(bmp))
        using (var bg = IconBackdrop(S))
        {
            g.DrawImage(bg, 0, 0, S, S);
            Starburst(g, S / 2f, S / 2f, 380, 0.85f);
            Dither(bmp, 4);
            bmp.Save(Path.Combine(outDir, "tapik_adaptive_bg.png"), ImageFormat.Png);
        }

        using (var bmp = new Bitmap(S, S, PixelFormat.Format32bppArgb))
        using (var g = Prep(bmp))
        {
            Emblem(g, p, S / 2f, S / 2f + 22, 0.68f, false);   // fits the 66/108 safe circle any launcher mask keeps
            bmp.Save(Path.Combine(outDir, "tapik_adaptive_fg.png"), ImageFormat.Png);
        }
        p.Dispose();
        return outDir;
    }

    public static Bitmap Portrait(string root)
    {
        var raw = LoadPortrait(root);
        var clean = RemoveTitle(raw);
        var graded = Gothic(clean, 0.56f, 0.27f);
        raw.Dispose(); clean.Dispose();
        return graded;
    }

    public static string Build(string root)
    {
        var p = Portrait(root);
        string outDir = Path.Combine(root, @"Assets\Tapik\Art\Logo");
        Directory.CreateDirectory(outDir);
        Logo(p, Path.Combine(outDir, "tapik_logo_hero.png"), 2400, false);
        Logo(p, Path.Combine(outDir, "tapik_logo_hero_bg.png"), 2400, true);
        Icon(p, Path.Combine(outDir, "tapik_icon_hero.png"), 1024);
        TitleOnly(Path.Combine(root, @"Assets\Resources\Branding\tapik_title.png"), 1400);
        Logo(p, Path.Combine(root, @"Assets\Resources\Branding\tapik_intro.png"), 1600, false);   // the intro's logo reveal
        p.Dispose();
        return outDir;
    }
}
