using UnityEngine;
using System.Collections.Generic;

public class PowerUpNotificator : MonoBehaviour
{
    public static PowerUpNotificator InstanceP;

    // lIst of observers.
    private List<IPowerUp> _obs = new List<IPowerUp>();
    private void Awake()
    {
        if (InstanceP != null && InstanceP != this)
        {
            Destroy(gameObject);
            return;
        }
        InstanceP = this;
    }

    public void Attach(IPowerUp obs)
    {
        if(obs == null)return;
        if (_obs.Contains(obs)) return;
        Debug.Log("Observer Attached: " + obs);
       _obs.Add(obs);
    }
    public void Detach(IPowerUp obs)
    {
        if(obs ==null)return;
        Debug.Log("Observer Detached: " + obs);
        _obs.Remove(obs);
    }

    public void Notify(PowerUpData data)
    {
        /* 
        1. POSIBLE CHANGE - FOR - COUNT -1 TO 0 -> SECURITY.

        for (int i = _observers.Count - 1; i >= 0; i--)
        {
            _observers[i].OnPowerUpBuy(data);
        }
        */

        if (data == null)
        {
            Debug.LogError("No se puede notificar un PowerUpData nulo.", this);
            return;
        }

        Debug.Log("Notifying " + data.powerUpName);
        for(int i = 0; i < _obs.Count; i++)
        {
            _obs[i].OnPowerUpBuy(data);
        }
    }

    /// <summary>True while Replay re-buys the owned items: one-shot effects (a heal) skip it.</summary>
    public bool IsReplaying { get; private set; }

    /// <summary>
    /// Resets every effect and buys <paramref name="items"/> again, in order. Effects stack, so
    /// this is the only way to take one item away: reset everything and re-apply the rest.
    /// </summary>
    public void Replay(IReadOnlyList<PowerUpData> items)
    {
        IsReplaying = true;
        try
        {
            for (int i = 0; i < _obs.Count; i++)
            {
                _obs[i].ResetEffect();
            }
            for (int i = 0; i < items.Count; i++)
            {
                Notify(items[i]);
            }
        }
        finally
        {
            IsReplaying = false;
        }
    }
}
