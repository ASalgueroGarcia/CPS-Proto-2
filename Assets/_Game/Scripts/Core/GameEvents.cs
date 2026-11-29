using System;
using UnityEngine;

/// <summary>
/// Notifications that cross feature boundaries. Core is the only assembly the player and the
/// shop share, so the channel lives here: the shop announces, the player listens.
/// A feature that needs to be told must subscribe on OnEnable and unsubscribe on OnDisable,
/// so a destroyed listener never stays on the list.
/// </summary>
public static class GameEvents
{
    /// <summary>
    /// The shop went on screen and took over: the world is frozen and the player stopped acting.
    /// Raised once per opening, right after the panel is shown.
    /// </summary>
    public static event Action ShopOpened;

    /// <summary>
    /// A power-up was purchased: the player is told to apply its effect.
    /// Raised once per purchase, right after the effect is applied.
    /// </summary>
    public static event Action PowerUpPurchased;

    public static void RaiseShopOpened() => ShopOpened?.Invoke();
    public static void RaisePowerUpPurchased() => PowerUpPurchased?.Invoke();

    // Statics survive entering Play Mode when domain reload is off: a listener left from the
    // previous session would keep firing, so the channel starts empty every session.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ShopOpened = null;
    }
}
