using System.Collections.Generic;
using UnityEngine;

public class ComboDiskProjectile : MonoBehaviour
{
    [Header("DISK SETTINGS")]
    [SerializeField] private float diskSpeed = 25f;
    [SerializeField] private float lifetime = 2f;
    //[SerializeField] private float spinSpeed = 720f;

    [Header("ENEMY LAYER")]
    [SerializeField] private string enemyLayer = "Enemy";

    /*
    [Header("VISUALS")]
    [SerializeField] private Transform visual; //for the visuals.
    */

    [SerializeField] private int maxEnemiesToHit = 2;
    private float diskDamage;
    private int enemiesHit = 0;
    private int enemyLayerId;
    private Rigidbody rb;
    private readonly List<Health> targets = new List<Health>();

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        enemyLayerId = LayerMask.NameToLayer(enemyLayer);
    }

    private void Start()
    {
        Destroy(gameObject, lifetime);
    }
    public void SetDiskDamage(float dmg)
    {
        diskDamage = dmg;
    }
    private void FixedUpdate()
    {
        rb.MovePosition(rb.position + transform.forward * diskSpeed * Time.fixedDeltaTime);
    }

    /*
    private void Update()
    {
        if (visual != null)
        {
            visual.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.Self);
        }
    }
    */
    private void OnTriggerEnter(Collider other)
    {
        if(other.gameObject.layer != enemyLayerId){
            return;
        }

        Health h = other.GetComponentInParent<Health>();
        if(h == null || targets.Contains(h)){
            return;
        }

        targets.Add(h);
        h.TakeDamage(diskDamage, transform.position);
        enemiesHit++;

        if (enemiesHit >= maxEnemiesToHit)
        {
            Destroy(gameObject);
        }
    }
}