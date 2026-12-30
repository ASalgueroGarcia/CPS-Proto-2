using UnityEngine;

// OBSERVER.
public interface IPowerUp
{
    void OnPowerUpBuy(PowerUpData d);

    // Back to "no items bought": undo what OnPowerUpBuy stacked. The items still owned are
    // bought again right after (PowerUpNotificator.Replay), so an item can be taken away.
    void ResetEffect();
}
