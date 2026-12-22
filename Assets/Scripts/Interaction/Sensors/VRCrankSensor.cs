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

    [Header("Crank Physics (change mode before Play)")]
    [SerializeField] private bool useCrankPhysics = true;
    [SerializeField, Range(0f, 15f)] private float resistance = 4f;
    [SerializeField, Range(2f, 35f)] private float releaseBrake = 20f;
    [SerializeField, Range(0.1f, 2f)] private float maxTorque = 0.8f;

    // Fixed gramophone. The hand drives a damped torsional spring.
    private const float Inertia = 0.001f;
    private Rigidbody rotor;
    private Vector3 axis;
    private Quaternion previousRotation;
    private float errorDegrees;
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

        if (useCrankPhysics && crankPivot != null)
            SetupRotor();
    }

    private void SetupRotor()
    {
        if (crankPivot.GetComponent<Rigidbody>() || crankPivot.GetComponent<Joint>())
        {
            Debug.LogError("CrankPivot already has physics components. Check the prefab before enabling physics.", this);
            enabled = false;
            return;
        }

        axis = crankPivot.up;
        rotor = crankPivot.gameObject.AddComponent<Rigidbody>();
        rotor.useGravity = false;
        rotor.mass = 0.2f;
        rotor.centerOfMass = Vector3.zero;
        rotor.inertiaTensorRotation = Quaternion.identity;
        rotor.inertiaTensor = Vector3.one * Inertia;
        rotor.angularDamping = 0f;
        rotor.maxAngularVelocity = 18f;
        rotor.sleepThreshold = 0f;
        rotor.interpolation = RigidbodyInterpolation.Interpolate;

        HingeJoint hinge = crankPivot.gameObject.AddComponent<HingeJoint>();
        hinge.anchor = Vector3.zero;
        hinge.axis = Vector3.up;
        hinge.autoConfigureConnectedAnchor = false;
        hinge.connectedAnchor = crankPivot.position;
        previousRotation = rotor.rotation;
    }

    private void FixedUpdate()
    {
        if (!rotor) return;
        ReadRotor();
        float speed = Vector3.Dot(rotor.angularVelocity, axis);
        float dt = Time.fixedDeltaTime;
        if (!isGrabbed || !hasPreviousDirection)
        {
            // Viscous drag while free. No accumulated drive after release.
            errorDegrees = 0f;
            if (Mathf.Abs(speed) < 0.01f)
            {
                if (!rotor.IsSleeping()) rotor.Sleep();
                return;
            }
            float drag = (Mathf.Exp(-releaseBrake * dt) - 1f) / dt;
            rotor.AddTorque(axis * (Inertia * speed * drag), ForceMode.Force);
            return;
        }

        // Stable spring-damper, with bounded hand torque and viscous friction.
        const float k = 1600f;
        float damping = 68f + resistance;
        float accel = (k * errorDegrees * Mathf.Deg2Rad - damping * speed)
                    / (1f + damping * dt + k * dt * dt);
        float torque = Mathf.Clamp(Inertia * accel, -maxTorque, maxTorque);
        if (Mathf.Abs(torque) > 0.000001f)
            rotor.AddTorque(axis * torque, ForceMode.Force);
    }

    private void ReadRotor()
    {
        Quaternion now = rotor.rotation;
        float moved = Vector3.SignedAngle(previousRotation * Vector3.right,
                                          now * Vector3.right, axis);
        previousRotation = now;
        if (!isGrabbed || !hasPreviousDirection) return;
        errorDegrees -= moved;
        if (Mathf.Abs(moved) > 0.00001f)
            ReportRotation(moved);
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
        if (rotor) rotor.Sleep();
    }

    private void OnGrabbed(SelectEnterEventArgs args)
    {
        if (crankPivot == null)
            return;

        errorDegrees = 0f;
        if (rotor) previousRotation = rotor.rotation;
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

        if (rotor)
        {
            errorDegrees = Mathf.Clamp(errorDegrees + deltaAngle, -60f, 60f);
            return;
        }

        crankAngle += deltaAngle;

        crankPivot.localRotation =
            initialRotation *
            Quaternion.AngleAxis(crankAngle, Vector3.up);

        ReportRotation(deltaAngle);
    }

    private void ReportRotation(float deltaAngle)
    {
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
        if (rotor && isGrabbed && isActiveAndEnabled) ReadRotor();
        errorDegrees = 0f;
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
