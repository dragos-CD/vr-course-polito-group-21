using UnityEngine;
//Implementare questa classe per creare un "Sensor" che invia un segnale (es. quando viene premuto un pulsante, quando un oggetto entra in un trigger, ecc.).
public abstract class BaseSensor : MonoBehaviour
{
    [SerializeField] private SignalChannelSO signalChannel;

    protected void SendSignal()
    {
        if (signalChannel != null)
        {
            signalChannel.Raise();
        }
    }
}