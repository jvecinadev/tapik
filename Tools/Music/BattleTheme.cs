// Renders Tapik's battle music to seamless-looping WAV files (Assets/Tapik/Resources/Music/combat.wav and boss.wav).
// Original composition, synthesised from scratch: kulintang gong-chimes, agung gongs, dabakan and taiko drums,
// a driven bass ostinato and a string section, on a dark gong scale (D Eb G A Bb).
//
// Form (32 bars): A drums + bass | B + kulintang melody + agung | C full: strings, backbeat | D breakdown, then a
// snare-roll build that lands on the downbeat of A. Every tail (reverb, gong decay) past the last bar is folded
// back onto the start, and the reverb runs in two passes around the loop, so the file loops with no seam.
//
// Build (no Unity needed): compile as an exe against .NET 8 (see CLAUDE.md for the Editor's bundled Roslyn), then
//   dotnet BattleTheme.dll "<project root>"
using System;
using System.IO;

public static class BattleTheme
{
    const int SR = 44100;

    public static int Main(string[] args)
    {
        string root = args.Length > 0 ? args[0] : ".";
        string dir = Path.Combine(root, "Assets", "Tapik", "Resources", "Music");
        Directory.CreateDirectory(dir);
        new Song(138, 0, false, 11).Render(Path.Combine(dir, "combat.wav"));
        new Song(150, -2, true, 23).Render(Path.Combine(dir, "boss.wav"));
        return 0;
    }

    sealed class Song
    {
        readonly double bpm, s16, bar;
        readonly int transpose; readonly bool boss;
        readonly Random rnd;
        const int Bars = 32;
        int N, Tail;
        float[] L, R, SL, SRt;   // dry and reverb-send buses

        public Song(double bpm, int transpose, bool boss, int seed)
        {
            this.bpm = bpm; this.transpose = transpose; this.boss = boss;
            s16 = 60.0 / bpm / 4; bar = s16 * 16;
            rnd = new Random(seed);
        }

        // ---------------- Pitch ----------------

        // Semitones relative to D. D2 = 73.416 Hz.
        double Hz(int semis, int octave) { return 73.416 * Math.Pow(2, (semis + transpose) / 12.0 + (octave - 2)); }

        // Chord roots per 2 bars across an 8-bar phrase: Dm, Bb, Gm, A (the A major gives a phrygian-dominant pull home).
        static readonly int[] Roots = { 0, -4, -7, -5 };
        static readonly int[][] Chords = { new[] { 0, 3, 7 }, new[] { -4, 0, 3 }, new[] { -7, -4, 0 }, new[] { -5, -1, 2 } };

        // Kulintang motifs: 32 sixteenth steps (2 bars), semitones over D4, -99 = rest.
        static readonly int[] MotifA = { 12, -99, 8, -99, 7, -99, 8, 7, 5, -99, 1, -99, 0, -99, -99, -99, 0, -99, 1, 5, 7, -99, 5, -99, 8, -99, 7, 5, 1, -99, 0, -99 };
        static readonly int[] MotifB = { 13, -99, 12, -99, 8, -99, 7, -99, 8, -99, 12, -99, 13, -99, -99, -99, 17, -99, 13, 12, 8, -99, 7, -99, 5, -99, 7, 8, 7, -99, -99, -99 };

        // ---------------- Buses ----------------

        void Put(int i, double v, double pan, double send)
        {
            if (i < 0 || i >= N + Tail) return;
            double a = (pan + 1) * Math.PI / 4, l = Math.Cos(a) * 1.414, r = Math.Sin(a) * 1.414;
            L[i] += (float)(v * l); R[i] += (float)(v * r);
            SL[i] += (float)(v * l * send); SRt[i] += (float)(v * r * send);
        }

        void PutLR(int i, double l, double r, double send)
        {
            if (i < 0 || i >= N + Tail) return;
            L[i] += (float)l; R[i] += (float)r; SL[i] += (float)(l * send); SRt[i] += (float)(r * send);
        }

        int Idx(double t) { return (int)Math.Round(t * SR); }
        double T(int barNo, double step) { return barNo * bar + step * s16; }
        double Noise() { return rnd.NextDouble() * 2 - 1; }

        // ---------------- Filters ----------------

        struct Svf
        {
            double ic1, ic2;
            public double Low, Band, High;
            public void Run(double x, double fc, double q)
            {
                fc = Math.Min(fc, SR * 0.45);
                double g = Math.Tan(Math.PI * fc / SR), k = 1 / q;
                double a1 = 1 / (1 + g * (g + k)), a2 = g * a1, a3 = g * a2;
                double v3 = x - ic2, v1 = a1 * ic1 + a2 * v3, v2 = ic2 + a2 * ic1 + a3 * v3;
                ic1 = 2 * v1 - ic1; ic2 = 2 * v2 - ic2;
                Low = v2; Band = v1; High = x - k * v1 - v2;
            }
        }

        static double Blep(double t, double dt)
        {
            if (t < dt) { t /= dt; return t + t - t * t - 1; }
            if (t > 1 - dt) { t = (t - 1) / dt; return t * t + t + t + 1; }
            return 0;
        }

        // ---------------- Instruments ----------------

        /// <summary>Kulintang gong-chime: bossed-gong partials, bright strike, quick bloom and decay.</summary>
        void Kulintang(double t, double f, double vel, double pan)
        {
            double[] ratio = { 1, 2.01, 2.76, 4.13, 5.43 }, amp = { 1, 0.22, 0.34, 0.12, 0.06 }, dec = { 1.1, 0.5, 0.42, 0.22, 0.12 };
            int s = Idx(t), n = (int)(SR * 2.2);
            double det = 1 + (rnd.NextDouble() - 0.5) * 0.004;
            for (int i = 0; i < n; i++)
            {
                double x = i / (double)SR, v = 0;
                for (int p = 0; p < ratio.Length; p++) v += amp[p] * Math.Sin(2 * Math.PI * f * det * ratio[p] * x) * Math.Exp(-x / dec[p]);
                double att = Math.Min(1, x / 0.002);
                if (i < 160) v += Noise() * 0.3 * (1 - i / 160.0);
                Put(s + i, v * att * vel * 0.16, pan, 0.35);
            }
        }

        /// <summary>Agung: deep hanging gong with a hum, slow beating and a slight downward glide.</summary>
        void Agung(double t, double f, double vel)
        {
            int s = Idx(t), n = (int)(SR * 4.5);
            double ph1 = 0, ph2 = 0, ph3 = 0;
            for (int i = 0; i < n; i++)
            {
                double x = i / (double)SR;
                double glide = 1 + 0.03 * Math.Exp(-x / 0.08);
                ph1 += f * glide / SR; ph2 += f * 1.006 * glide / SR; ph3 += f * 2.32 / SR;
                double env = Math.Exp(-x / 1.6) * Math.Min(1, x / 0.006);
                double v = (Math.Sin(2 * Math.PI * ph1) + 0.7 * Math.Sin(2 * Math.PI * ph2)) * env + 0.25 * Math.Sin(2 * Math.PI * ph3) * Math.Exp(-x / 0.5);
                if (i < 300) v += Noise() * 0.25 * (1 - i / 300.0);
                Put(s + i, v * vel * 0.26, 0, 0.3);
            }
        }

        /// <summary>Kick: a fast pitch drop with a click, tight for the ostinato sections.</summary>
        void Kick(double t, double vel)
        {
            int s = Idx(t), n = (int)(SR * 0.45); double ph = 0;
            for (int i = 0; i < n; i++)
            {
                double x = i / (double)SR;
                double f = 46 + 110 * Math.Exp(-x / 0.03);
                ph += f / SR;
                double v = Math.Sin(2 * Math.PI * ph) * Math.Exp(-x / 0.22);
                v = Math.Tanh(v * 1.6);
                if (i < 90) v += Noise() * 0.35 * (1 - i / 90.0);
                Put(s + i, v * vel * 0.5, 0, 0.04);
            }
        }

        /// <summary>Taiko: a big low skin with a second membrane mode and a felt thump; used for hits and accents.</summary>
        void Taiko(double t, double vel, double pan)
        {
            int s = Idx(t), n = (int)(SR * 1.1); double p1 = 0, p2 = 0;
            var lp = new Svf();
            for (int i = 0; i < n; i++)
            {
                double x = i / (double)SR;
                double f = 58 + 34 * Math.Exp(-x / 0.05);
                p1 += f / SR; p2 += f * 1.59 / SR;
                lp.Run(Noise(), 500, 0.7);
                double v = Math.Sin(2 * Math.PI * p1) * Math.Exp(-x / 0.42) + 0.4 * Math.Sin(2 * Math.PI * p2) * Math.Exp(-x / 0.18)
                         + lp.Low * 1.4 * Math.Exp(-x / 0.06);
                Put(s + i, Math.Tanh(v * 1.3) * vel * 0.55, pan, 0.2);
            }
        }

        /// <summary>Dabakan (goblet drum): a pitched skin with a slap.</summary>
        void Dabakan(double t, double vel, double pan, double pitch)
        {
            int s = Idx(t), n = (int)(SR * 0.3); double p1 = 0;
            var hp = new Svf();
            for (int i = 0; i < n; i++)
            {
                double x = i / (double)SR;
                double f = (190 + 70 * Math.Exp(-x / 0.02)) * pitch;
                p1 += f / SR;
                hp.Run(Noise(), 2200, 0.8);
                double v = Math.Sin(2 * Math.PI * p1) * Math.Exp(-x / 0.1) + 0.3 * Math.Sin(2 * Math.PI * p1 * 1.5) * Math.Exp(-x / 0.05)
                         + hp.Band * 0.9 * Math.Exp(-x / 0.025);
                Put(s + i, v * vel * 0.3, pan, 0.15);
            }
        }

        /// <summary>Tak: stick on the drum's wooden rim.</summary>
        void Tak(double t, double vel, double pan)
        {
            int s = Idx(t), n = (int)(SR * 0.08);
            var bp = new Svf();
            for (int i = 0; i < n; i++)
            {
                double x = i / (double)SR;
                bp.Run(Noise(), 2600, 3);
                double v = bp.Band * Math.Exp(-x / 0.018) * 1.4 + Math.Sin(2 * Math.PI * 1150 * x) * Math.Exp(-x / 0.015) * 0.6;
                Put(s + i, v * vel * 0.22, pan, 0.12);
            }
        }

        /// <summary>Snare-like crack (taiko rim and stretched skin) for backbeats and rolls.</summary>
        void Snare(double t, double vel, double pan)
        {
            int s = Idx(t), n = (int)(SR * 0.3); double ph = 0;
            var bp = new Svf();
            for (int i = 0; i < n; i++)
            {
                double x = i / (double)SR;
                ph += (185 + 60 * Math.Exp(-x / 0.01)) / SR;
                bp.Run(Noise(), 2000, 0.9);
                double v = bp.Band * 1.5 * Math.Exp(-x / 0.09) + Math.Sin(2 * Math.PI * ph) * Math.Exp(-x / 0.06) * 0.7;
                Put(s + i, v * vel * 0.3, pan, 0.25);
            }
        }

        void Shaker(double t, double vel, double pan)
        {
            int s = Idx(t), n = (int)(SR * 0.07);
            var hp = new Svf();
            for (int i = 0; i < n; i++)
            {
                double x = i / (double)SR;
                hp.Run(Noise(), 7000, 0.7);
                double env = Math.Min(1, x / 0.008) * Math.Exp(-x / 0.025);
                Put(s + i, hp.High * env * vel * 0.07, pan, 0.08);
            }
        }

        /// <summary>Cymbal-like wash for section hits: independent noise per side, so it is wide.</summary>
        void Crash(double t, double vel)
        {
            int s = Idx(t), n = (int)(SR * 2.6);
            var a = new Svf(); var b = new Svf();
            for (int i = 0; i < n; i++)
            {
                double x = i / (double)SR, env = Math.Exp(-x / 0.8) * Math.Min(1, x / 0.003);
                a.Run(Noise(), 5200, 0.6); b.Run(Noise(), 5200, 0.6);
                PutLR(s + i, a.High * env * vel * 0.12, b.High * env * vel * 0.12, 0.35);
            }
        }

        /// <summary>Bass: a PolyBLEP saw plus sine sub, enveloped low-pass, then driven.</summary>
        void Bass(double t, double f, double len, double vel, double cutoff, double drive)
        {
            int s = Idx(t), n = Idx(len) + (int)(SR * 0.05);
            double ph = 0, dt = f / SR; var lp = new Svf();
            for (int i = 0; i < n; i++)
            {
                double x = i / (double)SR;
                double saw = 2 * ph - 1 - Blep(ph, dt);
                ph += dt; if (ph >= 1) ph -= 1;
                double sub = Math.Sin(2 * Math.PI * f * x);
                double env = Math.Min(1, x / 0.003) * (x < len ? 1 : Math.Exp(-(x - len) / 0.012));
                double fenv = Math.Exp(-x / 0.07);
                lp.Run(saw, cutoff + cutoff * 5 * fenv, 1.4);
                double v = Math.Tanh((lp.Low * 0.9 + sub * 0.7) * drive) / Math.Tanh(drive);
                Put(s + i, v * env * vel * 0.34, 0, 0.02);
            }
        }

        /// <summary>A string-section voice: three detuned saws spread across the field, low-passed.</summary>
        void Strings(double t, double f, double len, double vel, double attack, double release, double cutoff, double send)
        {
            int s = Idx(t), n = Idx(len + release * 5);
            double[] det = { -0.0045, 0, 0.0052 }, pan = { -0.7, 0.05, 0.7 };
            double[] ph = { rnd.NextDouble(), rnd.NextDouble(), rnd.NextDouble() };
            var lps = new Svf[3];
            for (int i = 0; i < n; i++)
            {
                double x = i / (double)SR;
                double env = x < len ? Math.Min(1, x / attack) : Math.Min(1, len / attack) * Math.Exp(-(x - len) / release);
                double vib = 1 + 0.0025 * Math.Sin(2 * Math.PI * 5.3 * x) * Math.Min(1, x / 0.4);
                for (int v = 0; v < 3; v++)
                {
                    double dt = f * (1 + det[v]) * vib / SR;
                    double saw = 2 * ph[v] - 1 - Blep(ph[v], dt);
                    ph[v] += dt; if (ph[v] >= 1) ph[v] -= 1;
                    lps[v].Run(saw, cutoff, 0.8);
                    Put(s + i, lps[v].Low * env * vel * 0.06, pan[v], send);
                }
            }
        }

        /// <summary>Noise riser with a sweeping band-pass and a rising tone, over 'len' seconds.</summary>
        void Riser(double t, double len, double vel)
        {
            int s = Idx(t), n = Idx(len);
            var a = new Svf(); var b = new Svf(); double ph = 0;
            for (int i = 0; i < n; i++)
            {
                double u = i / (double)n;
                double fc = 300 * Math.Pow(25, u);
                a.Run(Noise(), fc, 2.5); b.Run(Noise(), fc * 1.1, 2.5);
                ph += (110 + 660 * u * u) / SR;
                double env = u * u * vel;
                double tone = Math.Sin(2 * Math.PI * ph) * 0.15 * u;
                PutLR(s + i, (a.Band * 0.5 + tone) * env * 0.3, (b.Band * 0.5 + tone) * env * 0.3, 0.4);
            }
        }

        // ---------------- Score ----------------

        void Compose()
        {
            for (int b = 0; b < Bars; b++)
            {
                int sec = b / 8, inPhrase = b % 8;
                int chordIx = inPhrase / 2;
                int root = Roots[chordIx];
                bool breakdown = sec == 3 && b < 28, build = sec == 3 && b >= 28;
                double tb = b * bar;

                // Section hits.
                if (inPhrase == 0)
                {
                    Crash(tb, sec == 3 ? 0.7 : 1);
                    Taiko(tb, 1.1, 0);
                    Agung(tb, Hz(root, 2), 1);
                    if (sec != 3) Kick(tb, 1);
                }
                else if (sec >= 1 && !build && inPhrase % (boss ? 1 : 2) == 0) Agung(tb, Hz(root, 2), boss ? 0.7 : 0.6);

                // Drums.
                for (int st = 0; st < 16; st++)
                {
                    double t = T(b, st) + (st % 2 == 1 ? s16 * 0.06 : 0);   // a touch of swing on the off-16ths
                    bool fillBar = inPhrase == 7 && !build;
                    if (!breakdown && !build)
                    {
                        bool k = sec == 2 ? (st == 0 || st == 3 || st == 6 || st == 8 || st == 10 || st == 11 || st == 14)
                                          : (st == 0 || st == 6 || st == 8 || st == 11);
                        if (boss && sec == 2 && (st == 1 || st == 9)) k = true;
                        if (k && !(inPhrase == 0 && st == 0)) Kick(t, st % 4 == 0 ? 0.95 : 0.78);

                        if (st == 4 || st == 12)
                        {
                            if (sec == 2) { Snare(t, 0.95, 0.05); Taiko(t, 0.45, -0.2); }
                            else Tak(t, 0.9, 0.1);
                        }
                        if (sec >= 1 && st % 2 == 1) Tak(t, 0.35 + 0.1 * rnd.NextDouble(), st % 4 == 1 ? 0.4 : -0.4);
                        if (sec >= 1) Shaker(t, st % 2 == 0 ? 1 : 0.55, 0.3);
                    }

                    // Dabakan carries the groove everywhere, softer in the breakdown.
                    bool dab = st == 2 || st == 5 || st == 7 || st == 10 || st == 13 || st == 15;
                    if (fillBar && st >= 12) dab = true;
                    if (build && b >= 30) dab = st % 2 == 0;
                    if (dab)
                    {
                        double dv = breakdown ? 0.45 : 0.75 + 0.2 * rnd.NextDouble();
                        double pitch = st >= 12 && fillBar ? 1 + (st - 12) * 0.07 : (st % 4 == 3 ? 1.12 : 1);
                        Dabakan(t, dv, st % 2 == 0 ? -0.35 : 0.35, pitch);
                    }
                }

                // The build: kick on quarters, snare roll from 8ths to 32nds with a crescendo, riser on top.
                if (build)
                {
                    int rb = b - 28;
                    for (int q = 0; q < 4; q++) Kick(T(b, q * 4), 0.7 + rb * 0.08);
                    int div = rb < 2 ? 2 : rb == 2 ? 1 : 0;   // step size in 16ths: 2 = 8ths, 1 = 16ths, 0 = 32nds
                    double step = div == 0 ? 0.5 : div;
                    for (double st = 0; st < 16 - 0.01; st += step)
                    {
                        double prog = (rb * 16 + st) / 64.0;
                        if (rb == 3 && st >= 14) break;   // a breath before the downbeat
                        Snare(T(b, st), 0.25 + 0.75 * prog, (st % 2 == 0 ? -0.15 : 0.15));
                    }
                    if (rb == 0) Riser(tb, bar * 4 - s16 * 2, 1);
                    if (rb == 3) { Taiko(T(b, 12), 0.9, -0.3); Taiko(T(b, 13), 0.9, 0.3); }
                }

                // Bass.
                if (breakdown)
                {
                    Bass(tb, Hz(root, 1), bar * 0.95, 0.8, 140, 1.2);
                }
                else
                {
                    bool[] acc = { true, false, true, true, false, true, true, false, true, false, true, true, false, true, false, true };
                    if (!(build && b < 30))
                        for (int st = 0; st < 16; st++)
                        {
                            if (!acc[st]) continue;
                            if (build && b == 31 && st >= 14) break;
                            int note = root + (st == 6 || st == 14 ? 12 : 0) + (st == 15 && inPhrase % 2 == 1 ? 1 : 0);
                            double cut = build ? 180 + (b - 30) * 200 + st * 18 : sec == 2 ? 320 : 240;
                            Bass(T(b, st), Hz(note, 1), s16 * 0.82, st % 4 == 0 ? 1 : 0.8, cut, boss ? 3.2 : 2.4);
                        }
                    else Bass(tb, Hz(root, 1), bar * 0.95, 0.7, 160, 1.4);
                }

                // Strings: a pad from B on, staccato arpeggios in C, tremolo crescendo in the build.
                int[] chord = Chords[chordIx];
                if (inPhrase % 2 == 0 && (sec >= 1 || inPhrase >= 4))
                {
                    double pv = sec == 0 ? 0.45 : breakdown ? 1.1 : sec == 2 ? 0.8 : 0.7;
                    if (!build)
                        foreach (int c in chord) Strings(tb, Hz(c, 3), bar * 2 - 0.05, pv, breakdown ? 0.6 : 0.3, 0.5, breakdown ? 2200 : 1600, 0.45);
                }
                if (build)
                {
                    double tv = 0.3 + (b - 28) * 0.25;
                    for (int st = 0; st < 16; st += 1)
                    {
                        if (b == 31 && st >= 14) break;
                        foreach (int c in chord) Strings(T(b, st), Hz(c, 3), s16 * 0.7, tv, 0.004, 0.05, 2000 + (b - 28) * 900, 0.3);
                    }
                }
                if (sec == 2)
                {
                    int[] arp = { chord[0] + 12, chord[1] + 12, chord[2] + 12, chord[1] + 12, chord[0] + 24, chord[2] + 12, chord[1] + 12, chord[2] + 12 };
                    for (int e = 0; e < 8; e++) Strings(T(b, e * 2), Hz(arp[e], 3), s16 * 0.9, 0.75, 0.004, 0.06, 3200, 0.25);
                }

                // Kulintang: the melody in B and C (doubled up an octave in C), sparse in the breakdown,
                // repeated-note tremolo through the build.
                if (sec == 1 || sec == 2 || breakdown)
                {
                    int[] motif = chordIx < 2 ? MotifA : MotifB;
                    int half = inPhrase % 2;
                    for (int st = 0; st < 16; st++)
                    {
                        int n = motif[half * 16 + st];
                        if (n == -99) continue;
                        if (breakdown && st % 4 != 0) continue;
                        double v = (breakdown ? 0.6 : 0.95) * (st % 4 == 0 ? 1 : 0.8);
                        double t = T(b, st);
                        Kulintang(t, Hz(n, 4), v, -0.25);
                        if (sec == 2) Kulintang(t + 0.004, Hz(n + 12, 4), v * 0.5, 0.35);
                    }
                }
                if (build && b >= 29)
                    for (int st = 0; st < 16; st++)
                    {
                        if (b == 31 && st >= 14) break;
                        Kulintang(T(b, st), Hz(12, 4), 0.35 + (b - 29) * 0.25 + st * 0.012, st % 2 == 0 ? -0.3 : 0.3);
                    }
            }
        }

        // ---------------- Reverb (Freeverb) ----------------

        static void Reverb(float[] input, float[] output, int spread, double room, double damp)
        {
            int[] combT = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 }, apT = { 556, 441, 341, 225 };
            var combs = new float[8][]; var ci = new int[8]; var store = new double[8];
            var aps = new float[4][]; var ai = new int[4];
            for (int c = 0; c < 8; c++) combs[c] = new float[combT[c] + spread];
            for (int a = 0; a < 4; a++) aps[a] = new float[apT[a] + spread];
            int n = input.Length;
            // Two passes around the loop: the second pass starts with the tail of the first, so it is seamless.
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    double x = input[i] * 0.015, o = 0;
                    for (int c = 0; c < 8; c++)
                    {
                        var buf = combs[c]; double y = buf[ci[c]];
                        store[c] = y * (1 - damp) + store[c] * damp;
                        buf[ci[c]] = (float)(x + store[c] * room);
                        ci[c] = (ci[c] + 1) % buf.Length; o += y;
                    }
                    for (int a = 0; a < 4; a++)
                    {
                        var buf = aps[a]; double b = buf[ai[a]];
                        buf[ai[a]] = (float)(o + b * 0.5);
                        o = b - o; ai[a] = (ai[a] + 1) % buf.Length;
                    }
                    if (pass == 1) output[i] = (float)o;
                }
        }

        // ---------------- Render ----------------

        public void Render(string file)
        {
            N = (int)Math.Round(Bars * bar * SR);
            Tail = SR * 5;
            L = new float[N + Tail]; R = new float[N + Tail]; SL = new float[N + Tail]; SRt = new float[N + Tail];
            Compose();

            // Fold everything that rings past the loop point back onto the start.
            foreach (var buf in new[] { L, R, SL, SRt })
                for (int i = 0; i < Tail; i++) buf[i] += buf[N + i];
            var l = new float[N]; var r = new float[N]; var sl = new float[N]; var sr = new float[N];
            Array.Copy(L, l, N); Array.Copy(R, r, N); Array.Copy(SL, sl, N); Array.Copy(SRt, sr, N);

            var wl = new float[N]; var wr = new float[N];
            Reverb(sl, wl, 0, 0.86, 0.3);
            Reverb(sr, wr, 23, 0.86, 0.3);

            // Mix, high-pass the rumble (two passes for a seamless filter state), glue with a soft clip.
            var outL = new double[N]; var outR = new double[N];
            for (int i = 0; i < N; i++) { outL[i] = l[i] + wl[i] * 0.9; outR[i] = r[i] + wr[i] * 0.9; }
            HighPass(outL, 28); HighPass(outR, 28);
            double peak = 0, sum = 0;
            for (int i = 0; i < N; i++) { peak = Math.Max(peak, Math.Max(Math.Abs(outL[i]), Math.Abs(outR[i]))); }
            double gain = 1.35 / peak;
            for (int i = 0; i < N; i++)
            {
                outL[i] = Math.Tanh(outL[i] * gain) * 0.93; outR[i] = Math.Tanh(outR[i] * gain) * 0.93;
                sum += outL[i] * outL[i] + outR[i] * outR[i];
            }
            double rms = Math.Sqrt(sum / (2.0 * N));
            Console.WriteLine("{0}: {1:F1} s, {2} BPM, RMS {3:F1} dBFS", Path.GetFileName(file), N / (double)SR, bpm, 20 * Math.Log10(rms));
            // Loudness per 4 bars, to check the shape of the arc.
            int seg = N / 8; var sb = new System.Text.StringBuilder("  arc (dB per 4 bars):");
            for (int s = 0; s < 8; s++)
            {
                double e = 0; for (int i = s * seg; i < (s + 1) * seg; i++) e += outL[i] * outL[i];
                sb.AppendFormat(" {0:F1}", 10 * Math.Log10(e / seg));
            }
            Console.WriteLine(sb.ToString());
            WriteWav(file, outL, outR);
        }

        static void HighPass(double[] x, double fc)
        {
            double a = Math.Exp(-2 * Math.PI * fc / SR), prevIn = 0, prevOut = 0;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < x.Length; i++)
                {
                    double input = x[i];
                    double y = a * (prevOut + input - prevIn);
                    prevIn = input; prevOut = y;
                    if (pass == 1) x[i] = y;
                }
        }

        void WriteWav(string file, double[] l, double[] r)
        {
            int n = l.Length;
            using (var w = new BinaryWriter(File.Create(file)))
            {
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + n * 4);
                w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' }); w.Write(16); w.Write((short)1); w.Write((short)2);
                w.Write(SR); w.Write(SR * 4); w.Write((short)4); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(n * 4);
                for (int i = 0; i < n; i++)
                {
                    double d1 = (rnd.NextDouble() - rnd.NextDouble()) / 32768.0, d2 = (rnd.NextDouble() - rnd.NextDouble()) / 32768.0;
                    w.Write((short)Math.Max(-32768, Math.Min(32767, Math.Round((l[i] + d1) * 32767))));
                    w.Write((short)Math.Max(-32768, Math.Min(32767, Math.Round((r[i] + d2) * 32767))));
                }
            }
        }
    }
}
