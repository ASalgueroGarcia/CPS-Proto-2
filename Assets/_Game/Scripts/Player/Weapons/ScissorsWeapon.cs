using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(ScissorsWeaponGizmos))]
public class ScissorsWeapon : MonoBehaviour, IWeapon
{

#region Fields

    [Header("Configuration")]
    [SerializeField] private ScissorsWeaponData _data;

    [Header("Animation")]
    /// <summary>Weapon id in the animator controller (0 = unarmed). It is the AnimID parameter.</summary>
    [SerializeField] private int _animatorId = 1;

    [Header("Presentation")]
    /// <summary>
    /// Mesh of the scissors inside the character's rig. It is not a child of the weapon:
    /// the rig comes from the character model, so the mesh is dragged in from there.
    /// </summary>
    [SerializeField] private GameObject _weaponMesh;

    [Header("Combo Steps (leave empty for defaults)")]
    [SerializeField] private ScissorsComboResult[] _comboSteps;

    [Header("Hitboxes (manual)")]
    [SerializeField] private GameObject generalAttackHitbox;
    [SerializeField] private GameObject hitboxAttack12;
    [SerializeField] private GameObject hitboxAttack3;

    [Header("Debug")]
    [SerializeField] private bool showSpecialGizmo = false;

    // Hitbox indices in the rig array (order: general, h12, h3)
    private const int GeneralHitboxIndex = 0;
    private const int Hitbox12Index = 1;
    private const int Hitbox3Index = 2;

    // Name of the scissors mesh inside the character rig (SARAH_Animations_V1 > Scissors_Geo).
    // It is the fallback for when the mesh was not dragged into the Inspector.
    private const string WeaponMeshName = "Scissors_Geo";

    // Defaults used when the Inspector _comboSteps array is empty.
    // Matches the original GetScissorsStepResult switch behavior.
    // The push comes from the weapon (ScissorsWeaponData.knockBackForce); a step's Knockback
    // is only extra on top of it. The heavy attack has its own (specialKnockbackForce).
    private static readonly ScissorsComboResult[] _defaultComboSteps = new[]
    {
        new ScissorsComboResult
        {
            DamageMultiplier = 1f, CritBonus = 0f, Knockback = 0f,
            Color = Color.white, AnimState = PlayerAnimator.Attack01State,
            HitboxIndex = Hitbox12Index, UseRandomLightClip = true,
        },
        new ScissorsComboResult
        {
            DamageMultiplier = 1.2f, CritBonus = 0f, Knockback = 0f,
            Color = Color.yellow, AnimState = PlayerAnimator.Attack02State,
            HitboxIndex = Hitbox12Index, UseRandomLightClip = true,
        },
        new ScissorsComboResult
        {
            DamageMultiplier = 1.5f, CritBonus = 0.25f, Knockback = 0f,
            Color = Color.red, AnimState = PlayerAnimator.Attack03State,
            HitboxIndex = Hitbox3Index, UseRandomLightClip = false,
        },
    };

    // Runtime state
    public event System.Action<Health> OnComboFinishedKillEnemy;
    public event System.Action<Health> OnHeavyAttackKillEnemy;
    public event System.Action<Transform> OnComboFinisherPerformed;
    public event System.Action<Transform> OnHeavyAttackPerformed;

    private Player _player;
    private WeaponComboSystem _combo;
    private WeaponHitboxRig _rig;
    private List<Health> _hitEnemies = new List<Health>();
    private List<IBreakable> _hitBreakables = new List<IBreakable>();
    private float _specialTimer = 0f;
    private float _lastHeavyTime = 0f;
    private float _specialCooldownItemMultiplier=1f;
    private float _specialDamageItemMultiplier= 1f;
    private float _specialRangeItemMultiplier=1f;
    private float _normalAttackCooldownItemMultiplier=1f;
    private float _normalDamageItemMultiplier=1f;
    private float _comboStepDamageB = 0f;
    private float _critChanceItemMultiplier = 1f;
    private bool _wasHit = false;
    private float _currentDamage;
    private float _currentCritChance;
    private float _currentKnockback;
    private int _currentStepInd = 0;

    private Color _originalColor;

    /// <summary>Layer of the controller that plays the scissors clips (not the Base layer).</summary>
    private int _animatorLayerIndex = PlayerAnimator.BaseLayerIndex;

    /// <summary>Mesh of the scissors found by name, for when the Inspector field was left empty.</summary>
    private GameObject _resolvedWeaponMesh;

    // The heavy attack spins in place, so it travels less than a light attack.
    private const float SpecialLungeFactor = 0.4f;

#endregion
#region Unity Lifecycle

    private void Awake()
    {
        // Work on a runtime copy so shop upgrades don't mutate the shared asset.
        if (_data != null) _data = Instantiate(_data);
    }

    public void Initialize(Player player)
    {
        _player = player;
        if (BodyRenderer != null) _originalColor = BodyRenderer.material.color;

        // The scissors clips live on their own layer of the controller. The code has to
        // cross-fade there: the layerless overload would aim at the Base layer, which
        // only carries the unarmed clips.
        _animatorLayerIndex = PlayerAnimator.LayerIndex(player != null ? player.animator : null, PlayerAnimator.ScissorsLayer);

        _combo = new WeaponComboSystem(
            _data.comboResetTime,
            _data.attackCooldown * _normalAttackCooldownItemMultiplier,
            _defaultComboSteps.Length);
        _rig = new WeaponHitboxRig(
            new[] { generalAttackHitbox, hitboxAttack12, hitboxAttack3 },
            HandleHit);
        _rig.DisableAll();
        _rig.SubscribeAll();
    }

    // Re-subscribe the hitbox rig after a disable/enable cycle so hits land
    // again if the weapon is pooled or the GameObject is toggled.
    private void OnEnable()
    {
        if (_rig != null) _rig.SubscribeAll();
    }

    public void OnDisable()
    {
        _rig?.UnsubscribeAll();
        _hitEnemies.Clear();
        _hitBreakables.Clear();
    }

    private void OnDestroy()
    {
        // Destroy the runtime copy of the ScriptableObject asset to avoid leaking it
        // across Play mode sessions in the Editor.
        if (_data != null) Destroy(_data);
    }

    public void OnEquip()
    {
        _hitEnemies.Clear();
        _hitBreakables.Clear();
        ResetCombo();
    }

    public void OnUnequip()
    {
        _rig?.DisableAll();
    }

#endregion
#region Combat

    public void OnAttackInput()
    {
        if (_wasHit)
        {
            ResetCombo();
            _wasHit = false;
        }

        ComboStep step = _combo.AdvanceStep();
        _currentStepInd = step.Index;

        // Last step of the combo -> notify -> the disk item.
        if (_currentStepInd >= _defaultComboSteps.Length)
        {
            OnComboFinisherPerformed?.Invoke(PlayerTransform);
        }

        ScissorsComboResult result = GetStep(step.Index);
        float cD = Mathf.Pow(1f + _comboStepDamageB, Mathf.Max(0, step.Index- 1));        

        _currentDamage = _data.weaponBaseDamage * result.DamageMultiplier * _normalDamageItemMultiplier * cD;
        _currentCritChance = Mathf.Clamp01((_data.baseCritChance + result.CritBonus) * _critChanceItemMultiplier);
        _currentKnockback = Knockback + result.Knockback;
        
        PlayStepSound(result);

        Animator anim = Animator;
        if (anim != null)
        {
            anim.CrossFadeInFixedTime(result.AnimState, 0.05f, _animatorLayerIndex, float.NegativeInfinity);
            Debug.Log($"[COMBO] Playing {result.AnimState} (Step {step.Index})");
        }

        // The attack pushes the player forward a little, along the way they are facing.
        StartLunge();

        _hitEnemies.Clear();
        _hitBreakables.Clear();

        SetPlayerColor(result.Color);
    }

    /// <summary>
    /// Pushes the player forward along the current facing, which the attack input has just
    /// turned towards the aim. The distance is the spec, so the push is not tied to the
    /// animation: it finishes on its own.
    /// </summary>
    private void StartLunge()
    {
        if (_player == null || _player.Locomotion == null || _data == null) return;

        _player.Locomotion.StartLunge(PlayerTransform.forward, _data.lungeDistance);
    }

    public void OnHeavyAttackInput()
    {
        Sfx.Play(SoundId.PlayerHeavy);
        _specialTimer = _data.specialCooldown * _specialCooldownItemMultiplier;
        _lastHeavyTime = Time.time;

        Renderer br = BodyRenderer;
        if (br != null) br.material.color = Color.cyan;

        Animator anim = Animator;
        if (anim != null)
        {
            // The controller has no trigger for the heavy attack: the state is played
            // directly on the weapon layer.
            anim.CrossFadeInFixedTime(PlayerAnimator.StrongAttackState, 0.05f, _animatorLayerIndex, float.NegativeInfinity);
        }

        // The heavy attack spins in place, so it nudges the player forward, not a full lunge.
        if (_player != null && _player.Locomotion != null && _data != null)
        {
            _player.Locomotion.StartLunge(PlayerTransform.forward, _data.lungeDistance * SpecialLungeFactor);
        }
    }

    public void SetSpecialCooldownMultiplier(float m)
    {
        _specialCooldownItemMultiplier =Mathf.Max(0f, m);
    }

    public void SetSpecialDamageMultiplier(float m)
    {
        _specialDamageItemMultiplier = Mathf.Max(0f, m);
    }
    public void SetSpecialRangeMultiplier(float m)
    {
        _specialRangeItemMultiplier = Mathf.Max(0.05f, m);
    }
    public void SetNormalAttackCooldownMultiplier(float m)
    {
        float n = Mathf.Max(0f, m);
        if (Mathf.Approximately(n, _normalAttackCooldownItemMultiplier)){
            return;
        }
        _normalAttackCooldownItemMultiplier = n;
        RefreshTuning();
    }

    /// <summary>The combo keeps its own copy of the timings: call this after changing them in Data.</summary>
    public void RefreshTuning()
    {
        if (_data == null || _combo == null) return;

        _combo = new WeaponComboSystem(_data.comboResetTime, _data.attackCooldown * _normalAttackCooldownItemMultiplier, _defaultComboSteps.Length);
    }

    /// <summary>Makes the special attack ready again.</summary>
    public void ClearCooldowns() => _specialTimer = 0f;

    public void SetNormalAttackDamageMultiplier(float m)
    {
        _normalDamageItemMultiplier = Mathf.Max(0f, m);
    }
    public void SetComboStepDamageBonus(float b)
    {
        _comboStepDamageB = Mathf.Max(0f, b);
    }

    public void SetCritChanceMultiplier(float m)
    {
        _critChanceItemMultiplier = Mathf.Max(0f, m);
    }

    public void ExecuteHeavyDamage()
    {
        Debug.Log("Executing Special Attack (Sphere AOE)");

        Transform pt = PlayerTransform;
        Vector3 origin = pt != null ? pt.position : transform.position;
        LayerMask layer = EnemyLayer;
        Collider[] hitEnemies = Physics.OverlapSphere(origin, _data.specialRange * _specialRangeItemMultiplier, layer);
        List<Health> damagedE = new List<Health>();

        for (int i = 0; i < hitEnemies.Length; i++)
        {
            Health h = hitEnemies[i].GetComponentInParent<Health>();
            if (h == null || damagedE.Contains(h)){
                continue;
            }
            damagedE.Add(h);

            bool alive = h.currentHealth > 0f;
            h.TakeDamage(_data.weaponBaseDamage * 2 * _specialDamageItemMultiplier, origin, _data.specialKnockbackForce);

            //if killed with the heavy attack -> notifyy
            if (alive && h.currentHealth <= 0f)
            {
                OnHeavyAttackKillEnemy?.Invoke(h);
            }
        }
        OnHeavyAttackPerformed?.Invoke(pt);
        StartCoroutine(ShowSpecialAOEVisual());
    }

    private IEnumerator ShowSpecialAOEVisual()
    {
        showSpecialGizmo = true;
        yield return new WaitForSeconds(0.3f);
        showSpecialGizmo = false;
    }

#endregion
#region Combo Management

    private ScissorsComboResult GetStep(int index)
    {
        ScissorsComboResult[] source = (_comboSteps != null && _comboSteps.Length > 0)
            ? _comboSteps
            : _defaultComboSteps;
        int clamped = Mathf.Clamp(index - 1, 0, source.Length - 1);
        ScissorsComboResult step = source[clamped];

        return step;
    }

    private void PlayStepSound(ScissorsComboResult result)
    {
        Sfx.Play(result.UseRandomLightClip ? SoundId.PlayerSwing : SoundId.PlayerFinisher);
    }

    public void OnDamageReceived()
    {
        _wasHit = true;
        _rig?.DisableAll();
        ResetCombo();
        _player?.Locomotion?.StopLunge();
    }

    public bool ShouldResetCombo()
    {
        return _combo != null && _combo.ShouldResetByTimeout();
    }

    public void TickTimers()
    {
        if (_specialTimer > 0) _specialTimer -= Time.deltaTime;
        if (_combo != null && _combo.ShouldResetByTimeout())
            ResetCombo();
    }

    public void ResetCombo()
    {
        _combo?.Reset();
        SetPlayerColor(_originalColor);
    }

#endregion
#region Animation Events

    public void OnAnimationEvent(string evt)
    {
        switch (evt)
        {
            case "EnableHitbox":
                EnableHitboxForCombo();
                break;
            case "EnableHitbox12":
                _rig.Enable(Hitbox12Index);
                break;
            case "EnableHitbox3":
                _rig.Enable(Hitbox3Index);
                break;
            case "DisableHitbox":
                _rig.DisableAll();
                break;
            case "ExecuteHeavyDamage":
                ExecuteHeavyDamage();
                break;
            case "OpenComboWindow":
                // The clips still fire it, but the window no longer gates anything: the grace
                // period (comboResetTime) is the only clock that ends a chain. Listed here so
                // the event is answered on purpose instead of falling through.
                break;
            case "ReturnToIdle":
                break;
            case "ResetCombo":
                ResetCombo();
                break;
            case "DebugPlayAttack3":
                while (_combo != null && _combo.CurrentStep < 3) _combo.AdvanceStep();
                Animator anim = Animator;
                if (anim != null)
                    anim.CrossFadeInFixedTime(PlayerAnimator.Attack03State, 0.05f, _animatorLayerIndex, float.NegativeInfinity);
                break;
        }
    }

    private void EnableHitboxForCombo()
    {
        if (_combo == null || _combo.CurrentStep == 0) return;

        Debug.Log($"Hitbox ENABLED via Animation Event. Combo Step: {_combo.CurrentStep}");

        int hitboxIndex = GetStep(_combo.CurrentStep).HitboxIndex;
        if (_rig.GetHitbox(hitboxIndex) == null) hitboxIndex = GeneralHitboxIndex;
        _rig.Enable(hitboxIndex);
    }

#endregion
#region Presentation

    /// <summary>
    /// Shows or hides the scissors in the character's rig. The rig keeps the mesh of
    /// every weapon, so the one that is not held has to be taken out of sight.
    /// </summary>
    public void SetMeshVisible(bool visible)
    {
        GameObject mesh = ResolveWeaponMesh();
        if (mesh == null) return;

        mesh.SetActive(visible);
    }

    /// <summary>
    /// The scissors live in the character rig, not under the weapon, so the mesh is
    /// looked up by name when it was not dragged into the Inspector: the rig is a
    /// vendor model and its contents change between Sarah revisions.
    /// </summary>
    private GameObject ResolveWeaponMesh()
    {
        if (_weaponMesh != null) return _weaponMesh;
        if (_resolvedWeaponMesh != null) return _resolvedWeaponMesh;

        Transform[] children = GetComponentsInChildren<Transform>(true);
        GameObject inactive = null;

        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name != WeaponMeshName) continue;

            // The prefab carries more than one Sarah, so the one on screen wins.
            if (children[i].gameObject.activeInHierarchy)
            {
                _resolvedWeaponMesh = children[i].gameObject;
                return _resolvedWeaponMesh;
            }

            if (inactive == null) inactive = children[i].gameObject;
        }

        _resolvedWeaponMesh = inactive;
        return _resolvedWeaponMesh;
    }

#endregion
#region Hit Handling

    private void SetPlayerColor(Color color)
    {
        Renderer br = BodyRenderer;
        if (br != null) br.material.color = color;
    }

    private void HandleHit(Collider other)
    {
        Health targetHealth = other.GetComponentInParent<Health>();

        if (targetHealth != null)
        {
            bool isEnemy = other.CompareTag("Enemy")
                || (other.transform.root != null && other.transform.root.CompareTag("Enemy"))
                || other.gameObject.layer == 6;

            if (isEnemy && !_hitEnemies.Contains(targetHealth) && targetHealth.gameObject != transform.root.gameObject)
            {
                bool isCrit = Random.value < _currentCritChance;
                float finalDamage = isCrit ? _currentDamage * 2 : _currentDamage;
                bool alive = targetHealth.currentHealth > 0f;

                targetHealth.TakeDamage(finalDamage, transform.root.position, _currentKnockback);
                _hitEnemies.Add(targetHealth);

                //if killed with the last step of the combo -> notify
                bool isFinisher = _currentStepInd >= _defaultComboSteps.Length;
                if (alive && isFinisher && targetHealth.currentHealth <= 0f)
                {
                    OnComboFinishedKillEnemy?.Invoke(targetHealth);
                }
                Debug.Log($"[Combat] {transform.root.name} hit {targetHealth.gameObject.name} for {finalDamage} damage");
            }
        }
        else if (other.CompareTag("Breakeable"))
        {
            IBreakable breakable = other.GetComponent<IBreakable>();
            if (breakable != null && !_hitBreakables.Contains(breakable))
            {
                breakable.TakeDamage(1);
                _hitBreakables.Add(breakable);
            }
        }
    }

#endregion
#region Properties

    public ScissorsWeaponData Data => _data;

    // What the items multiply (1 = no item).
    public float NormalDamageMultiplier => _normalDamageItemMultiplier;
    public float CritChanceMultiplier => _critChanceItemMultiplier;
    public float NormalCooldownMultiplier => _normalAttackCooldownItemMultiplier;
    public float SpecialDamageMultiplier => _specialDamageItemMultiplier;
    public float SpecialRangeMultiplier => _specialRangeItemMultiplier;
    public float SpecialCooldownMultiplier => _specialCooldownItemMultiplier;

    public string Name => "Scissors";

    /// <summary>Weapon id in the animator controller (0 = unarmed).</summary>
    public int AnimatorId => _animatorId;

    /// <summary>Layer of the controller that plays the scissors clips.</summary>
    public int AnimatorLayerIndex => _animatorLayerIndex;

    public float BaseDamage
    {
        get => _data != null ? _data.weaponBaseDamage : 0f;
        set { if (_data != null) _data.weaponBaseDamage = value; }
    }

    public float BaseCritChance
    {
        get => _data != null ? _data.baseCritChance : 0f;
        set { if (_data != null) _data.baseCritChance = value; }
    }

    /// <summary>
    /// Timestamp of the last light attack. The heavy attack is deliberately excluded: it has
    /// its own cooldown, and folding it in here made combo bookkeeping read a stale timestamp
    /// that reset the chain mid-combo.
    /// </summary>
    public float LastAttackTime => _combo != null ? _combo.LastAttackTime : 0f;

    public int CurrentComboStep => _combo != null ? _combo.CurrentStep : 0;
    public bool HasActiveHitbox => _rig != null && _rig.HasActiveHitbox;
    public bool CanAttack => _combo != null && _combo.CanAttack;
    public float AttackCooldownRemaining => _combo != null ? _combo.AttackCooldownRemaining : 0f;
    public float SpecialTimer => _specialTimer;
    public float SpecialCooldown => _data != null ? _data.specialCooldown : 0f;
    public float AttackAnimationSpeed => _data != null ? _data.attackAnimationSpeed : 1.5f;
    public float SpecialAnimationSpeed => _data != null ? _data.specialAttackAnimationSpeed : 1.2f;
    public bool CanUseSpecial => _specialTimer <= 0f;

    public float GetDamage() => _data != null ? _data.weaponBaseDamage : 0f;

    /// <summary>How hard a light attack pushes the enemies it hits. 0 = they stay in place.</summary>
    public float Knockback => _data != null ? Mathf.Max(0f, _data.knockBackForce) : 0f;

    // Internal accessors for ScissorsWeaponGizmos
    internal bool ShowSpecialGizmo
    {
        get => showSpecialGizmo;
        set => showSpecialGizmo = value;
    }
    internal float AttackRange => _data != null ? _data.attackRange : 0f;
    internal float SpecialRange => _data != null ? _data.specialRange : 0f;
    internal WeaponHitboxRig Rig => _rig;

    // Player-facade shortcuts
    private Animator Animator => _player != null ? _player.animator : null;
    private Renderer BodyRenderer => _player != null ? _player.bodyRenderer : null;
    private LayerMask EnemyLayer => _player != null ? _player.enemyLayer : 0;
    internal Transform PlayerTransform => _player != null ? _player.transform : transform;

#endregion

}
