using UnityEngine;
//Implementare questa classe per creare un "Reactor" che reagisce a un segnale (es. accendere una lampada, aprire una porta, riprodurre un audio, avviare un'animazione).
public abstract class BaseReactor : MonoBehaviour
{
    public abstract void React();
}