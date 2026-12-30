using UnityEngine;
using System;

public class Ticket : MonoBehaviour
{
    public event Action OnCollected;

    [SerializeField] private int amount = 1;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")){
            return;
        }

        if (Services.Run == null || !Services.Run.IsActive){
            return;
        }

        Sfx.Play(SoundId.CoinPickUp);

        Services.Run.AddTickets(amount);
        OnCollected?.Invoke();
        Destroy(gameObject);
    }
}
