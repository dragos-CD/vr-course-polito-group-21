using UnityEngine;
using UnityEngine.Audio;

// Place on PettingZone. Run after CatPettingController has updated the pivot.
[DefaultExecutionOrder(500), DisallowMultipleComponent]
public sealed class CatAudioController : MonoBehaviour
{
    [SerializeField] Animator catAnimator;
    [SerializeField] Transform handOrbitPivot;
    [SerializeField] AudioMixerGroup output;
    [SerializeField] AudioClip purr, petting01, petting02, scratch, trill01, trill02, meow;

    [Header("Animation cues (0 = start, 1 = end)")]
    [SerializeField] string scratchState = "Cat_after_caress";
    [SerializeField, Range(0, 1)] float scratchAt = 0.15f;
    [SerializeField] string trillState = "Cat_stomp";
    [SerializeField, Range(0, 1)] float trillAt = 0.15f;
    [Header("Timing")]
    [SerializeField, Min(0)] float purrTail = 3f;
    [SerializeField, Min(0)] float minIdle = 45f, maxIdle = 120f;
    [SerializeField, Min(0)] float minSpeed = 25f;
    [Header("Levels")]
    [SerializeField, Range(0, 1)]
    float purrLevel = .45f, rubLevel = .28f,
        scratchLevel = .35f, trillLevel = .55f, meowLevel = .45f;

    AudioSource motor, rub, voice, claws;

    // Normalized fade of the purr loop, independent of other cat sounds.
    public float PurrStrength => isActiveAndEnabled && motor != null &&
        motor.isPlaying && !motor.mute && purrLevel > 0f
        ? Mathf.Clamp01(motor.volume / purrLevel) : 0f;
    static readonly int Pet = Animator.StringToHash("IsPetting");
    static readonly int Idle = Animator.StringToHash("Cat_Idle_001");
    int lastState, scratchHash, trillHash;
    bool wasPetting, didScratch, didTrill, idle;
    float lastYaw, tail, wait;

#if UNITY_EDITOR
    void Reset()
    {
        catAnimator = GetComponentInParent<Animator>();
        handOrbitPivot = transform.Find("HandOrbitPivot");
        AudioClip Load(string suffix) => UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(
            "Assets/Audio/SFX/Cat/Cat_" + suffix + ".wav");
        purr = Load("Purr_Loop");
        petting01 = Load("Petting_01");
        petting02 = Load("Petting_02");
        scratch = Load("Scratch_01");
        trill01 = Load("Trill_01");
        trill02 = Load("Trill_02");
        meow = Load("Meow_01");
        var mixer = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioMixer>(
            "Assets/Audio/Mixers/WhitechapelAudioMixer.mixer");
        if (mixer != null)
            foreach (var group in mixer.FindMatchingGroups("SFX/Cat"))
                if (group.name == "Cat") output = group;
    }
#endif

    AudioSource Make(float distance)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.outputAudioMixerGroup = output;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = .3f;
        source.maxDistance = distance;
        return source;
    }

    void Awake()
    {
        if (!catAnimator || !handOrbitPivot || !output || !purr || !petting01 ||
            !petting02 || !scratch || !trill01 || !trill02 || !meow)
        {
            Debug.LogError("CatAudioController: assign Animator, pivot, mixer group and all seven clips.", this);
            enabled = false;
            return;
        }
        motor = Make(2.5f);
        motor.loop = true;
        motor.clip = purr;
        motor.volume = 0;
        rub = Make(1.6f);
        voice = Make(8f);
        claws = Make(2.5f);
    }

    void OnEnable()
    {
        lastState = 0;
        scratchHash = Animator.StringToHash(scratchState);
        trillHash = Animator.StringToHash(trillState);
        tail = 0;
        wasPetting = idle = didScratch = didTrill = false;
    }

    void OnDisable()
    {
        if (motor) { motor.Stop(); motor.volume = 0; }
        if (rub) rub.Stop();
        if (voice) voice.Stop();
        if (claws) claws.Stop();
    }

    static void Play(AudioSource source, AudioClip clip, float volume)
    {
        source.clip = clip;
        source.volume = volume;
        source.Play();
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0) return;
        bool pet = catAnimator.GetBool(Pet);
        float yaw = handOrbitPivot.localEulerAngles.y;
        float speed = Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) / dt;
        lastYaw = yaw;
        if (pet && !wasPetting) { voice.Stop(); claws.Stop(); }
        if (!pet && wasPetting) rub.Stop();
        tail = pet ? purrTail : Mathf.Max(0, tail - dt);
        bool audible = pet || tail > 0;
        if (audible && !motor.isPlaying) motor.Play();
        motor.volume = Mathf.MoveTowards(motor.volume, audible ? purrLevel : 0f, dt);
        if (!audible && motor.volume == 0 && motor.isPlaying) motor.Stop();

        if (pet && wasPetting && speed > minSpeed && !rub.isPlaying)
        {
            float strength = Mathf.InverseLerp(minSpeed, 220f, speed);
            rub.pitch = Mathf.Lerp(.95f, 1.08f, strength);
            Play(rub, Random.value < .5f ? petting01 : petting02,
                rubLevel * Mathf.Lerp(.45f, 1f, strength));
        }
        wasPetting = pet;

        bool blending = catAnimator.IsInTransition(0);
        var state = blending ? catAnimator.GetNextAnimatorStateInfo(0)
                             : catAnimator.GetCurrentAnimatorStateInfo(0);
        int id = state.shortNameHash;
        if (lastState != id)
        {
            lastState = id;
            didScratch = didTrill = false;
        }
        if (pet) didScratch = didTrill = true;
        if (!pet && id == scratchHash && !didScratch && state.normalizedTime >= scratchAt)
        {
            didScratch = true;
            Play(claws, scratch, scratchLevel);
        }
        if (!pet && id == trillHash && !didTrill && state.normalizedTime >= trillAt)
        {
            didTrill = true;
            Play(voice, Random.value < .5f ? trill01 : trill02, trillLevel);
        }

        bool resting = !pet && !blending && id == Idle && !motor.isPlaying && !claws.isPlaying;
        if (!resting) { idle = false; return; }
        if (!idle)
        {
            idle = true;
            wait = Random.Range(minIdle, Mathf.Max(minIdle, maxIdle));
        }
        wait -= dt;
        if (wait <= 0 && !voice.isPlaying)
        {
            Play(voice, meow, meowLevel);
            idle = false;
        }
    }
}