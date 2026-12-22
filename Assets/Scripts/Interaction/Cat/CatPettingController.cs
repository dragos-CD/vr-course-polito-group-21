using UnityEngine;

public class CatPettingController : MonoBehaviour
{
    [Header("Riferimenti Rig & Mani")]
    [Tooltip("Pivot figlio di questo oggetto che ruota solo sull'asse locale Y.")]
    [SerializeField] private Transform handOrbitPivot;

    [Tooltip("Punto di aggancio calibrato per la mano sinistra (figlio di handOrbitPivot).")]
    [SerializeField] private Transform leftHandAttach;

    [Tooltip("Punto di aggancio calibrato per la mano destra (figlio di handOrbitPivot).")]
    [SerializeField] private Transform rightHandAttach;

    [SerializeField] private HandPose petHandPose = HandPose.Idle;  //!!!Mettere posa nuova per Pet

    [Header("Animator Gatto")]
    [SerializeField] private Animator catAnimator;
    [SerializeField] private string isPettingParamName = "IsPetting";

    [Header("Distanze & Anti-Sgancio (Isteresi)")]
    [Tooltip("Distanza entro la quale la mano si aggancia alla testa del gatto (in metri).")]
    [SerializeField] private float attachDistance = 0.12f;

    [Tooltip("Distanza oltre la quale la mano si stacca (deve essere ben maggiore di attachDistance).")]
    [SerializeField] private float detachDistance = 0.22f;

    [Tooltip("Tempo di tolleranza fuori soglia prima di staccare, per assorbire micro-movimenti.")]
    [SerializeField] private float detachGraceTime = 0.12f;

    [Header("Rotazione Mano su Asse Y")]
    [Tooltip("Offset in gradi (es. 0, 90, -90 o 180) se la mano punta al contrario rispetto al controller.")]
    [SerializeField] private float yawOffset = 0f;

    [Tooltip("Raggio minimo sul piano XZ dal centro per evitare scatti quando il controller è esattamente sopra il pivot.")]
    [SerializeField] private float minDirectionRadius = 0.025f;

    [Tooltip("Velocità di interpolazione della rotazione Y della mano.")]
    [SerializeField] private float rotationSmoothSpeed = 14f;

    [Header("Audio - Fusa del Gatto")]
    [SerializeField] private AudioSource purrAudioSource;
    [SerializeField, Range(0f, 1f)] private float purrMaxVolume = 0.8f;
    [SerializeField] private float purrFadeSpeed = 2.5f;

    [Header("Audio - Feedback Rotazione Mano")]
    [SerializeField] private AudioSource rubAudioSource;
    [SerializeField, Range(0f, 1f)] private float rubMaxVolume = 0.6f;
    [Tooltip("Velocità angolare minima (gradi/sec) per iniziare a sentire il suono della carezza.")]
    [SerializeField] private float minAngularSpeedForRub = 25f;
    [Tooltip("Velocità angolare (gradi/sec) alla quale il suono raggiunge volume e pitch massimi.")]
    [SerializeField] private float maxAngularSpeedForRub = 220f;
    [SerializeField] private float rubMinPitch = 0.9f;
    [SerializeField] private float rubMaxPitch = 1.15f;
    [SerializeField] private float rubAudioSmoothSpeed = 8f;

    private int isPettingHash;
    private VRHandPoseController activeHand;
    private Transform activeAttachPoint;
    private bool isPetting;

    private Vector3 attachWorldOrigin;
    private float outOfRangeTimer;

    private float currentYaw;
    private float targetYaw;
    private float previousYaw;
    private float currentAngularSpeed;

    private void Awake()
    {
        isPettingHash = Animator.StringToHash(isPettingParamName);

        SetupLoopAudio(purrAudioSource);
        SetupLoopAudio(rubAudioSource);
    }

    private void OnDisable()
    {
        if (isPetting)
        {
            StopPetting();
        }
    }

    private void LateUpdate()
    {
        if (!isPetting)
        {
            TryFindAndAttachHand();
        }
        else
        {
            UpdateActivePetting();
        }

        UpdateAudio();
    }

    private void TryFindAndAttachHand()
    {
        var hands = VRHandPoseController.ActiveHands;
        if (hands.Count == 0) return;

        VRHandPoseController closestHand = null;
        float closestSqrDist = attachDistance * attachDistance;
        Vector3 anchorPos = transform.position;

        for (int i = 0; i < hands.Count; i++)
        {
            VRHandPoseController hand = hands[i];
            if (hand == null || !hand.isActiveAndEnabled || hand.IsBusy)
                continue;

            float sqrDist = (hand.transform.position - anchorPos).sqrMagnitude;
            if (sqrDist <= closestSqrDist)
            {
                closestSqrDist = sqrDist;
                closestHand = hand;
            }
        }

        if (closestHand != null)
        {
            StartPetting(closestHand);
        }
    }

    private void StartPetting(VRHandPoseController hand)
    {
        Transform attachPoint = hand.IsRightHand ? rightHandAttach : leftHandAttach;
        if (attachPoint == null || handOrbitPivot == null) return;

        activeHand = hand;
        activeAttachPoint = attachPoint;
        isPetting = true;
        outOfRangeTimer = 0f;
        attachWorldOrigin = hand.transform.position;

        currentYaw = ComputeYawFromController(hand.transform);
        targetYaw = currentYaw;
        previousYaw = currentYaw;
        currentAngularSpeed = 0f;
        handOrbitPivot.localRotation = Quaternion.Euler(0f, currentYaw, 0f);

        activeHand.AttachTo(activeAttachPoint, preserveHandYRotation: false);
        activeHand.SetPose(petHandPose);

        if (catAnimator != null)
        {
            catAnimator.SetBool(isPettingHash, true);
        }
    }

    private void UpdateActivePetting()
    {
        if (activeHand == null
            || !activeHand.isActiveAndEnabled
            || activeHand.IsHoldingObject
            || !activeHand.IsAttachedTo(activeAttachPoint))
        {
            StopPetting();
            return;
        }

        Vector3 controllerPos = activeHand.transform.position;
        float distToHead = Vector3.Distance(controllerPos, transform.position);
        float distToOrigin = Vector3.Distance(controllerPos, attachWorldOrigin);
        float effectiveDist = Mathf.Min(distToHead, distToOrigin);

        if (effectiveDist > detachDistance)
        {
            outOfRangeTimer += Time.deltaTime;
            if (outOfRangeTimer >= detachGraceTime)
            {
                StopPetting();
                return;
            }
        }
        else
        {
            outOfRangeTimer = 0f;
        }

        targetYaw = ComputeYawFromController(activeHand.transform);

        float smoothFactor = 1f - Mathf.Exp(-rotationSmoothSpeed * Time.deltaTime);
        currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, smoothFactor);
        handOrbitPivot.localRotation = Quaternion.Euler(0f, currentYaw, 0f);

        float deltaAngle = Mathf.Abs(Mathf.DeltaAngle(previousYaw, currentYaw));
        currentAngularSpeed = Time.deltaTime > 0f ? deltaAngle / Time.deltaTime : 0f;
        previousYaw = currentYaw;
    }

    private void StopPetting()
    {
        if (activeHand != null && activeHand.IsAttachedTo(activeAttachPoint))
        {
            activeHand.Detach();
            activeHand.SetPose(HandPose.Idle);
        }

        activeHand = null;
        activeAttachPoint = null;
        isPetting = false;
        outOfRangeTimer = 0f;
        currentAngularSpeed = 0f;

        if (catAnimator != null)
        {
            catAnimator.SetBool(isPettingHash, false);
        }
    }

    private float ComputeYawFromController(Transform controllerTransform)
    {
        Vector3 localOffset = Quaternion.Inverse(transform.rotation) * (controllerTransform.position - transform.position);
        Vector2 planarPos = new Vector2(localOffset.x, localOffset.z);

        if (planarPos.sqrMagnitude >= minDirectionRadius * minDirectionRadius)
        {
            return Mathf.Atan2(planarPos.x, planarPos.y) * Mathf.Rad2Deg + yawOffset;
        }

        // Fallback morbido quando il controller è esattamente sopra il centro della testa
        Vector3 localBack = Quaternion.Inverse(transform.rotation) * (-controllerTransform.forward);
        return Mathf.Atan2(localBack.x, localBack.z) * Mathf.Rad2Deg + yawOffset;
    }

    private void UpdateAudio()
    {
        if (purrAudioSource != null)
        {
            float targetVol = isPetting ? purrMaxVolume : 0f;
            if (targetVol > 0f && !purrAudioSource.isPlaying)
                purrAudioSource.Play();

            purrAudioSource.volume = Mathf.MoveTowards(purrAudioSource.volume, targetVol, purrFadeSpeed * Time.deltaTime);

            if (!isPetting && purrAudioSource.isPlaying && purrAudioSource.volume <= 0.001f)
                purrAudioSource.Pause();
        }

        if (rubAudioSource != null)
        {
            float targetVol = 0f;
            float targetPitch = rubMinPitch;

            if (isPetting && currentAngularSpeed > minAngularSpeedForRub)
            {
                float normalizedSpeed = Mathf.InverseLerp(minAngularSpeedForRub, maxAngularSpeedForRub, currentAngularSpeed);
                targetVol = normalizedSpeed * rubMaxVolume;
                targetPitch = Mathf.Lerp(rubMinPitch, rubMaxPitch, normalizedSpeed);
            }

            if (targetVol > 0.005f && !rubAudioSource.isPlaying)
                rubAudioSource.Play();

            float smooth = 1f - Mathf.Exp(-rubAudioSmoothSpeed * Time.deltaTime);
            rubAudioSource.volume = Mathf.Lerp(rubAudioSource.volume, targetVol, smooth);
            rubAudioSource.pitch = Mathf.Lerp(rubAudioSource.pitch, targetPitch, smooth);

            if (rubAudioSource.isPlaying && rubAudioSource.volume <= 0.002f && targetVol <= 0f)
                rubAudioSource.Pause();
        }
    }

    private void SetupLoopAudio(AudioSource source)
    {
        if (source == null) return;
        source.playOnAwake = false;
        source.loop = true;
        source.volume = 0f;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, attachDistance);

        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, detachDistance);
    }
}