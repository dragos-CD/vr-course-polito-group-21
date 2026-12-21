using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Mostra il laser del NearFarInteractor esclusivamente quando il controller punta una UI attiva
/// e non sta afferrando alcun oggetto. Aggiorna automaticamente la posa della mano su HandPose.Point.
/// </summary>
public class VRHandMenuPointer : MonoBehaviour
{
    [Header("XR References")]
    [Tooltip("Il componente NearFarInteractor di questa mano.")]
    [SerializeField] private NearFarInteractor nearFarInteractor;

    [Tooltip("Il componente che gestisce il disegno del raggio (es. CurveVisualController o XRInteractorLineVisual).")]
    [SerializeField] private Behaviour lineVisualController;

    [Tooltip("Opzionale: LineRenderer del laser, per forzarne lo spegnimento immediato.")]
    [SerializeField] private LineRenderer lineRenderer;

    [Tooltip("Opzionale: eventuale oggetto Reticle/puntino se non viene spento in automatico dal visual controller.")]
    [SerializeField] private GameObject reticleObject;

    [Header("Hand Pose")]
    [Tooltip("Riferimento al VRHandPoseController di questa mano (cercato nel parent se vuoto).")]
    [SerializeField] private VRHandPoseController handPoseController;

    [SerializeField] private bool controlHandPose = true;

    private readonly HashSet<GameObject> hoveredUIObjects = new HashSet<GameObject>();
    private bool isLaserVisible;
    private bool isApplyingPointPose;

    private static bool IsInvalidOrInactive(GameObject obj) => obj == null || !obj.activeInHierarchy;

    private void Awake()
    {
        if (nearFarInteractor == null)
            nearFarInteractor = GetComponent<NearFarInteractor>();

        if (handPoseController == null)
            handPoseController = GetComponentInParent<VRHandPoseController>();
    }

    private void OnEnable()
    {
        if (nearFarInteractor != null)
        {
            nearFarInteractor.uiHoverEntered.AddListener(OnUIHoverEntered);
            nearFarInteractor.uiHoverExited.AddListener(OnUIHoverExited);
            nearFarInteractor.selectEntered.AddListener(OnSelectEntered);
            nearFarInteractor.selectExited.AddListener(OnSelectExited);
        }

        ForceHideLaser();
    }

    private void OnDisable()
    {
        if (nearFarInteractor != null)
        {
            nearFarInteractor.uiHoverEntered.RemoveListener(OnUIHoverEntered);
            nearFarInteractor.uiHoverExited.RemoveListener(OnUIHoverExited);
            nearFarInteractor.selectEntered.RemoveListener(OnSelectEntered);
            nearFarInteractor.selectExited.RemoveListener(OnSelectExited);
        }

        hoveredUIObjects.Clear();
        ResetPointPoseIfApplied();
        ForceHideLaser();
    }

    private void LateUpdate()
    {
        // Gestisce il caso in cui un menu (es. Pausa o Taccuino) venga chiuso mentre il raggio ci punta sopra
        if (hoveredUIObjects.Count > 0 && hoveredUIObjects.RemoveWhere(IsInvalidOrInactive) > 0)
        {
            RefreshState();
        }
    }

    private void OnUIHoverEntered(UIHoverEventArgs args)
    {
        if (args.uiObject != null)
        {
            hoveredUIObjects.Add(args.uiObject);
        }

        RefreshState();
    }

    private void OnUIHoverExited(UIHoverEventArgs args)
    {
        if (args.uiObject != null)
        {
            hoveredUIObjects.Remove(args.uiObject);
        }

        RefreshState();
    }

    private void OnSelectEntered(SelectEnterEventArgs args)
    {
        // Se la mano afferra un oggetto, smette subito di gestire la posa Point
        // senza sovrascrivere la posa di presa (es. Grip o CrankGrip)
        isApplyingPointPose = false;
        RefreshState();
    }

    private void OnSelectExited(SelectExitEventArgs args)
    {
        RefreshState();
    }

    private void RefreshState()
    {
        bool isHoldingObject = nearFarInteractor != null && nearFarInteractor.hasSelection;
        bool shouldShowLaser = hoveredUIObjects.Count > 0 && !isHoldingObject;

        if (shouldShowLaser != isLaserVisible)
        {
            SetLaserVisible(shouldShowLaser);
        }

        if (!controlHandPose || handPoseController == null) return;

        if (shouldShowLaser && !isApplyingPointPose)
        {
            handPoseController.SetPose(HandPose.Point);
            isApplyingPointPose = true;
        }
        else if (!shouldShowLaser && isApplyingPointPose)
        {
            ResetPointPoseIfApplied();
        }
    }

    private void SetLaserVisible(bool visible)
    {
        isLaserVisible = visible;

        if (lineVisualController != null)
            lineVisualController.enabled = visible;

        if (!visible)
        {
            if (lineRenderer != null)
                lineRenderer.enabled = false;

            if (reticleObject != null)
                reticleObject.SetActive(false);
        }
    }

    private void ForceHideLaser()
    {
        isLaserVisible = true;
        SetLaserVisible(false);
    }

    private void ResetPointPoseIfApplied()
    {
        if (!isApplyingPointPose) return;

        isApplyingPointPose = false;
        bool isHoldingObject = nearFarInteractor != null && nearFarInteractor.hasSelection;

        if (!isHoldingObject && handPoseController != null)
        {
            handPoseController.SetPose(HandPose.Idle);
        }
    }
}