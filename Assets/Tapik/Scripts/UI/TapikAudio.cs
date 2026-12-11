// Sound for Tapik, synthesised in code like the art: no audio files are required.
//
// - Sound effects: TapikAudio.Play("hit"), with optional pitch / volume. Each key is generated once and cached.
//   A clip named after the key in Assets/Resources/Audio (e.g. Audio/hit.wav) replaces the generated one.
// - Music tracks (Assets/Tapik/Resources/Music): a file named after a mood (menu, map, rest, combat, boss,
//   end) loops on it; bg-1, bg-2... form the calm-screen playlist. combat/boss come from Tools/Music/BattleTheme.cs.
// - Generated music: a score in the spirit of kulintang gong ensembles over a night-forest drone. Gongs pick
//   notes from a pentatonic scale; in a fight a dabakan drum pattern keeps time, faster for bosses. Set the
//   mood with TapikAudio.SetMood(...); notes are scheduled on the DSP clock so the rhythm stays tight.
// - Volumes (master, music, effects) are saved in PlayerPrefs.
//
// Domain reload is disabled: generated clips are destroyed when Play stops, so every cache is checked with == null.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tapik.UI
{
    public enum AudioMood { Silent, Menu, Map, Calm, Combat, Boss, End }

    public class TapikAudio : MonoBehaviour
    {
        static TapikAudio instance;
        const int SR = 44100;

        // ---------------- Volumes ----------------

        public static float Master { get { return PlayerPrefs.GetFloat("tapik.vol.master", 0.9f); } set { PlayerPrefs.SetFloat("tapik.vol.master", Mathf.Clamp01(value)); Apply(); } }
        public static float Music { get { return PlayerPrefs.GetFloat("tapik.vol.music", 0.6f); } set { PlayerPrefs.SetFloat("tapik.vol.music", Mathf.Clamp01(value)); Apply(); } }
        public static float Effects { get { return PlayerPrefs.GetFloat("tapik.vol.sfx", 0.8f); } set { PlayerPrefs.SetFloat("tapik.vol.sfx", Mathf.Clamp01(value)); Apply(); } }

        static void Apply() { if (instance != null) instance.ApplyVolumes(); }

        // ---------------- Setup ----------------

        public static void Ensure(GameObject host)
        {
            if (instance != null) return;
            instance = host.AddComponent<TapikAudio>();
        }

        readonly List<AudioSource> sfx = new List<AudioSource>();
        readonly List<AudioSource> notes = new List<AudioSource>();
        AudioSource drone, wind;
        int sfxNext, noteNext;

        void Awake()
        {
            missing.Clear();   // domain reload is off: forget "no track" results so newly added files are found
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            for (int i = 0; i < 14; i++) sfx.Add(NewSource());
            for (int i = 0; i < 24; i++) notes.Add(NewSource());
            drone = NewSource(); drone.loop = true;
            wind = NewSource(); wind.loop = true;
        }

        AudioSource NewSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = 0; s.dopplerLevel = 0;
            return s;
        }

        void OnDestroy() { if (instance == this) instance = null; }

        // ---------------- Effects ----------------

        static readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();

        /// <summary>Plays a sound effect. Repeats of the same key within 35 ms are dropped (no stacking clicks).</summary>
        public static void Play(string key, float pitch = 1f, float volume = 1f)
        {
            if (instance == null) return;
            float now = Time.unscaledTime, last;
            if (lastPlayed.TryGetValue(key, out last) && now - last < 0.035f && now >= last) return;
            lastPlayed[key] = now;
            var clip = Clip(key);
            if (clip == null) return;
            var s = instance.sfx[instance.sfxNext];
            instance.sfxNext = (instance.sfxNext + 1) % instance.sfx.Count;
            s.pitch = pitch * UnityEngine.Random.Range(0.97f, 1.03f);
            s.panStereo = 0;
            s.PlayOneShot(clip, volume * Master * Effects);
        }

        // ---------------- Music ----------------

        AudioMood mood = AudioMood.Silent;
        double nextBeat, nextGong, nextCricket;
        int beat;
        float droneTarget, windTarget;
        readonly System.Random rnd = new System.Random(7);

        public static void SetMood(AudioMood m)
        {
            if (instance == null || instance.mood == m) return;
            instance.EnterMood(m);
        }

        void EnterMood(AudioMood m)
        {
            mood = m;
            PickTrack(m);
            if (drone.clip == null) { drone.clip = Clip("~drone"); drone.volume = 0; drone.Play(); }
            if (wind.clip == null) { wind.clip = Clip("~wind"); wind.volume = 0; wind.Play(); }
            double now = AudioSettings.dspTime;
            nextBeat = now + 0.25; beat = 0;
            nextGong = now + (m == AudioMood.Combat || m == AudioMood.Boss ? 0.25 : 0.8);
            nextCricket = now + 1.5;
            switch (m)
            {
                case AudioMood.Menu: droneTarget = 0.55f; windTarget = 0.5f; break;
                case AudioMood.Map: droneTarget = 0.45f; windTarget = 0.45f; break;
                case AudioMood.Calm: droneTarget = 0.5f; windTarget = 0.3f; break;
                case AudioMood.Combat: droneTarget = 0.5f; windTarget = 0.2f; break;
                case AudioMood.Boss: droneTarget = 0.7f; windTarget = 0.15f; break;
                case AudioMood.End: droneTarget = 0.35f; windTarget = 0.4f; break;
                default: droneTarget = 0; windTarget = 0; break;
            }
            drone.pitch = m == AudioMood.Boss ? 0.94f : 1f;
            if (track != null) { droneTarget = 0; windTarget = 0; }
        }

        void ApplyVolumes() { /* sources pick up the new volumes on the next frame */ }

        // Kulintang-like pentatonic scale (ratios over the tonic) and the tonic for the gong clip (generated at 220 Hz).
        static readonly float[] Scale = { 1f, 9f / 8f, 5f / 4f, 3f / 2f, 5f / 3f, 2f, 9f / 4f };
        const float Tonic = 196f;
        int lastNote = 2;

        void Update()
        {
            float mv = Master * Music;
            float dt = Time.unscaledDeltaTime;
            if (drone != null) drone.volume = Mathf.MoveTowards(drone.volume, droneTarget * 0.32f * mv, dt * 0.25f);
            if (wind != null) wind.volume = Mathf.MoveTowards(wind.volume, windTarget * 0.22f * mv, dt * 0.25f);
            UpdateTracks(mv, dt);
            if (mood == AudioMood.Silent || mv <= 0.001f || track != null) return;

            double now = AudioSettings.dspTime, ahead = now + 0.12;
            bool fight = mood == AudioMood.Combat || mood == AudioMood.Boss;

            // Dabakan drum pattern in fights (8 steps): BOOM . tak BOOM . tak tak .
            if (fight)
            {
                double step = mood == AudioMood.Boss ? 0.2 : 0.24;
                while (nextBeat < ahead)
                {
                    int b = beat % 8;
                    if (b == 0 || b == 3) Note("~drum", 1f, 0.5f, nextBeat, 0);
                    else if (b == 2 || b == 5 || b == 6) Note("~tak", 1f + (b == 6 ? 0.06f : 0), 0.22f, nextBeat, b == 5 ? -0.25f : 0.25f);
                    if (mood == AudioMood.Boss && beat % 32 == 0) Note("~agung", 1f, 0.5f, nextBeat, 0);
                    beat++;
                    nextBeat += step;
                }
            }

            // Gong melody: a wandering line on the scale; quicker and on the beat in fights, sparse elsewhere.
            while (nextGong < ahead)
            {
                int move = rnd.Next(5) - 2; if (move == 0) move = rnd.Next(2) == 0 ? -1 : 1;
                lastNote = Mathf.Clamp(lastNote + move, 0, Scale.Length - 1);
                float pitch = Scale[lastNote] * Tonic / 220f;
                float vol = fight ? 0.22f : 0.3f;
                Note("~gong", pitch, vol, nextGong, (float)(rnd.NextDouble() * 0.8 - 0.4));
                // An occasional answering note an octave down, like a second player.
                if (rnd.NextDouble() < (fight ? 0.25 : 0.35)) Note("~gong", pitch * 0.5f, vol * 0.8f, nextGong + (fight ? 0.24 : 0.5), 0);
                double gap;
                if (fight) gap = (mood == AudioMood.Boss ? 0.2 : 0.24) * (rnd.NextDouble() < 0.5 ? 2 : 4);
                else if (mood == AudioMood.Calm) gap = 2.5 + rnd.NextDouble() * 3;
                else gap = 1.6 + rnd.NextDouble() * 3.2;
                nextGong += gap;
            }

            // Night insects outside of fights.
            if (!fight && nextCricket < ahead)
            {
                Note("~cricket", 0.9f + (float)rnd.NextDouble() * 0.25f, 0.12f, nextCricket, (float)(rnd.NextDouble() * 1.6 - 0.8));
                nextCricket += 0.8 + rnd.NextDouble() * 2.6;
            }
        }

        void Note(string key, float pitch, float volume, double at, float pan)
        {
            var clip = Clip(key);
            if (clip == null) return;
            var s = notes[noteNext];
            noteNext = (noteNext + 1) % notes.Count;
            s.Stop();
            s.clip = clip; s.pitch = pitch; s.panStereo = pan;
            s.volume = volume * Master * Music;
            s.PlayScheduled(at);
        }

        // ---------------- Music tracks ----------------
        // Tracks live in a Resources/Music folder (Assets/Tapik/Resources/Music).
        // - A track named after a mood (menu, map, rest, combat, boss, end) loops on that mood. rest falls back to map,
        //   boss to combat. .ogg or .wav loop cleanly; .mp3 adds a small gap at the loop point.
        // - Tracks named bg-1, bg-2, ... form the background playlist: on any calm mood without its own track they play
        //   in order, one after another, and carry on across screens instead of restarting. After a fight the
        //   playlist resumes with the next song.
        // - Changes of track crossfade. With no track at all, the generated score plays.

        AudioSource trackA, trackB, track;
        float trackVol;       // fights a little louder than the calm screens
        bool onPlaylist;      // the current track is a playlist song (advance when it ends) rather than a looped one
        int playlistIndex = -1;
        float trackStarted;

        static readonly Dictionary<string, AudioClip> music = new Dictionary<string, AudioClip>();
        static readonly HashSet<string> missing = new HashSet<string>();
        static List<AudioClip> playlist;

        static AudioClip MusicClip(string name)
        {
            AudioClip c;
            if (music.TryGetValue(name, out c) && c != null) return c;
            if (missing.Contains(name)) return null;
            c = Resources.Load<AudioClip>("Music/" + name);
            if (c == null) { missing.Add(name); return null; }
            music[name] = c;
            return c;
        }

        static List<AudioClip> Playlist()
        {
            if (playlist != null && playlist.TrueForAll(c => c != null)) return playlist;
            playlist = new List<AudioClip>();
            foreach (var c in Resources.LoadAll<AudioClip>("Music"))
                if (c.name.StartsWith("bg", StringComparison.OrdinalIgnoreCase)) playlist.Add(c);
            playlist.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return playlist;
        }

        /// <summary>The looped track for a mood, or null to use the playlist (calm moods) or the generated score.</summary>
        static AudioClip TrackFor(AudioMood m)
        {
            switch (m)
            {
                case AudioMood.Menu: return MusicClip("menu");
                case AudioMood.Map: return MusicClip("map");
                case AudioMood.Calm: { var c = MusicClip("rest"); return c != null ? c : MusicClip("map"); }
                case AudioMood.Combat: return MusicClip("combat");
                case AudioMood.Boss: { var c = MusicClip("boss"); return c != null ? c : MusicClip("combat"); }
                case AudioMood.End: return MusicClip("end");
                default: return null;
            }
        }

        static bool IsFight(AudioMood m) { return m == AudioMood.Combat || m == AudioMood.Boss; }

        void PickTrack(AudioMood m)
        {
            if (trackA == null) { trackA = NewSource(); trackA.priority = 0; trackB = NewSource(); trackB.priority = 0; }
            var clip = TrackFor(m);
            if (clip == null && m != AudioMood.Silent && !IsFight(m) && Playlist().Count > 0)
            {
                if (onPlaylist && track != null) return;   // already on the playlist: keep the song going
                playlistIndex = (playlistIndex + 1) % playlist.Count;
                StartTrack(playlist[playlistIndex], false, 0.75f);
                onPlaylist = true;
                return;
            }
            if (track != null && clip != null && track.clip == clip) return;   // same looped music: keep playing
            onPlaylist = false;
            if (clip == null) { track = null; return; }
            StartTrack(clip, true, IsFight(m) ? 0.9f : 0.8f);
        }

        void StartTrack(AudioClip clip, bool loop, float vol)
        {
            var next = track == trackA ? trackB : trackA;
            next.Stop();
            next.clip = clip; next.loop = loop; next.volume = 0; next.time = 0;
            next.Play();
            track = next;
            trackStarted = Time.unscaledTime;
            trackVol = vol;
        }

        void UpdateTracks(float mv, float dt)
        {
            if (trackA == null) return;
            // Playlist: shortly before a song ends, crossfade into the next one.
            if (onPlaylist && track != null && track.clip != null && playlist != null && playlist.Count > 0
                && Time.unscaledTime - trackStarted > 3f
                && (!track.isPlaying || track.clip.length - track.time < 1.5f))
            {
                playlistIndex = (playlistIndex + 1) % playlist.Count;
                if (playlist[playlistIndex] != null) StartTrack(playlist[playlistIndex], false, 0.75f);
            }
            foreach (var s in new[] { trackA, trackB })
            {
                float target = s == track ? trackVol * mv : 0;
                // Fade in over ~1.2 s, out over ~0.8 s; a stopped source frees its stream.
                s.volume = Mathf.MoveTowards(s.volume, target, dt * (target > s.volume ? 0.75f : 1.25f));
                if (s != track && s.isPlaying && s.volume <= 0.001f) s.Stop();
            }
        }

        // ---------------- Clip cache ----------------

        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        static AudioClip Clip(string key)
        {
            AudioClip c;
            if (cache.TryGetValue(key, out c) && c != null) return c;
            c = Resources.Load<AudioClip>("Audio/" + key.TrimStart('~'));
            if (c == null)
            {
                float[] data = Synth(key);
                if (data == null) return null;
                float peak = 0;
                for (int i = 0; i < data.Length; i++) { float a = Math.Abs(data[i]); if (a > peak) peak = a; if (float.IsNaN(data[i])) data[i] = 0; }
                if (peak > 0.9f) { float g = 0.9f / peak; for (int i = 0; i < data.Length; i++) data[i] *= g; }
                c = AudioClip.Create(key, data.Length, 1, SR, false);
                c.SetData(data, 0);
            }
            cache[key] = c;
            return c;
        }

        // ---------------- Synthesis ----------------

        const float TAU = Mathf.PI * 2;

        static float[] Buf(float seconds) { return new float[Mathf.Max(1, (int)(seconds * SR))]; }

        /// <summary>White noise run through a one-pole low-pass whose cutoff follows cutoff(t).</summary>
        static float Noise(System.Random r, ref float lp, float t, float cutoffHz)
        {
            float a = 1 - Mathf.Exp(-TAU * cutoffHz / SR);
            lp += a * ((float)(r.NextDouble() * 2 - 1) - lp);
            return lp;
        }

        static float Soft(float x) { return (float)Math.Tanh(x); }

        /// <summary>Struck metal: inharmonic partials with their own decays, a dull mallet thump at the start.</summary>
        static void Bell(float[] b, float start, float f, float[] ratios, float[] amps, float[] decays, float gain)
        {
            int s0 = (int)(start * SR);
            for (int i = s0; i < b.Length; i++)
            {
                float t = (i - s0) / (float)SR;
                float v = 0;
                for (int p = 0; p < ratios.Length; p++) v += amps[p] * Mathf.Sin(TAU * f * ratios[p] * t) * Mathf.Exp(-t * decays[p]);
                float atk = Mathf.Clamp01(t / 0.004f);
                b[i] += v * atk * gain;
            }
        }

        static float[] Synth(string key)
        {
            var r = new System.Random(key.GetHashCode());
            float lp = 0, lp2 = 0;
            float[] b;
            switch (key)
            {
                // ---------- UI ----------
                case "click":
                    b = Buf(0.07f);
                    for (int i = 0; i < b.Length; i++)
                    {
                        float t = i / (float)SR;
                        b[i] = (Mathf.Sin(TAU * 820 * t) * 0.5f + Mathf.Sin(TAU * 2150 * t) * 0.2f) * Mathf.Exp(-t * 85)
                             + Noise(r, ref lp, t, 4000) * Mathf.Exp(-t * 260) * 0.5f;
                        b[i] *= 0.5f;
                    }
                    return b;
                case "hover":
                    b = Buf(0.04f);
                    for (int i = 0; i < b.Length; i++) { float t = i / (float)SR; b[i] = Mathf.Sin(TAU * 1650 * t) * Mathf.Exp(-t * 140) * 0.09f; }
                    return b;
                case "page":   // airy page-turn whoosh between screens
                    b = Buf(0.42f);
                    for (int i = 0; i < b.Length; i++)
                    {
                        float t = i / (float)SR, k = t / 0.42f;
                        float env = Mathf.Sin(Mathf.PI * k); env *= env;
                        b[i] = Noise(r, ref lp, t, Mathf.Lerp(600, 2600, k)) * env * 0.35f;
                    }
                    return b;

                // ---------- Cards ----------
                case "card_draw":   // paper sliding
                    b = Buf(0.2f);
                    for (int i = 0; i < b.Length; i++)
                    {
                        float t = i / (float)SR, k = t / 0.2f;
                        float env = Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.6f));
                        float n = Noise(r, ref lp, t, Mathf.Lerp(3200, 1200, k));
                        lp2 += 0.2f * (n - lp2);
                        b[i] = (n - lp2) * env * 0.9f;
                    }
                    return b;
                case "card_flip":
                    b = Buf(0.06f);
                    for (int i = 0; i < b.Length; i++) { float t = i / (float)SR; float n = Noise(r, ref lp, t, 5000); lp2 += 0.3f * (n - lp2); b[i] = (n - lp2) * Mathf.Exp(-t * 90) * 1.1f; }
                    return b;
                case "card_play":   // a card set down on the table
                    b = Buf(0.24f);
                    for (int i = 0; i < b.Length; i++)
                    {
                        float t = i / (float)SR;
                        float thump = Mathf.Sin(TAU * (150 - 260 * t) * t) * Mathf.Exp(-t * 28) * 0.55f;
                        b[i] = thump + Noise(r, ref lp, t, 2500) * Mathf.Exp(-t * 40) * 0.45f;
                    }
                    return b;

                // ---------- Combat ----------
                case "swing":   // weapon whoosh
                    b = Buf(0.24f);
                    for (int i = 0; i < b.Length; i++)
                    {
                        float t = i / (float)SR, k = t / 0.24f;
                        float env = Mathf.Sin(Mathf.PI * k); env *= env;
                        b[i] = Noise(r, ref lp, t, Mathf.Lerp(400, 3600, k)) * env * 0.75f;
                    }
                    return b;
                case "hit":
                case "hit_heavy":
                    {
                        bool heavy = key == "hit_heavy";
                        float len = heavy ? 0.6f : 0.34f;
                        b = Buf(len);
                        float ph = 0;
                        for (int i = 0; i < b.Length; i++)
                        {
                            float t = i / (float)SR;
                            float f = heavy ? 40 + 70 * Mathf.Exp(-t * 18) : 52 + 90 * Mathf.Exp(-t * 26);
                            ph += TAU * f / SR;
                            float body = Mathf.Sin(ph) * Mathf.Exp(-t * (heavy ? 7 : 13));
                            float crack = Noise(r, ref lp, t, heavy ? 1800 : 2800) * Mathf.Exp(-t * (heavy ? 22 : 40));
                            b[i] = Soft((body * 1.3f + crack * 1.1f) * 1.4f) * 0.75f;
                        }
                        return b;
                    }
                case "block":   // a strike turned aside by a shield: wooden knock and a dull metal ring
                    b = Buf(0.55f);
                    Bell(b, 0, 410, new[] { 1f, 2.32f, 3.86f, 5.4f }, new[] { 0.5f, 0.32f, 0.2f, 0.12f }, new[] { 9f, 12f, 16f, 22f }, 0.5f);
                    for (int i = 0; i < b.Length; i++) { float t = i / (float)SR; b[i] += Noise(r, ref lp, t, 3000) * Mathf.Exp(-t * 60) * 0.5f + Mathf.Sin(TAU * 120 * t) * Mathf.Exp(-t * 30) * 0.4f; }
                    return b;
                case "heal":   // three soft chimes rising
                    b = Buf(1.3f);
                    float[] heal = { 784f, 988f, 1175f };
                    for (int n = 0; n < 3; n++) Bell(b, n * 0.09f, heal[n], new[] { 1f, 2.76f, 5.4f }, new[] { 0.5f, 0.12f, 0.04f }, new[] { 3.5f, 6f, 10f }, 0.32f);
                    return b;
                case "buff":   // rising shimmer
                    b = Buf(0.5f);
                    {
                        float ph = 0;
                        for (int i = 0; i < b.Length; i++)
                        {
                            float t = i / (float)SR, k = t / 0.5f;
                            ph += TAU * Mathf.Lerp(330, 660, k * k) / SR;
                            float env = Mathf.Sin(Mathf.PI * k);
                            b[i] = (Mathf.Sin(ph) * 0.5f + Mathf.Sin(ph * 2.01f) * 0.25f + Mathf.Sin(ph * 3.02f) * 0.1f) * env * 0.35f;
                        }
                    }
                    return b;
                case "debuff":   // a sour, sinking tone
                    b = Buf(0.6f);
                    {
                        float p1 = 0, p2 = 0;
                        for (int i = 0; i < b.Length; i++)
                        {
                            float t = i / (float)SR, k = t / 0.6f;
                            float f = Mathf.Lerp(300, 140, Mathf.Sqrt(k));
                            p1 += TAU * f / SR; p2 += TAU * f * 1.06f / SR;
                            float env = Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t * 4);
                            b[i] = (Mathf.Sin(p1) + Mathf.Sin(p2) * 0.7f + Noise(r, ref lp, t, 900) * 0.3f) * env * 0.3f;
                        }
                    }
                    return b;
                case "death":   // a spirit unravelling: low growl falling into breath
                    b = Buf(1.2f);
                    {
                        float ph = 0;
                        for (int i = 0; i < b.Length; i++)
                        {
                            float t = i / (float)SR, k = t / 1.2f;
                            ph += TAU * Mathf.Lerp(95, 38, k) / SR;
                            float trem = 0.7f + 0.3f * Mathf.Sin(TAU * 11 * t);
                            float env = Mathf.Clamp01(t / 0.03f) * (1 - k) * (1 - k);
                            b[i] = Soft((Mathf.Sin(ph) * trem * 0.9f + Noise(r, ref lp, t, Mathf.Lerp(2200, 300, k)) * 0.8f) * 1.3f) * env * 0.6f;
                        }
                    }
                    return b;
                case "summon":
                    b = Buf(0.9f);
                    {
                        float ph = 0;
                        for (int i = 0; i < b.Length; i++)
                        {
                            float t = i / (float)SR, k = t / 0.9f;
                            ph += TAU * Mathf.Lerp(60, 140, k) / SR;
                            float env = Mathf.Sin(Mathf.PI * k);
                            b[i] = (Mathf.Sin(ph) * 0.6f + Noise(r, ref lp, t, 700) * 0.5f) * env * 0.45f;
                        }
                    }
                    return b;

                // ---------- Rewards ----------
                case "coin":
                    b = Buf(0.5f);
                    Bell(b, 0, 2093, new[] { 1f, 2.4f, 3.9f }, new[] { 0.5f, 0.2f, 0.08f }, new[] { 14f, 20f, 28f }, 0.35f);
                    Bell(b, 0.07f, 2637, new[] { 1f, 2.4f, 3.9f }, new[] { 0.5f, 0.2f, 0.08f }, new[] { 10f, 18f, 26f }, 0.35f);
                    return b;
                case "relic":   // a low gong and a high answering bell
                    b = Buf(2.2f);
                    Bell(b, 0, 196, new[] { 1f, 2f, 2.76f, 4.07f }, new[] { 0.6f, 0.22f, 0.18f, 0.06f }, new[] { 1.8f, 3f, 4.5f, 7f }, 0.35f);
                    Bell(b, 0.12f, 1175, new[] { 1f, 2.76f }, new[] { 0.4f, 0.1f }, new[] { 3f, 6f }, 0.25f);
                    return b;

                // ---------- Stingers ----------
                case "battle":   // a fight begins: drum hit and a struck gong
                    b = Buf(2.4f);
                    Bell(b, 0.02f, 147, new[] { 1f, 2f, 2.76f, 4.07f }, new[] { 0.6f, 0.25f, 0.2f, 0.06f }, new[] { 1.4f, 2.6f, 4f, 7f }, 0.45f);
                    for (int i = 0; i < b.Length; i++) { float t = i / (float)SR; b[i] += Mathf.Sin(TAU * (48 + 60 * Mathf.Exp(-t * 20)) * t) * Mathf.Exp(-t * 8) * 0.6f; }
                    return b;
                case "victory":
                    b = Buf(3.6f);
                    {
                        float[] seq = { 1f, 5f / 4f, 3f / 2f, 2f };
                        for (int n = 0; n < seq.Length; n++) Bell(b, n * 0.22f, 220 * seq[n], new[] { 1f, 2f, 2.76f }, new[] { 0.55f, 0.2f, 0.12f }, new[] { 1.6f, 3f, 5f }, 0.3f);
                        Bell(b, 0.9f, 110, new[] { 1f, 1.006f, 2f }, new[] { 0.5f, 0.4f, 0.15f }, new[] { 0.9f, 0.9f, 2f }, 0.35f);
                    }
                    return b;
                case "defeat":
                    b = Buf(4f);
                    {
                        float[] seq = { 3f / 2f, 5f / 4f, 9f / 8f, 1f };
                        for (int n = 0; n < seq.Length; n++) Bell(b, n * 0.45f, 165 * seq[n], new[] { 1f, 2f, 2.76f }, new[] { 0.55f, 0.18f, 0.1f }, new[] { 1.3f, 2.6f, 4f }, 0.3f);
                        Bell(b, 1.9f, 55, new[] { 1f, 1.01f, 2f }, new[] { 0.6f, 0.5f, 0.1f }, new[] { 0.7f, 0.7f, 1.8f }, 0.45f);
                    }
                    return b;
                case "turn":   // your turn: one soft high gong
                    b = Buf(1.4f);
                    Bell(b, 0, 392, new[] { 1f, 2f, 2.76f }, new[] { 0.5f, 0.15f, 0.08f }, new[] { 2.4f, 4f, 6f }, 0.3f);
                    return b;
                case "enemy_turn":   // a low, ominous gong
                    b = Buf(1.8f);
                    Bell(b, 0, 98, new[] { 1f, 1.008f, 2f, 2.76f }, new[] { 0.5f, 0.4f, 0.15f, 0.1f }, new[] { 1.5f, 1.5f, 3f, 5f }, 0.45f);
                    return b;

                // ---------- Music voices (prefixed ~, played by the scheduler) ----------
                case "~gong":   // kulintang gong at 220 Hz: strong fundamental, inharmonic upper partials, mallet thump
                    b = Buf(2.6f);
                    Bell(b, 0, 220, new[] { 1f, 2f, 2.92f, 4.2f }, new[] { 0.6f, 0.2f, 0.1f, 0.04f }, new[] { 1.5f, 3.2f, 5f, 8f }, 0.5f);
                    for (int i = 0; i < b.Length; i++) { float t = i / (float)SR; b[i] += Mathf.Sin(TAU * 110 * t) * Mathf.Exp(-t * 40) * 0.2f; }
                    return b;
                case "~agung":   // the deep hanging gong, slowly beating
                    b = Buf(4.5f);
                    Bell(b, 0, 65, new[] { 1f, 1.012f, 2f, 2.9f }, new[] { 0.55f, 0.45f, 0.15f, 0.06f }, new[] { 0.7f, 0.7f, 1.6f, 3f }, 0.6f);
                    return b;
                case "~drum":   // dabakan: low skin with a short body
                    b = Buf(0.45f);
                    for (int i = 0; i < b.Length; i++)
                    {
                        float t = i / (float)SR;
                        b[i] = Soft((Mathf.Sin(TAU * (55 + 50 * Mathf.Exp(-t * 30)) * t) * Mathf.Exp(-t * 9) + Noise(r, ref lp, t, 900) * Mathf.Exp(-t * 50) * 0.5f) * 1.3f) * 0.8f;
                    }
                    return b;
                case "~tak":   // rim / stick tap
                    b = Buf(0.12f);
                    for (int i = 0; i < b.Length; i++) { float t = i / (float)SR; float n = Noise(r, ref lp, t, 6000); lp2 += 0.15f * (n - lp2); b[i] = ((n - lp2) * 1.2f + Mathf.Sin(TAU * 1250 * t) * 0.3f) * Mathf.Exp(-t * 55) * 0.6f; }
                    return b;
                case "~cricket":   // three quick chirps
                    b = Buf(0.36f);
                    for (int i = 0; i < b.Length; i++)
                    {
                        float t = i / (float)SR;
                        float gate = 0;
                        for (int c = 0; c < 3; c++) { float u = (t - c * 0.1f) / 0.05f; if (u > 0 && u < 1) gate = Mathf.Sin(Mathf.PI * u); }
                        b[i] = Mathf.Sin(TAU * 4400 * t) * (0.6f + 0.4f * Mathf.Sin(TAU * 60 * t)) * gate * 0.25f;
                    }
                    return b;
                case "~drone":   // 16 s seamless loop: every partial completes a whole number of cycles
                    {
                        const float L = 16f;
                        b = Buf(L);
                        float[] fr = { 55f, 55.25f, 82.5f, 110.125f, 164.875f };
                        float[] am = { 0.32f, 0.28f, 0.16f, 0.1f, 0.05f };
                        for (int i = 0; i < b.Length; i++)
                        {
                            float t = i / (float)SR;
                            float v = 0;
                            for (int p = 0; p < fr.Length; p++)
                            {
                                float mod = 0.75f + 0.25f * Mathf.Sin(TAU * (p + 1) / L * t + p);
                                v += am[p] * mod * Mathf.Sin(TAU * fr[p] * t);
                            }
                            b[i] = v * 0.8f;
                        }
                        return b;
                    }
                case "~wind":   // 12 s of filtered noise with a slow swell, cross-faded at the seam so it loops
                    {
                        const float L = 12f, X = 1.5f;
                        var raw = Buf(L + X);
                        for (int i = 0; i < raw.Length; i++)
                        {
                            float t = i / (float)SR;
                            float cut = 350 + 250 * Mathf.Sin(TAU * t / 6f);
                            float n = Noise(r, ref lp, t, cut);
                            lp2 += 0.002f * (n - lp2);
                            raw[i] = (n - lp2) * (0.6f + 0.4f * Mathf.Sin(TAU * t / 4f + 1));
                        }
                        b = Buf(L);
                        int xs = (int)(X * SR);
                        for (int i = 0; i < b.Length; i++)
                        {
                            float v = raw[i];
                            if (i < xs) { float k = i / (float)xs; v = raw[i] * k + raw[i + b.Length] * (1 - k); }
                            b[i] = v * 1.6f;
                        }
                        return b;
                    }
            }
            return null;
        }
    }
}
