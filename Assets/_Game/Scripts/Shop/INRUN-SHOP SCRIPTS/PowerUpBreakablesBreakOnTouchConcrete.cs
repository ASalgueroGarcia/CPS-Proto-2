using UnityEngine;

public class PowerUpBreakablesBreakOnTouchConcrete : PowerUpConcreteBase
{
    [SerializeField] private PlayerStatsManager s;

    private void Awake()
    {
        if (s == null)
        {
            s = PlayerStatsManager.Instance;
        }
    }

    protected override void Apply(float v)
    {
        PlayerStatsManager stats = PlayerStatsManager.Instance;

        if (stats == null)
        {
            Debug.LogError("PlayerStatsManager no encontrado.", this);
            return;
        }

        if (v >0f)
        {
            stats.SetPlayerBreakBreakeables(true);
        }
        else
        {
            stats.SetPlayerBreakBreakeables(false);
        }
    }
}