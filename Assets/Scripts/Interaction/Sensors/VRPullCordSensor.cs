using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRBaseInteractable))]
public class VRPullCordSensor : BaseSensor
{
    [Header("3D Cord Stretch")]
    [Tooltip("Oggetto vuoto posizionato in cima alla corda (dove entra nella lampada) che contiene la mesh del filo.")]
    [SerializeField] private Transform cordStretchAnchor;

    [Header("Hand Attach Points (figli di Cord_Handle)")]
    [SerializeField] private Transform leftHandAttach;
    [SerializeField] private Transform rightHandAttach;

    [Header("Pull Settings (in metri)")]
    [Tooltip("Allungamento massimo verso il basso (es. 0.12 = 12 cm).")]
    [SerializeField] private float maxPullDistance = 0.12f;

    [Tooltip("Distanza di tirata per far scattare la luce (minore di Max Pull Distance).")]
    [SerializeField] private float triggerDistance = 0.08f;

    [Tooltip("Velocità con cui la corda torna alla lunghezza originale al rilascio.")]
    [SerializeField] private float returnSpeed = 10f;

    [Header("Hand Orientation")]
    [Tooltip("Opzionale: riferimento alla testa del giocatore (Main Camera). Se vuoto usa Camera.main.")]
    [SerializeField] private Transform playerHead;

    [Tooltip("Offset in gradi attorno a Y se gli AttachPoint guardano una direzione diversa dal +Z di Cord_Handle (es. 0, 90, -90, 180).")]
    [Range(-180f, 180f)]
    [SerializeField] private float facePlayerYawOffset = 0f;

    private XRBaseInteractable interactable;
    private Vector3 restLocalPosition;
    private Vector3 cordInitialScale;
    private float restCordLength;

    private bool isGrabbed;
    private bool hasTriggeredThisPull;
    private Transform grabbingInteractor;
    private Vector3 grabStartHandPos;
    private VRHandPoseController currentHand;

    private void Awake()
    {
        interactable = GetComponent<XRBaseInteractable>();
        restLocalPosition = transform.localPosition;

        if (cordStretchAnchor != null)
        {
            cordInitialScale = cordStretchAnchor.localScale;
            // Misura automaticamente la lunghezza iniziale tra cima della corda e pomello.
            restCordLength = Vector3.Distance(cordStretchAnchor.position, transform.position);
        }
    }

    private void OnEnable()
    {
        interactable.selectEntered.AddListener(OnGrabbed);
        interactable.selectExited.AddListener(OnReleased);
    }

    private void OnDisable()
    {
        interactable.selectEntered.RemoveListener(OnGrabbed);
        interactable.selectExited.RemoveListener(OnReleased);
        ReleaseHandVisual();
    }

    private void OnGrabbed(SelectEnterEventArgs args)
    {
        isGrabbed = true;
        hasTriggeredThisPull = false;

        grabbingInteractor = args.interactorObject.transform;
        grabStartHandPos = grabbingInteractor.position;

        currentHand = grabbingInteractor.GetComponentInParent<VRHandPoseController>();
        if (currentHand != null)
        {
            currentHand.SetPose(HandPose.Grip);
            Transform targetAttach = currentHand.IsRightHand ? rightHandAttach : leftHandAttach;
            Transform headTarget = playerHead != null ? playerHead : (Camera.main != null ? Camera.main.transform : null);

            currentHand.AttachToFacing(targetAttach, transform, headTarget, facePlayerYawOffset);
        }
    }

    private void OnReleased(SelectExitEventArgs args)
    {
        isGrabbed = false;
        grabbingInteractor = null;
        ReleaseHandVisual();
    }

    private void Update()
    {
        if (isGrabbed && grabbingInteractor != null)
        {
            Vector3 pullAxis = transform.parent != null ? -transform.parent.up : Vector3.down;
            float pullAmount = Vector3.Dot(grabbingInteractor.position - grabStartHandPos, pullAxis);
            pullAmount = Mathf.Clamp(pullAmount, 0f, maxPullDistance);

            transform.localPosition = restLocalPosition + Vector3.down * pullAmount;

            if (!hasTriggeredThisPull && pullAmount >= triggerDistance)
            {
                hasTriggeredThisPull = true;
                SendSignal();
            }
        }
        else
        {
            transform.localPosition = Vector3.Lerp(
                transform.localPosition,
                restLocalPosition,
                Time.deltaTime * returnSpeed
            );
        }
    }

    // Calcola il rapporto di allungamento e scala Cord_StretchAnchor solo lungo Y così il filo resta incollato sia in cima alla lampada sia al pomello in basso.
    private void LateUpdate()
    {
        if (cordStretchAnchor != null && restCordLength > 0.0001f)
        {
            float currentLength = Vector3.Distance(cordStretchAnchor.position, transform.position);
            float stretchRatio = currentLength / restCordLength;

            cordStretchAnchor.localScale = new Vector3(
                cordInitialScale.x,
                cordInitialScale.y * stretchRatio,
                cordInitialScale.z
            );
        }
    }

    private void ReleaseHandVisual()
    {
        if (currentHand != null)
        {
            currentHand.Detach();
            currentHand.SetPose(HandPose.Idle);
            currentHand = null;
        }
    }
}