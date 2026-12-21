using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Gestisce il menu di pausa VR:
/// - Posiziona il menu davanti allo sguardo del giocatore all'apertura.
/// - Isola la camera sui soli Layer di pausa (mani, laser, menu ed eventuale ambiente/sfondo dedicato).
/// - Blocca Time.timeScale e disattiva locomozione e rotazione finché la pausa è attiva.
/// 
/// COME USARLO:
/// Mettilo su un GameObject manager sempre attivo in scena (MAI sullo stesso oggetto di Menu Root).
/// </summary>
public class VRPauseMenuController : MonoBehaviour
{
    [Header("Menu Setup")]
    [Tooltip("GameObject radice del Canvas World Space del menu di pausa.")]
    [SerializeField] private GameObject menuRoot;

    [Tooltip("Main Camera dell'XR Origin (se vuoto usa Camera.main).")]
    [SerializeField] private Transform headTransform;

    [Tooltip("Radice Complete XR Origin Set Up Variant, usata per allineare l'eventuale ambiente di pausa al pavimento reale.")]
    [SerializeField] private Transform xrOriginTransform;

    [Tooltip("Azione Input System collegata al tasto Menu o Y del controller.")]
    [SerializeField] private InputActionReference togglePauseAction;

    [Header("Spawn Placement")]
    [Tooltip("Distanza in metri davanti agli occhi del giocatore.")]
    [SerializeField] private float spawnDistance = 1.4f;

    [Tooltip("Offset verticale rispetto all'altezza degli occhi.")]
    [SerializeField] private float verticalOffset = -0.05f;

    [Header("Camera Isolation & Custom Background")]
    [Tooltip("Se attivo, nasconde tutta la scena durante la pausa mostrando solo i Layer in Pause Culling Mask.")]
    [SerializeField] private bool isolateCameraOnPause = true;

    [Tooltip("Camera VR principale (se vuota usa Camera.main).")]
    [SerializeField] private Camera targetCamera;

    [Tooltip("Seleziona i Layer visibili in pausa (es. VRHands e PauseOverlay).")]
    [SerializeField] private LayerMask pauseCullingMask;

    [Tooltip("Colore di sfondo usato in pausa se non è assegnato un Pause Skybox (es. nero puro).")]
    [SerializeField] private Color pauseBackgroundColor = Color.black;

    [Tooltip("Opzionale: materiale Skybox personalizzato da mostrare solo durante la pausa.")]
    [SerializeField] private Material pauseSkybox;

    [Tooltip("Opzionale: oggetto padre di cupola 360°, pavimento minimale o luci dedicate (sul Layer PauseOverlay).")]
    [SerializeField] private GameObject pauseEnvironmentRoot;

    [Tooltip("Se attivo, ruota l'ambiente di pausa nella stessa direzione orizzontale in cui compare il menu.")]
    [SerializeField] private bool alignEnvironmentYawToHead = true;

    [Header("Pause Behavior")]
    [SerializeField] private bool freezeTimeScale = true;

    [Tooltip("Trascina qui il GameObject 'Locomotion' dentro Complete XR Origin Set Up Variant.")]
    [SerializeField] private GameObject[] objectsToDisableOnPause;

    [Tooltip("Opzionale: singoli script da disattivare durante la pausa.")]
    [SerializeField] private Behaviour[] behavioursToDisableOnPause;

    public bool IsPaused { get; private set; }

    private float previousTimeScale = 1f;
    private bool hasSavedCameraState;
    private int savedCullingMask;
    private CameraClearFlags savedClearFlags;
    private Color savedBackgroundColor;
    private Material savedSkybox;

    private void Awake()
    {
        ResolveCameraReferences();

        if (menuRoot != null)
            menuRoot.SetActive(false);

        if (pauseEnvironmentRoot != null)
            pauseEnvironmentRoot.SetActive(false);
    }

    private void OnEnable()
    {
        if (togglePauseAction != null && togglePauseAction.action != null)
        {
            if (!togglePauseAction.action.enabled)
                togglePauseAction.action.Enable();

            togglePauseAction.action.performed += OnTogglePausePerformed;
        }
    }

    private void OnDisable()
    {
        if (togglePauseAction != null && togglePauseAction.action != null)
        {
            togglePauseAction.action.performed -= OnTogglePausePerformed;
        }
    }

    private void OnDestroy()
    {
        if (!IsPaused) return;

        RestoreCameraState();

        if (freezeTimeScale)
            Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
    }

    private void OnTogglePausePerformed(InputAction.CallbackContext context)
    {
        TogglePause();
    }

    public void TogglePause()
    {
        if (IsPaused)
            Resume();
        else
            OpenPause();
    }

    public void OpenPause()
    {
        if (IsPaused) return;

        ResolveCameraReferences();
        IsPaused = true;

        Vector3 horizontalForward = GetHorizontalHeadForward();

        PositionMenuInFrontOfHead(horizontalForward);
        PositionEnvironmentAtPlayer(horizontalForward);

        if (pauseEnvironmentRoot != null)
            pauseEnvironmentRoot.SetActive(true);

        if (menuRoot != null)
            menuRoot.SetActive(true);

        ApplyPauseCameraState();
        SetGameplaySystemsActive(false);

        if (freezeTimeScale)
        {
            previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
        }
    }

    public void Resume()
    {
        if (!IsPaused) return;

        IsPaused = false;

        RestoreCameraState();

        if (menuRoot != null)
            menuRoot.SetActive(false);

        if (pauseEnvironmentRoot != null)
            pauseEnvironmentRoot.SetActive(false);

        SetGameplaySystemsActive(true);

        if (freezeTimeScale)
        {
            Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
        }
    }

    private void ResolveCameraReferences()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        if (headTransform == null && targetCamera != null)
            headTransform = targetCamera.transform;
    }

    private Vector3 GetHorizontalHeadForward()
    {
        if (headTransform == null)
            return Vector3.forward;

        Vector3 forward = headTransform.forward;
        forward.y = 0f;

        if (forward.sqrMagnitude < 0.001f)
        {
            forward = headTransform.up;
            forward.y = 0f;
        }

        return forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
    }

    private void PositionMenuInFrontOfHead(Vector3 horizontalForward)
    {
        if (menuRoot == null || headTransform == null) return;

        Vector3 targetPosition = headTransform.position
                                 + (horizontalForward * spawnDistance)
                                 + (Vector3.up * verticalOffset);

        Quaternion targetRotation = Quaternion.LookRotation(horizontalForward, Vector3.up);
        menuRoot.transform.SetPositionAndRotation(targetPosition, targetRotation);
    }

    private void PositionEnvironmentAtPlayer(Vector3 horizontalForward)
    {
        if (pauseEnvironmentRoot == null || headTransform == null) return;

        float floorY = xrOriginTransform != null
            ? xrOriginTransform.position.y
            : headTransform.position.y - 1.6f;

        Vector3 envPos = new Vector3(headTransform.position.x, floorY, headTransform.position.z);

        if (alignEnvironmentYawToHead)
        {
            Quaternion envRot = Quaternion.LookRotation(horizontalForward, Vector3.up);
            pauseEnvironmentRoot.transform.SetPositionAndRotation(envPos, envRot);
        }
        else
        {
            pauseEnvironmentRoot.transform.position = envPos;
        }
    }

    private void ApplyPauseCameraState()
    {
        if (!isolateCameraOnPause || targetCamera == null) return;

        if (pauseCullingMask.value == 0)
        {
            Debug.LogWarning("[VRPauseMenuController] Pause Culling Mask è vuoto: seleziona almeno VRHands e PauseOverlay nell'Inspector.", this);
            return;
        }

        savedCullingMask = targetCamera.cullingMask;
        savedClearFlags = targetCamera.clearFlags;
        savedBackgroundColor = targetCamera.backgroundColor;
        savedSkybox = RenderSettings.skybox;
        hasSavedCameraState = true;

        targetCamera.cullingMask = pauseCullingMask;

        if (pauseSkybox != null)
        {
            targetCamera.clearFlags = CameraClearFlags.Skybox;
            RenderSettings.skybox = pauseSkybox;
        }
        else
        {
            targetCamera.clearFlags = CameraClearFlags.SolidColor;
            targetCamera.backgroundColor = pauseBackgroundColor;
        }
    }

    private void RestoreCameraState()
    {
        if (!hasSavedCameraState) return;

        if (targetCamera != null)
        {
            targetCamera.cullingMask = savedCullingMask;
            targetCamera.clearFlags = savedClearFlags;
            targetCamera.backgroundColor = savedBackgroundColor;
        }

        if (pauseSkybox != null)
        {
            RenderSettings.skybox = savedSkybox;
        }

        hasSavedCameraState = false;
    }

    private void SetGameplaySystemsActive(bool active)
    {
        if (objectsToDisableOnPause != null)
        {
            foreach (GameObject obj in objectsToDisableOnPause)
            {
                if (obj != null)
                    obj.SetActive(active);
            }
        }

        if (behavioursToDisableOnPause != null)
        {
            foreach (Behaviour behaviour in behavioursToDisableOnPause)
            {
                if (behaviour != null)
                    behaviour.enabled = active;
            }
        }
    }
}