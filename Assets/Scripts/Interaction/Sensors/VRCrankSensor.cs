using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRBaseInteractable))]
public class VRCrankSensor : BaseSensor
{
    [Header("Crank Setup")]
    [SerializeField] private Transform crankPivot;

    [Header("Hand Attach Points")]
    [SerializeField] private Transform leftHandAttach;
    [SerializeField] private Transform rightHandAttach;

    [Header("Rotation Settings")]
    [SerializeField, Min(0.1f)]
    private float requiredTurns = 3f;

    [Header("Feedback")]
    [SerializeField] private CrankFeedback crankFeedback;

    [SerializeField, Min(0.1f)]
    private float stopTurns = 1f;

    [SerializeField]
    private bool reverseDirection = false;

    [SerializeField, Min(0.001f)]
    private float minimumRadius = 0.015f;

    private XRBaseInteractable interactable;
    private Transform grabbingInteractor;
    private VRHandPoseController currentHand;

    private Quaternion initialRotation;
    private Vector3 previousDirection;

    private float accumulatedRotation;
    private float accumulatedReverseRotation;
    private float crankAngle;

    private bool isGrabbed;
    private bool hasPreviousDirection;
    private bool isPlaying;

    private void Awake()
    {
        interactable = GetComponent<XRBaseInteractable>();

        if (crankPivot != null)
            initialRotation = crankPivot.localRotation;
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

        ReleaseHand();
    }

    private void OnGrabbed(SelectEnterEventArgs args)
    {
        if (crankPivot == null)
            return;

        grabbingInteractor = args.interactorObject.transform;
        isGrabbed = true;

        currentHand = grabbingInteractor
            .GetComponentInParent<VRHandPoseController>();

        if (currentHand != null)
        {
            currentHand.SetPose(HandPose.CrankGrip);

            Transform attachPoint =
                currentHand.IsRightHand
                ? rightHandAttach
                : leftHandAttach;

            currentHand.AttachTo(attachPoint);

            if (crankFeedback != null)
            {
                crankFeedback.BeginFeedback(
                    currentHand.IsRightHand
                );
            }
        }

        hasPreviousDirection =
            TryGetHandDirection(out previousDirection);
    }

    private void OnReleased(SelectExitEventArgs args)
    {
        ReleaseHand();
    }

    private void Update()
    {
        if (!isGrabbed || grabbingInteractor == null)
            return;

        if (!TryGetHandDirection(out Vector3 currentDirection))
        {
            hasPreviousDirection = false;
            return;
        }

        if (!hasPreviousDirection)
        {
            previousDirection = currentDirection;
            hasPreviousDirection = true;
            return;
        }

        float deltaAngle = Vector3.SignedAngle(
            previousDirection,
            currentDirection,
            Vector3.up
        );

        previousDirection = currentDirection;

        crankAngle += deltaAngle;

        crankPivot.localRotation =
            initialRotation *
            Quaternion.AngleAxis(crankAngle, Vector3.up);

        float windingDelta =
            reverseDirection ? -deltaAngle : deltaAngle;

        if (crankFeedback != null)
        {
            crankFeedback.ProcessRotation(deltaAngle);
        }

        ProcessRotation(windingDelta);
    }

    
    private void ProcessRotation(float delta)
    {
        if (!isPlaying)
        {
            accumulatedRotation = Mathf.Clamp(
                accumulatedRotation + delta,
                0f,
                requiredTurns * 360f
            );

            if (accumulatedRotation >= requiredTurns * 360f)
            {
                isPlaying = true;

                accumulatedRotation = 0f;
                accumulatedReverseRotation = 0f;

                Debug.Log("Gramophone started!");

                // Feedback di accensione
                if (crankFeedback != null)
                {
                    crankFeedback.PlayCompletionFeedback();
                }

                SendSignal();
            }
        }
        else
        {
            accumulatedReverseRotation = Mathf.Clamp(
                accumulatedReverseRotation - delta,
                0f,
                stopTurns * 360f
            );

            if (accumulatedReverseRotation >= stopTurns * 360f)
            {
                isPlaying = false;

                accumulatedRotation = 0f;
                accumulatedReverseRotation = 0f;

                Debug.Log("Gramophone stopped!");

                // Feedback di spegnimento
                if (crankFeedback != null)
                {
                    crankFeedback.PlayCompletionFeedback();
                }

                SendSignal();
            }
        }
    }


    private bool TryGetHandDirection(out Vector3 direction)
    {
        Transform parent = crankPivot.parent;

        Vector3 offset = grabbingInteractor.position
                         - crankPivot.position;

        Vector3 worldAxis =
            crankPivot.TransformDirection(Vector3.up);

        Vector3 projected = Vector3.ProjectOnPlane(
            offset,
            worldAxis
        );

        if (projected.sqrMagnitude <
            minimumRadius * minimumRadius)
        {
            direction = Vector3.zero;
            return false;
        }

        Vector3 parentDirection = parent != null
            ? parent.InverseTransformVector(projected)
            : projected;

        direction = Vector3.ProjectOnPlane(
            Quaternion.Inverse(initialRotation) *
            parentDirection,
            Vector3.up
        ).normalized;

        return direction.sqrMagnitude > 0.0001f;
    }

    private void ReleaseHand()
    {
        isGrabbed = false;
        grabbingInteractor = null;
        hasPreviousDirection = false;

        if (currentHand != null)
        {
            currentHand.Detach();
            currentHand.SetPose(HandPose.Idle);
            currentHand = null;
        }

        if (crankFeedback != null)
        {
            crankFeedback.EndFeedback();
        }
    }
}