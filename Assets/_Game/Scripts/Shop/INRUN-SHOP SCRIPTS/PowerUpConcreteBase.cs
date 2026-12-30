using UnityEngine;

public abstract class PowerUpConcreteBase : MonoBehaviour, IPowerUp
{
    [Header("POWERUPS SETTINGS")]
    [SerializeField] private PowerUpData.PowerUpType type;
    protected PowerUpData.PowerUpType EffectType => type; //to compare

    protected virtual void OnEnable()
    {
        RegisterWithNotificator();
    }

    protected virtual void Start()
    {
        RegisterWithNotificator();
    }

    private void RegisterWithNotificator()
    {
        PowerUpNotificator notificator = PowerUpNotificator.InstanceP;
        if (notificator == null)
        {
            notificator = FindFirstObjectByType<PowerUpNotificator>();
        }

        if (notificator == null)
        {
            return;
        }

        notificator.Attach(this);
    }

    protected virtual void OnDisable()
    {
        if (PowerUpNotificator.InstanceP != null)
        {
            PowerUpNotificator.InstanceP.Detach(this);
        }
    }

public void OnPowerUpBuy(PowerUpData data)
{
    if (data == null)
    {
        return;
    }

    if (data.effects == null)
    {
        Debug.LogError(
            "El PowerUpData no tiene efectos configurados.",
            data);
        return;
    }

    for (int i = 0; i < data.effects.Length; i++)
    {
        PowerUpData.PowerUpEffect effect = data.effects[i];

        if (effect.type == type)
        {
            Apply(effect.value);
        }
    }
}
    protected abstract void Apply(float value);

    // Only effects that keep their own stack need this: the stats the player and the enemies
    // hold are reset by PlayerStatsManager before the replay.
    public virtual void ResetEffect() { }
}