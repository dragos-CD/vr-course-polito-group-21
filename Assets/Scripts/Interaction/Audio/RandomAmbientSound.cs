using System.Collections;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class RandomAmbientSound : MonoBehaviour
{
    [Header("Playback Timing")]
    [SerializeField, Min(0f)] private float initialDelay = 30f;
    [SerializeField, Min(0f)] private float minDelay = 120f;
    [SerializeField, Min(0f)] private float maxDelay = 240f;

    [Header("Volume Variation")]
    [SerializeField] private bool randomizeVolume = true;

    [SerializeField, Range(0f, 1f)]
    private float minVolume = 0.8f;

    [SerializeField, Range(0f, 1f)]
    private float maxVolume = 1f;

    [Header("Pitch Variation")]
    [SerializeField] private bool randomizePitch = false;

    [SerializeField, Range(0.5f, 1.5f)]
    private float minPitch = 0.95f;

    [SerializeField, Range(0.5f, 1.5f)]
    private float maxPitch = 1.05f;

    private AudioSource audioSource;
    private Coroutine playbackRoutine;

    private float originalVolume;
    private float originalPitch;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();

        originalVolume = audioSource.volume;
        originalPitch = audioSource.pitch;

        audioSource.playOnAwake = false;
        audioSource.loop = false;
    }

    private void OnEnable()
    {
        if (audioSource.clip == null)
        {
            Debug.LogWarning(
                "RandomAmbientSound: no AudioClip assigned.",
                this
            );

            return;
        }

        playbackRoutine = StartCoroutine(PlaybackLoop());
    }

    private void OnDisable()
    {
        if (playbackRoutine != null)
        {
            StopCoroutine(playbackRoutine);
            playbackRoutine = null;
        }

        if (audioSource != null)
        {
            audioSource.Stop();
            audioSource.volume = originalVolume;
            audioSource.pitch = originalPitch;
        }
    }

    private IEnumerator PlaybackLoop()
    {
        yield return new WaitForSeconds(initialDelay);

        AudioClip clip = audioSource.clip;

        if (clip.loadState == AudioDataLoadState.Unloaded)
            clip.LoadAudioData();

        while (clip.loadState == AudioDataLoadState.Loading)
            yield return null;

        if (clip.loadState != AudioDataLoadState.Loaded)
        {
            Debug.LogWarning("Ambient audio failed to load.", this);
            yield break;
        }

        while (true)
        {
            ApplyVariations();

            audioSource.Play();

            yield return new WaitWhile(
                () => audioSource.isPlaying
            );

            float delay = Random.Range(minDelay, maxDelay);

            yield return new WaitForSeconds(delay);
        }
    }

    private void ApplyVariations()
    {
        audioSource.volume = randomizeVolume
            ? originalVolume * Random.Range(minVolume, maxVolume)
            : originalVolume;

        audioSource.pitch = randomizePitch
            ? originalPitch * Random.Range(minPitch, maxPitch)
            : originalPitch;
    }

    private void OnValidate()
    {
        maxDelay = Mathf.Max(minDelay, maxDelay);
        maxVolume = Mathf.Max(minVolume, maxVolume);
        maxPitch = Mathf.Max(minPitch, maxPitch);
    }
}