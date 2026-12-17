using UnityEngine;
using System;

public class Ticket : MonoBehaviour
{
    public event Action OnCollected;

    [SerializeField] private int amount = 1;
    [SerializeField] private AudioClip pickUpClip;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")){
            return;
        }

        if (Services.Run == null || !Services.Run.IsActive){
            return;
        }

        if (SoundManager.Instance != null && pickUpClip != null)
        {
            SoundManager.Instance.PlaySound(pickUpClip);
        }

        Services.Run.AddTickets(amount);
        OnCollected?.Invoke();
        Destroy(gameObject);
    }
}
