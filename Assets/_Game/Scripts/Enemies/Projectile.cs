using UnityEngine;
using Core.Utils;

public class Projectile : MonoBehaviour
{
    private float damage;
    private Rigidbody rb;

    [Header("Explosion Settings")]
    [SerializeField] private bool isExplosive = true;
    [SerializeField] private float explosionRadius = 3.5f;
    [SerializeField] private GameObject explosionEffectPrefab;
    [SerializeField] private float explosionDuration = 2f;
    [SerializeField] private float knockbackForce = 10f;

    public void Setup(Vector3 targetPos, float dmg, float angle)
    {
        damage = dmg;
        rb = gameObject.GetOrAddComponent<Rigidbody>();

        rb.isKinematic = false;
        rb.useGravity = true;

        // 1. Get the distances
        Vector3 displacement = targetPos - transform.position;
        float deltaY = displacement.y; // Height difference
        
        Vector3 planarTarget = new Vector3(targetPos.x, 0, targetPos.z);
        Vector3 planarPosition = new Vector3(transform.position.x, 0, transform.position.z);
        float distanceX = Vector3.Distance(planarPosition, planarTarget);

        // 2. Physics Math: Solve for Speed (v)
        // Formula: v^2 = (g * x^2) / (2 * cos^2(theta) * (x * tan(theta) - y))
        float g = Mathf.Abs(Physics.gravity.y);
        float theta = angle * Mathf.Deg2Rad; // Convert angle to radians
        
        // Calculate the denominator of the projectile formula
        float cosTheta = Mathf.Cos(theta);
        float denominator = 2 * (cosTheta * cosTheta) * (distanceX * Mathf.Tan(theta) - deltaY);

        // Safety check: if denominator is <= 0, the target is physically impossible to hit at this angle
        if (denominator <= 0)
        {
            Debug.LogWarning("Target is unreachable at this angle! Defaulting to time-based launch.");
            // Fallback: Just use a flat speed if the math fails
            rb.linearVelocity = (planarTarget - planarPosition).normalized * 15f + Vector3.up * 10f;
            return;
        }

        float speedSquared = (g * distanceX * distanceX) / denominator;
        float speed = Mathf.Sqrt(speedSquared);

        // 3. Construct the Velocity Vector
        Vector3 horizontalDirection = (planarTarget - planarPosition).normalized;
        Vector3 launchVelocity = horizontalDirection * (speed * Mathf.Cos(theta));
        launchVelocity.y = speed * Mathf.Sin(theta);

        // Apply to Rigidbody
        rb.linearVelocity = launchVelocity;

        // Make the projectile face the direction of travel
        transform.forward = launchVelocity.normalized;

        Destroy(gameObject, 5f);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (isExplosive)
        {
            Explode();
        }
        else if (other.CompareTag("Player") || other.GetComponent<Player>() != null)
        {
            Health playerHealth = other.GetComponent<Health>();
            if (playerHealth != null) playerHealth.TakeDamage(damage);
            Destroy(gameObject);
        }
        else if (other.gameObject.layer == LayerMask.NameToLayer("Default") || other.CompareTag("Ground"))
        {
            Destroy(gameObject);
        }
    }

    private void Explode()
    {
        if (explosionEffectPrefab != null)
        {
            GameObject effect = Instantiate(explosionEffectPrefab, transform.position, Quaternion.identity);
            Destroy(effect, explosionDuration);
        }

        Collider[] hits = Physics.OverlapSphere(transform.position, explosionRadius);
        var damagedEnemies = new System.Collections.Generic.HashSet<Health>();
        foreach (var hit in hits)
        {
            // Damage Player
            if (hit.CompareTag("Player"))
            {
                Health h = hit.GetComponent<Health>();
                if (h != null) h.TakeDamage(damage, transform.position, knockbackForce);
            }
            // Damage Enemies (optional, based on design)
            else if (hit.CompareTag("Enemy") && hit.gameObject != gameObject)
            {
                Health h = hit.GetComponentInParent<Health>();
                if (h != null && damagedEnemies.Add(h)) h.TakeDamage(damage * 0.5f, transform.position, knockbackForce);
            }
        }

        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        if (isExplosive)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, explosionRadius);
        }
    }
}