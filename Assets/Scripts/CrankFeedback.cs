using UnityEngine;
using UnityEngine.XR;

public class CrankFeedback : MonoBehaviour
{
    [Header("Mechanical Audio")]
    [SerializeField] private AudioSource mechanicalAudio;
    [SerializeField] private AudioClip mechanicalClick;

    [Header("Haptic Feedback")]
    [SerializeField] private bool enableHaptics = true;

    [SerializeField, Range(0f, 1f)]
    private float hapticAmplitude = 0.15f;

    [SerializeField, Min(0f)]
    private float hapticDuration = 0.025f;

    [Header("Feedback Settings")]
    [SerializeField, Min(1f)]
    private float degreesPerClick = 30f;

    [SerializeField, Min(0f)]
    private float minimumClickInterval = 0.05f;

    private float accumulatedDegrees;
    private float lastClickTime = float.NegativeInfinity;

    private InputDevice activeController;

    public void BeginFeedback(bool isRightHand)
    {
        accumulatedDegrees = 0f;
        lastClickTime = float.NegativeInfinity;

        XRNode hand = isRightHand
            ? XRNode.RightHand
            : XRNode.LeftHand;

        activeController =
            InputDevices.GetDeviceAtXRNode(hand);
    }

    public void ProcessRotation(float deltaAngle)
    {
        accumulatedDegrees += Mathf.Abs(deltaAngle);

        if (accumulatedDegrees < degreesPerClick)
            return;

        if (Time.unscaledTime - lastClickTime
            < minimumClickInterval)
            return;

        accumulatedDegrees %= degreesPerClick;
        lastClickTime = Time.unscaledTime;

        PlayMechanicalClick();
        PlayHapticImpulse(
            hapticAmplitude,
            hapticDuration
        );
    }

    private void PlayMechanicalClick()
    {
        if (mechanicalAudio != null &&
            mechanicalClick != null)
        {
            mechanicalAudio.PlayOneShot(mechanicalClick);
        }
    }

    private void PlayHapticImpulse(
        float amplitude,
        float duration
    )
    {
        if (!enableHaptics || !activeController.isValid)
            return;

        if (activeController.TryGetHapticCapabilities(
            out HapticCapabilities capabilities))
        {
            if (capabilities.supportsImpulse)
            {
                activeController.SendHapticImpulse(
                    0u,
                    amplitude,
                    duration
                );
            }
        }
    }

    public void PlayCompletionFeedback()
    {
        PlayHapticImpulse(0.35f, 0.12f);
    }

    public void EndFeedback()
    {
        accumulatedDegrees = 0f;
        activeController = default;
    }
}
