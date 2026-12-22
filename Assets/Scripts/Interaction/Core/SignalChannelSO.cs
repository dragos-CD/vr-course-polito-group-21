using System;
using UnityEngine;
//creare l'asset dal menu se serve creare un nuovo canale di segnale (es. per un pulsante, un trigger, ecc.). I segnali possono essere inviati da un "Sensor" e ricevuti da un "Reactor".
[CreateAssetMenu(menuName = "Interaction/Signal Channel")]
public class SignalChannelSO : ScriptableObject
{
    public event Action OnSignal;

    [ContextMenu("Test Signal")]
    public void Raise()
    {
        OnSignal?.Invoke();
    }
}