using UnityEngine;

public class LampReactor : BaseReactor
{
    [SerializeField] private Light lampLight;
    [SerializeField] private AudioSource clickSound;
    [SerializeField] private AudioClip clickOn;
    [SerializeField] private AudioClip clickOff;

    private bool isOn = false;

    private void Start()
    {
        if (lampLight != null)
        {
            lampLight.enabled = isOn;
        }
    }

    public override void React()
    {
        isOn = !isOn;

        if (lampLight != null)
        {
            lampLight.enabled = isOn;
        }

        if (clickSound == null)
            return;

        AudioClip click = isOn ? clickOn : clickOff;
        if (click == null)
            click = clickSound.clip;

        if (click != null)
        {
            clickSound.Stop();
            clickSound.PlayOneShot(click);
        }
    }
}
