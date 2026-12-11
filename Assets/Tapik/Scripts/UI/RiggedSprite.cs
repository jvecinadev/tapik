// A character's full-body sprite drawn as a deformable grid mesh, so one flat picture can move: each arm is a
// two-joint limb (shoulder, elbow) whose pixels are rotated with soft falloff, and the upper body breathes and sways.
// Rig points are placed by hand per character (CharacterRig); animations add pose angles on top of the idle.
using UnityEngine;
using UnityEngine.UI;

namespace Tapik.UI
{
    /// <summary>Where a character's arms and hips are in its battle sprite. Coordinates are measured on a
    /// 1659x2212 frame (y down, as in an image editor) and converted to y-up; they scale to any sprite size.</summary>
    public class CharacterRig
    {
        public class Arm { public Vector2 S, E, H; public float R0, R1; }   // shoulder, elbow, hand; radius at shoulder / hand

        public const float RefW = 1659f, RefH = 2212f;
        public float HipY, TopY;     // y-up: the body below HipY stays planted, breathing grows toward TopY
        public Arm Back, Front;      // Back = far arm (viewer's left), Front = arm toward the enemy (viewer's right)

        static Vector2 P(float x, float y) { return new Vector2(x, RefH - y); }
        static Arm A(float sx, float sy, float ex, float ey, float hx, float hy, float r0, float r1)
        {
            return new Arm { S = P(sx, sy), E = P(ex, ey), H = P(hx, hy), R0 = r0, R1 = r1 };
        }
        static CharacterRig R(float hip, float top, Arm back, Arm front)
        {
            return new CharacterRig { HipY = RefH - hip, TopY = RefH - top, Back = back, Front = front };
        }

        public static CharacterRig Get(string id)
        {
            switch (id)
            {
                case "kapre":        return R(1000, 150, A(470, 740, 410, 930, 410, 1170, 80, 115), A(1080, 720, 1170, 920, 1300, 1170, 80, 100));
                case "tikbalang":    return R(950, 150, A(470, 420, 400, 700, 350, 1120, 80, 95), A(1110, 480, 1200, 750, 1370, 1170, 68, 100));
                case "magindara":    return R(950, 100, A(570, 640, 470, 820, 360, 1040, 70, 85), A(1010, 660, 1080, 870, 1300, 960, 70, 150));
                case "mambabarang":  return R(900, 200, A(590, 710, 500, 900, 430, 1160, 72, 92), A(1050, 640, 1150, 860, 1330, 700, 70, 130));
                case "nuno":         return R(1250, 280, A(520, 980, 430, 1090, 340, 820, 78, 125), A(1090, 1000, 1240, 1130, 1400, 1170, 70, 90));
                case "sigbin":       return R(1150, 200, A(530, 920, 410, 1200, 330, 1500, 85, 115), A(1090, 960, 1230, 1180, 1400, 1480, 68, 110));
            }
            return R(RefH * 0.45f, RefH * 0.08f, null, null);   // unknown art: idle breathing only
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public class RiggedSprite : MaskableGraphic
    {
        public Sprite sprite;
        public CharacterRig Rig;
        /// <summary>Action pose in degrees (counter-clockwise on screen), added to the idle. U = shoulder, F = elbow.
        /// For a right-facing character, positive FrontU raises the front arm toward the enemy.</summary>
        public float FrontU, FrontF, BackU, BackF;
        public float Idle = 1f;          // idle motion strength
        public float Phase;
        public float FrozenTime = -1;    // >= 0: hold the idle at this moment (afterimages)

        const int Cols = 40, Rows = 52;

        public override Texture mainTexture { get { return sprite != null ? sprite.texture : s_WhiteTexture; } }

        void Update() { SetVerticesDirty(); }

        public float Now { get { return FrozenTime >= 0 ? FrozenTime : Time.unscaledTime; } }

        /// <summary>A frozen copy of this figure in its current pose (for dash afterimages).</summary>
        public void CopyPoseTo(RiggedSprite o)
        {
            o.sprite = sprite; o.Rig = Rig; o.Idle = Idle; o.Phase = Phase; o.FrozenTime = Now;
            o.FrontU = FrontU; o.FrontF = FrontF; o.BackU = BackU; o.BackF = BackF;
        }

        static readonly float[] wBack = new float[(Cols + 1) * (Rows + 1)];
        static readonly float[] wFront = new float[(Cols + 1) * (Rows + 1)];

        /// <summary>The current arm angles (action pose + idle) and the breathing / sway phase.</summary>
        void Angles(out float bu, out float bf, out float fu, out float ff, out float breath, out float sway)
        {
            float t = Now + Phase;
            breath = Mathf.Sin(t * 1.9f) * Idle;
            sway = Mathf.Sin(t * 0.95f + 0.6f) * Idle;
            bu = BackU + Mathf.Sin(t * 1.9f + 0.5f) * 2.5f * Idle; bf = BackF + Mathf.Sin(t * 1.9f + 1.3f) * 4f * Idle;
            fu = FrontU + Mathf.Sin(t * 1.9f + 2.1f) * 2.5f * Idle; ff = FrontF + Mathf.Sin(t * 1.9f + 2.9f) * 4f * Idle;
        }

        /// <summary>Where rig point o (reference frame, y up) is drawn now.</summary>
        static Vector2 Deform(Vector2 o, CharacterRig rig, float bu, float bf, float fu, float ff, float breath, float sway, out float wb, out float wf)
        {
            Vector2 p = o;
            float w;
            wb = wf = 0;
            if (rig.Back != null) { p += Bend(o, rig.Back, bu, bf, out w) - o; wb = w; }
            if (rig.Front != null) { p += Bend(o, rig.Front, fu, ff, out w) - o; wf = w; }
            // Breathing and sway: nothing below the hips moves, the chest and head move most.
            float k = Mathf.Clamp01((o.y - rig.HipY) / (rig.TopY - rig.HipY));
            k = k * k * (3 - 2 * k);
            p.y += k * breath * CharacterRig.RefH * 0.007f;
            p.x += k * k * sway * CharacterRig.RefW * 0.012f;
            p.x += (p.x - CharacterRig.RefW * 0.5f) * k * breath * 0.008f;
            return p;
        }

        /// <summary>World position of a hand as currently posed (front = the arm toward the enemy).
        /// Without a rig, the middle of the figure.</summary>
        public Vector3 HandWorld(bool front)
        {
            var rt = rectTransform;
            Rect r = rt.rect;
            var arm = Rig == null ? null : front ? Rig.Front : Rig.Back;
            if (arm == null) return rt.TransformPoint(r.center);
            float bu, bf, fu, ff, breath, sway, wb, wf;
            Angles(out bu, out bf, out fu, out ff, out breath, out sway);
            Vector2 p = Deform(arm.H, Rig, bu, bf, fu, ff, breath, sway, out wb, out wf);
            return rt.TransformPoint(new Vector3(r.xMin + p.x * r.width / CharacterRig.RefW, r.yMin + p.y * r.height / CharacterRig.RefH));
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (sprite == null) return;
            var rig = Rig ?? CharacterRig.Get(null);
            Rect r = rectTransform.rect;
            Vector4 uv = UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
            float bu, bf, fu, ff, breath, sway;
            Angles(out bu, out bf, out fu, out ff, out breath, out sway);
            float sx = r.width / CharacterRig.RefW, sy = r.height / CharacterRig.RefH;
            Color32 c32 = color;

            int n = 0;
            for (int j = 0; j <= Rows; j++)
                for (int i = 0; i <= Cols; i++, n++)
                {
                    float u = (float)i / Cols, v = (float)j / Rows;
                    var o = new Vector2(u * CharacterRig.RefW, v * CharacterRig.RefH);
                    Vector2 p = Deform(o, rig, bu, bf, fu, ff, breath, sway, out wBack[n], out wFront[n]);
                    vh.AddVert(new Vector3(r.xMin + p.x * sx, r.yMin + p.y * sy), c32,
                        new Vector2(Mathf.Lerp(uv.x, uv.z, u), Mathf.Lerp(uv.y, uv.w, v)));
                }

            // Draw order = layering: the far arm behind the body, the front arm over it.
            for (int pass = 0; pass < 3; pass++)
                for (int j = 0; j < Rows; j++)
                    for (int i = 0; i < Cols; i++)
                    {
                        int a = j * (Cols + 1) + i, b = a + 1, c = a + Cols + 1, d = c + 1;
                        float wb = (wBack[a] + wBack[b] + wBack[c] + wBack[d]) * 0.25f;
                        float wf = (wFront[a] + wFront[b] + wFront[c] + wFront[d]) * 0.25f;
                        int layer = wf > 0.5f ? 2 : wb > 0.5f ? 0 : 1;
                        if (layer != pass) continue;
                        vh.AddTriangle(a, c, d);
                        vh.AddTriangle(a, d, b);
                    }
        }

        /// <summary>Where point p goes when the arm turns by <paramref name="upper"/> at the shoulder and
        /// <paramref name="fore"/> at the elbow; w is how much p belongs to the arm.</summary>
        static Vector2 Bend(Vector2 p, CharacterRig.Arm a, float upper, float fore, out float w)
        {
            float lenA = (a.E - a.S).magnitude, lenB = (a.H - a.E).magnitude;
            float ta = Proj(p, a.S, a.E), tb = Proj(p, a.E, a.H);
            float da = (p - (a.S + (a.E - a.S) * Mathf.Clamp01(ta))).magnitude;
            float db = (p - (a.E + (a.H - a.E) * Mathf.Clamp01(tb))).magnitude;
            float along = da <= db ? Mathf.Clamp01(ta) * lenA : lenA + Mathf.Clamp01(tb) * lenB;
            float rad = Mathf.Lerp(a.R0, a.R1, along / Mathf.Max(1, lenA + lenB));
            float inside = 1 - Smooth(rad * 0.9f, rad * 1.4f, Mathf.Min(da, db));
            float wU = inside * Smooth(-0.1f, 0.35f, ta);
            float wF = inside * Smooth(-0.25f, 0.2f, tb);
            w = wU;
            if (wU <= 0 && wF <= 0) return p;
            Vector2 q = Rot(p, a.E, fore * wF);
            return Rot(q, a.S, upper * wU);
        }

        static float Proj(Vector2 p, Vector2 a, Vector2 b) { var ab = b - a; return Vector2.Dot(p - a, ab) / Mathf.Max(1e-3f, ab.sqrMagnitude); }
        static float Smooth(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t); }
        static Vector2 Rot(Vector2 p, Vector2 c, float deg)
        {
            if (deg == 0) return p;
            float r = deg * Mathf.Deg2Rad, cs = Mathf.Cos(r), sn = Mathf.Sin(r);
            var d = p - c;
            return c + new Vector2(d.x * cs - d.y * sn, d.x * sn + d.y * cs);
        }
    }
}
