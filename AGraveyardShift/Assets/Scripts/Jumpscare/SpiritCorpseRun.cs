using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The sanity-0 Spirit's wait and run (picked 2026-12-19). She waits on your side of the front gate, behind its open
/// leaf, her face between its bars and a hand round a bar either side, faintly lit. When you come within the event's
/// activation distance and look at her (or come right up to her), her head snaps over; 0.16 s later she lets go, whips
/// along behind the bars and round the end of the leaf in 0.3 s, already in her run, and comes at you as a broken
/// corpse (CorpseRunMotion). KillerNPC still moves her by the navmesh and starts her kill as for any killer: this only
/// poses her model where her body is and plays her sounds. KillerNPC adds it and calls Begin, ShouldGo, Go and Release.
/// </summary>
[DefaultExecutionOrder(1000)]   // after KillerNPC and NPCAntiPush have moved her body this frame
public class SpiritCorpseRun : MonoBehaviour
{
    // from the moment she sees you (s): her head snaps over; she lets go; she is round the leaf's end, running
    private const float SnapTime = 0.1f, HoldTime = 0.16f, ThroughTime = 0.3f;
    // her glow while she waits, and how much of it goes once she runs (her shape still reads at night)
    private const float WaitGlow = 0.42f, RunDim = 0.45f;
    private static readonly Vector3 U = Vector3.up;

    private enum Phase { Waiting, Exiting, Running, Released }

    private SpiritCorpseRunSettings set;
    private SpiritCorpseRunSettings.Spot spot;
    private Transform player;
    private Camera cam;
    private float catchDistance = 1.8f;
    private Transform model;
    private Vector3 modelPosition, modelScale;
    private Quaternion modelRotation;
    private KillSequenceRig rig;
    private KillBreaks breaks;
    private KillPoser poser;
    private Vector3 headUp = Vector3.up;
    private readonly List<Collider> solid = new List<Collider>();
    private NavMeshAgent agent;
    private int avoidance = 50;
    private Phase phase = Phase.Waiting;
    private float goAt, goDistance = 8f;
    private Vector3 heldModel, runFrom, runDir;
    // the blend from holding the bars into her run: every bone of her, held and running
    private Transform[] bones;
    private Vector3[] heldPos, runPos, heldScale, runScale;
    private Quaternion[] heldRot, runRot;
    private Vector3 heldAt, runAt;
    private Quaternion heldTurn, runTurn;
    // her run
    private CorpseRunMotion.Stride stride;
    private Vector3 lastBody, moving, offset, facing;
    private float travelled;
    // her sounds
    private AudioSource shots, loop, whine;
    private bool creaked, looping;
    private float distance0 = 8f, lastCrack = -9f;
    private int crackCount;
    private readonly int[] kickSlot = new int[3];
    private readonly int[] landNext = new int[2];

    /// <summary>Still behind the leaf, waiting for you.</summary>
    public bool Waiting => phase == Phase.Waiting;

    private Vector3 PlayerAt => player != null ? player.position : cam.transform.position;
    private Vector3 Look => cam.transform.position;
    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    /// <summary>
    /// Puts her behind the leaf. False (and nothing changed) if the leaf, her clips or a humanoid model of her own are
    /// missing: she then comes as a plain killer. <paramref name="catchAt"/>: how near she gets before her kill.
    /// </summary>
    public bool Begin(SpiritCorpseRunSettings settings, Transform playerTransform, Camera playerCamera, float catchAt)
    {
        set = settings;
        player = playerTransform;
        cam = playerCamera;
        catchDistance = catchAt;
        if (set == null || cam == null || set.idle == null || set.run == null)
        {
            Debug.LogWarning("SpiritCorpseRun: her settings, clips or the camera are missing; she comes as a plain killer.");
            return false;
        }
        if (!set.FindSpot(out spot, transform))
        {
            Debug.LogWarning("SpiritCorpseRun: there is no '" + set.leafName + "' to wait behind; she comes as a plain killer.");
            return false;
        }
        Animator animator = GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman || animator.transform == transform)
        {
            Debug.LogWarning("SpiritCorpseRun: her model has no humanoid Animator of its own; she comes as a plain killer.");
            return false;
        }
        model = animator.transform;
        modelPosition = model.localPosition;
        modelRotation = model.localRotation;
        modelScale = model.localScale;

        rig = KillSequenceRig.ForChase(model, transform, cam, player);
        rig.UseClips(0.42f, 0.05f, ("idle", set.idle), ("krun", set.run));
        breaks = KillBreaks.Build(rig, 0.5f, true, KillBreaks.AllLimbs);
        poser = new KillPoser(rig, breaks, null);
        runFrom = spot.round;
        runDir = Toward(runFrom, spot.toYou);
        // her soles and her skull's up, learnt from her standing
        poser.BeginPose();
        rig.Place(runFrom, runDir);
        poser.Frame();
        poser.Pose("idle", 0.6f);
        poser.LearnSoles();
        Transform head = rig.Bone(HumanBodyBones.Head);
        if (head != null) headUp = Quaternion.Inverse(head.rotation) * U;

        var list = new List<Transform>(model.GetComponentsInChildren<Transform>(true));
        list.Remove(model);
        bones = list.ToArray();
        heldPos = new Vector3[bones.Length]; runPos = new Vector3[bones.Length];
        heldScale = new Vector3[bones.Length]; runScale = new Vector3[bones.Length];
        heldRot = new Quaternion[bones.Length]; runRot = new Quaternion[bones.Length];

        // Her body waits on the navmesh where she will come round the leaf, in the gateway; she is behind the bars, so
        // nothing of her may stand in the way there until she runs.
        foreach (Collider c in GetComponents<Collider>())
        {
            if (c.enabled)
            {
                solid.Add(c);
                c.enabled = false;
            }
        }
        // and nobody walking through the gate steps round her (the least important agent is the one others ignore)
        agent = GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            avoidance = agent.avoidancePriority;
            agent.avoidancePriority = 99;
        }

        stride = new CorpseRunMotion.Stride(transform, player);
        stride.Restart(runFrom, runDir);
        MakeSounds();
        AtTheBars(0f);
        poser.Glow(WaitGlow);
        Debug.Log("SpiritCorpseRun: waiting behind '" + set.leafName + "' at " + spot.wait + ", her body at " + transform.position
                  + " (" + (breaks != null ? breaks.summary : "no extra joints") + ")");
        return true;
    }

    /// <summary>
    /// Whether she goes now: you are within <paramref name="distance"/> of her (across the ground) and looking within
    /// <paramref name="lookAngle"/> degrees of her face, or within the settings' goAnyway wherever you look.
    /// </summary>
    public bool ShouldGo(float distance, float lookAngle)
    {
        if (phase != Phase.Waiting || rig == null) return false;
        goDistance = Mathf.Max(1f, distance);
        float d = Flat(PlayerAt - spot.wait).magnitude;
        if (d <= set.goAnyway) return true;
        if (d > distance) return false;
        return Vector3.Angle(cam.transform.forward, rig.Face - cam.transform.position) <= lookAngle;
    }

    /// <summary>She has seen you. Returns how long she takes to come round the leaf; then KillerNPC sets her running.</summary>
    public float Go()
    {
        if (phase != Phase.Waiting || rig == null) return 0f;
        phase = Phase.Exiting;
        goAt = Time.time;
        runDir = Toward(runFrom, runDir);
        AtTheBars(1f);
        heldModel = rig.killer.position;    // where she is as she lets go
        distance0 = Mathf.Max(catchDistance + 0.5f, Flat(PlayerAt - runFrom).magnitude);
        for (int i = 0; i < kickSlot.Length; i++) kickSlot[i] = Mathf.FloorToInt(-ThroughTime * CorpseRunMotion.KickRate);
        for (int j = 0; j < landNext.Length; j++) landNext[j] = -2;
        Place(shots, spot.wait + U * 1.6f);
        if (set.letGo != null) shots.PlayOneShot(set.letGo, set.volume);
        Debug.Log("SpiritCorpseRun: she has seen you (" + Flat(PlayerAt - spot.wait).magnitude.ToString("F1") + " m)");
        return HoldTime + ThroughTime;
    }

    /// <summary>Her kill takes her over: her model, mesh and bones as they were, her sounds stopped. Called once, before the kill's rig is made.</summary>
    public void Release()
    {
        if (phase == Phase.Released) return;
        phase = Phase.Released;
        if (loop != null) loop.Stop();
        if (whine != null) whine.Stop();
        if (poser != null)
        {
            poser.BeginPose();     // fingers, head and her height as built: the kill learns them from her as she is
            poser.Restore();
        }
        if (breaks != null) breaks.Dispose();
        if (rig != null) rig.Dispose();
        poser = null;
        breaks = null;
        rig = null;
        if (model != null)
        {
            model.localPosition = modelPosition;
            model.localRotation = modelRotation;
            model.localScale = modelScale;
        }
        foreach (Collider c in solid) if (c != null) c.enabled = true;
        if (agent != null) agent.avoidancePriority = avoidance;
    }

    private void OnDestroy()
    {
        if (phase == Phase.Released) return;
        try { Release(); }
        catch (System.Exception) { }    // the scene is going, and her bones with it
    }

    private void LateUpdate()
    {
        if (phase == Phase.Released || rig == null) return;
        float t = Time.time - goAt;
        switch (phase)
        {
            case Phase.Waiting:
                AtTheBars(0f);
                break;
            case Phase.Exiting:
                if (t < HoldTime) AtTheBars(CorpseRunMotion.S(0f, SnapTime, t));
                else if (t < HoldTime + ThroughTime) RoundTheLeaf((t - HoldTime) / ThroughTime);
                else
                {
                    StartRunning();
                    Running(t - HoldTime - ThroughTime);
                }
                break;
            default:
                Running(t - HoldTime - ThroughTime);
                break;
        }
        float run0 = HoldTime + ThroughTime;
        poser.Glow(WaitGlow * (phase == Phase.Waiting ? 1f : 1f - RunDim * CorpseRunMotion.S(run0 - 0.15f, run0 + 0.25f, t)));
        Sounds(t);
    }

    // ------------------------------------------------------------------ her shapes

    // behind the open leaf, her face between its bars and a hand round the bar either side, her head on you;
    // react: her head snapping over as she sees you (0..1)
    private void AtTheBars(float react)
    {
        Vector3 along = spot.along, toYou = spot.toYou;
        poser.BeginPose();
        rig.Place(spot.wait, toYou);
        poser.Frame();
        poser.Pose("idle", 0.6f);
        poser.Spine(8f + 4f * react, 0f, 0f);
        float near = CorpseRunMotion.S(goDistance * 2f, goDistance, Flat(PlayerAt - spot.wait).magnitude);   // her head goes over as you come
        float roll = Mathf.Lerp(Mathf.Lerp(-8f, -22f, near), 24f, react);
        poser.Head(roll, 0f, -4f, 1f, 0.6f);
        poser.Stand();
        Vector3 off = spot.Along(set.gapAlong) - toYou * 0.03f - rig.Face;
        off.y = 0f;
        rig.killer.position += off;
        Vector3 barRight = spot.Along(set.gapAlong + 0.40f) - toYou * 0.075f + U * 2.72f;
        Vector3 barLeft = spot.Along(set.gapAlong - 0.40f) - toYou * 0.075f + U * 2.72f;
        poser.ZigTo(true, false, barRight, (0.8f * along - 0.6f * U - 0.6f * toYou).normalized, "++--", 0f, 1f);
        poser.ZigTo(true, true, barLeft, (-0.8f * along - 0.6f * U - 0.6f * toYou).normalized, "++--", 0f, 1f);
        poser.Hand(false, (-0.15f * along + 0.2f * U + toYou).normalized, 1.4f + 0.4f * react, 45f + 30f * react);
        poser.Hand(true, (0.15f * along + 0.2f * U + toYou).normalized, 1.4f + 0.4f * react, 45f + 30f * react);
    }

    // she lets go and whips along behind the bars and round the end of the leaf, already in her run (its first shape,
    // carried along); u 0..1
    private void RoundTheLeaf(float u)
    {
        float uGo = CorpseRunMotion.S(0f, 0.45f, u), uAlong = CorpseRunMotion.S(0f, 0.65f, u), uOut = CorpseRunMotion.S(0.4f, 1f, u);
        runDir = Toward(runFrom, runDir);
        stride.Restart(runFrom, runDir);
        Vector3 behindEnd = spot.Along(3.0f) - spot.toYou * 0.36f;
        Vector3 pos = Vector3.Lerp(Vector3.Lerp(heldModel, behindEnd, uAlong), runFrom, uOut);
        pos.y = CorpseRunMotion.GroundY(pos + U * 0.6f, 0.6f, transform, player);
        Vector3 face = Vector3.Slerp(spot.toYou, runDir, uOut);
        AtTheBars(1f);
        Snap(true);
        CorpseRunMotion.Run(poser, rig, stride, runFrom, runDir, 0f, 0f, -ThroughTime * (1f - u), Look, headUp, transform);
        rig.killer.RotateAround(runFrom, U, Vector3.SignedAngle(runDir, face, U));
        rig.killer.position += pos - runFrom;
        Snap(false);
        Blend(uGo);
        poser.mirror = false;
        poser.Frame();
    }

    private void StartRunning()
    {
        phase = Phase.Running;
        foreach (Collider c in solid) if (c != null) c.enabled = true;
        if (agent != null) agent.avoidancePriority = avoidance;
        offset = Flat(runFrom - transform.position);    // what is left of the step from where she came round to where her body stood
        lastBody = runFrom;
        moving = runDir * 6f;
        facing = runDir;
        travelled = 0f;
        stride.Restart(runFrom, runDir);
    }

    // her run, tr s after she came round the leaf: her model over her body (which the navmesh moves), her face on you
    private void Running(float tr)
    {
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        offset *= Mathf.Exp(-dt / 0.05f);
        Vector3 B = transform.position + offset;
        B.y = CorpseRunMotion.GroundY(B + U, 1f, transform, player);
        Vector3 step = Flat(B - lastBody);
        travelled += step.magnitude;
        moving = Vector3.Lerp(moving, step / dt, 1f - Mathf.Exp(-dt / 0.05f));
        lastBody = B;
        Vector3 to = Flat(Look - B);
        if (to.sqrMagnitude > 0.01f) facing = to.normalized;
        stride.Record(tr, B, facing, moving);
        CorpseRunMotion.Run(poser, rig, stride, B, facing, travelled, tr, tr, Look, headUp, transform);
    }

    private Vector3 Toward(Vector3 from, Vector3 otherwise)
    {
        Vector3 d = Flat(PlayerAt - from);
        return d.sqrMagnitude > 0.01f ? d.normalized : otherwise;
    }

    // every bone of her (and where she stands), held or running
    private void Snap(bool held)
    {
        Vector3[] p = held ? heldPos : runPos, s = held ? heldScale : runScale;
        Quaternion[] r = held ? heldRot : runRot;
        for (int i = 0; i < bones.Length; i++)
        {
            p[i] = bones[i].localPosition;
            r[i] = bones[i].localRotation;
            s[i] = bones[i].localScale;
        }
        if (held) { heldAt = model.position; heldTurn = model.rotation; }
        else { runAt = model.position; runTurn = model.rotation; }
    }

    private void Blend(float u)
    {
        for (int i = 0; i < bones.Length; i++)
        {
            bones[i].localPosition = Vector3.LerpUnclamped(heldPos[i], runPos[i], u);
            bones[i].localRotation = Quaternion.SlerpUnclamped(heldRot[i], runRot[i], u);
            bones[i].localScale = Vector3.LerpUnclamped(heldScale[i], runScale[i], u);
        }
        model.SetPositionAndRotation(Vector3.LerpUnclamped(heldAt, runAt, u), Quaternion.SlerpUnclamped(heldTurn, runTurn, u));
    }

    // ------------------------------------------------------------------ her sounds

    private void MakeSounds()
    {
        var go = new GameObject("SpiritCorpseRun Sounds");
        go.transform.SetParent(transform, false);
        shots = Source(go, false);
        loop = Source(go, true);
        whine = Source(go, true);
        // decoded now, so that nothing waits on them when she goes
        Load(set.creak); Load(set.letGo); Load(set.runLoop); Load(set.whine);
        if (set.cracks != null) foreach (AudioClip c in set.cracks) Load(c);
        if (set.thuds != null) foreach (AudioClip c in set.thuds) Load(c);
    }

    private static void Load(AudioClip c)
    {
        if (c != null && c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
    }

    private AudioSource Source(GameObject go, bool looped)
    {
        AudioSource a = go.AddComponent<AudioSource>();
        a.playOnAwake = false;
        a.loop = looped;
        a.spatialBlend = set.spatial;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.minDistance = 2f;
        a.maxDistance = 40f;
        a.dopplerLevel = 0f;
        a.volume = looped ? 0f : 1f;
        return a;
    }

    private static void Place(AudioSource a, Vector3 at)
    {
        if (a != null) a.transform.position = at;
    }

    // 0 as she lets go, 1 when she has you
    private float Near()
    {
        float d = Flat(PlayerAt - (phase == Phase.Running ? lastBody : runFrom)).magnitude;
        return Mathf.Clamp01(1f - (d - catchDistance) / Mathf.Max(0.3f, distance0 - catchDistance));
    }

    // t: s since she saw you
    private void Sounds(float t)
    {
        if (shots == null) return;
        if (phase == Phase.Waiting)
        {
            // the leaf creaks once as you come near
            if (!creaked && set.creak != null && Flat(PlayerAt - spot.wait).magnitude <= set.creakAt)
            {
                creaked = true;
                Place(shots, spot.Along(set.gapAlong) + U * 1.6f);
                shots.PlayOneShot(set.creak, set.volume);
            }
            return;
        }
        Transform chest = rig.Bone(HumanBodyBones.Chest);
        Place(shots, chest != null ? chest.position : transform.position + U * 1.4f);
        float near = Near();
        // from the moment she lets go: the rattle, the screech and her clothes; the whine, louder the nearer she is
        if (!looping && t >= HoldTime)
        {
            looping = true;
            if (set.runLoop != null) { loop.clip = set.runLoop; loop.volume = 0f; loop.Play(); }
            if (set.whine != null) { whine.clip = set.whine; whine.volume = 0f; whine.Play(); }
        }
        if (looping)
        {
            loop.volume = set.volume * Mathf.Clamp01((t - HoldTime) / 0.06f);
            whine.volume = set.volume * near;
        }
        float tn = t - HoldTime - ThroughTime;     // her run's clock (-0.3 as she lets go)
        // a crack for every twitch of her joints (twitches that come together crack once)
        for (int i = 0; i < kickSlot.Length; i++)
        {
            int slot = Mathf.FloorToInt(tn * CorpseRunMotion.KickRate);
            while (kickSlot[i] < slot)
            {
                kickSlot[i]++;
                if (!CorpseRunMotion.Twitches(kickSlot[i], CorpseRunMotion.KickSeeds[i])) continue;
                float at = kickSlot[i] / CorpseRunMotion.KickRate;
                if (at - lastCrack <= 0.05f) continue;
                lastCrack = at;
                Shot(set.cracks, crackCount++, 8f * (near - 1f));
            }
        }
        // her feet hitting the ground
        for (int j = 0; j < landNext.Length; j++)
        {
            float at;
            while ((at = CorpseRunMotion.Stride.LandTime(landNext[j], CorpseRunMotion.Phases[j])) <= tn)
            {
                landNext[j]++;
                if (at > 0.05f) Shot(set.thuds, j * 2 + (int)(at * 20f), 7f * (near - 1f));
            }
        }
    }

    // one of a set of sounds, at its own level less db (0 or below: they are made at their loudest)
    private void Shot(AudioClip[] clips, int index, float db)
    {
        if (clips == null || clips.Length == 0) return;
        AudioClip c = clips[index % clips.Length];
        if (c != null) shots.PlayOneShot(c, set.volume * Mathf.Pow(10f, db / 20f));
    }
}
