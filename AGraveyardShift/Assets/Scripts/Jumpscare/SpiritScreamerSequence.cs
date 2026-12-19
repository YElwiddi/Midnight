using System.Runtime.CompilerServices;
using UnityEngine;

/// <summary>
/// The sanity-0 Spirit's kill (ending I), picked 2026-12-19. The moment she reaches you she is in your face, screaming,
/// her painted mouth open and her arms up either side of it, broken twice as they were when she ran at you. Black.
/// Then her drag as it ships (SpiritDraggedSequence, from the yank), until a moment after she lets go of your collar,
/// and black. The Crooked Walk's walk and bite are cut: the screamer is the only scare, the drag what comes after it.
/// The turn-away spirit keeps SpiritCrookedWalk.
/// </summary>
[CreateAssetMenu(menuName = "Graveyard/Kill Sequences/Spirit Screamer", fileName = "SpiritScreamer")]
public class SpiritScreamerSequence : SpiritCrookedWalkSequence
{
    [Header("The Screamer")]
    [Tooltip("Seconds she screams in your face.")]
    public float zing = 0.85f;
    [Tooltip("Black between the scream and the drag (s).")]
    public float gap = 0.067f;
    [Tooltip("Where the drag picks up: the yank (s into the drag).")]
    public float resume = 0.36f;
    [Tooltip("Where the drag goes black: a moment after she lets go (s into the drag; she lets go at release).")]
    public float dragTo = 3.40f;
    [Tooltip("Black at the end, before the ending screen (s).")]
    public float endHold = 0.45f;

    // the torch as it was before the scream lit her with it (per kill: the asset is shared)
    private class TorchWas
    {
        public Texture cookie;
        public LightShadows shadows;
        public bool saved;
    }

    private static readonly ConditionalWeakTable<KillSequenceRig, TorchWas> torches = new ConditionalWeakTable<KillSequenceRig, TorchWas>();

    public override float Duration { get { return zing + gap + Mathf.Max(0f, dragTo - resume) + endHold; } }

    public override void Begin(KillSequenceRig rig)
    {
        base.Begin(rig);
        torches.Remove(rig);
        torches.Add(rig, new TorchWas());
    }

    public override void End(KillSequenceRig rig)
    {
        TorchBack(rig);
        torches.Remove(rig);
        base.End(rig);
    }

    public override void Evaluate(KillSequenceRig rig, float t)
    {
        if (t < zing && TryGetLayer(rig, out KillPoser poser, out PaintedMaw maw))
        {
            Scream(rig, poser, maw, t);
            return;
        }
        TorchBack(rig);
        float k = t - zing - gap + resume;      // the drag's own time
        bool black = t < zing + gap || k >= dragTo;
        base.Evaluate(rig, Mathf.Clamp(k, resume, dragTo));
        if (black)
        {
            rig.fx.flashColor = Color.black;
            rig.fx.flash = 1f;
        }
    }

    private static void TorchBack(KillSequenceRig rig)
    {
        if (rig.torch != null && torches.TryGetValue(rig, out TorchWas was) && was.saved)
        {
            rig.torch.cookie = was.cookie;
            rig.torch.shadows = was.shadows;
        }
    }

    // In your face, screaming, s seconds after she reached you: the picture jolts and shakes, her face lunges at the
    // lens 6.5 times a second, her arms are up either side of it, and your torch lights her from below.
    private void Scream(KillSequenceRig rig, KillPoser p, PaintedMaw maw, float s)
    {
        if (rig.torch != null && torches.TryGetValue(rig, out TorchWas was) && !was.saved)
        {
            was.cookie = rig.torch.cookie;
            was.shadows = rig.torch.shadows;
            was.saved = true;
        }
        rig.BeginFrame();
        p.BeginPose();
        p.LightsOff();
        Vector3 C = rig.Eye(), fw = rig.forward, up = Vector3.up, rt = rig.right;
        float q = Steps(s, 30f);
        float thrust = Mathf.Abs(Mathf.Sin(q * 2f * Mathf.PI * 6.5f));
        float hit = Mathf.Exp(-s * 16f);
        Quaternion rot = Quaternion.LookRotation(fw, up) * Quaternion.Euler(2f * Jitter(s, 30f, 5f), 2f * Jitter(s, 30f, 6f), 3.5f * Jitter(s, 30f, 7f) + 7f * hit);
        rig.cam.SetPositionAndRotation(C + rt * (0.014f * Jitter(s, 30f, 8f)) + up * (0.014f * Jitter(s, 30f, 9f)) - fw * (0.06f * hit), rot);
        rig.camera.fieldOfView = rig.baseFov - 6f * hit + 1.2f * Jitter(s, 30f, 10f);
        rig.Visible(true);
        rig.killer.SetPositionAndRotation(C + fw * 1.0f - up * 2.0f, Quaternion.LookRotation(-fw, up));
        p.Frame();
        p.Pose("idle", 0.6f);
        Spasm(rig, q, 0.5f, 40f);
        Vector3 faceAt = C + fw * (0.72f - 0.12f * thrust - 0.1f * hit) + up * 0.04f + rt * (0.02f * Jitter(q, 30f, 4f));
        for (int i = 0; i < 3; i++)
        {
            rig.PutFace(faceAt);
            rig.Stare(C, 1f);
        }
        rig.HeadTurn(C, 26f + 22f * Jitter(q, 30f, 1f), 12f * Jitter(q, 30f, 2f), 6f * Jitter(q, 30f, 3f), 0.3f);
        rig.PutFace(faceAt);
        CorpseRunMotion.CatchArms(p, rig, q, fw, rt);
        if (maw != null) maw.Set(1f + 0.05f * Mathf.Sin(s * 55f), 1f, 0f, 1.12f + 0.1f * thrust, 0.2f);
        p.Glow(1.35f, 0.5f);
        if (rig.torch != null)
        {
            rig.torch.cookie = null;
            rig.torch.shadows = LightShadows.None;
            rig.Torch(1.1f + 0.25f * Jitter(s, 20f, 11f), C - fw * 1.1f + up * 0.1f, faceAt - up * 0.15f, 30f, 70f);
        }
        rig.SetVhs(s < 0.07f ? 1f : (0.42f + (Jitter(s, 10f, 12f) > 0.45f ? 0.5f : 0f)), -1f, 0.014f);
        if (s < 0.034f)
        {
            rig.fx.flashColor = Color.white;
            rig.fx.flash = 0.6f;
        }
    }
}
