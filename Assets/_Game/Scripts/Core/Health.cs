using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class Health : MonoBehaviour
{

#region Fields

    [Header("Health Settings")]
    [SerializeField] private float _maxHealth = 100f;
    [SerializeField] private float _currentHealth = 100f;

    [Header("Events")]
    // Created here, not only in the Inspector: a Health built in code (a spawner, a test)
    // has no serialized UnityEvents, and every AddListener on them would throw.
    public UnityEvent<float, float> OnHealthChanged = new UnityEvent<float, float>();
    public UnityEvent<float> OnDamageTaken = new UnityEvent<float>();
    public UnityEvent OnDeath = new UnityEvent();
    public UnityEvent<Vector3, float> OnKnockbackReceived = new UnityEvent<Vector3, float>(); // (source, force)

    [Header("Settings")]
    [Tooltip("If true, the entity is always invulnerable to damage. Configured in the Inspector; use GrantInvulnerability() for timed i-frames and SetStateInvulnerability() for state-driven ones.")]
    [SerializeField] private bool isInvulnerable = false;
    public bool useInternalKnockback = true;

    [Header("Visual Feedback")]
    [SerializeField] private Renderer targetRenderer;
    private Color originalColor;
    private Coroutine flashCoroutine;
    private IHitFlash hitFlash;

    [Header("Fall Detection")]
    [SerializeField] private bool checkFall = true;
    [SerializeField] private float fallThreshold = -5f;
    [SerializeField] private float checkInterval = 0.5f;

    private bool isDying = false;
    // Set by RestoreHealth: this body carries HP over from an earlier room.
    private bool healthRestored;

    // Timed i-frames: the time (Time.time) until which damage is ignored. GrantInvulnerability()
    // extends it; a shorter grant never cuts a longer one short.
    private float _invulnerableUntil = -1f;
    // State-driven invulnerability (dash, burrow): on for as long as the state lasts.
    private bool _isInvulnerableByState = false;

    // The last hit that landed, for MergeSameFrameHits.
    private int _lastHitFrame = -1;
    private Vector3 _lastHitSource;

#endregion
#region Unity Lifecycle

    private void Start()
    {
        if (targetRenderer == null) targetRenderer = GetComponentInChildren<Renderer>();
        hitFlash = GetComponent<IHitFlash>();
        if (hitFlash == null && targetRenderer != null)
            originalColor = targetRenderer.material.color;

        // GDD: HP carries over from room to room and is never refilled automatically, so a body
        // given the run's HP (RestoreHealth) keeps it; any other body starts full.
        if (!healthRestored) _currentHealth = _maxHealth;
        OnHealthChanged?.Invoke(_currentHealth, _maxHealth);

        if (checkFall)
        {
            InvokeRepeating(nameof(CheckFall), Random.Range(0f, checkInterval), checkInterval);
        }
    }

#endregion
#region Fall Detection

    private void CheckFall()
    {
        if (isDying) return;

        if (transform.position.y < fallThreshold)
        {
            Die();
        }
    }

#endregion
#region Health

    public void TakeDamage(float amount, Vector3 knockbackSource = default, float knockbackForce = 0f)
    {
        if (IsInvulnerable || isDying) return;

        if (MergeSameFrameHits)
        {
            if (_lastHitFrame == Time.frameCount && _lastHitSource == knockbackSource) return;
            _lastHitFrame = Time.frameCount;
            _lastHitSource = knockbackSource;
        }

        SetHealth(_currentHealth - amount);

        OnDamageTaken?.Invoke(amount);
        // Trigger Orange Hit Flash
        TriggerHitFlash(new Color(1f, 0.5f, 0f));

        // Apply Knockback: internally or delegated to an external receiver (Player).
        if (knockbackForce > 0 && knockbackSource != default)
        {
            if (useInternalKnockback)
                ApplyKnockback(knockbackSource, knockbackForce);
            else
                OnKnockbackReceived?.Invoke(knockbackSource, knockbackForce);
        }

        if (_currentHealth <= 0)
        {
            Die();
        }

        Sfx.Play(HurtSound);
    }

    public void SetHealth(float amount)
    {
        _currentHealth = Mathf.Clamp(amount, 0, _maxHealth);
        OnHealthChanged?.Invoke(_currentHealth, _maxHealth);
    }

    public void SetMaxHealth(float amount)
    {
        _maxHealth = amount;
        _currentHealth = Mathf.Clamp(_currentHealth, 0, _maxHealth);
        OnHealthChanged?.Invoke(_currentHealth, _maxHealth);
    }

    /// <summary>
    /// Gives a new body the HP it had in the previous room (PlayerStatsManager, before Start runs),
    /// so Start doesn't refill it.
    /// </summary>
    public void RestoreHealth(float current, float max)
    {
        healthRestored = true;
        SetMaxHealth(max);
        SetHealth(current);
    }

    public void ResetHealth()
    {
        SetHealth(_maxHealth);
    }

#endregion
#region Visual Feedback

    private void TriggerHitFlash(Color flashColor)
    {
        if (hitFlash == null) hitFlash = GetComponent<IHitFlash>();
        if (hitFlash != null)
        {
            hitFlash.ShowHitFlash();
            return;
        }

        if (targetRenderer == null) return;
        if (flashCoroutine != null) StopCoroutine(flashCoroutine);
        flashCoroutine = StartCoroutine(FlashCoroutine(flashColor));
    }

    private IEnumerator FlashCoroutine(Color flashColor)
    {
        targetRenderer.material.color = flashColor;
        yield return new WaitForSeconds(0.15f);
        targetRenderer.material.color = originalColor;
        flashCoroutine = null;
    }

#endregion
#region Knockback

    private void ApplyKnockback(Vector3 source, float force)
    {
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            Vector3 direction = (transform.position - source).normalized;
            direction.y = 0;
            rb.AddForce(direction * force, ForceMode.Impulse);
        }
        else
        {
            Vector3 direction = (transform.position - source).normalized;
            StartCoroutine(SimpleKnockbackCoroutine(direction, force * 0.1f));
        }
    }

    private IEnumerator SimpleKnockbackCoroutine(Vector3 direction, float distance)
    {
        float elapsed = 0f;
        float duration = 0.2f;
        while (elapsed < duration)
        {
            transform.position += direction * (distance * (1f - (elapsed / duration)));
            elapsed += Time.deltaTime;
            yield return null;
        }
    }

#endregion
#region Invulnerability
    public void GrantInvulnerability(float seconds)
    {
        if (seconds <= 0f) return;
        _invulnerableUntil = Mathf.Max(_invulnerableUntil, Time.time + seconds);
    }

    public void SetStateInvulnerability(bool value)
    {
        _isInvulnerableByState = value;
    }

    /// <summary>Ends the timed i-frames, for damage that a recent hit must not cancel (a pit fall).</summary>
    public void ClearTimedInvulnerability()
    {
        _invulnerableUntil = -1f;
    }
#endregion
#region Death

    /// <summary>
    /// Ends this body outright, whatever its HP or i-frames: for deaths that are not a hit,
    /// like an enemy knocked into a pit. Goes through the same death as damage, so drops,
    /// wave counts and sounds still happen.
    /// </summary>
    public void Kill()
    {
        SetHealth(0f);
        Die();
    }

    private void Die()
    {
        if (isDying) return;
        isDying = true;

        CancelInvoke(nameof(CheckFall));

        OnDeath?.Invoke();
        Debug.Log($"{gameObject.name} has DIED!");

        Sfx.Play(DeathSound);

        Destroy(gameObject, 0.1f);
    }

#endregion
#region Properties

    /// <summary>
    /// For bodies made of several colliders (the Caterpillar): an area attack calls TakeDamage once per
    /// collider, so only the first hit from one source in a frame counts.
    /// </summary>
    public bool MergeSameFrameHits { get; set; }

    /// <summary>Sound library rows for this body, set by whoever owns it.</summary>
    public SoundId HurtSound { get; set; }
    public SoundId DeathSound { get; set; }

    public bool IsInvulnerable
    {
        // Three independent sources: the Inspector flag, a state toggle (dash, burrow)
        // and the timed i-frames granted after a hit.
        get => isInvulnerable || _isInvulnerableByState || Time.time < _invulnerableUntil;
    }

    /// <summary>The Inspector flag: ignores all damage for as long as it is on.</summary>
    public bool AlwaysInvulnerable
    {
        get => isInvulnerable;
        set => isInvulnerable = value;
    }

    public float maxHealth
    {
        get => _maxHealth;
        set => SetMaxHealth(value);
    }

    public float currentHealth
    {
        get => _currentHealth;
        set => SetHealth(value);
    }

#endregion
}
