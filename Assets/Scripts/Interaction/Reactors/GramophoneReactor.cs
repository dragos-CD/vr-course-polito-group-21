using UnityEngine;

public class GramophoneReactor : BaseReactor
{
    [Header("Gramophone References")]
    [SerializeField] private DiscRotation discRotation;
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioSource crackleSource;

    [Header("Playback")]
    [SerializeField, Range(0.5f, 0.98f)] private float musicStartSpeed = 0.85f;

    private bool motorOn;
    private bool musicStarted;
    private bool crackleStarted;
    private float musicVolume;
    private float crackleVolume;

    private void Awake()
    {
        if (!discRotation || !musicSource || !crackleSource ||
            musicSource == crackleSource || !musicSource.clip || !crackleSource.clip)
        {
            Debug.LogError("Gramophone: assign the disc and two distinct audio sources with clips.", this);
            enabled = false;
            return;
        }

        musicVolume = musicSource.volume;
        crackleVolume = crackleSource.volume;
        musicSource.playOnAwake = crackleSource.playOnAwake = false;
        musicSource.loop = crackleSource.loop = true;
        discRotation.StopRotation();
        StopAudio();
    }

    public override void React()
    {
        if (!isActiveAndEnabled) return;
        motorOn = !motorOn;
        if (motorOn) discRotation.StartRotation();
        else discRotation.StopRotation();
    }

    private void LateUpdate()
    {
        float speed = discRotation.NormalizedSpeed;
        if (speed <= 0f)
        {
            if (musicStarted || crackleStarted) StopAudio();
            return;
        }

        crackleSource.pitch = Mathf.Lerp(0.65f, 1f, speed);
        crackleSource.volume = crackleVolume * Mathf.SmoothStep(0f, 1f, speed / 0.35f);
        if (!crackleStarted && motorOn)
        {
            crackleSource.Play();
            crackleStarted = true;
        }

        if (!musicStarted && motorOn && speed >= musicStartSpeed)
        {
            musicSource.volume = 0f;
            musicSource.pitch = speed;
            musicSource.Play();
            musicStarted = true;
        }

        if (!musicStarted) return;
        musicSource.pitch = Mathf.Max(0.25f, speed);
        float gain = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.85f, speed));
        musicSource.volume = Mathf.MoveTowards(musicSource.volume,
            musicVolume * gain, Time.deltaTime * musicVolume * 6f);
    }

    private void StopAudio()
    {
        musicSource.Stop();
        crackleSource.Stop();
        musicSource.volume = musicVolume;
        crackleSource.volume = crackleVolume;
        musicSource.pitch = crackleSource.pitch = 1f;
        musicStarted = crackleStarted = false;
    }

    private void OnDisable()
    {
        if (musicStarted || crackleStarted) StopAudio();
    }
}
