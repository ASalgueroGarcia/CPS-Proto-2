using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using Core.Utils;


/// <summary>
/// Structure to hold references to the player's modules (locomotion, dash, weapon).
/// (Just a convenient way to pass around the modules as a single object. :) )
/// </summary>
public readonly struct PlayerModules
{
    public readonly PlayerLocomotion Locomotion;
    public readonly PlayerDashController Dash;
    public readonly PlayerWeaponController Weapon;
    public readonly PlayerPitFallController PitFall;

    public PlayerModules(PlayerLocomotion locomotion, PlayerDashController dash, PlayerWeaponController weapon, PlayerPitFallController pitFall = null)
    {
        Locomotion = locomotion;
        Dash = dash;
        Weapon = weapon;
        PitFall = pitFall;
    }
}

/// <summary>
/// Main player class that manages the player's state, input, and interactions with modules like locomotion, dash, and weapon.
/// It also handles player health, damage reception, and state transitions.
/// </summary>
/// Facade Power b*tch
public class Player : MonoBehaviour
{
    public enum PlayerState
    {
        Idle,
        Moving,
        Dashing,
        Attacking,
        SpecialAttacking
    }

#region Fields

    [Header("State Tracker")]
    public PlayerState currentState = PlayerState.Idle;

    [Header("Components")]
    public CharacterController controller;
    public Renderer bodyRenderer;
    public Health playerHealth;
    public AudioSource audioSource;
    public Animator animator;

    [Header("Input Actions")]
    public InputActionReference moveAction;
    public InputActionReference dashAction;
    public InputActionReference attackAction;
    public InputActionReference specialAttackAction;

    [Header("Identification")]
    public LayerMask enemyLayer;

    [Header("Configuration")]
    [SerializeField] private PlayerConfig config;
    [SerializeField] private PlayerData data;

    [Header("Invulnerability Settings")]
    [SerializeField] private float hitInvulnerabilityTime = 0.5f;
    private float hitInvulnerabilityM = 1f;

    [Header("Damage Bus")]
#pragma warning disable CS0414 // Field assigned but never used (dummy field kept for [Header] decoration)
    [SerializeField] private bool _damageBusHeader = false;
#pragma warning restore CS0414
    public event Action<float> OnDamageReceived;
    public event Action OnHitInterrupted;

    private Dictionary<PlayerState, PlayerStateBase> _states;
    private PlayerStateBase _currentStateInstance;

    /// <summary>When the current attack state was entered, used by the attack failsafe.</summary>
    private float _attackStateEnteredTime = 0f;

    private static bool _isPaused;
    private static int _unpausedFrame = -1;

    /// <summary>
    /// Pause menu, shop and other screens over the game. The frame a screen closes still ignores input:
    /// the press that closed it (A on the shop, Resume) must not also dash or attack.
    /// </summary>
    public static bool IsPaused
    {
        get => _isPaused;
        set
        {
            if (_isPaused && !value) _unpausedFrame = Time.frameCount;
            _isPaused = value;
        }
    }

    private static bool PressedThisFrame(InputActionReference action)
    {
        return action != null && action.action != null && action.action.WasPressedThisFrame()
               && Time.frameCount != _unpausedFrame;
    }

    /// <summary>Move input with a null-safe read: the prefab ships the action references unwired
    /// (each scene wires its player instance), so any context without that wiring must read zero
    /// instead of throwing — an unguarded read here crashed the state machine every frame.</summary>
    public Vector2 ReadMoveInput()
    {
        return moveAction != null && moveAction.action != null ? moveAction.action.ReadValue<Vector2>() : Vector2.zero;
    }

    /// <summary>On a gamepad Interact and Special share the North button: next to something usable, it uses it.</summary>
    public static bool InteractableInRange = false;

    /// <summary>Set during scripted walks (room entrance and exit): the states ignore input while it is on.</summary>
    public bool InputLocked { get; set; }

#endregion
#region Unity Lifecycle

    private void Awake()
    {
        // The prefab wires this field to the Sarah model's own Animator through a prefab-instance
        // stub. That stub resolves in the Editor but comes back null in player builds, which left
        // OnAttackInput without an animator: attacks never crossed-faded, the hitbox never armed
        // (its enable call is an animation event on the model), and every run stalled in room 1.
        // The model is a child of this prefab, so resolving it here is safe in both targets.
        if (animator == null) animator = GetComponentInChildren<Animator>(true);

        // Work on runtime copies so shop upgrades don't mutate the shared assets.
        if (config != null) config = Instantiate(config);
        if (data != null) data = Instantiate(data);

        Locomotion = gameObject.GetOrAddComponent<PlayerLocomotion>();
        Dash = gameObject.GetOrAddComponent<PlayerDashController>();
        Weapon = gameObject.GetOrAddComponent<PlayerWeaponController>();
        PitFall = gameObject.GetOrAddComponent<PlayerPitFallController>();

        Locomotion.Initialize(this);
        Dash.Initialize(this);
        Weapon.Initialize(this);
        PitFall.Initialize(this);

        // Push stats from PlayerData ScriptableObject into Health.
        if (playerHealth == null) playerHealth = GetComponent<Health>();
        if (playerHealth != null)
        {
            playerHealth.HurtSound = SoundId.PlayerHurt;
            playerHealth.DeathSound = SoundId.PlayerDeath;
        }
        if (playerHealth != null && data != null)
        {
            playerHealth.maxHealth = data.maxHealth;
            playerHealth.currentHealth = data.maxHealth;
        }

        // Player handles its own knockback via PlayerLocomotion (CharacterController),
        // so disable Health's internal knockback. The listener is (un)subscribed in
        // OnEnable/OnDisable to keep the subscription lifecycle symmetric.
        if (playerHealth != null)
        {
            playerHealth.useInternalKnockback = false;
        }

        InitializeStates();
    }

    private void Update()
    {
        if (Weapon != null) Weapon.TickWeapon();

        if (currentState == PlayerState.Attacking || currentState == PlayerState.SpecialAttacking) {
            // Measured against the time the state was entered, not the last attack: a combo
            // reset clears the weapon's attack timestamp, which would trip this instantly.
            if (Weapon != null && Time.time - _attackStateEnteredTime > attackFailsafeSeconds)
            {
                Debug.LogWarning($"[FAILSAFE] Stuck in attack for >{attackFailsafeSeconds:F1}s. Forcing reset.");
                Weapon.ResetCombo();
                SwitchState(PlayerState.Idle);
            }
        }

        // Read here and not in the states: dashing and the heavy attack ignore the move input,
        // but a direction tapped during them is still the last one the player asked for.
        if (!IsPaused && !InputLocked) Locomotion.RememberInput(ReadMoveInput());

        _currentStateInstance?.Tick();

        Locomotion.Tick();
        PitFall?.Tick();
    }

    private void OnEnable()
    {
        if (playerHealth == null) playerHealth = GetComponent<Health>();

        if (moveAction != null && moveAction.action != null) moveAction.action.Enable();
        if (dashAction != null && dashAction.action != null) dashAction.action.Enable();
        if (attackAction != null && attackAction.action != null) attackAction.action.Enable();
        if (specialAttackAction != null && specialAttackAction.action != null) specialAttackAction.action.Enable();

        // Events
        if (playerHealth != null)
        {
            playerHealth.OnDamageTaken.AddListener(HandleHealthDamage);
            playerHealth.OnKnockbackReceived.AddListener(HandleHealthKnockback);
        }

        
        if (Locomotion != null) OnDamageReceived += Locomotion.HandleDamageReceived;
        if (Weapon != null) OnDamageReceived += Weapon.OnDamageReceived;
        OnDamageReceived += HandleHitInterrupted;

        GameEvents.ShopOpened += HandleShopOpened;
        GameEvents.PowerUpPurchased += HandlePowerUpPurchased;
    }

    private void OnDisable()
    {
        // Tick stops while disabled (shop zoom), so the footsteps have to be stopped here.
        Sfx.Loop(Locomotion, SoundId.PlayerRun, false);
        if (Locomotion != null) Locomotion.StopLean(); // the same goes for a lean caught mid-turn

        if (moveAction != null && moveAction.action != null) moveAction.action.Disable();
        if (dashAction != null && dashAction.action != null) dashAction.action.Disable();
        if (attackAction != null && attackAction.action != null) attackAction.action.Disable();
        if (specialAttackAction != null && specialAttackAction.action != null) specialAttackAction.action.Disable();

        // Remove events
        if (playerHealth != null)
        {
            playerHealth.OnDamageTaken.RemoveListener(HandleHealthDamage);
            playerHealth.OnKnockbackReceived.RemoveListener(HandleHealthKnockback);
        }

        if (Locomotion != null) OnDamageReceived -= Locomotion.HandleDamageReceived;
        if (Weapon != null) OnDamageReceived -= Weapon.OnDamageReceived;
        OnDamageReceived -= HandleHitInterrupted;

        GameEvents.ShopOpened -= HandleShopOpened;
        GameEvents.PowerUpPurchased -= HandlePowerUpPurchased;
    }

    private void OnDestroy()
    {
        // Destroy runtime copies of the ScriptableObject assets to avoid leaking them
        // across Play mode sessions in the Editor.
        if (config != null) Destroy(config);
        if (data != null) Destroy(data);
    }

#endregion
#region State Management

    private void InitializeStates()
    {
        _states = new Dictionary<PlayerState, PlayerStateBase>
        {
            { PlayerState.Idle, new PlayerIdleState() },
            { PlayerState.Moving, new PlayerMovingState() },
            { PlayerState.Dashing, new PlayerDashingState() },
            { PlayerState.Attacking, new PlayerAttackingState() },
            { PlayerState.SpecialAttacking, new PlayerSpecialAttackingState() }
        };

        foreach (var statePair in _states)
        {
            statePair.Value.SetPlayer(this);
        }

        _currentStateInstance = _states[currentState];
        _currentStateInstance.Enter();
    }

    public void SwitchState(PlayerState newState)
    {
        if (currentState == newState) return;

        _currentStateInstance?.Exit();
        currentState = newState;
        _currentStateInstance = _states[newState];
        ApplyAnimatorSpeed(newState);
        _attackStateEnteredTime = Time.time;
        _currentStateInstance.Enter();
    }

#endregion
#region Handlers and Input Checks

    private void HandleHealthDamage(float dmg)
    {
        OnDamageReceived?.Invoke(dmg);
        animator?.SetTrigger(PlayerAnimator.DamagedHash);
        playerHealth.GrantInvulnerability(hitInvulnerabilityTime * hitInvulnerabilityM);
    }

    public void MultiplyHitInvulnerability(float m)
    {
        hitInvulnerabilityM *= Mathf.Max(0f, m);
    }

    /// <summary>The i-frames with no item bought.</summary>
    public void ResetHitInvulnerabilityMultiplier()
    {
        hitInvulnerabilityM = 1f;
    }

    // Named handler so we can unsubscribe symmetrically in OnDisable.
    private void HandleHitInterrupted(float dmg) => OnHitInterrupted?.Invoke();

    public void OnPlayerHit()
    {
        OnDamageReceived?.Invoke(0f);
    }

    // Routes Health knockback events through PlayerLocomotion (CharacterController-based).
    private void HandleHealthKnockback(Vector3 source, float force)
    {
        Locomotion?.ApplyKnockback(transform.position - source, force * 0.1f, 0.2f, force); // source is a position, not a direction
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        IBreakable breakable = hit.collider.GetComponentInParent<IBreakable>();
        breakable?.TryBreakOnPlayerContact();
    }

    /// <summary>
    /// The shop opened and took over the screen. The world is frozen, so nothing of the fight
    /// may carry into it: the hitbox of an attack in flight is killed and the combo chain is
    /// dropped, the same way taking damage drops it.
    /// </summary>
    private void HandleShopOpened()
    {
        Weapon?.ResetCombo();
        SwitchState(PlayerState.Idle);
        animator?.SetTrigger(PlayerAnimator.PickupHash);
    }

    private void HandlePowerUpPurchased()
    {
        animator?.SetTrigger(PlayerAnimator.PickupHash);
    }

    public bool CheckDashInput()
    {
        if (!PressedThisFrame(dashAction)) return false;
        if (!Dash.CanDash())return false;

        Vector2 input = moveAction != null && moveAction.action != null ? moveAction.action.ReadValue<Vector2>() : Vector2.zero;
        Dash.StartDash(new Vector3(input.x, 0, input.y).normalized);
        SwitchState(PlayerState.Dashing);
        return true;
    }

    public bool CheckAttackInput()
    {
        if (!PressedThisFrame(attackAction)) return false;

        Weapon.OnAttackInput(ResolveAttackAim(attackAction));
        return true;
    }

    public bool CheckHeavyAttackInput()
    {
        if (!PressedThisFrame(specialAttackAction)) return false;
        // Not activeControl: a tap shorter than one input update leaves it null.
        if (InteractableInRange && Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame) return false;

        if (Weapon?.CurrentWeapon != null && !Weapon.CurrentWeapon.CanUseSpecial) return false;

        Weapon.OnHeavyAttackInput(ResolveAttackAim(specialAttackAction));
        return true;
    }

    /// <summary>
    /// Where the attack that was just pressed points. Keyboard and mouse aim at the cursor:
    /// swinging along the last WASD move made it hard to tell where a hit would land. A pad
    /// has no cursor, so it aims with the move stick. Zero keeps the way the player faces:
    /// a keyboard-and-mouse press with no usable cursor never falls back to WASD.
    /// </summary>
    private Vector3 ResolveAttackAim(InputActionReference action)
    {
        bool keyboardOrMouse = action != null && action.action != null && PressedOnKeyboardOrMouse(action.action);
        Vector3 cursorAim = Vector3.zero;
        bool hasCursorAim = keyboardOrMouse && TryGetCursorAim(out cursorAim);

        return PlayerAimRules.AttackAim(keyboardOrMouse, hasCursorAim, cursorAim, ReadMoveInput());
    }

    private bool TryGetCursorAim(out Vector3 direction)
    {
        direction = Vector3.zero;
        Camera cam = Camera.main;
        Mouse mouse = Mouse.current;
        if (cam == null || mouse == null) return false;

        Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
        return PlayerAimRules.TryGetCursorDirection(ray, transform.position, out direction);
    }

    private static bool PressedOnKeyboardOrMouse(InputAction action)
    {
        InputControl active = action.activeControl;
        if (active != null) return IsKeyboardOrMouse(active.device);

        // A tap shorter than one input update leaves activeControl null: look for the
        // binding that went down this frame instead.
        foreach (InputControl control in action.controls)
        {
            if (control is ButtonControl button && button.wasPressedThisFrame)
                return IsKeyboardOrMouse(control.device);
        }

        return Gamepad.current == null;
    }

    private static bool IsKeyboardOrMouse(InputDevice device) => device is Keyboard || device is Mouse;

    /// <summary>
    /// Turns the player to face a flat direction at once. The swing and its push follow the
    /// facing, so the turn has to land before the attack starts, not ease in over frames.
    /// </summary>
    public void FaceDirection(Vector3 direction)
    {
        Vector3 flat = new Vector3(direction.x, 0f, direction.z);
        if (flat.sqrMagnitude < 0.0001f) return;

        transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
    }

#endregion
#region Animation and Visual Effects

    private void ApplyAnimatorSpeed(PlayerState state)
    {
        if (animator == null) return;

        float attackSpeed = Weapon?.CurrentWeapon?.AttackAnimationSpeed ?? 1.5f;
        float specialSpeed = Weapon?.CurrentWeapon?.SpecialAnimationSpeed ?? 1.2f;

        switch (state)
        {
            case PlayerState.Moving:
                animator.speed = runAnimationSpeed;
                break;
            case PlayerState.Attacking:
                animator.speed = attackSpeed;
                break;
            case PlayerState.SpecialAttacking:
                animator.speed = specialSpeed;
                break;
            default:
                animator.speed = 1.0f;
                break;
        }
    }

    public void ApplyKnockback(Vector3 direction, float force, float duration)
    {
        Locomotion.ApplyKnockback(direction, force, duration, force);
    }

    public void OnAnimationEvent(string evt)
    {
        Weapon?.OnAnimationEvent(evt);

        // ReturnToIdle only returns the player to Idle; it must NOT clear the combo.
        // The combo chain is ended by the weapon's own grace period (comboResetTime) or by
        // taking damage. Resetting here used to drop every chain back to step 1 as soon as
        // the attack animation finished, which made the grace period unreadable from the Inspector.
        if (evt == "ReturnToIdle"
            && (currentState == PlayerState.Attacking || currentState == PlayerState.SpecialAttacking))
        {
            SwitchState(PlayerState.Idle);
        }
    }

#endregion
#region Debugging

    [ContextMenu("Debug: Play Attack 3")]
    public void DebugPlayAttack3()
    {
        Weapon?.OnAnimationEvent("DebugPlayAttack3");
        SwitchState(PlayerState.Attacking);
    }

#endregion
#region Properties

    public PlayerConfig Config => config;

    public PlayerData Data => data;

    public float speed
    {
        get => config != null ? config.speed : 0f;
        set { if (config != null) config.speed = value; }
    }

    public float dashSpeed
    {
        get => config != null ? config.dashSpeed : 0f;
        set { if (config != null) config.dashSpeed = value; }
    }

    public float gravity => config != null ? config.gravity : 0f;

    public float acceleration => config != null ? config.acceleration : 40f;

    public float deceleration => config != null ? config.deceleration : 80f;

    public float lungeSpeed => config != null ? config.lungeSpeed : 8f;

    public float runAnimationSpeed => config != null ? config.runAnimationSpeed : 1.5f;

    public float dashDuration => config != null ? config.dashDuration : 0.2f;

    public float attackFailsafeSeconds => config != null ? config.attackFailsafeSeconds : 3.0f;

    public PlayerLocomotion Locomotion { get; private set; }
    public PlayerDashController Dash { get; private set; }
    public PlayerWeaponController Weapon { get; private set; }
    public PlayerPitFallController PitFall { get; private set; }

    public PlayerModules Modules => new PlayerModules(Locomotion, Dash, Weapon, PitFall);

    public float GetPlayerDamage() => Weapon != null ? Weapon.GetPlayerDamage() : 0f;

    public float WeaponBaseDamage
    {
        get => Weapon?.CurrentWeapon?.BaseDamage ?? 0f;
        set { if (Weapon?.CurrentWeapon != null) Weapon.CurrentWeapon.BaseDamage = value; }
    }

    public float BaseCritChance
    {
        get => Weapon?.CurrentWeapon?.BaseCritChance ?? 0f;
        set { if (Weapon?.CurrentWeapon != null) Weapon.CurrentWeapon.BaseCritChance = value; }
    }

    public float SpecialTimer => Weapon?.CurrentWeapon?.SpecialTimer ?? 0f;

    public float SpecialCooldown => Weapon?.CurrentWeapon?.SpecialCooldown ?? 0f;

    public int ComboStep => Weapon?.CurrentWeapon?.CurrentComboStep ?? 0;

#endregion
}
