using UnityEngine;

public class DiscRotation : MonoBehaviour
{
    [Header("Rotation Settings")]
    [SerializeField] private float rpm = 78f;

    [SerializeField] private Vector3 rotationAxis = Vector3.up;

    [SerializeField] private bool isSpinning = false;

    private void Update()
    {
        if (!isSpinning)
            return;

        transform.Rotate(
            rotationAxis.normalized,
            rpm * 6f * Time.deltaTime,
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
