using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

// Run after CatAudioController (500). The purr tail alone never triggers haptics.
[DefaultExecutionOrder(550), DisallowMultipleComponent]
public sealed class CatPurrHaptics : MonoBehaviour
{
    [SerializeField] CatPettingController petting;
    [SerializeField] CatAudioController catAudio;
    [Header("Optional overrides for controllers outside the hand hierarchy")]
    [SerializeField] HapticImpulsePlayer leftPlayer;
    [SerializeField] HapticImpulsePlayer rightPlayer;
    [Header("Purr")]
    [SerializeField, Range(0f, 1f)] float intensity = 0.12f;
    [SerializeField, Range(0.03f, 0.1f)] float pulseSeconds = 0.055f;

    VRHandPoseController hand;
    HapticImpulsePlayer player;
    float nextPulse;

    void Awake()
    {
        if (petting == null) petting = GetComponent<CatPettingController>();
        if (catAudio == null) catAudio = GetComponent<CatAudioController>();
        if (petting == null || catAudio == null)
        {
            Debug.LogWarning("CatPurrHaptics: assign Petting and Cat Audio.", this);
            enabled = false;
        }
    }

    void ResetContact()
    {
        hand = null;
        player = null;
        nextPulse = 0f;
    }

    void OnDisable() => ResetContact();

    void LateUpdate()
    {
        var current = petting != null ? petting.PettingHand : null;
        float gain = catAudio != null ? catAudio.PurrStrength : 0f;
        if (current == null || gain <= 0f || intensity <= 0f ||
            Time.deltaTime <= 0f || !Application.isFocused)
        {
            ResetContact();
            return;
        }

        if (hand != current)
        {
            hand = current;
            player = hand.IsRightHand ? rightPlayer : leftPlayer;
            if (player == null) player = hand.GetComponentInChildren<HapticImpulsePlayer>();
            nextPulse = 0f;
        }

        float now = Time.unscaledTime;
        if (player == null || !player.isActiveAndEnabled || now < nextPulse) return;

        // A soft rise and fall. Short impulses expire without stopping other XR effects.
        float envelope = 0.84f + 0.16f * Mathf.Sin(now * 2f * Mathf.PI * 1.5f);
        bool sent = player.SendHapticImpulse(intensity * gain * envelope, pulseSeconds);
        nextPulse = now + (sent ? pulseSeconds * 0.8f : 0.5f);
    }
}
