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

    [Header("Animazioni gatto - Base Layer")]
    [SerializeField] private string idleState = "Cat_Idle_001";
    [SerializeField] private string stompState = "Cat_stomp";
    [SerializeField] private string afterCaressState = "Cat_after_caress";
    [SerializeField, Min(0.1f)] private float minIdleSeconds = 8f;
    [SerializeField, Min(0.1f)] private float maxIdleSeconds = 20f;
    [SerializeField, Min(0f)] private float blendSeconds = 0.12f;

    private int idleHash, stompHash, afterCaressHash;
    private float idleRemaining = -1f;
    private bool requestedAfterCaress;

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

    private int isPettingHash;
    private VRHandPoseController activeHand;
    private Transform activeAttachPoint;
    private bool isPetting;

    public VRHandPoseController PettingHand =>
        isActiveAndEnabled && isPetting && activeHand != null &&
        activeHand.isActiveAndEnabled && !activeHand.IsHoldingObject &&
        activeHand.IsAttachedTo(activeAttachPoint) ? activeHand : null;

    private Vector3 attachWorldOrigin;
    private float outOfRangeTimer;

    private float currentYaw;
    private float targetYaw;

    private void Awake()
    {
        if (catAnimator != null && catAnimator.runtimeAnimatorController != null)
        {
            string layer = catAnimator.GetLayerName(0) + ".";
            idleHash = ResolveState(layer, idleState);
            stompHash = ResolveState(layer, stompState);
            afterCaressHash = ResolveState(layer, afterCaressState);
        }
        isPettingHash = Animator.StringToHash(isPettingParamName);
    }

    private int ResolveState(string layer, string state)
    {
        int hash = Animator.StringToHash(layer + state);
        if (catAnimator.HasState(0, hash)) return hash;
        Debug.LogWarning("Stato del gatto mancante: " + layer + state, this);
        return 0;
    }

    private void ResetIdle()
    {
        idleRemaining = -1f;
        requestedAfterCaress = false;
    }

    private void UpdateIdle()
    {
        if (catAnimator == null || !catAnimator.isActiveAndEnabled ||
            idleHash == 0 || afterCaressHash == 0 ||
            catAnimator.IsInTransition(0) ||
            catAnimator.GetCurrentAnimatorStateInfo(0).fullPathHash != idleHash)
        {
            ResetIdle();
            return;
        }

        if (requestedAfterCaress) return;
        if (idleRemaining < 0f)
        {
            float min = Mathf.Max(0.1f, minIdleSeconds);
            idleRemaining = Random.Range(min, Mathf.Max(min, maxIdleSeconds));
        }

        idleRemaining -= Time.deltaTime;
        if (idleRemaining > 0f) return;
        requestedAfterCaress = true;
        catAnimator.CrossFadeInFixedTime(afterCaressHash, blendSeconds, 0, 0f);
    }

    private void OnDisable()
    {
        ResetIdle();
        if (isPetting)
        {
            StopPetting(playStomp: false);
        }
    }

    private void LateUpdate()
    {
        if (!isPetting)
        {
            TryFindAndAttachHand();
            if (!isPetting) UpdateIdle();
        }
        else
        {
            UpdateActivePetting();
        }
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
        ResetIdle();
        isPetting = true;
        outOfRangeTimer = 0f;
        attachWorldOrigin = hand.transform.position;

        currentYaw = ComputeYawFromController(hand.transform);
        targetYaw = currentYaw;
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
    }

    private void StopPetting(bool playStomp = true)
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

        if (catAnimator != null)
        {
            catAnimator.SetBool(isPettingHash, false);
            if (playStomp && stompHash != 0 && catAnimator.isActiveAndEnabled)
                catAnimator.CrossFadeInFixedTime(stompHash, blendSeconds, 0, 0f);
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

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, attachDistance);

        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, detachDistance);
    }
}