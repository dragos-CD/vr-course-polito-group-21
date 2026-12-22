using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Metodi pronti da collegare agli eventi Button.onClick per cambiare pagina/pannello o scena.
/// </summary>
public class VRMenuActions : MonoBehaviour
{
    [Header("Panels / Pages (Opzionale)")]
    [Tooltip("Pannelli di un menu o pagine di un taccuino da alternare.")]
    [SerializeField] private GameObject[] panels;

    [SerializeField] private int startingPanelIndex = 0;

    private int currentPanelIndex;

    private void Start()
    {
        if (panels != null && panels.Length > 0)
        {
            ShowPanel(startingPanelIndex);
        }
    }

    public void ShowPanel(int index)
    {
        if (panels == null || panels.Length == 0) return;

        currentPanelIndex = Mathf.Clamp(index, 0, panels.Length - 1);

        for (int i = 0; i < panels.Length; i++)
        {
            if (panels[i] != null)
                panels[i].SetActive(i == currentPanelIndex);
        }
    }

    public void NextPanel()
    {
        if (panels == null || panels.Length == 0) return;
        ShowPanel((currentPanelIndex + 1) % panels.Length);
    }

    public void PreviousPanel()
    {
        if (panels == null || panels.Length == 0) return;
        ShowPanel((currentPanelIndex - 1 + panels.Length) % panels.Length);
    }

    public void LoadScene(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return;

        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    public void QuitGame()
    {
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}