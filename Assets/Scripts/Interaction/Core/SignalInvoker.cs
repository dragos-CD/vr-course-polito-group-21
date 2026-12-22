using UnityEngine;
//Da mettere sopra al Gameobject che deve reagire a un segnale (es. lampada, porta, audio, animazione).
public class SignalInvoker : MonoBehaviour
{
    [SerializeField] private SignalChannelSO signalChannel;
    [SerializeField] private BaseReactor[] reactors;        //lasciare vuoto se i reactor sono sullo stesso GameObject, altrimenti compilare manualmente

    private void Awake()
    {
        if (reactors == null || reactors.Length == 0)
        {
            reactors = GetComponents<BaseReactor>();
        }
    }

    private void OnEnable()
    {
        if (signalChannel != null)
        {
            signalChannel.OnSignal += InvokeAll;
        }
    }

    private void OnDisable()
    {
        if (signalChannel != null)
        {
            signalChannel.OnSignal -= InvokeAll;
        }
    }

    protected virtual void InvokeAll()
    {
        foreach (BaseReactor reactor in reactors)
        {
            if (reactor != null && reactor.isActiveAndEnabled)
            {
                reactor.React();
            }
        }
    }
}