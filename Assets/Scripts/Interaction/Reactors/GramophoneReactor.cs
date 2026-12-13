using UnityEngine;

public class GramophoneReactor : BaseReactor
{
    [Header("Gramophone References")]
    [SerializeField] private DiscRotation discRotation;
    [SerializeField] private AudioSource musicSource;

    private bool isPlaying = false;

    private void Start()
    {
        StopGramophone();
    }

    public override void React()
    {
        if (isPlaying)
            StopGramophone();
        else
            StartGramophone();
    }

    private void StartGramophone()
    {
        isPlaying = true;

        if (discRotation != null)
            discRotation.StartRotation();

        if (musicSource != null)
            musicSource.Play();
    }

    private void StopGramophone()
    {
        isPlaying = false;

        if (discRotation != null)
            discRotation.StopRotation();

        if (musicSource != null)
            musicSource.Stop();
    }
}
