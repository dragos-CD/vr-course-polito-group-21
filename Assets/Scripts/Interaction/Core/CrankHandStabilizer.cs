using UnityEngine;

public class CrankHandStabilizer : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform stableReference;

    private Quaternion initialRelativeRotation;

    private void Awake()
    {
        if (stableReference == null)
            return;

        initialRelativeRotation =
            Quaternion.Inverse(stableReference.rotation)
            * transform.rotation;
    }

    private void LateUpdate()
    {
        if (stableReference == null)
            return;

        transform.rotation =
            stableReference.rotation
            * initialRelativeRotation;
    }
}