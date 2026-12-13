using UnityEngine;

/// <summary>
/// Elenco delle pose disponibili nell'Animator Controller della mano.
/// I valori numerici devono coincidere con il parametro Int "PoseState".
/// </summary>
public enum HandPose
{
    Idle = 0,
    Grip = 1,
    Point = 2,
    CrankGrip = 3
}




// Gestisce le pose animate (via Animator keyframes) e l'aggancio visivo temporaneo del modello 3D della mano a un punto di presa in scena (es. corda, manovella).
// 
// COME USARLO:
// 1. Aggiungilo su Left Controller e Right Controller nella Prefab Variant di XR Origin.
// 2. Spunta "Is Right Hand" solo sul controller destro.
// 3. Trascina il GameObject figlio del modello 3D della mano in "Hand Visual" e il suo componente Animator in "Hand Animator".

public class VRHandPoseController : MonoBehaviour
{
    [Header("Hand Setup")]
    [Tooltip("Spunta solo sul controller destro; lascia spento sul sinistro.")]
    [SerializeField] private bool isRightHand = false;

    [Tooltip("Oggetto figlio che contiene il modello 3D della mano (separato dal controller logico).")]
    [SerializeField] private Transform handVisual;

    [Tooltip("Animator della mano con il parametro Int per cambiare posa.")]
    [SerializeField] private Animator handAnimator;

    [SerializeField] private string poseParameterName = "PoseState";

    public bool IsRightHand => isRightHand;

    private int poseParamHash;
    private Transform originalParent;
    private Vector3 originalLocalPos;
    private Quaternion originalLocalRot;
    private Vector3 originalLocalScale;

    private void Awake()
    {
        poseParamHash = Animator.StringToHash(poseParameterName);

        if (handVisual != null)
        {
            originalParent = handVisual.parent;
            originalLocalPos = handVisual.localPosition;
            originalLocalRot = handVisual.localRotation;
            originalLocalScale = handVisual.localScale;
        }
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

    /// <summary>
    /// Aggancia temporaneamente la mano visiva al punto di presa dell'oggetto afferrato.
    /// </summary>
    public void AttachTo(Transform targetAttach, bool preserveHandYRotation = false, Transform yOrbitPivot = null)
    {
        if (handVisual == null || targetAttach == null) return;

        // Salva la rotazione Y della mano PRIMA di agganciarla al nuovo padre
        float handYBeforeGrip = handVisual.eulerAngles.y;

        // Aggancia la mano nella posa base del punto di presa
        handVisual.SetParent(targetAttach, true);
        handVisual.position = targetAttach.position;
        handVisual.rotation = targetAttach.rotation;

        if (preserveHandYRotation)
        {
            if (yOrbitPivot != null)
            {
                // Ruota la mano (rotazione + eventuale offset del polso) attorno all'asse Y del pomolo:
                // X e Z restano quelli di targetAttach, Y diventa esattamente handYBeforeGrip
                float deltaY = Mathf.DeltaAngle(targetAttach.eulerAngles.y, handYBeforeGrip);
                handVisual.RotateAround(yOrbitPivot.position, Vector3.up, deltaY);
            }
            else
            {
                // Mantiene ferma la posizione di targetAttach e sostituisce solo la Y della rotazione
                Vector3 attachEuler = targetAttach.eulerAngles;
                handVisual.rotation = Quaternion.Euler(attachEuler.x, handYBeforeGrip, attachEuler.z);
            }
        }
    }

    /// <summary>
    /// Riporta la mano visiva al controller nella sua posizione originale.
    /// </summary>
    public void Detach()
    {
        if (handVisual == null) return;

        handVisual.SetParent(originalParent, worldPositionStays: false);

        handVisual.localPosition = originalLocalPos;
        handVisual.localRotation = originalLocalRot;
        handVisual.localScale = originalLocalScale;
    }
}