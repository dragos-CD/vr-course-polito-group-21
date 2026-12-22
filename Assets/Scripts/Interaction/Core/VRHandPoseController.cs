using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Unity.Scripting.LifecycleManagement;

// Elenco delle pose disponibili nell'Animator Controller della mano.
// I valori numerici devono coincidere con il parametro Int "PoseState".
public enum HandPose
{
    Idle = 0,
    Grip = 1,
    Point = 2,
    CrankGrip = 3,
    //Pet = 4    Da implementare se si vuole una posa di carezza per interazioni con animali o simili.
}

// Gestisce le pose animate (via Animator keyframes) e l'aggancio visivo temporaneo del modello 3D della mano a un punto di presa in scena.
// Le mani si registrano automaticamente in ActiveHands appena diventano attive in scena.
[AutoStaticsCleanup]
public partial class VRHandPoseController : MonoBehaviour
{
    private static readonly List<VRHandPoseController> activeHands = new List<VRHandPoseController>();
    public static IReadOnlyList<VRHandPoseController> ActiveHands => activeHands;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetActiveHands()
    {
        activeHands.Clear();
    }

    [Header("Hand Setup")]
    [Tooltip("Spunta solo sul controller destro; lascia spento sul sinistro.")]
    [SerializeField] private bool isRightHand = false;

    [Tooltip("Oggetto figlio che contiene il modello 3D della mano (separato dal controller logico).")]
    [SerializeField] private Transform handVisual;

    [Tooltip("Animator della mano con il parametro Int per cambiare posa.")]
    [SerializeField] private Animator handAnimator;

    [SerializeField] private string poseParameterName = "PoseState";

    public bool IsRightHand => isRightHand;
    public bool IsAttached => currentAttachTarget != null;

    // True se uno qualsiasi degli interactor della mano sta afferrando un XRGrabInteractable o altro interactable.
    public bool IsHoldingObject
    {
        get
        {
            if (selectInteractors == null) return false;
            for (int i = 0; i < selectInteractors.Length; i++)
            {
                if (selectInteractors[i] != null && selectInteractors[i].hasSelection)
                    return true;
            }
            return false;
        }
    }

    // True se la mano è già agganciata a un punto di presa o sta tenendo un oggetto.
    public bool IsBusy => IsAttached || IsHoldingObject;

    private int poseParamHash;
    private Transform originalParent;
    private Vector3 originalLocalPos;
    private Quaternion originalLocalRot;
    private Vector3 originalLocalScale;

    private Transform currentAttachTarget;
    private IXRSelectInteractor[] selectInteractors;

    private void Awake()
    {
        poseParamHash = Animator.StringToHash(poseParameterName);
        selectInteractors = GetComponentsInChildren<IXRSelectInteractor>(true);

        if (handVisual != null)
        {
            originalParent = handVisual.parent;
            originalLocalPos = handVisual.localPosition;
            originalLocalRot = handVisual.localRotation;
            originalLocalScale = handVisual.localScale;
        }
    }

    private void OnEnable()
    {
        if (!activeHands.Contains(this))
            activeHands.Add(this);
    }

    private void OnDisable()
    {
        activeHands.Remove(this);
    }

    public bool IsAttachedTo(Transform target)
    {
        return currentAttachTarget != null && currentAttachTarget == target;
    }

    /// <summary>
    /// Aggiorna il parametro dell'Animator per far transitare i keyframe verso la posa richiesta.
    /// </summary>
    public void SetPose(HandPose pose)
    {
        if (handAnimator != null)
        {
            handAnimator.SetInteger(poseParamHash, (int)pose);
        }
    }

    // Aggancia la mano al punto di presa dell'oggetto afferrato.
    public void AttachTo(Transform targetAttach, bool preserveHandYRotation = false, Transform yOrbitPivot = null)
    {
        if (handVisual == null || targetAttach == null) return;

        float handYBeforeGrip = handVisual.eulerAngles.y;

        handVisual.SetParent(targetAttach, true);
        handVisual.position = targetAttach.position;
        handVisual.rotation = targetAttach.rotation;
        currentAttachTarget = targetAttach;

        if (preserveHandYRotation)
        {
            if (yOrbitPivot != null)
            {
                float deltaY = Mathf.DeltaAngle(targetAttach.eulerAngles.y, handYBeforeGrip);
                handVisual.RotateAround(yOrbitPivot.position, Vector3.up, deltaY);
            }
            else
            {
                Vector3 attachEuler = targetAttach.eulerAngles;
                handVisual.rotation = Quaternion.Euler(attachEuler.x, handYBeforeGrip, attachEuler.z);
            }
        }
    }
    // Aggancia la mano al punto di presa e la fa orbitare attorno a yOrbitPivot
    // in modo che il polso risulti orientato verso faceTarget (es. la Main Camera).
    public void AttachToFacing(Transform targetAttach, Transform yOrbitPivot, Transform faceTarget, float yawOffset = 0f)
    {
        if (handVisual == null || targetAttach == null) return;

        handVisual.SetParent(targetAttach, true);
        handVisual.position = targetAttach.position;
        handVisual.rotation = targetAttach.rotation;
        currentAttachTarget = targetAttach;

        if (yOrbitPivot == null || faceTarget == null) return;

        // Vettore orizzontale dal giocatore verso la corda (ignora la differenza di altezza)
        Vector3 desiredDir = Vector3.ProjectOnPlane(yOrbitPivot.position - faceTarget.position, Vector3.up);

        // Fallback se il giocatore ha la testa esattamente sulla verticale della corda
        if (desiredDir.sqrMagnitude < 0.0001f)
        {
            desiredDir = Vector3.ProjectOnPlane(faceTarget.forward, Vector3.up);
        }

        // Direzione orizzontale di riferimento di Cord_Handle (freccia blu +Z)
        Vector3 referenceDir = Vector3.ProjectOnPlane(yOrbitPivot.forward, Vector3.up);
        if (referenceDir.sqrMagnitude < 0.0001f)
        {
            referenceDir = Vector3.forward;
        }

        if (desiredDir.sqrMagnitude >= 0.0001f)
        {
            float deltaY = Vector3.SignedAngle(referenceDir, desiredDir, Vector3.up) + yawOffset;
            handVisual.RotateAround(yOrbitPivot.position, Vector3.up, deltaY);
        }
    }

    // Riporta la mano al controller nella sua posizione originale.
    public void Detach()
    {
        currentAttachTarget = null;
        if (handVisual == null) return;

        handVisual.SetParent(originalParent, worldPositionStays: false);

        handVisual.localPosition = originalLocalPos;
        handVisual.localRotation = originalLocalRot;
        handVisual.localScale = originalLocalScale;
    }
}