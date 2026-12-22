using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Limita la raccolta a distanza di un XRGrabInteractable entro maxGrabDistance
/// e accende/spegne di scatto il GameObject figlio dedicato al bordo (outline)
/// solo quando una mano lo punta entro distanza o entra nell'area di presa ravvicinata.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class VRGrabbableHighlight : MonoBehaviour, IXRHoverFilter, IXRSelectFilter
{
    [Header("Grab Distance")]
    [Tooltip("Distanza massima in metri dalla mano per evidenziare e raccogliere l'oggetto.")]
    [SerializeField] private float maxGrabDistance = 2.0f;

    [Tooltip("Opzionale: collider principale dell'oggetto per misurare la distanza dal bordo più vicino.")]
    [SerializeField] private Collider distanceReferenceCollider;

    [Header("Outline Child")]
    [Tooltip("Trascina qui il GameObject figlio dedicato al bordo (con il materiale MAT_GrabOutline).")]
    [SerializeField] private GameObject outlineObject;

    [Header("Debug")]
    [Tooltip("Se attivo, stampa in Console quale interactor sta attivando/disattivando l'outline.")]
    [SerializeField] private bool logHoverDebug = false;

    private XRGrabInteractable grabInteractable;

    public bool canProcess => isActiveAndEnabled;

    private void Awake()
    {
        grabInteractable = GetComponent<XRGrabInteractable>();

        if (distanceReferenceCollider == null)
            distanceReferenceCollider = GetComponent<Collider>() ?? GetComponentInChildren<Collider>();
    }

    private void OnEnable()
    {
        grabInteractable.hoverFilters.Add(this);
        grabInteractable.selectFilters.Add(this);

        grabInteractable.hoverEntered.AddListener(OnInteractionStateChanged);
        grabInteractable.hoverExited.AddListener(OnInteractionStateChanged);
        grabInteractable.selectEntered.AddListener(OnInteractionStateChanged);
        grabInteractable.selectExited.AddListener(OnInteractionStateChanged);

        SetOutlineActive(false);
    }

    private void OnDisable()
    {
        grabInteractable.hoverFilters.Remove(this);
        grabInteractable.selectFilters.Remove(this);

        grabInteractable.hoverEntered.RemoveListener(OnInteractionStateChanged);
        grabInteractable.hoverExited.RemoveListener(OnInteractionStateChanged);
        grabInteractable.selectEntered.RemoveListener(OnInteractionStateChanged);
        grabInteractable.selectExited.RemoveListener(OnInteractionStateChanged);

        SetOutlineActive(false);
    }

    public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable)
    {
        return IsValidHandInteractor(interactor) && IsWithinGrabDistance(interactor);
    }

    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        if (!IsValidHandInteractor(interactor))
            return false;

        if (grabInteractable.isSelected && grabInteractable.interactorsSelecting.Contains(interactor))
            return true;

        return IsWithinGrabDistance(interactor);
    }

    private bool IsValidHandInteractor(IXRInteractor interactor)
    {
        if (interactor == null) return false;

        // Ignora il Gaze Interactor della testa/occhi così guardare l'oggetto non accende l'outline
        if (interactor is XRGazeInteractor) return false;

        return true;
    }

    private bool IsWithinGrabDistance(IXRInteractor interactor)
    {
        Vector3 handPos = interactor.transform.position;
        Vector3 closestPoint = distanceReferenceCollider != null
            ? distanceReferenceCollider.bounds.ClosestPoint(handPos)
            : transform.position;

        return Vector3.Distance(handPos, closestPoint) <= maxGrabDistance;
    }

    private void OnInteractionStateChanged(BaseInteractionEventArgs args)
    {
        bool hasValidHover = false;

        foreach (IXRHoverInteractor hoveringInteractor in grabInteractable.interactorsHovering)
        {
            if (IsValidHandInteractor(hoveringInteractor))
            {
                hasValidHover = true;

                if (logHoverDebug)
                    Debug.Log($"[VRGrabbableHighlight] Hover attivo su {name} da: {hoveringInteractor.transform.name}", this);

                break;
            }
        }

        bool shouldHighlight = hasValidHover && !grabInteractable.isSelected;
        SetOutlineActive(shouldHighlight);
    }

    private void SetOutlineActive(bool active)
    {
        if (outlineObject != null && outlineObject.activeSelf != active)
        {
            outlineObject.SetActive(active);
        }
    }
}