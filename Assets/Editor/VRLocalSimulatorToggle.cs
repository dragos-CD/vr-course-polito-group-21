using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Aggiunge un toggle locale (salvato in EditorPrefs, ignorato da Git) nella barra dei menu:
/// Tools -> VR -> Usa Simulatore su questo PC.
/// Quando attivo, istanzia automaticamente il prefab "XR Interaction Simulator" all'avvio del Play Mode.
/// </summary>
[InitializeOnLoad]
public static class VRLocalSimulatorToggle
{
    private const string MenuPath = "Tools/VR/Usa Simulatore su questo PC";
    private const string SimulatorPrefabName = "XR Interaction Simulator";

    // Chiave legata al percorso del progetto così non interferisce con altri tuoi progetti Unity
    private static string PrefKey => $"VRTools_UseLocalSimulator_{Application.dataPath}";

    private static bool IsEnabled
    {
        get => EditorPrefs.GetBool(PrefKey, false);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    static VRLocalSimulatorToggle()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    [MenuItem(MenuPath, false, 100)]
    private static void ToggleSimulator()
    {
        IsEnabled = !IsEnabled;
        Menu.SetChecked(MenuPath, IsEnabled);
        Debug.Log($"[VRLocalSimulatorToggle] Simulatore VR su questo PC: {(IsEnabled ? "ATTIVO" : "DISATTIVO")}");
    }

    [MenuItem(MenuPath, true)]
    private static bool ValidateToggleSimulator()
    {
        Menu.SetChecked(MenuPath, IsEnabled);
        return true;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !IsEnabled)
            return;

        if (GameObject.Find(SimulatorPrefabName) != null)
            return;

        GameObject simulatorPrefab = FindSimulatorPrefab();
        if (simulatorPrefab == null)
        {
            Debug.LogWarning(
                $"[VRLocalSimulatorToggle] Prefab '{SimulatorPrefabName}' non trovato nel progetto. " +
                "Verifica di aver importato il sample 'XR Interaction Simulator'.");
            return;
        }

        GameObject instance = Object.Instantiate(simulatorPrefab);
        instance.name = SimulatorPrefabName;
        Object.DontDestroyOnLoad(instance);
    }

    private static GameObject FindSimulatorPrefab()
    {
        string[] guids = AssetDatabase.FindAssets($"{SimulatorPrefabName} t:Prefab");

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(path) == SimulatorPrefabName)
            {
                return AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
        }

        return null;
    }
}