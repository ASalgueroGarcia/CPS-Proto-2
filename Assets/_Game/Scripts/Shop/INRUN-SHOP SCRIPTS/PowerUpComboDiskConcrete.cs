using UnityEngine;

public class PowerUpComboDiskConcrete : PowerUpConcreteBase
{
    [SerializeField] private ScissorsWeapon s;

    [Header("DISK SETTINGS")]
    [SerializeField] private ComboDiskProjectile diskPrefab;
    [SerializeField] private float spawnForwardOffset = 1f; //the distance in front of the player
    [SerializeField] private float diskSpawnHeight = 1f;

    private float diskDamage = 0f;
    private bool subscribed = false;

    protected override void OnEnable()
    {
        base.OnEnable();
        if (diskDamage >0f){
            Subscribe();
        }
    }
    protected override void Start()
    {
        base.Start();
        PlayerStatsManager st = PlayerStatsManager.Instance;
        if (st == null)
        {
            return;   
        }

        for (int i = 0; i < st.InventoryItems.Count; i++)
        {
            PowerUpData powerUp = st.InventoryItems[i];
            if (powerUp == null || powerUp.effects == null){
                continue;
            }
            for (int j = 0; j < powerUp.effects.Length; j++)
            {
                if (powerUp.effects[j].type == PowerUpData.PowerUpType.ComboDisk)
                {
                    Apply(powerUp.effects[j].value);
                }
            }
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        Unsubscribe();
    }

    protected override void Apply(float damageToApply)
    {
        diskDamage += damageToApply;
        Subscribe();
    }

    // Still subscribed, but ShootDisk does nothing at 0 damage.
    public override void ResetEffect()
    {
        diskDamage = 0f;
    }

    private void Subscribe()
    {
        if (subscribed){
            return;
        }
        if (s == null)
        {
            s = FindFirstObjectByType<ScissorsWeapon>();
        }        
        
        if (s == null){
            return;
        }
        s.OnComboFinisherPerformed += ShootDisk;
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (subscribed && s!= null)
        {
            s.OnComboFinisherPerformed -= ShootDisk;
        }
        subscribed = false;
    }

    private void ShootDisk(Transform player)
    {
        if (diskDamage <= 0f || diskPrefab == null){
            return;
        }
        Vector3 diskSpawnPosition = player.position + player.forward * spawnForwardOffset + Vector3.up * diskSpawnHeight;
        ComboDiskProjectile disk = Instantiate(diskPrefab, diskSpawnPosition, player.rotation);
        disk.SetDiskDamage(diskDamage);
    }
}