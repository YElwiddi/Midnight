using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Where the sanity-0 Spirit waits and what she sounds like when she comes (SpiritCorpseRun, picked 2026-12-19). She
/// waits on your side of the front gate, behind its open leaf, her face between its bars. A ConditionalKillerEvent that
/// names one of these spawns its killer there and has SpiritCorpseRun pose her.
/// </summary>
[CreateAssetMenu(menuName = "Graveyard/Spirit Corpse Run", fileName = "SpiritCorpseRun")]
public class SpiritCorpseRunSettings : ScriptableObject
{
    [Header("Where she waits")]
    [Tooltip("The open gate leaf she waits behind. Its pivot is the hinge and its bars run along its local right; you are on the side its local forward faces.")]
    public string leafName = "FrontGate2";
    [Tooltip("How far along the bars from the hinge her face is (m): in the gap between the bars at 2.084 and 2.350.")]
    public float gapAlong = 2.217f;
    [Tooltip("How far behind the bars she stands (m).")]
    public float behind = 0.30f;
    [Tooltip("Where she is when she has come round the leaf's end (m along it from the hinge; the leaf is 3.38 m long).")]
    public float roundAt = 3.66f;

    [Header("When she goes")]
    [Tooltip("She goes when you are within the event's activation distance of her and look at her, or this close (m, across the ground) wherever you look.")]
    public float goAnyway = 3.5f;
    [Tooltip("The leaf creaks once, quietly, when you first come this close (m, across the ground).")]
    public float creakAt = 12.5f;

    [Header("Her clips")]
    [Tooltip("SpiritIdle: how she stands at the bars.")]
    public AnimationClip idle;
    [Tooltip("KillerRun: the run her thrashing is laid over.")]
    public AnimationClip run;

    [Header("Sounds")]
    [Tooltip("The leaf creaking as you come near (once).")]
    public AudioClip creak;
    [Tooltip("From the moment she sees you: the bars ringing as she lets go, her nails along them, her clothes, her breath, the rush of air as she comes round.")]
    public AudioClip letGo;
    [Tooltip("Loops from the moment she lets go until she has you: a dry bony rattle, a thin screech, her clothes whipping.")]
    public AudioClip runLoop;
    [Tooltip("Loops from the moment she lets go, louder the nearer she is: a thin whine.")]
    public AudioClip whine;
    [Tooltip("A crack for every twitch of her joints (taken in turn), louder the nearer she is.")]
    public AudioClip[] cracks;
    [Tooltip("Her feet hitting the ground (taken in turn), louder the nearer she is.")]
    public AudioClip[] thuds;
    [Range(0f, 1f)] public float volume = 1f;
    [Tooltip("How much her sounds come from where she is (0: all in your head, as the chase sting plays).")]
    [Range(0f, 1f)] public float spatial = 0.35f;

    /// <summary>The leaf and where she stands by it.</summary>
    public struct Spot
    {
        /// <summary>The leaf's hinge, on the ground.</summary>
        public Vector3 hinge;
        /// <summary>Along the bars from the hinge, and out of the leaf toward you (both level).</summary>
        public Vector3 along, toYou;
        /// <summary>Where she stands behind the bars, and where she is when she has come round the leaf's end (on the ground).</summary>
        public Vector3 wait, round;
        /// <summary>Where her body (the navmesh agent) waits: on the navmesh at the leaf's end, where she sets off from.</summary>
        public Vector3 start;

        /// <summary>A point on the leaf's line, <paramref name="s"/> m from the hinge.</summary>
        public Vector3 Along(float s) => hinge + along * s;
    }

    /// <summary>Finds the leaf in the loaded scenes and where she stands by it (<paramref name="ignore"/>: her own root, once
    /// she is there, is not ground). False if there is no such leaf.</summary>
    public bool FindSpot(out Spot spot, Transform ignore = null)
    {
        spot = default(Spot);
        GameObject leaf = string.IsNullOrEmpty(leafName) ? null : GameObject.Find(leafName);
        if (leaf == null) return false;
        Vector3 along = leaf.transform.right;
        along.y = 0f;
        if (along.sqrMagnitude < 1e-4f) return false;
        along.Normalize();
        spot.hinge = leaf.transform.position;
        spot.along = along;
        spot.toYou = Vector3.Cross(along, Vector3.up);
        spot.wait = OnGround(spot.Along(gapAlong) - spot.toYou * behind, ignore);
        spot.round = OnGround(spot.Along(roundAt), ignore);
        spot.start = NavMesh.SamplePosition(spot.round, out NavMeshHit hit, 2f, NavMesh.AllAreas) ? hit.position : spot.round;
        return true;
    }

    private static Vector3 OnGround(Vector3 p, Transform ignore)
    {
        p.y = CorpseRunMotion.GroundY(p + Vector3.up * 0.6f, 0.6f, ignore, null);
        return p;
    }
}
