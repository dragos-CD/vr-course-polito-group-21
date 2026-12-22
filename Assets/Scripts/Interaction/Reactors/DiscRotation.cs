using UnityEngine;

public class DiscRotation : MonoBehaviour
{
    [Header("Rotation Settings")]
    [SerializeField] private float rpm = 78f;
    [SerializeField] private Vector3 rotationAxis = Vector3.up;
    [SerializeField] private bool isSpinning = false;

    [Header("Acceleration Settings")]
    [SerializeField, Min(0f)]
    private float accelerationTime = 1.5f;

    [SerializeField, Min(0f)]
    private float decelerationTime = 2f;

    private float currentRPM;

    public float NormalizedSpeed => Mathf.Abs(rpm) < 0.001f
        ? 0f : Mathf.Clamp01(Mathf.Abs(currentRPM / rpm));

    private void Update()
    {
        float targetRPM = isSpinning ? rpm : 0f;

        float transitionTime = isSpinning
            ? accelerationTime
            : decelerationTime;

        if (transitionTime <= 0f)
        {
            currentRPM = targetRPM;
        }
        else
        {
            float changeSpeed =
                Mathf.Abs(rpm) / transitionTime;

            currentRPM = Mathf.MoveTowards(
                currentRPM,
                targetRPM,
                changeSpeed * Time.deltaTime
            );
        }

        transform.Rotate(
            rotationAxis.normalized,
            currentRPM * 6f * Time.deltaTime,
            Space.World
        );
    }

    public void StartRotation()
    {
        isSpinning = true;
    }

    public void StopRotation()
    {
        isSpinning = false;
    }
}

