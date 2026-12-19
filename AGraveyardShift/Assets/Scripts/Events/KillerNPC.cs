using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Defines the current state of the killer NPC.
/// </summary>
public enum KillerState
{
    Idle,       // Waiting for player (ambush mode)
    Chasing,    // Actively chasing the player
    Killing     // Game over triggered
}

/// <summary>
/// Component that makes an NPC a "killer" that can end the game when touching the player.
/// Can be configured to use a jumpscare or instant game over.
/// Supports ambush mode where the killer waits until the player is close and looking at them.
/// </summary>
public class KillerNPC : MonoBehaviour
{
    [Header("Kill Settings")]
    [Tooltip("If true, the game ends when the killer touches the player")]
    [SerializeField] private bool endGameOnPlayerTouch = true;

    [Tooltip("Distance at which the killer triggers the game over")]
    [SerializeField] private float killDistance = 1.5f;

    [Tooltip("If true, uses jumpscare effect before game over")]
    [SerializeField] private bool useJumpscare = true;

    [Header("Endings Integration")]
    [Tooltip("If true, killing the player unlocks an ending + shows the reveal, then returns to the main menu.")]
    public bool unlocksEnding = false;
    [Tooltip("Which ending to unlock when this killer kills the player. Copied from the ConditionalKillerEvent on spawn.")]
    public Ending endingToUnlock = Ending.Ambush;

    [Header("Ambush Settings")]
    [Tooltip("If true, killer stays idle until player is close and looking at them")]
    [SerializeField] private bool useAmbushMode = false;

    [Tooltip("Animation bool to set while idle/waiting")]
    [SerializeField] private string idleAnimationBool = "IsIdle";

    [Tooltip("Distance at which the killer can be triggered")]
    [SerializeField] private float activationDistance = 10f;

    [Tooltip("If true, the killer activates as soon as the player looks at it, regardless of distance (activationDistance is ignored)")]
    [SerializeField] private bool ignoreActivationDistance = false;

    [Tooltip("If true, player must be looking at the killer to trigger chase")]
    [SerializeField] private bool requirePlayerLooking = true;

    [Tooltip("How long the player must look at the killer before it activates (seconds)")]
    [SerializeField] private float lookDurationRequired = 0f;

    [Tooltip("Field of view angle for detecting if player is looking (degrees from center)")]
    [SerializeField] private float playerLookAngle = 30f;

    [Tooltip("Animation trigger to play when starting to chase")]
    [SerializeField] private string chaseAnimationTrigger = "StartChase";

    [Tooltip("Animation bool to set while chasing")]
    [SerializeField] private string chaseAnimationBool = "";

    [Tooltip("Movement speed when chasing the player")]
    [SerializeField] private float chaseSpeed = 6f;

    [Tooltip("If true, killer instantly reaches max speed with no acceleration")]
    [SerializeField] private bool instantAcceleration = false;

    [Tooltip("Looping sound to play at the killer's position while idle (stops when chase begins)")]
    [SerializeField] private AudioClip idleLoopSound;

    [Tooltip("Volume of the idle loop sound")]
    [SerializeField] private float idleLoopVolume = 0.5f;

    [Tooltip("Sound to play when the killer activates and starts chasing")]
    [SerializeField] private AudioClip activationSound;

    [Tooltip("Volume of the activation sound")]
    [SerializeField] private float activationSoundVolume = 1f;

    [Tooltip("If true, activation sound plays at constant volume (2D) instead of from killer's position")]
    [SerializeField] private bool activationSoundConstant = false;

    [Header("Kill Sequence Settings")]
    [Tooltip("Distance from player where killer stops to perform kill")]
    [SerializeField] private float killStopDistance = 1.5f;

    [Tooltip("Animation trigger to play when killing")]
    [SerializeField] private string killAnimationTrigger = "Kill";

    [Tooltip("If true, slows down time during kill sequence")]
    [SerializeField] private bool useSlowMotion = true;

    [Tooltip("Time scale during kill sequence")]
    [SerializeField] private float slowMotionTimeScale = 0.3f;

    [Tooltip("Duration of slow motion in real seconds")]
    [SerializeField] private float slowMotionDuration = 2f;

    [Header("Jumpscare Settings")]
    [Tooltip("Reference to the killer's face transform for camera focus")]
    [SerializeField] private Transform killerFace;

    [Tooltip("If no face transform, camera looks at killer position + this height")]
    [SerializeField] private float faceHeightOffset = 1.6f;

    [Tooltip("Vertical offset applied to face position (use negative to look lower, e.g., -0.2 to look at eyes instead of top of head)")]
    [SerializeField] private float faceLookVerticalOffset = 0f;

    [Tooltip("Sound to play during kill sequence")]
    [SerializeField] private AudioClip jumpscareSound;

    [Tooltip("Delay before game over in real seconds")]
    [SerializeField] private float gameOverDelay = 2f;

    [Tooltip("Camera shake intensity")]
    [SerializeField] private float shakeIntensity = 0.5f;

    [Tooltip("Camera shake duration")]
    [SerializeField] private float shakeDuration = 2f;

    [Header("Player Position During Jumpscare")]
    [Tooltip("How much to lower the player during jumpscare so they look UP at the killer (negative = lower)")]
    [SerializeField] private float jumpscarePlayerHeightOffset = -0.3f;

    [Header("Flashlight Settings")]
    [Tooltip("If false, this killer does not make the player's flashlight flicker when nearby")]
    [SerializeField] private bool causesFlashlightFlicker = true;
    [SerializeField] private bool lockFlashlightOnDuringJumpscare = true;

    [Tooltip("Height offset for flashlight target (0 = killer's feet, 1.6 = typical face height)")]
    [SerializeField] private float flashlightTargetHeight = 1.2f;

    [Tooltip("Flashlight intensity during jumpscare")]
    [SerializeField] private float jumpscareFlashlightIntensity = 3f;

    [Tooltip("Flashlight range during jumpscare")]
    [SerializeField] private float jumpscareFlashlightRange = 15f;

    [Header("Screen Effect")]
    [Tooltip("Prefab to instantiate for screen effect during kill")]
    [SerializeField] private GameObject screenEffectPrefab;

    [Tooltip("Delay before showing screen effect")]
    [SerializeField] private float screenEffectDelay = 0f;

    [Header("VHS Effect Intensify")]
    [SerializeField] private bool intensifyVHSOnKill = true;
    [SerializeField] private float killGlitchIntensity = 0.7f;
    [SerializeField] private float killRGBShift = 0.04f;
    [SerializeField] private float killNoiseIntensity = 0.25f;
    [SerializeField] private float killScanlineIntensity = 0.8f;
    [SerializeField] private float killTrackingNoise = 0.1f;

    [Header("Game Over Settings")]
    [Tooltip("Optional: UI canvas group to fade in on game over")]
    [SerializeField] private CanvasGroup gameOverUI;

    [Tooltip("Optional: Scene to load on game over (leave empty to just show UI)")]
    [SerializeField] private string gameOverSceneName = "";

    // Jumpscare head shake
    private bool jumpscareHeadShake = false;
    private string headShakeBoneName = "CC_Base_Head";
    private float headShakeTiltAmount = 35f;
    private float headShakeTurnAmount = 15f;
    private float headShakeSpeed = 30f;
    private float headShakeRandomness = 10f;
    private Transform headShakeBone;
    private Quaternion headShakeBaseRotation = Quaternion.identity;
    private bool headShakeBaseCaptured = false;

    // Periodic full 360° head spin (optionally double/triple)
    private bool headSpinEnabled = false;
    private float headSpinInterval = 4f;
    private float headSpinDuration = 0.5f;
    private float headDoubleSpinChance = 0f;
    private float headTripleSpinChance = 0f;
    private float headSpinTimer = 0f;
    private float headSpinProgress = 0f;
    private int headSpinRevolutions = 1;
    private bool headSpinning = false;

    // Chase contortion — violent procedural spasm of the arms/legs/head while running at the player.
    // Layered on top of the walk animation in LateUpdate; only ever enabled by the graveyard spirit's event.
    private bool chaseContortion = false;
    private float contortionSpeed = 24f;
    private float contortionAngle = 115f;
    private float contortionJitter = 45f;
    private Transform[] contortionBones;
    private float[] contortionWeights;   // per-bone amplitude scale (parallel to the resolved bones)
    private bool contortionResolved = false;
    private static readonly string[] ContortionBoneNames = new string[]
    {
        "mixamorig:Head", "mixamorig:Neck",
        "mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand",
        "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
        "mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:LeftFoot",
        "mixamorig:RightUpLeg", "mixamorig:RightLeg", "mixamorig:RightFoot",
    };
    // Per-bone amplitude (parallel to ContortionBoneNames). Limb ROOTS (shoulders/hips) get only a
    // little so the whole arm/leg can't swing inward into the torso and vanish; elbows/knees bend
    // more; extremities (hands/feet/head) shake fully. Net effect reads as a violent shake, not a fold.
    private static readonly float[] ContortionBoneWeights = new float[]
    {
        1.0f, 0.6f,          // Head, Neck
        0.35f, 0.85f, 1.0f,  // LeftArm (shoulder), LeftForeArm (elbow), LeftHand
        0.35f, 0.85f, 1.0f,  // RightArm, RightForeArm, RightHand
        0.3f,  0.85f, 1.0f,  // LeftUpLeg (hip), LeftLeg (knee), LeftFoot
        0.3f,  0.85f, 1.0f,  // RightUpLeg, RightLeg, RightFoot
    };
    // Float (hover) while chasing + random limb-length warp. Hips is translated up; each limb segment
    // is scaled along its length axis. Scale isn't animated, so it must be reset when the spasm ends.
    private float chaseFloatHeight = 0.35f;
    private float contortionStretch = 0.4f;
    private Transform contortionHips;
    private Transform[] stretchBones;
    private int[] stretchAxis;
    private Vector3[] stretchBaseScale;
    private bool contortionWasActive = false;
    // Each pair = (bone to stretch, its next bone in the chain — used to find the length axis).
    private static readonly string[,] StretchBonePairs = new string[,]
    {
        { "mixamorig:LeftArm",     "mixamorig:LeftForeArm" },
        { "mixamorig:LeftForeArm", "mixamorig:LeftHand" },
        { "mixamorig:RightArm",    "mixamorig:RightForeArm" },
        { "mixamorig:RightForeArm","mixamorig:RightHand" },
        { "mixamorig:LeftUpLeg",   "mixamorig:LeftLeg" },
        { "mixamorig:LeftLeg",     "mixamorig:LeftFoot" },
        { "mixamorig:RightUpLeg",  "mixamorig:RightLeg" },
        { "mixamorig:RightLeg",    "mixamorig:RightFoot" },
    };

    // Jumpscare dialogue
    private bool showJumpscareDialogue = false;
    private string jumpscareDialogueText = "";
    private TMP_FontAsset jumpscareDialogueFont;
    private Color jumpscareDialogueColor = Color.white;
    private float jumpscareDialogueFontSize = 36f;
    private float jumpscareDialogueDelay = 0.5f;
    private float jumpscareDialogueShakeIntensity = 0f;
    private float jumpscareDialogueShakeSpeed = 25f;
    private bool jumpscareDialogueFlash = false;
    private float jumpscareDialogueFlashSpeed = 4f;
    private float jumpscareDialogueFlashMinAlpha = 0f;
    private GameObject jumpscareDialogueInstance;
    private TextMeshProUGUI jumpscareDialogueTMP;
    private CanvasGroup jumpscareDialogueCanvasGroup;

    [Header("References")]
    [Tooltip("Player transform (auto-found if not set)")]
    [SerializeField] private Transform playerTransform;

    [Tooltip("Player camera (auto-found if not set)")]
    [SerializeField] private Camera playerCamera;

    // Runtime state
    private KillerState currentState = KillerState.Idle;
    private bool hasTriggeredGameOver = false;
    private AudioSource audioSource;
    private Animator animator;
    private NavMeshAgent navAgent;
    private float currentShakeAmount = 0f;
    private float currentShakeDuration = 0f;
    private bool isShaking = false;

    // Ambush state tracking
    private float playerLookTimer = 0f;
    private bool isPlayerLooking = false;
    private bool hasBeenInitialized = false;

    // Jumpscare spotlight tracking
    private Light jumpscareSpotlight;

    // Stuck detection for NavMeshAgent
    private float stuckTimer = 0f;
    private const float STUCK_THRESHOLD = 0.01f;

    // The sanity-0 Spirit's wait behind the gate leaf and her run at you (SpiritCorpseRun), when the event names one:
    // it decides when she goes and poses her; this still moves her and kills.
    private SpiritCorpseRun corpseRun;
    private bool corpseRunGoing, lanternsLocked;
    private bool navAgentAbandoned = false;

    // Lantern override
    private bool overrideLanternsOnJumpscare = false;
    private Color jumpscareLanternColor = Color.red;

    // Mute the ambient bed (e.g. the church ambience) the instant the jumpscare fires. Set from the event in Initialize().
    private bool muteAmbientOnJumpscare = false;

    // Scripted kill (the Spirit's Lights Out, the Grave Robber's burial). Set from the event in Initialize();
    // when set it plays the whole kill instead of JumpscareSequence.
    private KillSequence killSequence;
    private KillSequenceRig killRig;
    private float killSequenceStart;

    // Ambush turn: she turns round to you, her head first and then her body, before she comes. Set from the event in
    // Initialize(); off when ambushTurnTime is 0.
    private float ambushTurnTime, ambushHeadTurnTime, ambushBodyDelay, ambushBodyTurnTime;
    private AudioClip ambushTurnSound;
    private float ambushTurnSoundVolume = 1f;
    private bool ambushHairOnHead;
    private float idleSobAngle;
    private bool ambushTurning, ambushTurned;
    private float ambushTurnStart, ambushTurnAngle;
    private Quaternion ambushTurnFrom;

    // The ambush pulls the player's view onto her face and holds it there until the kill takes over (Initialize).
    private bool lockCameraOnAmbush;
    private float ambushCameraTurnTime;
    private bool cameraLocked;
    private float cameraLockStart;
    private Quaternion cameraLockFrom;
    private Transform cameraLockTarget;
    private Movement cameraLockMovement;

    // Her long hair rides on her head while it is turned further round than her body: a copy of her mesh with the
    // hair skinned to the head alone (her own hair hangs from her back as well, and would twist across it).
    private SkinnedMeshRenderer hairSkin;
    private Mesh hairMesh, hairOnHeadMesh;


    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        // Try to find Animator on this object first, then in children
        animator = GetComponent<Animator>();
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        navAgent = GetComponent<NavMeshAgent>();
    }

    private void Start()
    {
        // Auto-find player if not set
        if (playerTransform == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                playerTransform = player.transform;
            }
        }

        // Auto-find camera if not set
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        // Try to find killer face if not set
        if (killerFace == null)
        {
            // Try common names for head/face (search recursively)
            string[] faceNames = { "Head", "head", "Face", "face", "Skull", "skull" };
            foreach (string faceName in faceNames)
            {
                Transform found = FindChildRecursive(transform, faceName);
                if (found != null)
                {
                    killerFace = found;
                    Debug.Log($"KillerNPC: Found face transform '{faceName}' at {found.name}");
                    break;
                }
            }

            // If still not found, use self
            if (killerFace == null)
            {
                killerFace = transform;
                Debug.LogWarning("KillerNPC: Could not find face transform, using root transform");
            }
        }

        // Only initialize state if not already done via Initialize()
        if (!hasBeenInitialized)
        {
            if (useAmbushMode)
            {
                EnterIdleState();
            }
            else if (navAgent != null && playerTransform != null)
            {
                EnterChaseState();
            }
        }
    }

    private void LateUpdate()
    {
        // A scripted kill poses the killer and drives the camera after the animators have run.
        if (killRig != null)
        {
            // The chase spasm stretched the limbs; restore them before the sequence poses her.
            if (contortionWasActive)
            {
                ResetContortion();
                contortionWasActive = false;
            }
            killSequence.Evaluate(killRig, Time.time - killSequenceStart);
            return;
        }

        // The ambush: her head comes round ahead of her body; before that, she sobs.
        if (ambushTurning)
        {
            TurnHeadAhead();
        }
        else if (idleSobAngle > 0f && currentState == KillerState.Idle && !hasTriggeredGameOver)
        {
            Sob();
        }

        // Violent procedural limb/head contortion while running at the player (spirit-only). Runs after
        // the Animator has written this frame's walk pose, and is captured fresh each frame so it can't drift.
        bool contortNow = chaseContortion && !hasTriggeredGameOver && currentState == KillerState.Chasing;
        if (contortNow) ApplyChaseContortion();
        else if (contortionWasActive) ResetContortion(); // restore limb scales (rotation + float self-correct via the Animator)
        contortionWasActive = contortNow;

        // The ambush holds the player's view on her face (after her head has turned this frame) until the kill takes over.
        if (cameraLocked && !hasTriggeredGameOver)
        {
            HoldCameraOnAmbush();
        }

        if (!hasTriggeredGameOver || !jumpscareHeadShake || headShakeBone == null)
            return;

        // Capture the face-forward base pose once; we assign around it each frame (never accumulate),
        // so the head can't drift/spin over the neck on its own.
        if (!headShakeBaseCaptured)
        {
            headShakeBaseRotation = headShakeBone.localRotation;
            headShakeBaseCaptured = true;
        }

        float t = Time.unscaledTime * headShakeSpeed;

        // Continuous tremor + tilt. Roll (Z, ear-toward-shoulder) carries it so the face stays
        // toward the camera; pitch (X, up/down) is tiny; yaw (Y) uses the modest configured turn.
        float roll = (Mathf.Sin(t) + Mathf.Sin(t * 2.7f) * 0.5f) / 1.5f * headShakeTiltAmount;
        float yaw = Mathf.Sin(t * 1.9f) * headShakeTurnAmount;
        float pitch = Mathf.Sin(t * 3.1f) * (headShakeTiltAmount * 0.1f);

        // Optional per-frame jitter. Set headShakeRandomness to 0 for a clean, deterministic tremor.
        if (headShakeRandomness > 0f)
        {
            roll += Random.Range(-headShakeRandomness, headShakeRandomness);
            yaw += Random.Range(-headShakeRandomness, headShakeRandomness) * 0.2f;
            pitch += Random.Range(-headShakeRandomness, headShakeRandomness) * 0.2f;
        }

        // Every so often, spin the head a full 360° on its (vertical) axis, then resume the tremor.
        float spinYaw = 0f;
        if (headSpinEnabled && headSpinDuration > 0f)
        {
            if (!headSpinning)
            {
                headSpinTimer += Time.unscaledDeltaTime;
                if (headSpinTimer >= headSpinInterval)
                {
                    headSpinning = true;
                    headSpinTimer = 0f;
                    headSpinProgress = 0f;

                    // Decide how many revolutions this spin does (triple takes priority over double).
                    float roll01 = Random.value;
                    if (roll01 < headTripleSpinChance) headSpinRevolutions = 3;
                    else if (roll01 < headTripleSpinChance + headDoubleSpinChance) headSpinRevolutions = 2;
                    else headSpinRevolutions = 1;
                }
            }

            if (headSpinning)
            {
                // headSpinDuration is the time per single revolution, so a double/triple keeps the
                // same spin speed and just lasts proportionally longer.
                headSpinProgress += Time.unscaledDeltaTime / headSpinDuration;
                if (headSpinProgress >= headSpinRevolutions)
                {
                    headSpinProgress = 0f;
                    headSpinning = false; // completed all revolutions → back to facing forward
                }
                else
                {
                    spinYaw = headSpinProgress * 360f;
                }
            }
        }

        Vector3 offset = new Vector3(pitch, yaw + spinYaw, roll);
        headShakeBone.localRotation = headShakeBaseRotation * Quaternion.Euler(offset);
    }

    /// <summary>
    /// Violently spasms the killer's arms, legs and head while she runs at the player. Each frame this
    /// reads the Animator's just-written walk pose for every target bone and slams a large, fast,
    /// chaotic rotation on top — so joints bend backward/sideways in impossible ways. Because the base
    /// pose is re-read every frame (never accumulated), it self-corrects and snaps cleanly back to the
    /// normal animation the instant the contortion stops (e.g. when the kill fires).
    /// </summary>
    private void ApplyChaseContortion()
    {
        if (!contortionResolved) ResolveContortionBones();

        // Float her off the ground a little while she advances. Added on top of the animated hips
        // position each frame (world up), so it self-corrects the instant the spasm stops.
        if (contortionHips != null && chaseFloatHeight != 0f)
            contortionHips.position += Vector3.up * chaseFloatHeight;

        // Violent rotation thrash on the arms / legs / head.
        float t = Time.time * contortionSpeed;
        if (contortionBones != null)
        {
            for (int i = 0; i < contortionBones.Length; i++)
            {
                Transform b = contortionBones[i];
                if (b == null) continue;

                // The Animator already wrote this bone's animated (walking) rotation this frame — contort around it.
                Quaternion baseRot = b.localRotation;

                // Per-bone phase so every joint thrashes out of sync (chaotic spasm, not a uniform wobble).
                float p = i * 1.37f;
                float ex = Mathf.Sin(t + p) + Mathf.Sin(t * 2.3f + p * 1.7f) * 0.6f;
                float ey = Mathf.Sin(t * 1.4f + p * 2.1f) + Mathf.Sin(t * 3.1f + p) * 0.6f;
                float ez = Mathf.Sin(t * 1.7f + p * 0.7f) + Mathf.Sin(t * 2.9f + p * 1.3f) * 0.6f;

                // 1.6 = peak magnitude of the summed sines above, so contortionAngle is the real per-axis cap.
                Vector3 e = new Vector3(ex, ey, ez) * (contortionAngle / 1.6f);

                if (contortionJitter > 0f)
                {
                    e.x += Random.Range(-contortionJitter, contortionJitter);
                    e.y += Random.Range(-contortionJitter, contortionJitter);
                    e.z += Random.Range(-contortionJitter, contortionJitter);
                }

                // Scale by the per-bone weight: limb roots barely move (the limb can't fold into the
                // body and disappear) while elbows/knees and extremities shake & bend freely, staying visible.
                e *= (contortionWeights != null && i < contortionWeights.Length) ? contortionWeights[i] : 1f;

                b.localRotation = baseRot * Quaternion.Euler(e);
            }
        }

        // Randomly warp each limb's length by scaling the bone along its length axis. Slower than the
        // rotation thrash so the stretching reads as morphing limbs rather than a buzz.
        if (stretchBones != null && contortionStretch > 0f)
        {
            float st = Time.time * 5f;
            for (int i = 0; i < stretchBones.Length; i++)
            {
                Transform b = stretchBones[i];
                if (b == null) continue;

                float p = i * 1.91f;
                float osc = Mathf.Sin(st + p) * 0.6f + Mathf.Sin(st * 1.7f + p * 1.3f) * 0.4f; // ~ -1..1
                float lenFactor = 1f + osc * contortionStretch + Random.Range(-0.08f, 0.08f);
                lenFactor = Mathf.Max(0.25f, lenFactor); // never collapse/invert the segment

                Vector3 sc = stretchBaseScale[i];
                sc[stretchAxis[i]] = stretchBaseScale[i][stretchAxis[i]] * lenFactor;
                b.localScale = sc;
            }
        }
    }

    /// <summary>Resolves the contortion bones by their Mixamo names once (skips any that aren't found).</summary>
    private void ResolveContortionBones()
    {
        contortionResolved = true;
        var found = new System.Collections.Generic.List<Transform>();
        var foundW = new System.Collections.Generic.List<float>();
        for (int i = 0; i < ContortionBoneNames.Length; i++)
        {
            Transform bone = FindChildRecursive(transform, ContortionBoneNames[i]);
            if (bone != null) { found.Add(bone); foundW.Add(ContortionBoneWeights[i]); }
        }
        contortionBones = found.ToArray();
        contortionWeights = foundW.ToArray();

        // Hips drives the float (translated in world space).
        contortionHips = FindChildRecursive(transform, "mixamorig:Hips");

        // Resolve the stretch bones and the local axis each runs along (taken from its child's local
        // position, so we scale length rather than girth — no hard-coded per-rig axis assumption).
        int pairCount = StretchBonePairs.GetLength(0);
        var sBones = new System.Collections.Generic.List<Transform>();
        var sAxis = new System.Collections.Generic.List<int>();
        var sBase = new System.Collections.Generic.List<Vector3>();
        for (int i = 0; i < pairCount; i++)
        {
            Transform bone = FindChildRecursive(transform, StretchBonePairs[i, 0]);
            Transform child = FindChildRecursive(transform, StretchBonePairs[i, 1]);
            if (bone == null || child == null) continue;

            Vector3 lp = child.localPosition;
            int axis = 0; // pick the dominant component of the child offset = the bone's length axis
            if (Mathf.Abs(lp.y) >= Mathf.Abs(lp.x) && Mathf.Abs(lp.y) >= Mathf.Abs(lp.z)) axis = 1;
            else if (Mathf.Abs(lp.z) >= Mathf.Abs(lp.x) && Mathf.Abs(lp.z) >= Mathf.Abs(lp.y)) axis = 2;

            sBones.Add(bone);
            sAxis.Add(axis);
            sBase.Add(bone.localScale);
        }
        stretchBones = sBones.ToArray();
        stretchAxis = sAxis.ToArray();
        stretchBaseScale = sBase.ToArray();

        Debug.Log($"KillerNPC: chaseContortion resolved {contortionBones.Length}/{ContortionBoneNames.Length} bones, hips={contortionHips != null}, stretch={stretchBones.Length}");
    }

    /// <summary>Restores the limb scales the stretch warps. The Animator never writes bone scale, so
    /// unlike the rotation/float (which the Animator overwrites each frame) it can't self-correct.</summary>
    private void ResetContortion()
    {
        if (stretchBones == null) return;
        for (int i = 0; i < stretchBones.Length; i++)
            if (stretchBones[i] != null) stretchBones[i].localScale = stretchBaseScale[i];
    }

    private void Update()
    {
        // The scripted kill owns the camera, the torch and the killer (see LateUpdate).
        if (killRig != null)
        {
            AnimateJumpscareDialogue();
            return;
        }

        if (hasTriggeredGameOver)
        {
            if (playerCamera != null)
            {
                // Handle camera shake during jumpscare (includes face lock)
                if (isShaking && currentShakeDuration > 0)
                {
                    ApplyCameraShake();
                }
                else
                {
                    // Keep camera locked on killer's face when not shaking
                    LockCameraOnKiller();
                }
            }

            // Keep spotlight pointed at killer throughout jumpscare
            UpdateSpotlightTarget();

            AnimateJumpscareDialogue();
            return;
        }

        if (playerTransform == null)
        {
            return;
        }

        float distanceToPlayer = Vector3.Distance(transform.position, playerTransform.position);

        switch (currentState)
        {
            case KillerState.Idle:
                UpdateIdleState(distanceToPlayer);
                break;

            case KillerState.Chasing:
                UpdateChaseState(distanceToPlayer);
                break;

            case KillerState.Killing:
                // Already triggered game over, handled above
                break;
        }
    }

    private void UpdateIdleState(float distanceToPlayer)
    {
        if (ambushTurning)
        {
            return;
        }

        // Behind the gate leaf she goes when you are within reach and look at her, or come right up to her.
        if (corpseRun != null)
        {
            if (!corpseRunGoing && corpseRun.ShouldGo(activationDistance, playerLookAngle))
            {
                ActivateChase();
            }
            return;
        }

        // Check if player is within activation distance (skipped when ignoreActivationDistance is set — the player only needs to SEE the killer)
        if (!ignoreActivationDistance && distanceToPlayer > activationDistance)
        {
            // Player too far, reset look timer
            playerLookTimer = 0f;
            isPlayerLooking = false;
            return;
        }

        // Player is close enough, check if looking (if required)
        if (requirePlayerLooking)
        {
            isPlayerLooking = IsPlayerLookingAtMe();

            if (isPlayerLooking)
            {
                // Accumulate look time
                playerLookTimer += Time.deltaTime;

                // Check if looked long enough
                if (playerLookTimer >= lookDurationRequired)
                {
                    ActivateChase();
                }
            }
            else
            {
                // Reset timer if player looks away
                playerLookTimer = 0f;
            }
        }
        else
        {
            // No looking required, activate immediately when in range
            ActivateChase();
        }
    }

    private void UpdateChaseState(float distanceToPlayer)
    {
        if (playerTransform == null)
        {
            return;
        }

        // Use horizontal distance only (ignore Y difference) for more reliable detection
        Vector3 toPlayer = playerTransform.position - transform.position;
        toPlayer.y = 0;
        float horizontalDistance = toPlayer.magnitude;

        // Always face the player during chase
        if (toPlayer.sqrMagnitude > 0.01f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(toPlayer);
            transform.rotation = targetRotation;
        }

        // Check for kill distance - pure distance check
        if (endGameOnPlayerTouch && horizontalDistance <= killStopDistance)
        {
            // Stop movement immediately
            if (navAgent != null && navAgent.isOnNavMesh)
            {
                navAgent.isStopped = true;
                navAgent.velocity = Vector3.zero;
            }

            Debug.Log($"KillerNPC: Kill range reached! Distance: {horizontalDistance}");
            TriggerGameOver();
            return;
        }

        // Chase the player
        if (!navAgentAbandoned && navAgent != null && navAgent.enabled && navAgent.isOnNavMesh)
        {
            navAgent.isStopped = false;
            navAgent.SetDestination(playerTransform.position);

            // Detect if the agent is stuck (on NavMesh but not actually moving)
            if (navAgent.velocity.sqrMagnitude < 0.01f)
            {
                stuckTimer += Time.deltaTime;
                if (stuckTimer >= STUCK_THRESHOLD)
                {
                    Debug.LogWarning($"KillerNPC: NavMeshAgent stuck for {stuckTimer:F1}s (velocity={navAgent.velocity.magnitude:F3}, pathStatus={navAgent.pathStatus}, hasPath={navAgent.hasPath}, pending={navAgent.pathPending}). Switching to direct movement.");
                    navAgent.enabled = false;
                    navAgentAbandoned = true;
                }
            }
            else
            {
                stuckTimer = 0f;
            }
        }
        else
        {
            // Direct movement toward the player (no pathfinding)
            if (navAgent != null && navAgent.enabled)
            {
                navAgent.enabled = false;
            }
            Vector3 moveDir = toPlayer.normalized;
            transform.position += moveDir * chaseSpeed * Time.deltaTime;
        }
    }

    private bool IsPlayerLookingAtMe()
    {
        if (playerCamera == null)
        {
            return false;
        }

        // Get direction from camera to killer
        Vector3 directionToKiller = (transform.position - playerCamera.transform.position).normalized;

        // Get camera forward direction
        Vector3 cameraForward = playerCamera.transform.forward;

        // Calculate angle between camera forward and direction to killer
        float angle = Vector3.Angle(cameraForward, directionToKiller);

        // Player is looking if angle is within the look angle threshold
        return angle <= playerLookAngle;
    }

    private void EnterIdleState()
    {
        currentState = KillerState.Idle;
        playerLookTimer = 0f;
        isPlayerLooking = false;

        // Stop movement
        if (navAgent != null && navAgent.isOnNavMesh)
        {
            navAgent.isStopped = true;
            navAgent.velocity = Vector3.zero;
        }

        // Set idle animation
        if (animator != null && !string.IsNullOrEmpty(idleAnimationBool))
        {
            animator.SetBool(idleAnimationBool, true);
        }

        // Start idle loop sound
        if (idleLoopSound != null && audioSource != null)
        {
            audioSource.clip = idleLoopSound;
            audioSource.volume = idleLoopVolume;
            audioSource.loop = true;
            audioSource.spatialBlend = 1f; // 3D sound at killer's position
            audioSource.Play();
            Debug.Log("KillerNPC: Idle loop sound started");
        }

        Debug.Log($"KillerNPC '{gameObject.name}': Entered idle state, waiting for player...");
    }

    private void EnterChaseState()
    {
        currentState = KillerState.Chasing;

        // Note: idle loop sound is stopped in ActivateChase() before PlayOneShot.
        // Stopping here would kill the activation sound since audioSource.Stop() kills PlayOneShot too.
        // Safety: just clear loop flag and clip reference without calling Stop().
        if (audioSource != null)
        {
            audioSource.loop = false;
            audioSource.clip = null;
        }

        Debug.Log($"KillerNPC '{gameObject.name}': EnterChaseState called. Animator: {animator}, chaseAnimationBool: '{chaseAnimationBool}'");

        // Clear idle animation
        if (animator != null && !string.IsNullOrEmpty(idleAnimationBool))
        {
            animator.SetBool(idleAnimationBool, false);
            Debug.Log($"KillerNPC: Set {idleAnimationBool} = false");
        }

        // Set chase animation
        if (animator != null)
        {
            if (!string.IsNullOrEmpty(chaseAnimationTrigger))
            {
                animator.SetTrigger(chaseAnimationTrigger);
                Debug.Log($"KillerNPC: Triggered {chaseAnimationTrigger}");
            }
            if (!string.IsNullOrEmpty(chaseAnimationBool))
            {
                animator.SetBool(chaseAnimationBool, true);
                Debug.Log($"KillerNPC: Set {chaseAnimationBool} = true");
            }
            else
            {
                Debug.LogWarning($"KillerNPC: chaseAnimationBool is empty!");
            }
        }
        else
        {
            Debug.LogWarning($"KillerNPC: Animator is null!");
        }

        // Start movement with sharp, responsive settings
        if (navAgent != null)
        {
            // If the agent isn't on a NavMesh, warp it to the nearest valid point
            if (!navAgent.isOnNavMesh)
            {
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 10f, NavMesh.AllAreas))
                {
                    navAgent.Warp(hit.position);
                    Debug.Log($"KillerNPC: Warped to nearest NavMesh point (offset: {Vector3.Distance(transform.position, hit.position):F2}m)");
                }
                else
                {
                    Debug.LogWarning("KillerNPC: No NavMesh found within 10m! Agent cannot pathfind.");
                }
            }

            if (navAgent.isOnNavMesh)
            {
                navAgent.isStopped = false;
                navAgent.speed = chaseSpeed;
                navAgent.acceleration = instantAcceleration ? 999999f : 1000f;
                navAgent.angularSpeed = 1000f;      // Very fast turning
                navAgent.autoBraking = false;       // Don't slow down when approaching destination
                navAgent.updateRotation = false;    // We handle rotation manually to always face player
                navAgent.stoppingDistance = 0f;     // We handle stopping via distance check
                navAgent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance; // Don't get stuck on player

                if (playerTransform != null)
                {
                    navAgent.SetDestination(playerTransform.position);

                    // Force immediate full-speed velocity toward player
                    if (instantAcceleration)
                    {
                        Vector3 dirToPlayer = (playerTransform.position - transform.position).normalized;
                        navAgent.velocity = dirToPlayer * chaseSpeed;
                    }
                }
            }
        }

        // Log NavMesh status for debugging
        if (navAgent != null)
        {
            Debug.Log($"KillerNPC: NavAgent status - isOnNavMesh={navAgent.isOnNavMesh}, enabled={navAgent.enabled}, position={transform.position}");
        }

        // Override lanterns (turn red, lock them) as soon as chase begins
        if (overrideLanternsOnJumpscare && !lanternsLocked)
        {
            LanternInteractable.LockAllLanterns(jumpscareLanternColor);
            lanternsLocked = true;
        }

        Debug.Log($"KillerNPC '{gameObject.name}': Entered chase state!");
    }

    private void ActivateChase()
    {
        if (ambushTurning)
        {
            return;
        }
        if (corpseRun != null)
        {
            if (!corpseRunGoing && currentState == KillerState.Idle)
            {
                StartCoroutine(CorpseRunGo());
            }
            return;
        }
        if (lockCameraOnAmbush && !cameraLocked && !hasTriggeredGameOver)
        {
            LockCameraOnAmbush();
        }
        if (ambushTurnTime > 0f && !ambushTurned)
        {
            StartCoroutine(AmbushTurnRoutine());
            return;
        }

        Debug.Log($"KillerNPC '{gameObject.name}': Player detected! Activating chase!");

        // Stop idle loop sound BEFORE playing activation sound
        // (audioSource.Stop() kills all sounds including PlayOneShot, so we must stop first)
        if (audioSource != null && audioSource.isPlaying && audioSource.clip == idleLoopSound)
        {
            audioSource.Stop();
            audioSource.loop = false;
            audioSource.clip = null;
            Debug.Log("KillerNPC: Idle loop sound stopped (chase activation)");
        }

        // Play activation sound (after idle loop is stopped)
        if (activationSound != null && audioSource != null)
        {
            if (activationSoundConstant)
            {
                // Play as 2D (constant volume regardless of distance/direction)
                audioSource.spatialBlend = 0f;
                audioSource.PlayOneShot(activationSound, activationSoundVolume);
            }
            else
            {
                audioSource.PlayOneShot(activationSound, activationSoundVolume);
            }
        }

        EnterChaseState();
    }

    /// <summary>
    /// The Spirit has seen you from behind the gate leaf: the activation sound and the lanterns going red at once, her
    /// head snapping over, and she lets go and comes round the leaf (SpiritCorpseRun); she is chasing as she comes round
    /// its end.
    /// </summary>
    private IEnumerator CorpseRunGo()
    {
        corpseRunGoing = true;
        Debug.Log($"KillerNPC '{gameObject.name}': Player detected! She lets go of the gate...");

        if (audioSource != null && audioSource.isPlaying && audioSource.clip == idleLoopSound)
        {
            audioSource.Stop();
            audioSource.loop = false;
            audioSource.clip = null;
        }
        if (activationSound != null && audioSource != null)
        {
            if (activationSoundConstant)
            {
                audioSource.spatialBlend = 0f;
            }
            audioSource.PlayOneShot(activationSound, activationSoundVolume);
        }
        if (overrideLanternsOnJumpscare && !lanternsLocked)
        {
            LanternInteractable.LockAllLanterns(jumpscareLanternColor);
            lanternsLocked = true;
        }

        float until = Time.time + corpseRun.Go();
        while (Time.time < until && !hasTriggeredGameOver)
        {
            yield return null;
        }
        if (!hasTriggeredGameOver && currentState == KillerState.Idle)
        {
            EnterChaseState();
        }
    }

    /// <summary>
    /// Gets the current state of the killer.
    /// </summary>
    public KillerState GetCurrentState() => currentState;

    /// <summary>
    /// Returns true if the killer is currently in ambush/idle mode.
    /// </summary>
    public bool IsInAmbushMode() => useAmbushMode && currentState == KillerState.Idle;

    /// <summary>
    /// Whether this killer should cause the player's flashlight to flicker when nearby.
    /// </summary>
    public bool CausesFlashlightFlicker => causesFlashlightFlicker;

    /// <summary>
    /// Manually trigger the chase (bypasses ambush conditions).
    /// </summary>
    public void ForceActivateChase()
    {
        if (currentState == KillerState.Idle)
        {
            ActivateChase();
        }
    }

    /// <summary>
    /// Initialize the killer NPC with settings from a ConditionalKillerEvent.
    /// </summary>
    public void Initialize(ConditionalKillerEvent killerEvent)
    {
        // Kill settings
        endGameOnPlayerTouch = killerEvent.endGameOnPlayerTouch;
        killDistance = killerEvent.killDistance;
        useJumpscare = killerEvent.useJumpscare;
        killSequence = killerEvent.killSequence;

        // Kill sequence settings
        killStopDistance = killerEvent.killStopDistance;
        killAnimationTrigger = killerEvent.killAnimationTrigger;
        useSlowMotion = killerEvent.useSlowMotion;
        slowMotionTimeScale = killerEvent.slowMotionTimeScale;
        slowMotionDuration = killerEvent.slowMotionDuration;

        // Jumpscare settings
        jumpscareSound = killerEvent.jumpscareSound;
        gameOverDelay = killerEvent.gameOverDelay;
        shakeIntensity = killerEvent.shakeIntensity;
        shakeDuration = killerEvent.shakeDuration;
        faceHeightOffset = killerEvent.faceHeightOffset;
        faceLookVerticalOffset = killerEvent.faceLookVerticalOffset;

        // Player position during jumpscare
        jumpscarePlayerHeightOffset = killerEvent.jumpscarePlayerHeightOffset;

        // Flashlight settings
        causesFlashlightFlicker = killerEvent.causesFlashlightFlicker;
        lockFlashlightOnDuringJumpscare = killerEvent.lockFlashlightOnDuringJumpscare;
        flashlightTargetHeight = killerEvent.flashlightTargetHeight;
        jumpscareFlashlightIntensity = killerEvent.jumpscareFlashlightIntensity;
        jumpscareFlashlightRange = killerEvent.jumpscareFlashlightRange;

        // Screen effect settings
        screenEffectPrefab = killerEvent.screenEffectPrefab;
        screenEffectDelay = killerEvent.screenEffectDelay;

        // VHS intensify settings
        intensifyVHSOnKill = killerEvent.intensifyVHSOnKill;
        killGlitchIntensity = killerEvent.killGlitchIntensity;
        killRGBShift = killerEvent.killRGBShift;
        killNoiseIntensity = killerEvent.killNoiseIntensity;
        killScanlineIntensity = killerEvent.killScanlineIntensity;
        killTrackingNoise = killerEvent.killTrackingNoise;

        // Lantern override settings
        overrideLanternsOnJumpscare = killerEvent.overrideLanternsOnJumpscare;
        jumpscareLanternColor = killerEvent.jumpscareLanternColor;

        // Ambient mute on jumpscare (used by the church Bride to cut the church ambience)
        muteAmbientOnJumpscare = killerEvent.muteAmbientOnJumpscare;

        // Jumpscare head shake settings
        jumpscareHeadShake = killerEvent.jumpscareHeadShake;
        headShakeBoneName = killerEvent.headShakeBoneName;
        headShakeTiltAmount = killerEvent.headShakeTiltAmount;
        headShakeTurnAmount = killerEvent.headShakeTurnAmount;
        headShakeSpeed = killerEvent.headShakeSpeed;
        headShakeRandomness = killerEvent.headShakeRandomness;
        headSpinEnabled = killerEvent.headSpinEnabled;
        headSpinInterval = killerEvent.headSpinInterval;
        headSpinDuration = killerEvent.headSpinDuration;
        headDoubleSpinChance = killerEvent.headDoubleSpinChance;
        headTripleSpinChance = killerEvent.headTripleSpinChance;

        // Chase contortion settings (violent spasm while running at the player)
        chaseContortion = killerEvent.chaseContortion;
        contortionSpeed = killerEvent.contortionSpeed;
        contortionAngle = killerEvent.contortionAngle;
        contortionJitter = killerEvent.contortionJitter;
        chaseFloatHeight = killerEvent.chaseFloatHeight;
        contortionStretch = killerEvent.contortionStretch;

        // Find the head shake bone
        if (jumpscareHeadShake && !string.IsNullOrEmpty(headShakeBoneName))
        {
            headShakeBone = FindChildRecursive(transform, headShakeBoneName);
            if (headShakeBone != null)
            {
                Debug.Log($"KillerNPC: Found head shake bone '{headShakeBoneName}'");
            }
            else
            {
                Debug.LogWarning($"KillerNPC: Could not find head shake bone '{headShakeBoneName}'");
            }
        }

        // Jumpscare dialogue settings
        showJumpscareDialogue = killerEvent.showJumpscareDialogue;
        jumpscareDialogueText = killerEvent.jumpscareDialogueText;
        jumpscareDialogueFont = killerEvent.jumpscareDialogueFont;
        jumpscareDialogueColor = killerEvent.jumpscareDialogueColor;
        jumpscareDialogueFontSize = killerEvent.jumpscareDialogueFontSize;
        jumpscareDialogueDelay = killerEvent.jumpscareDialogueDelay;
        jumpscareDialogueShakeIntensity = killerEvent.jumpscareDialogueShakeIntensity;
        jumpscareDialogueShakeSpeed = killerEvent.jumpscareDialogueShakeSpeed;
        jumpscareDialogueFlash = killerEvent.jumpscareDialogueFlash;
        jumpscareDialogueFlashSpeed = killerEvent.jumpscareDialogueFlashSpeed;
        jumpscareDialogueFlashMinAlpha = killerEvent.jumpscareDialogueFlashMinAlpha;

        // Game over settings
        gameOverSceneName = killerEvent.gameOverSceneName;

        // Ambush settings
        useAmbushMode = killerEvent.useAmbushMode;
        idleAnimationBool = killerEvent.idleAnimationBool;
        activationDistance = killerEvent.activationDistance;
        ignoreActivationDistance = killerEvent.ignoreActivationDistance;
        requirePlayerLooking = killerEvent.requirePlayerLooking;
        lookDurationRequired = killerEvent.lookDurationRequired;
        playerLookAngle = killerEvent.playerLookAngle;
        chaseAnimationTrigger = killerEvent.chaseAnimationTrigger;
        chaseAnimationBool = killerEvent.chaseAnimationBool;
        chaseSpeed = killerEvent.chaseSpeed;
        instantAcceleration = killerEvent.instantAcceleration;
        idleLoopSound = killerEvent.idleLoopSound;
        idleLoopVolume = killerEvent.idleLoopVolume;
        activationSound = killerEvent.activationSound;
        activationSoundVolume = killerEvent.activationSoundVolume;
        activationSoundConstant = killerEvent.activationSoundConstant;
        ambushTurnTime = killerEvent.ambushTurnTime;
        ambushHeadTurnTime = killerEvent.ambushHeadTurnTime;
        ambushBodyDelay = killerEvent.ambushBodyDelay;
        ambushBodyTurnTime = killerEvent.ambushBodyTurnTime;
        ambushTurnSound = killerEvent.ambushTurnSound;
        ambushTurnSoundVolume = killerEvent.ambushTurnSoundVolume;
        ambushHairOnHead = killerEvent.ambushHairOnHead;
        idleSobAngle = killerEvent.idleSobAngle;
        lockCameraOnAmbush = killerEvent.lockCameraOnAmbush;
        ambushCameraTurnTime = killerEvent.ambushCameraTurnTime;

        // Try to find the face object by name (search recursively)
        if (!string.IsNullOrEmpty(killerEvent.killerFaceObjectName))
        {
            Transform foundFace = FindChildRecursive(transform, killerEvent.killerFaceObjectName);
            if (foundFace != null)
            {
                killerFace = foundFace;
                Debug.Log($"KillerNPC: Found face transform '{killerEvent.killerFaceObjectName}'");
            }
            else
            {
                Debug.LogWarning($"KillerNPC: Could not find face transform '{killerEvent.killerFaceObjectName}'");
            }
        }

        // Ensure we have references (Initialize is called before Start)
        if (animator == null)
        {
            animator = GetComponent<Animator>();
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }
        }
        if (navAgent == null)
        {
            navAgent = GetComponent<NavMeshAgent>();
        }
        if (playerTransform == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                playerTransform = player.transform;
            }
        }
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        // Endings integration — carry the unlock tag from the event config.
        unlocksEnding = killerEvent.unlocksEnding;
        endingToUnlock = killerEvent.endingToUnlock;

        // The sanity-0 Spirit waits behind the open gate leaf and comes at you as a broken corpse. If anything she needs
        // is missing she comes as before.
        if (killerEvent.corpseRun != null && useAmbushMode && corpseRun == null)
        {
            SpiritCorpseRun run = gameObject.AddComponent<SpiritCorpseRun>();
            if (run.Begin(killerEvent.corpseRun, playerTransform, playerCamera, killStopDistance))
            {
                corpseRun = run;
                chaseContortion = false;
            }
            else
            {
                Destroy(run);
            }
        }

        // Mark as initialized so Start() doesn't re-initialize
        if (ambushHairOnHead)
        {
            PrepareHairOnHead();
        }

        hasBeenInitialized = true;

        Debug.Log($"KillerNPC Initialize: useAmbushMode={useAmbushMode}, chaseAnimationBool='{chaseAnimationBool}', animator={(animator != null ? "found" : "NULL")}");

        // Initialize state based on ambush mode
        if (useAmbushMode)
        {
            EnterIdleState();
        }
        else
        {
            EnterChaseState();
        }
    }

    /// <summary>
    /// Configure killer settings at runtime.
    /// </summary>
    public void Configure(bool endGame, float distance, bool jumpscare, AudioClip sound, float delay, float shake, float shakeDur)
    {
        endGameOnPlayerTouch = endGame;
        killDistance = distance;
        useJumpscare = jumpscare;
        jumpscareSound = sound;
        gameOverDelay = delay;
        shakeIntensity = shake;
        shakeDuration = shakeDur;
    }

    /// <summary>
    /// Set the kill distance at runtime.
    /// </summary>
    public void SetKillDistance(float distance)
    {
        killDistance = distance;
    }

    /// <summary>
    /// Enable or disable the game over trigger.
    /// </summary>
    public void SetEndGameOnTouch(bool enabled)
    {
        endGameOnPlayerTouch = enabled;
    }

    /// <summary>
    /// Triggers the game over sequence.
    /// </summary>
    public void TriggerGameOver()
    {
        if (hasTriggeredGameOver)
        {
            return;
        }

        hasTriggeredGameOver = true;
        Debug.Log($"KillerNPC: Game over triggered by {gameObject.name}!");

        // The Spirit's run gives her model back (mesh, bones, sounds) before her kill takes it over.
        if (corpseRun != null)
        {
            corpseRun.Release();
        }

        // If a standalone KillerJumpscare is attached, hand the whole scare off to it (richer shake +
        // face-bone aim + ending handling). Stop our own chase so it doesn't fight the jumpscare positioning.
        KillerJumpscare customJumpscare = GetComponent<KillerJumpscare>();
        if (customJumpscare != null)
        {
            currentState = KillerState.Killing;
            if (navAgent != null && navAgent.isOnNavMesh)
            {
                navAgent.isStopped = true;
                navAgent.velocity = Vector3.zero;
            }
            customJumpscare.TriggerJumpscare(killAnimationTrigger);
            return;
        }

        if (killSequence != null)
        {
            StartCoroutine(KillSequenceRoutine());
            return;
        }

        if (useJumpscare)
        {
            StartCoroutine(JumpscareSequence());
        }
        else
        {
            // Instant game over
            ExecuteGameOver();
        }
    }

    private IEnumerator JumpscareSequence()
    {
        currentState = KillerState.Killing;

        // Stop the killer's movement
        if (navAgent != null && navAgent.isOnNavMesh)
        {
            navAgent.isStopped = true;
            navAgent.velocity = Vector3.zero;
        }

        // Silence the ambient bed so the jumpscare lands in dead air (e.g. the church ambience during the Bride).
        // No un-mute needed: this killer ends in game over / a scene change, which tears down the AmbientSoundManager.
        if (muteAmbientOnJumpscare)
        {
            AmbientSoundManager.Instance?.Mute("killerJumpscare");
        }

        // Stop chase animation
        if (animator != null && !string.IsNullOrEmpty(chaseAnimationBool))
        {
            animator.SetBool(chaseAnimationBool, false);
        }

        CloseOpenUI();

        // Freeze player movement (including mouse look on children)
        FreezePlayer(true);

        // Ground the player (in case they're jumping)
        GroundPlayer();

        // Lower the player position so they look UP at the killer
        if (playerTransform != null && jumpscarePlayerHeightOffset != 0f)
        {
            CharacterController controller = playerTransform.GetComponent<CharacterController>();
            if (controller != null)
            {
                controller.enabled = false;
            }

            Vector3 loweredPosition = playerTransform.position;
            loweredPosition.y += jumpscarePlayerHeightOffset;
            playerTransform.position = loweredPosition;

            // Keep controller disabled (already disabled by FreezePlayer)
            Debug.Log($"KillerNPC: Lowered player by {jumpscarePlayerHeightOffset} for dramatic upward angle");
        }

        // Lock flashlight on (silently, no click sound)
        if (lockFlashlightOnDuringJumpscare)
        {
            LockFlashlightOn();
        }
        else
        {
            LockFlashlightOff();
        }

        // Hide the crosshair
        HideCrosshair();

        // Position killer in front of the player camera
        if (playerCamera != null)
        {
            // Calculate position in front of camera
            Vector3 cameraForward = playerCamera.transform.forward;
            cameraForward.y = 0; // Keep on horizontal plane
            cameraForward.Normalize();

            Vector3 bestDirection = cameraForward;

            // Check if there's a wall blocking the killer placement
            Vector3 rayOrigin = playerCamera.transform.position;
            if (Physics.Raycast(rayOrigin, cameraForward, killStopDistance + 0.3f))
            {
                // Wall in front - find an open direction to turn the player
                bestDirection = FindOpenDirection(rayOrigin, cameraForward);

                // Rotate the player camera to face the new direction
                Quaternion targetRotation = Quaternion.LookRotation(bestDirection);
                playerCamera.transform.rotation = targetRotation;
            }

            Vector3 targetPosition = playerCamera.transform.position + bestDirection * killStopDistance;

            // Ground the killer at this position
            if (Physics.Raycast(targetPosition + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 10f))
            {
                targetPosition.y = hit.point.y;
            }
            else
            {
                targetPosition.y = playerTransform.position.y; // Fall back to player height
            }

            // Move killer to position
            transform.position = targetPosition;

            // Make killer face the player directly
            Vector3 directionToPlayer = playerCamera.transform.position - transform.position;
            directionToPlayer.y = 0;
            if (directionToPlayer.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(directionToPlayer);
            }

            // Make camera look at killer's face position
            Vector3 lookTarget = GetKillerFacePosition();
            playerCamera.transform.LookAt(lookTarget);

            // Point flashlight at killer's face
            if (lockFlashlightOnDuringJumpscare)
            {
                PointFlashlightAtKiller();
            }
        }

        // Play jumpscare sound
        if (jumpscareSound != null && audioSource != null)
        {
            audioSource.PlayOneShot(jumpscareSound);
        }

        // Play kill animation
        if (animator != null && !string.IsNullOrEmpty(killAnimationTrigger))
        {
            animator.SetTrigger(killAnimationTrigger);
            Debug.Log($"KillerNPC: Playing kill animation '{killAnimationTrigger}'");
        }

        // Spawn screen effect (checks for VHS camera effect first, then prefab)
        StartCoroutine(SpawnScreenEffect());

        // Show jumpscare dialogue
        if (showJumpscareDialogue && !string.IsNullOrEmpty(jumpscareDialogueText))
        {
            StartCoroutine(ShowJumpscareDialogue());
        }

        // Start slow motion
        float originalTimeScale = Time.timeScale;
        float originalFixedDeltaTime = Time.fixedDeltaTime;

        if (useSlowMotion)
        {
            Time.timeScale = slowMotionTimeScale;
            Time.fixedDeltaTime = 0.02f * slowMotionTimeScale; // Adjust physics rate
            Debug.Log($"KillerNPC: Slow motion started (timeScale = {slowMotionTimeScale})");
        }

        // Start camera shake
        StartCameraShake();

        // Show game over UI with fade
        if (gameOverUI != null)
        {
            StartCoroutine(FadeInUI());
        }

        // Wait for slow motion duration (use unscaled time so it's real seconds)
        yield return new WaitForSecondsRealtime(slowMotionDuration);

        // Wait additional delay before game over
        if (gameOverDelay > 0)
        {
            yield return new WaitForSecondsRealtime(gameOverDelay);
        }

        // Restore time scale before game over
        Time.timeScale = originalTimeScale;
        Time.fixedDeltaTime = originalFixedDeltaTime;

        // Execute game over
        ExecuteGameOver();
    }

    /// <summary>
    /// Plays the event's scripted kill. The sequence drives the camera, the killer, the torch, the lanterns and
    /// the screen effects every LateUpdate (as a function of the seconds since the kill started), then the
    /// ending screen takes over exactly like after a jumpscare.
    /// </summary>
    private IEnumerator KillSequenceRoutine()
    {
        currentState = KillerState.Killing;

        if (navAgent != null && navAgent.isOnNavMesh)
        {
            navAgent.isStopped = true;
            navAgent.velocity = Vector3.zero;
        }
        if (animator != null && !string.IsNullOrEmpty(chaseAnimationBool))
        {
            animator.SetBool(chaseAnimationBool, false);
        }

        CloseOpenUI();
        FreezePlayer(true);
        HideCrosshair();

        // Hold the player's input as well: the pause menu checks it (the old jumpscare's slow motion blocked
        // pausing; this sequence runs at normal speed), and resuming would free the player mid-kill.
        Movement movement = playerTransform != null ? playerTransform.GetComponent<Movement>() : null;
        if (movement != null)
        {
            movement.DisableAllInput();
        }

        // Stage the kill in front of the player, turned toward open ground if a wall is in the way.
        Vector3 stage = playerCamera.transform.forward;
        stage.y = 0f;
        if (stage.sqrMagnitude < 0.001f)
        {
            stage = transform.position - playerCamera.transform.position;
            stage.y = 0f;
        }
        stage.Normalize();
        if (SceneryAhead(playerCamera.transform.position, stage, killStopDistance + 0.3f))
        {
            stage = FindOpenDirection(playerCamera.transform.position, stage);
        }

        // The chase stinger stops dead; the sequence brings its own sound.
        if (audioSource != null)
        {
            audioSource.Stop();
        }

        // ...and the ambient bed goes too, where the event asks (the church ambience under the Bride).
        if (muteAmbientOnJumpscare)
        {
            AmbientSoundManager.Instance?.Mute("killerJumpscare");
        }

        killRig = KillSequenceRig.Create(transform, playerCamera, playerTransform, stage, killSequence.screenFxShader);
        killSequence.Begin(killRig);
        // Game time (no slow motion here): pausing pauses the kill.
        killSequenceStart = Time.time;
        killSequence.Evaluate(killRig, 0f);
        if (showJumpscareDialogue && !string.IsNullOrEmpty(jumpscareDialogueText) && killSequence.lineAt >= 0f)
        {
            StartCoroutine(KillSequenceLine(killSequence.lineAt));
        }
        if (killSequence.sound != null && audioSource != null)
        {
            audioSource.spatialBlend = 0f;
            audioSource.PlayOneShot(killSequence.sound, killSequence.soundVolume);
        }
        Debug.Log($"KillerNPC: Scripted kill '{killSequence.name}' started ({killSequence.Duration:F2}s)");

        // Same clock the sequence is evaluated on, so a hitch can't end the kill early.
        while (Time.time - killSequenceStart < killSequence.Duration)
        {
            yield return null;
        }

        killSequence.End(killRig);
        ExecuteGameOver();
    }

    /// <summary>The event's line, shown when the scripted kill says; it shakes and flashes from Update.</summary>
    private IEnumerator KillSequenceLine(float at)
    {
        while (Time.time - killSequenceStart < at)
        {
            yield return null;
        }
        yield return ShowJumpscareDialogue();
    }

    /// <summary>
    /// The ambush turn: her crying stops, a crack, and she turns round to you, her head first and then her body
    /// (the head's lead is drawn in LateUpdate); then she comes, with the activation sound.
    /// </summary>
    private IEnumerator AmbushTurnRoutine()
    {
        ambushTurning = true;
        Debug.Log($"KillerNPC '{gameObject.name}': Player detected! Turning round...");

        if (audioSource != null && audioSource.isPlaying && audioSource.clip == idleLoopSound)
        {
            audioSource.Stop();
            audioSource.loop = false;
            audioSource.clip = null;
        }
        if (ambushTurnSound != null && audioSource != null)
        {
            audioSource.spatialBlend = 0f;
            audioSource.PlayOneShot(ambushTurnSound, ambushTurnSoundVolume);
        }

        Vector3 toPlayer = playerTransform != null ? playerTransform.position - transform.position : transform.forward;
        toPlayer.y = 0f;
        ambushTurnFrom = transform.rotation;
        ambushTurnAngle = toPlayer.sqrMagnitude > 0.0001f ? Vector3.SignedAngle(transform.forward, toPlayer, Vector3.up) : 0f;
        ambushTurnStart = Time.time;
        while (Time.time - ambushTurnStart < ambushTurnTime)
        {
            transform.rotation = Quaternion.AngleAxis(ambushTurnAngle * AmbushBody(Time.time - ambushTurnStart), Vector3.up) * ambushTurnFrom;
            yield return null;
        }
        transform.rotation = Quaternion.AngleAxis(ambushTurnAngle, Vector3.up) * ambushTurnFrom;

        ambushTurning = false;
        ambushTurned = true;
        SetHairOnHead(false);
        ActivateChase();
    }

    private float AmbushHead(float u) => Smooth01(u / Mathf.Max(0.001f, ambushHeadTurnTime));
    private float AmbushBody(float u) => Smooth01((u - ambushBodyDelay) / Mathf.Max(0.001f, ambushBodyTurnTime));
    private static float Smooth01(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    /// <summary>Her head turned round ahead of her body (a share of it in the neck), over the animator's pose.</summary>
    private void TurnHeadAhead()
    {
        float u = Time.time - ambushTurnStart;
        float lead = ambushTurnAngle * (AmbushHead(u) - AmbushBody(u));
        SetHairOnHead(Mathf.Abs(lead) > 0.5f);
        if (Mathf.Abs(lead) < 0.01f || animator == null || !animator.isHuman)
        {
            return;
        }
        Transform neck = animator.GetBoneTransform(HumanBodyBones.Neck);
        Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
        if (neck != null)
        {
            neck.rotation = Quaternion.AngleAxis(lead * 0.3f, Vector3.up) * neck.rotation;
        }
        if (head != null)
        {
            head.rotation = Quaternion.AngleAxis(neck != null ? lead * 0.7f : lead, Vector3.up) * head.rotation;
        }
    }

    /// <summary>While she waits: her head and shoulders shake with sobs, over the animator's pose.</summary>
    private void Sob()
    {
        if (animator == null || !animator.isHuman)
        {
            return;
        }
        float sob = Mathf.Max(0f, Mathf.Sin(Time.time * 9f));
        Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
        if (chest != null)
        {
            chest.rotation = Quaternion.AngleAxis(idleSobAngle * 0.375f * sob, transform.right) * chest.rotation;
        }
        if (head != null)
        {
            head.rotation = Quaternion.AngleAxis(idleSobAngle * sob, transform.right) * head.rotation;
        }
    }

    /// <summary>Builds the copy of her mesh with the hair (submeshes whose material starts with "Hair") on her head alone.</summary>
    private void PrepareHairOnHead()
    {
        Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
        if (head == null)
        {
            return;
        }
        foreach (SkinnedMeshRenderer smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh mesh = smr.sharedMesh;
            int headIndex = mesh != null ? System.Array.IndexOf(smr.bones, head) : -1;
            if (headIndex < 0)
            {
                continue;
            }
            if (!mesh.isReadable)
            {
                Debug.LogWarning($"KillerNPC: '{mesh.name}' needs Read/Write for its hair to ride on its head; leaving it as it is.");
                return;
            }
            Material[] materials = smr.sharedMaterials;
            Mesh copy = null;
            BoneWeight[] weights = null;
            for (int sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
            {
                if (materials[sub] == null || !materials[sub].name.StartsWith("Hair"))
                {
                    continue;
                }
                if (copy == null)
                {
                    copy = Instantiate(mesh);
                    copy.name = mesh.name + " (hair on head)";
                    weights = copy.boneWeights;
                }
                foreach (int v in copy.GetTriangles(sub))
                {
                    weights[v] = new BoneWeight { boneIndex0 = headIndex, weight0 = 1f };
                }
            }
            if (copy == null)
            {
                continue;
            }
            copy.boneWeights = weights;
            hairSkin = smr;
            hairMesh = mesh;
            hairOnHeadMesh = copy;
            return;
        }
    }

    private void SetHairOnHead(bool onHead)
    {
        if (hairSkin == null || hairOnHeadMesh == null)
        {
            return;
        }
        Mesh want = onHead ? hairOnHeadMesh : hairMesh;
        if (hairSkin.sharedMesh != want)
        {
            hairSkin.sharedMesh = want;
        }
    }

    /// <summary>The ambush starts: the player's view swings onto her and stays there (HoldCameraOnAmbush).</summary>
    private void LockCameraOnAmbush()
    {
        if (playerCamera == null || playerTransform == null)
        {
            return;
        }
        cameraLocked = true;
        cameraLockStart = Time.time;
        cameraLockFrom = playerCamera.transform.rotation;
        // Her real head (the event's face object can be a fixed marker above it, as the Bride's is).
        cameraLockTarget = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
        cameraLockMovement = playerTransform.GetComponent<Movement>();
        if (cameraLockMovement != null)
        {
            cameraLockMovement.DisableCameraControl();
        }
    }

    /// <summary>Turns the player's body (yaw) and camera (pitch), the way Movement turns them, to look at her face.</summary>
    private void HoldCameraOnAmbush()
    {
        if (playerCamera == null || playerTransform == null)
        {
            return;
        }
        Vector3 face = cameraLockTarget != null
            ? cameraLockTarget.position
            : (killerFace != null ? killerFace.position : transform.position + Vector3.up * faceHeightOffset) + Vector3.up * faceLookVerticalOffset;
        Vector3 look = face - playerCamera.transform.position;
        if (look.sqrMagnitude < 0.0001f)
        {
            return;
        }
        float u = ambushCameraTurnTime > 0f ? Smooth01((Time.time - cameraLockStart) / ambushCameraTurnTime) : 1f;
        Vector3 e = Quaternion.Slerp(cameraLockFrom, Quaternion.LookRotation(look), u).eulerAngles;
        float pitch = Mathf.Clamp(e.x > 180f ? e.x - 360f : e.x, -85f, 85f);
        playerTransform.rotation = Quaternion.Euler(0f, e.y, 0f);
        playerCamera.transform.rotation = Quaternion.Euler(pitch, e.y, 0f);
    }

    private void OnDestroy()
    {
        if (hairOnHeadMesh != null)
        {
            Destroy(hairOnHeadMesh);
        }

        // Removed without a kill while it held the player's view: give the view back.
        if (cameraLocked && !hasTriggeredGameOver && cameraLockMovement != null)
        {
            cameraLockMovement.SyncRotationFromCamera();
            cameraLockMovement.EnableCameraControl();
        }
    }

    /// <summary>The jumpscare line's shake and flash.</summary>
    private void AnimateJumpscareDialogue()
    {
        if (jumpscareDialogueTMP != null && jumpscareDialogueShakeIntensity > 0f)
        {
            ApplyJumpscareTextShake();
        }

        // Flash (blink) the line on/off
        if (jumpscareDialogueCanvasGroup != null && jumpscareDialogueFlash)
        {
            float cycle = Mathf.Repeat(Time.unscaledTime * jumpscareDialogueFlashSpeed, 1f);
            float on = cycle < 0.5f ? 1f : 0f;
            jumpscareDialogueCanvasGroup.alpha = Mathf.Lerp(jumpscareDialogueFlashMinAlpha, 1f, on);
        }
    }

    /// <summary>True if solid scenery (not this killer, not the player, not a trigger) is within <paramref name="distance"/>.</summary>
    private bool SceneryAhead(Vector3 origin, Vector3 direction, float distance)
    {
        foreach (RaycastHit hit in Physics.RaycastAll(origin, direction, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (playerTransform != null && hit.collider.transform.IsChildOf(playerTransform)) continue;
            return true;
        }
        return false;
    }

    /// <summary>Closes notes, books and dialogue so nothing sits over the kill.</summary>
    private void CloseOpenUI()
    {
        // Someone kneeling at a headstone stands straight up, so the kill is staged from standing height.
        TombstoneKneel.CancelForTakeover();

        if (ReadableUI.Instance != null && ReadableUI.Instance.IsOpen)
        {
            ReadableUI.Instance.Close();
        }

        SimpleDialogueTrigger.CancelActiveSimpleDialogue();
        DialogueUI dialogueUI = FindObjectOfType<DialogueUI>();
        if (dialogueUI != null && dialogueUI.IsVisible)
        {
            dialogueUI.ClearChoices();
            dialogueUI.Hide();
        }
        DialogueManager dialogueManager = DialogueManager.GetInstance();
        if (dialogueManager != null && dialogueManager.IsDialoguePlaying())
        {
            dialogueManager.ExitDialogueMode();
        }
    }

    private void StartCameraShake()
    {
        currentShakeAmount = shakeIntensity;
        currentShakeDuration = shakeDuration;
        isShaking = true;
    }

    private Vector3 GetKillerFacePosition()
    {
        Vector3 facePos;
        if (killerFace != null)
        {
            facePos = killerFace.position;
            Debug.Log($"KillerNPC FACE DEBUG: Using killerFace '{killerFace.name}' at world pos {facePos}, killer root at {transform.position}, camera at {(playerCamera != null ? playerCamera.transform.position.ToString() : "null")}");
        }
        else
        {
            // Estimate face height if no face transform assigned
            facePos = transform.position + Vector3.up * faceHeightOffset;
            Debug.Log($"KillerNPC FACE DEBUG: No killerFace, using root + faceHeightOffset({faceHeightOffset}) = {facePos}");
        }

        // Apply vertical offset (use negative to look lower on the face)
        facePos.y += faceLookVerticalOffset;
        return facePos;
    }

    private Vector3 FindOpenDirection(Vector3 origin, Vector3 blockedForward)
    {
        float checkDistance = killStopDistance + 0.3f;

        // Try directions in order of preference: behind, left, right, then diagonals
        Vector3[] directionsToTry = new Vector3[]
        {
            -blockedForward,                                                    // Behind (180°)
            Quaternion.Euler(0, 90, 0) * blockedForward,                       // Right (90°)
            Quaternion.Euler(0, -90, 0) * blockedForward,                      // Left (-90°)
            Quaternion.Euler(0, 135, 0) * blockedForward,                      // Back-right (135°)
            Quaternion.Euler(0, -135, 0) * blockedForward,                     // Back-left (-135°)
            Quaternion.Euler(0, 45, 0) * blockedForward,                       // Front-right (45°)
            Quaternion.Euler(0, -45, 0) * blockedForward,                      // Front-left (-45°)
        };

        foreach (Vector3 dir in directionsToTry)
        {
            if (!Physics.Raycast(origin, dir, checkDistance))
            {
                Debug.Log($"KillerNPC: Found open direction, rotating player");
                return dir;
            }
        }

        // No open direction found - return behind as last resort
        Debug.LogWarning("KillerNPC: No open direction found, defaulting to behind player");
        return -blockedForward;
    }

    private void LockCameraOnKiller()
    {
        Vector3 facePosition = GetKillerFacePosition();
        playerCamera.transform.LookAt(facePosition);
    }

    private void ApplyCameraShake()
    {
        if (playerCamera == null)
        {
            return;
        }

        // Get the base rotation looking at the killer's face
        Vector3 facePosition = GetKillerFacePosition();
        Vector3 lookDir = (facePosition - playerCamera.transform.position).normalized;
        Quaternion baseRotation = Quaternion.LookRotation(lookDir);

        // Apply small random shake offset from the base rotation
        Vector3 shakeOffset = new Vector3(
            Random.Range(-currentShakeAmount, currentShakeAmount),
            Random.Range(-currentShakeAmount, currentShakeAmount),
            0
        );

        // Apply shake as offset from base (keeps camera centered on face)
        playerCamera.transform.rotation = baseRotation * Quaternion.Euler(shakeOffset);

        // Keep spotlight pointed at killer during shake
        UpdateSpotlightTarget();

        // Decrease shake over time (use unscaled time for slow-mo)
        currentShakeDuration -= Time.unscaledDeltaTime;
        currentShakeAmount = Mathf.Lerp(0, shakeIntensity, currentShakeDuration / shakeDuration);

        if (currentShakeDuration <= 0)
        {
            isShaking = false;
            currentShakeDuration = 0f;
            currentShakeAmount = 0f;
        }
    }

    private IEnumerator FadeInUI()
    {
        if (gameOverUI == null)
        {
            yield break;
        }

        gameOverUI.gameObject.SetActive(true);
        float startAlpha = 0f;
        float endAlpha = 1f;
        float duration = 1f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            gameOverUI.alpha = Mathf.Lerp(startAlpha, endAlpha, elapsed / duration);
            yield return null;
        }

        gameOverUI.alpha = endAlpha;
    }

    private IEnumerator ShowJumpscareDialogue()
    {
        if (jumpscareDialogueDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(jumpscareDialogueDelay);
        }

        // Create canvas
        GameObject canvasObj = new GameObject("JumpscareDialogue");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
        jumpscareDialogueCanvasGroup = canvasObj.AddComponent<CanvasGroup>();

        // Create text
        GameObject textObj = new GameObject("DialogueText");
        textObj.transform.SetParent(canvasObj.transform, false);

        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        tmp.text = Loc.Tr(jumpscareDialogueText);
        tmp.color = jumpscareDialogueColor;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = true;

        // Font before the outline below: assigning a font resets the material.
        Loc.ApplyFont(tmp, jumpscareDialogueFont != null ? jumpscareDialogueFont : tmp.font, jumpscareDialogueFontSize);

        // White outline via TMP material
        tmp.outlineWidth = 0.2f;
        tmp.outlineColor = Color.white;

        // Position at lower-center of screen
        RectTransform rect = tmp.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.1f, 0.1f);
        rect.anchorMax = new Vector2(0.9f, 0.35f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        jumpscareDialogueTMP = tmp;
        jumpscareDialogueInstance = canvasObj;
    }

    private void FreezePlayer(bool freeze)
    {
        if (playerTransform == null)
        {
            return;
        }

        // Try to disable common player controller components
        CharacterController controller = playerTransform.GetComponent<CharacterController>();
        if (controller != null)
        {
            controller.enabled = !freeze;
        }

        // Disable scripts with Controller or Movement in the name
        MonoBehaviour[] scripts = playerTransform.GetComponents<MonoBehaviour>();
        foreach (MonoBehaviour script in scripts)
        {
            string typeName = script.GetType().Name;
            if (typeName.Contains("Controller") || typeName.Contains("Movement") ||
                typeName.Contains("Player") || typeName.Contains("Input"))
            {
                script.enabled = !freeze;
            }
        }

        // Also check parent for player controller
        if (playerTransform.parent != null)
        {
            scripts = playerTransform.parent.GetComponents<MonoBehaviour>();
            foreach (MonoBehaviour script in scripts)
            {
                string typeName = script.GetType().Name;
                if (typeName.Contains("Controller") || typeName.Contains("Movement") ||
                    typeName.Contains("Player") || typeName.Contains("Input"))
                {
                    script.enabled = !freeze;
                }
            }
        }

        // Also check children (camera rigs, mouse look, etc.)
        scripts = playerTransform.GetComponentsInChildren<MonoBehaviour>();
        foreach (MonoBehaviour script in scripts)
        {
            string typeName = script.GetType().Name;
            if (typeName.Contains("MouseLook") || typeName.Contains("CameraController") ||
                typeName.Contains("Look") || typeName.Contains("Input"))
            {
                script.enabled = !freeze;
            }
        }

        Debug.Log($"KillerNPC: Player {(freeze ? "frozen" : "unfrozen")}");
    }

    private void GroundPlayer()
    {
        if (playerTransform == null)
        {
            return;
        }

        // Raycast down from player to find ground
        RaycastHit hit;
        Vector3 rayStart = playerTransform.position + Vector3.up * 0.5f;

        if (Physics.Raycast(rayStart, Vector3.down, out hit, 10f))
        {
            // Move player to ground level
            CharacterController controller = playerTransform.GetComponent<CharacterController>();
            if (controller != null)
            {
                // Disable controller temporarily to move player directly
                controller.enabled = false;
                playerTransform.position = hit.point;
                controller.enabled = true;
            }
            else
            {
                playerTransform.position = hit.point;
            }

            Debug.Log($"KillerNPC: Player grounded at Y={hit.point.y}");
        }
    }

    private void LockFlashlightOn()
    {
        // Find the flashlight and force it on without playing sound
        SimpleFlashlight flashlight = FindObjectOfType<SimpleFlashlight>();
        if (flashlight != null)
        {
            // Disable the component so player can't toggle it
            flashlight.enabled = false;

            // Directly enable the spotlight without playing sound
            if (flashlight.spotLight != null)
            {
                flashlight.spotLight.enabled = true;
            }

            Debug.Log("KillerNPC: Flashlight locked on (player control disabled)");
        }
    }

    private void LockFlashlightOff()
    {
        SimpleFlashlight flashlight = FindObjectOfType<SimpleFlashlight>();
        if (flashlight != null)
        {
            flashlight.enabled = false;

            if (flashlight.spotLight != null)
            {
                flashlight.spotLight.enabled = false;
            }

            Debug.Log("KillerNPC: Flashlight locked off (player control disabled)");
        }
    }

    private void ApplyJumpscareTextShake()
    {
        jumpscareDialogueTMP.ForceMeshUpdate();
        TMP_TextInfo textInfo = jumpscareDialogueTMP.textInfo;

        for (int i = 0; i < textInfo.characterCount; i++)
        {
            TMP_CharacterInfo charInfo = textInfo.characterInfo[i];
            if (!charInfo.isVisible) continue;

            Vector3[] vertices = textInfo.meshInfo[charInfo.materialReferenceIndex].vertices;
            int vertexIndex = charInfo.vertexIndex;

            float offsetX = Mathf.PerlinNoise((Time.unscaledTime * jumpscareDialogueShakeSpeed) + i * 0.3f, 0f) * 2f - 1f;
            float offsetY = Mathf.PerlinNoise(0f, (Time.unscaledTime * jumpscareDialogueShakeSpeed) + i * 0.3f) * 2f - 1f;
            Vector3 offset = new Vector3(offsetX, offsetY, 0f) * jumpscareDialogueShakeIntensity;

            vertices[vertexIndex + 0] += offset;
            vertices[vertexIndex + 1] += offset;
            vertices[vertexIndex + 2] += offset;
            vertices[vertexIndex + 3] += offset;
        }

        for (int i = 0; i < textInfo.meshInfo.Length; i++)
        {
            textInfo.meshInfo[i].mesh.vertices = textInfo.meshInfo[i].vertices;
            jumpscareDialogueTMP.UpdateGeometry(textInfo.meshInfo[i].mesh, i);
        }
    }

    private void HideCrosshair()
    {
        CrosshairManager crosshair = FindObjectOfType<CrosshairManager>();
        if (crosshair != null)
        {
            crosshair.Hide();
            Debug.Log("KillerNPC: Crosshair hidden");
        }
    }

    private void PointFlashlightAtKiller()
    {
        SimpleFlashlight flashlight = FindObjectOfType<SimpleFlashlight>();
        if (flashlight != null && flashlight.spotLight != null)
        {
            jumpscareSpotlight = flashlight.spotLight;

            // Ensure spotlight is enabled
            jumpscareSpotlight.enabled = true;

            // Apply jumpscare light settings
            jumpscareSpotlight.intensity = jumpscareFlashlightIntensity;
            jumpscareSpotlight.range = jumpscareFlashlightRange;
            jumpscareSpotlight.spotAngle = 60f;

            // Position and point spotlight at killer
            UpdateSpotlightTarget();

            Debug.Log($"KillerNPC: Flashlight pointed at height {flashlightTargetHeight} (intensity: {jumpscareSpotlight.intensity}, range: {jumpscareSpotlight.range})");
        }
    }

    private void UpdateSpotlightTarget()
    {
        if (jumpscareSpotlight == null || playerCamera == null)
        {
            return;
        }

        // Position spotlight at camera position
        jumpscareSpotlight.transform.position = playerCamera.transform.position;

        // Point at killer's configured height
        Vector3 targetPosition = transform.position + Vector3.up * flashlightTargetHeight;
        jumpscareSpotlight.transform.LookAt(targetPosition);
    }

    private IEnumerator SpawnScreenEffect()
    {
        // Wait for delay if specified (using real time since we may be in slow motion)
        if (screenEffectDelay > 0)
        {
            yield return new WaitForSecondsRealtime(screenEffectDelay);
        }

        // Try to intensify VHS effect on camera
        if (playerCamera != null)
        {
            VHSRetroFeature vhsEffect = playerCamera.GetComponent<VHSRetroFeature>();
            if (vhsEffect != null)
            {
                vhsEffect.enabled = true;

                // Apply intensified VHS settings for the kill sequence
                if (intensifyVHSOnKill)
                {
                    vhsEffect.glitchIntensity = killGlitchIntensity;
                    vhsEffect.rgbShiftAmount = killRGBShift;
                    vhsEffect.noiseIntensity = killNoiseIntensity;
                    vhsEffect.scanlineIntensity = killScanlineIntensity;
                    vhsEffect.trackingNoise = killTrackingNoise;
                    Debug.Log($"KillerNPC: VHS effect intensified (glitch: {killGlitchIntensity}, RGB: {killRGBShift}, noise: {killNoiseIntensity})");
                }
                else
                {
                    Debug.Log("KillerNPC: VHS screen effect enabled");
                }
                yield break;
            }
        }

        // Fallback: Instantiate the screen effect prefab
        if (screenEffectPrefab != null)
        {
            GameObject effect = Instantiate(screenEffectPrefab);
            Debug.Log("KillerNPC: Screen effect prefab spawned");
        }
    }

    private void ExecuteGameOver()
    {
        Debug.Log("KillerNPC: Executing game over!");

        // Clean up jumpscare dialogue
        if (jumpscareDialogueInstance != null)
        {
            Destroy(jumpscareDialogueInstance);
        }

        // Show game over UI if available
        if (gameOverUI != null)
        {
            gameOverUI.alpha = 1f;
            gameOverUI.gameObject.SetActive(true);
        }

        // Reset game state before loading new scene
        // GameManager persists across scenes (DontDestroyOnLoad), so reset it here
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ResetAllFlags();
            Debug.Log("KillerNPC: GameManager stats reset");
        }

        // Reset time scale in case slow motion was active
        Time.timeScale = 1f;

        // Endings: unlock it, show the reveal screen, then return to the main menu.
        if (unlocksEnding)
        {
            // Silence whatever the killer is still playing (for the bride that's the loud
            // activation static, since her jumpscareSound is unset) so it doesn't bleed into
            // the reveal screen — the ending should land in silence.
            if (audioSource != null)
            {
                audioSource.Stop();
            }

            EndingFlow.Trigger(endingToUnlock);
            return;
        }

        // Load game over scene if specified
        if (!string.IsNullOrEmpty(gameOverSceneName))
        {
            // A death without an ending: the menu still offers to return to this watch.
            LastDeathSave.RecordDeath(DeathCauses.Night, DeathCauses.CurrentWatch());
            SceneManager.LoadScene(gameOverSceneName);
        }

        // Fire game over event if GameEventsManager exists
        // You can extend this to call a custom game over handler
    }

    /// <summary>
    /// Recursively searches for a child transform by name.
    /// </summary>
    private Transform FindChildRecursive(Transform parent, string childName)
    {
        // Check direct children first
        foreach (Transform child in parent)
        {
            if (child.name == childName)
            {
                return child;
            }

            // Recursively search in this child's children
            Transform found = FindChildRecursive(child, childName);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    // Visualization in editor
    private void OnDrawGizmosSelected()
    {
        // Kill distance (red)
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, killDistance);

        // Activation distance for ambush mode (yellow)
        if (useAmbushMode)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, activationDistance);
        }
    }
}
