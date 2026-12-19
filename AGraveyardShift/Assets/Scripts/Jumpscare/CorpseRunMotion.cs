using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// How the sanity-0 Spirit moves when she comes for you ("Broken twice" on "Steady face", picked 2026-12-19): her face
/// comes at you dead level on a straight line about 2.2 m up while her body thrashes and twists beneath it, her legs
/// kicked out mid-stride, and her arms held up, each broken hard at the elbow and again halfway down the forearm,
/// shivering 30 times a second and now and then twitching. The screamer on her kill holds the same arms either side of
/// her face. Everything is a function of time, so it plays the same at any frame rate. Poses through KillPoser and
/// KillBreaks (her extra joints), as her kills do.
/// </summary>
public static class CorpseRunMotion
{
    /// <summary>She is 10% taller than in the take she was picked from: her face line, hips, arms and stance.</summary>
    public const float Scale = 1.1f;
    /// <summary>Her stride: each foot stands for Duty of every Period (s), then swings, lifted Lift (m).</summary>
    public const float Period = 0.3f, Duty = 0.38f, Lift = 0.6f;
    /// <summary>Where each foot is in the stride (left, right).</summary>
    public static readonly float[] Phases = { 0f, 0.5f };
    /// <summary>Her twitches: the spine's and each arm's (seeds), all KickRate slots a second. A crack sounds on each.</summary>
    public static readonly int[] KickSeeds = { 300, 160, 197 };
    public const float KickRate = 6f;

    private const float HipHeight = 1.42f, FaceHeight = 2.0f, FaceRise = 0.15f, FaceRiseOver = 7f, Stance = 0.25f;
    private const float ArmLength = 1.45f, CatchArmLength = 0.95f;
    private static readonly Vector3 U = Vector3.up;

    // ------------------------------------------------------------------ noise

    /// <summary>A fixed random value in -1..1 for slot <paramref name="k"/>.</summary>
    public static float H(int k, int seed)
    {
        float a = Mathf.Sin(k * 12.9898f + seed * 78.233f) * 43758.5453f;
        return (a - Mathf.Floor(a)) * 2f - 1f;
    }

    /// <summary>Smooth noise in about -1..1 (Catmull-Rom through hz random values a second).</summary>
    public static float N(float t, int seed, float hz)
    {
        float x = t * hz;
        int k = Mathf.FloorToInt(x);
        float u = x - k;
        float a = H(k - 1, seed), b = H(k, seed), c = H(k + 1, seed), d = H(k + 2, seed);
        float v = 0.5f * (2f * b + (-a + c) * u + (2f * a - 5f * b + 4f * c - d) * u * u + (-a + 3f * b - 3f * c + d) * u * u * u);
        return Mathf.Clamp(v, -1.2f, 1.2f);
    }

    /// <summary>Smooth noise with an octave on top.</summary>
    public static float N2(float t, int seed, float hz) => 0.72f * N(t, seed, hz) + 0.38f * N(t, seed + 31, hz * 2.3f);

    public static Vector3 V(float t, int seed, float hz) => new Vector3(N2(t, seed, hz), N2(t, seed + 101, hz), N2(t, seed + 202, hz));

    /// <summary>A twitch: in some slots (rate a second) a jolt to ±1 that dies within a third of the slot; 0 between.</summary>
    public static float Kick(float t, int seed, float rate)
    {
        float x = t * rate;
        int k = Mathf.FloorToInt(x);
        float u = x - k;
        if (!Twitches(k, seed)) return 0f;
        return Mathf.Sign(H(k, seed + 7)) * Mathf.Max(0f, 1f - u * 3.2f);
    }

    /// <summary>Whether slot <paramref name="k"/> of <see cref="Kick"/> is a twitch.</summary>
    public static bool Twitches(int k, int seed) => Mathf.Abs(H(k, seed + 7)) >= 0.55f;

    // A new random value hz times a second: a shiver, not a wiggle.
    private static float J(float t, int seed, float hz) => H(Mathf.FloorToInt(t * hz), seed);
    private static Vector3 JV(float t, int seed, float hz) => HV(Mathf.FloorToInt(t * hz), seed);
    private static Vector3 HV(int k, int seed) => new Vector3(H(k, seed), H(k, seed + 1), H(k, seed + 2));

    /// <summary>Smoothstep from e0 to e1.</summary>
    public static float S(float e0, float e1, float x)
    {
        float t = Mathf.Clamp01((x - e0) / (e1 - e0));
        return t * t * (3f - 2f * t);
    }

    // ------------------------------------------------------------------ the ground

    private static readonly RaycastHit[] hits = new RaycastHit[32];

    /// <summary>
    /// The ground under <paramref name="p"/>: the highest surface below p.y + <paramref name="from"/>. Characters (anything
    /// animated), the player, <paramref name="ignore"/> (her own root) and invisible walls are not ground.
    /// </summary>
    public static float GroundY(Vector3 p, float from, Transform ignore, Transform player)
    {
        int n = Physics.RaycastNonAlloc(new Vector3(p.x, p.y + from, p.z), Vector3.down, hits, from + 12f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        for (int i = 0; i < n; i++)
        {
            Collider c = hits[i].collider;
            if (c == null) continue;
            if (ignore != null && c.transform.IsChildOf(ignore)) continue;
            if (player != null && c.transform.IsChildOf(player)) continue;
            if (c.GetComponentInParent<Animator>() != null) continue;
            string name = c.name.ToLowerInvariant();
            if (name.Contains("donotpass") || name.Contains("barrier") || name.Contains("invisible") || name.Contains("player")) continue;
            if (hits[i].point.y > best) best = hits[i].point.y;
        }
        return float.IsNegativeInfinity(best) ? p.y : best;
    }

    // ------------------------------------------------------------------ her stride

    /// <summary>
    /// Her feet on the ground as she runs: each foot stands for Duty of every Period, then swings to where her body will
    /// be halfway through its next stand, lifted Lift on the way. Where her body was comes from what she has done; where
    /// it will be, from how she is moving now.
    /// </summary>
    public class Stride
    {
        private readonly List<float> times = new List<float>();
        private readonly List<Vector3> bodies = new List<Vector3>(), dirs = new List<Vector3>();
        private Vector3 start, startDir, velocity;
        private readonly Transform ignore, player;

        public Stride(Transform ignore, Transform player)
        {
            this.ignore = ignore;
            this.player = player;
        }

        /// <summary>Before she sets off: both feet home either side of <paramref name="at"/>, her line along <paramref name="dir"/>.</summary>
        public void Restart(Vector3 at, Vector3 dir)
        {
            start = at;
            startDir = dir;
            velocity = Vector3.zero;
            times.Clear(); bodies.Clear(); dirs.Clear();
            times.Add(0f); bodies.Add(at); dirs.Add(dir);
        }

        /// <summary>Where her body is (on the ground) t s into her run, the way she faces, and how she is moving.</summary>
        public void Record(float t, Vector3 body, Vector3 dir, Vector3 moving)
        {
            velocity = moving;
            if (t <= times[times.Count - 1]) return;
            times.Add(t); bodies.Add(body); dirs.Add(dir);
            // a foot looks back at most one stride, so a second of the past is plenty
            while (times.Count > 2 && times[1] < t - 1f)
            {
                times.RemoveAt(0); bodies.RemoveAt(0); dirs.RemoveAt(0);
            }
        }

        private void BodyAt(float tm, out Vector3 p, out Vector3 dir)
        {
            int last = times.Count - 1;
            if (tm >= times[last])
            {
                p = bodies[last] + velocity * (tm - times[last]);
                p.y = bodies[last].y;
                dir = dirs[last];
                return;
            }
            if (tm <= times[0])
            {
                p = bodies[0];
                dir = dirs[0];
                return;
            }
            int i = last - 1;
            while (i > 0 && times[i] > tm) i--;
            float u = Mathf.InverseLerp(times[i], times[i + 1], tm);
            p = Vector3.Lerp(bodies[i], bodies[i + 1], u);
            dir = Vector3.Slerp(dirs[i], dirs[i + 1], u);
        }

        private static Vector3 Right(Vector3 dir) => new Vector3(dir.z, 0f, -dir.x);

        private Vector3 Plant(float sd, float c, float phase)
        {
            float tm = (c - phase + Duty * 0.5f) * Period;
            BodyAt(Mathf.Max(tm, 0f), out Vector3 p, out Vector3 dir);
            p += Right(dir) * sd;
            p.y = GroundY(p, 2f, ignore, player);
            return p;
        }

        /// <summary>Where a foot (sd m to her right of her line, its phase in the stride) is t s into her run; swing 0..1 while it is in the air.</summary>
        public Vector3 End(float sd, float phase, float t, out float swing)
        {
            swing = 0f;
            if (t <= 0f)
            {
                Vector3 h = start + Right(startDir) * sd;
                h.y = GroundY(h, 2f, ignore, player);
                return h;
            }
            float x = t / Period + phase;
            float c = Mathf.Floor(x), u = x - c;
            Vector3 a = Plant(sd, c, phase);
            if (u < Duty) return a;
            Vector3 b = Plant(sd, c + 1f, phase);
            float s = (u - Duty) / (1f - Duty);
            swing = s;
            Vector3 q = Vector3.Lerp(a, b, S(0f, 1f, s));
            q.y += Lift * Mathf.Sin(Mathf.PI * s);
            return q;
        }

        /// <summary>The run time a foot comes down for the n-th time (n from -2; only those after 0.05 s count).</summary>
        public static float LandTime(int n, float phase) => (n + 1 - phase) * Period;
    }

    // ------------------------------------------------------------------ her run

    /// <summary>
    /// Poses her running. Her body is at <paramref name="B"/> on the ground facing <paramref name="T"/>,
    /// <paramref name="d"/> m into her run and <paramref name="t"/> s into it (0 or less: about to set off);
    /// <paramref name="tn"/> is the clock her spasms run on; her face is locked on <paramref name="look"/>.
    /// </summary>
    public static void Run(KillPoser po, KillSequenceRig rig, Stride stride, Vector3 B, Vector3 T, float d, float t, float tn,
        Vector3 look, Vector3 headUp, Transform ignore)
    {
        Vector3 R = new Vector3(T.z, 0f, -T.x);
        po.BeginPose();
        rig.Place(B, T);
        po.Frame();
        po.Pose("krun", 0.3f);
        // her body thrashes and twists every way, and twitches many times a second; her face stays dead still, on a straight line at you
        float jerk = Kick(tn, 300, KickRate);
        po.Hips(22f * N2(tn, 4, 5f) + 7f * N(tn, 903, 17f), 30f * N2(tn, 5, 6f) + 9f * N(tn, 904, 15f), 0f);
        po.Spine(32f + 26f * N2(tn, 1, 6f) + 8f * N(tn, 900, 17f), 42f * N2(tn, 2, 5f) + 30f * jerk + 10f * N(tn, 901, 19f),
                 48f * N2(tn, 3, 6f) + 12f * N(tn, 902, 16f));
        HipsAt(rig, HipHeight * Scale, B, ignore);
        Vector3 fp = B + U * ((FaceHeight + FaceRise * Mathf.Clamp01(d / FaceRiseOver)) * Scale);
        for (int i = 0; i < 3; i++)
        {
            LockHead(rig, look, 24f, 0f, 0f, 0.5f, headUp);
            rig.PutFace(fp);
        }
        Legs(po, stride, t, tn, T, R, Stance * Scale);
        for (int s = 0; s < 2; s++) CorpseArm(po, rig, s == 0, s, s == 0 ? -R : R, T, tn, ArmLength * Scale, false);
    }

    /// <summary>
    /// The screamer's arms: the same broken shapes up either side of her face. She faces you, so her left is on your
    /// right (<paramref name="rt"/>); <paramref name="fw"/> is the way you face.
    /// </summary>
    public static void CatchArms(KillPoser po, KillSequenceRig rig, float tn, Vector3 fw, Vector3 rt)
    {
        for (int s = 0; s < 2; s++) CorpseArm(po, rig, s == 0, s, s == 0 ? rt : -rt, -fw, tn, CatchArmLength, true);
    }

    // legs: planted on her line and swung to the next plant; kicked out mid-swing; bent at the extra joints
    private static void Legs(KillPoser po, Stride stride, float t, float tn, Vector3 T, Vector3 R, float sideW)
    {
        for (int s = 0; s < 2; s++)
        {
            bool left = s == 0;
            Vector3 side = left ? -R : R;   // she faces along T: her left is -R
            Vector3 ft = stride.End((left ? -1f : 1f) * sideW, Phases[s], t, out float sw);
            Vector3 fl = V(tn, 40 + s * 9, 8f);
            ft += (side * (0.35f + 0.45f * fl.x) + U * (0.35f * Mathf.Abs(fl.y)) + T * (0.4f * fl.z)) * Mathf.Sin(Mathf.PI * sw);
            Vector3 bend = (T + 0.9f * V(tn, 50 + s * 9, 6f)).normalized;
            po.ZigTo(false, left, ft + U * 0.06f, bend, N(tn, 60 + s, 4f) > 0f ? "+-+-" : "++--", 12f + 22f * Mathf.Abs(N(tn, 70 + s, 5f)), 1f);
            po.Foot(left, (T * 0.6f - U + side * 0.3f * fl.x).normalized);
        }
    }

    /// <summary>
    /// One corpse arm: its shape held, the whole of it jumping a little 30 times a second (and each piece a little on its
    /// own), and now and then a twitch: the broken part flicks and is back within 0.05 s. Shapes are in her own terms
    /// (x out to her side, y up, z towards you): the upper arm in two pieces, then the forearm in two, a hard break at the
    /// elbow and again halfway down the forearm. <paramref name="catchShot"/>: the screamer, in your face.
    /// </summary>
    private static void CorpseArm(KillPoser po, KillSequenceRig rig, bool left, int s, Vector3 side, Vector3 Tf, float tn, float len, bool catchShot)
    {
        Vector3 a, b, c, d, hd;
        float curl;
        if (s == 0)
        {
            a = b = catchShot ? new Vector3(0.75f, 0.6f, 0.25f) : new Vector3(0.45f, 1f, 0.15f);
            c = catchShot ? new Vector3(-0.15f, 1f, 0.3f) : new Vector3(-0.9f, 0.2f, 0.3f);
            d = catchShot ? new Vector3(0.85f, -0.35f, 0.45f) : new Vector3(0.55f, -0.8f, 0.3f);
            hd = new Vector3(0.3f, -1f, 0.4f);
            curl = 60f;
        }
        else
        {
            a = b = catchShot ? new Vector3(0.6f, 0.8f, 0.2f) : new Vector3(0.3f, 1f, 0.1f);
            c = catchShot ? new Vector3(1f, -0.45f, 0.3f) : new Vector3(1f, -0.3f, 0.3f);
            d = catchShot ? new Vector3(-0.35f, -0.8f, 0.55f) : new Vector3(-0.6f, -0.7f, 0.4f);
            hd = new Vector3(-0.2f, -1f, 0.4f);
            curl = 65f;
        }
        a = World(a, side, Tf); b = World(b, side, Tf); c = World(c, side, Tf); d = World(d, side, Tf); hd = World(hd, side, Tf);
        Vector3 jc = 0.07f * JV(tn, 240 + s * 11, 30f);
        a = (a + jc + 0.035f * JV(tn, 250 + s * 11, 30f)).normalized;
        b = (b + jc + 0.035f * JV(tn, 260 + s * 11, 30f)).normalized;
        c = (c + jc + 0.04f * JV(tn, 270 + s * 11, 30f)).normalized;
        d = (d + jc + 0.04f * JV(tn, 280 + s * 11, 30f)).normalized;
        float rate = catchShot ? 7f : 6f, k = Kick(tn, 160 + s * 37, rate);
        if (k != 0f)
        {
            // the broken forearm flicks (both its pieces), the hand with it
            Vector3 fd = HV(Mathf.FloorToInt(tn * rate), 290 + s * 11);
            float amt = 0.7f * Mathf.Abs(k);
            c = (c + amt * fd).normalized;
            d = (d + amt * fd).normalized;
            hd = (hd + 0.8f * Mathf.Abs(k) * fd).normalized;
        }
        Pieces(po, rig, left, a, b, c, d, len);
        po.Hand(left, (hd + 0.2f * JV(tn, 300 + s * 11, 30f)).normalized, 1.8f, curl + 12f * J(tn, 310 + s, 30f));
    }

    private static Vector3 World(Vector3 v, Vector3 side, Vector3 Tf) => (side * v.x + U * v.y + Tf * v.z).normalized;

    /// <summary>Aims one arm piece by piece (upper arm; on from its extra joint; forearm; on from its extra joint), the whole arm <paramref name="len"/> long.</summary>
    private static void Pieces(KillPoser po, KillSequenceRig rig, bool left, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float len)
    {
        KillBreaks br = po.breaks;
        if (br == null) return;
        HumanBodyBones up = left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm;
        HumanBodyBones lo = left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm;
        KillBreaks.Joint ju = br.Get(up), jl = br.Get(lo);
        Transform u0 = rig.Bone(up), l0 = rig.Bone(lo), e = rig.Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        if (ju == null || jl == null || u0 == null || l0 == null || e == null) return;
        br.Lengthen(up, 1f, 1f);
        br.Lengthen(lo, 1f, 1f);
        float n = (ju.brk.position - u0.position).magnitude + (l0.position - ju.brk.position).magnitude
                + (jl.brk.position - l0.position).magnitude + (e.position - jl.brk.position).magnitude;
        float k = len / Mathf.Max(n, 0.01f);
        br.Lengthen(up, k, k);
        br.Lengthen(lo, k, k);
        rig.AimBone(up, ju.brk.position, a);
        br.BendTo(up, b);
        rig.AimBone(lo, jl.brk.position, c);
        br.BendTo(lo, d);
    }

    /// <summary>
    /// Sets her head's world turn outright: her face on <paramref name="target"/>, then rolled / turned / pitched (degrees),
    /// a share of it in the neck. Up is her skull's own (to the top of her head), not her idle pose's, which is cocked.
    /// </summary>
    public static void LockHead(KillSequenceRig rig, Vector3 target, float roll, float yaw, float pitch, float neckShare, Vector3 headUp)
    {
        Transform head = rig.Bone(HumanBodyBones.Head), neck = rig.Bone(HumanBodyBones.Neck);
        if (head == null) return;
        for (int pass = 0; pass < 2; pass++)
        {
            Vector3 view = (target - head.position).normalized;
            Vector3 across = Vector3.Cross(Vector3.up, view).normalized;
            Quaternion want = Quaternion.AngleAxis(roll, view) * Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, across) * Quaternion.LookRotation(view, Vector3.up);
            Vector3 upNow = rig.headTop != null ? rig.headTop.position - head.position : head.rotation * headUp;
            Quaternion cur = Quaternion.LookRotation(rig.FaceDirection, upNow);
            Quaternion corr = want * Quaternion.Inverse(cur);
            if (pass == 0 && neck != null && neckShare > 0f) neck.rotation = Quaternion.Slerp(Quaternion.identity, corr, neckShare) * neck.rotation;
            else { head.rotation = corr * head.rotation; break; }
        }
    }

    // her hips at a height above the ground under her
    private static void HipsAt(KillSequenceRig rig, float height, Vector3 at, Transform ignore)
    {
        Transform h = rig.Bone(HumanBodyBones.Hips);
        if (h == null) return;
        float gy = GroundY(at, 2f, ignore, rig.player);
        rig.killer.position += U * (gy + height - h.position.y);
    }
}
