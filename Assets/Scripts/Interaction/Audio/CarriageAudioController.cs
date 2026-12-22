using System.Collections;
using UnityEngine;

public class CarriageAudioController : MonoBehaviour
{
    [Header("Audio")]
    [SerializeField] private AudioSource carriageAudio;

    [Header("Movement Points")]
    [SerializeField] private Transform pointA;
    [SerializeField] private Transform pointB;
    [SerializeField] private Transform pointC;
    [SerializeField] private Transform pointD;

    [Header("Audio Synchronization")]
    [SerializeField, Min(0f)] private float approachEnd = 20f;
    [SerializeField, Min(0f)] private float passageEnd = 50f;

    [Header("Playback Settings")]
    [SerializeField, Min(0f)] private float initialDelay = 5f;
    [SerializeField, Min(0f)] private float minDelay = 60f;
    [SerializeField, Min(0f)] private float maxDelay = 120f;

    [SerializeField] private bool randomDirection = true;

    private Coroutine playbackRoutine;

    private void OnEnable()
    {
        if (!ValidateConfiguration())
            return;

        carriageAudio.playOnAwake = false;
        carriageAudio.loop = false;
        carriageAudio.dopplerLevel = 0f;

        playbackRoutine = StartCoroutine(PlaybackLoop());
    }

    private void OnDisable()
    {
        if (playbackRoutine != null)
        {
            StopCoroutine(playbackRoutine);
            playbackRoutine = null;
        }

        if (carriageAudio != null)
            carriageAudio.Stop();
    }

    private bool ValidateConfiguration()
    {
        if (carriageAudio == null || carriageAudio.clip == null ||
            pointA == null || pointB == null ||
            pointC == null || pointD == null)
        {
            Debug.LogError(
                "CarriageAudioController: missing references.", this);

            return false;
        }

        if (approachEnd <= 0f ||
            passageEnd <= approachEnd ||
            passageEnd >= carriageAudio.clip.length ||
            maxDelay < minDelay)
        {
            Debug.LogError(
                "CarriageAudioController: invalid timing settings.", this);

            return false;
        }

        return true;
    }

    private IEnumerator PlaybackLoop()
    {
        yield return new WaitForSeconds(initialDelay);

        while (true)
        {
            bool reverse = randomDirection && Random.value > 0.5f;

            yield return PlayCarriage(reverse);

            float delay = Random.Range(minDelay, maxDelay);

            yield return new WaitForSeconds(delay);
        }
    }

    private IEnumerator PlayCarriage(bool reverse)
    {
        Transform start = reverse ? pointD : pointA;
        Transform nearStart = reverse ? pointC : pointB;
        Transform nearEnd = reverse ? pointB : pointC;
        Transform end = reverse ? pointA : pointD;

        float duration = carriageAudio.clip.length;

        carriageAudio.transform.position = start.position;

        carriageAudio.Play();

        while (carriageAudio.isPlaying)
        {
            float audioTime =
                (float)carriageAudio.timeSamples /
                carriageAudio.clip.frequency;

            Vector3 position;

            if (audioTime < approachEnd)
            {
                float t = audioTime / approachEnd;

                position = Vector3.Lerp(
                    start.position,
                    nearStart.position,
                    t
                );
            }
            else if (audioTime < passageEnd)
            {
                float t = (audioTime - approachEnd) /
                          (passageEnd - approachEnd);

                position = Vector3.Lerp(
                    nearStart.position,
                    nearEnd.position,
                    t
                );
            }
            else
            {
                float t = (audioTime - passageEnd) /
                          (duration - passageEnd);

                position = Vector3.Lerp(
                    nearEnd.position,
                    end.position,
                    t
                );
            }

            carriageAudio.transform.position = position;

            yield return null;
        }

        carriageAudio.transform.position = end.position;
    }

    private void OnDrawGizmosSelected()
    {
        if (pointA == null || pointB == null ||
            pointC == null || pointD == null)
            return;

        Gizmos.color = Color.yellow;

        Gizmos.DrawLine(pointA.position, pointB.position);
        Gizmos.DrawLine(pointC.position, pointD.position);

        Gizmos.color = Color.green;

        Gizmos.DrawLine(pointB.position, pointC.position);

        Gizmos.DrawWireSphere(pointA.position, 0.15f);
        Gizmos.DrawWireSphere(pointB.position, 0.15f);
        Gizmos.DrawWireSphere(pointC.position, 0.15f);
        Gizmos.DrawWireSphere(pointD.position, 0.15f);
    }
}