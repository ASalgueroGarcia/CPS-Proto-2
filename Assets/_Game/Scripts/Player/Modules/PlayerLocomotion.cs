using UnityEngine;

/// <summary>
/// This class handles the player's locomotion, including movement, gravity, and animation.
/// It provides methods to update the player's position and rotation based on input and state.
/// All references (controller, animator) and tunable stats are delegated to the Player facade / config.
/// </summary>
public class PlayerLocomotion : MonoBehaviour
{

#region Fields

    [Header("References")]
    public Transform modelTransform;

    private Vector3 _moveDirection = Vector3.zero;
    /// <summary>Direction the input asks for, normalized.</summary>
    private Vector3 _inputDirection = Vector3.zero;
    /// <summary>Speed the player is actually moving at right now (m/s).</summary>
    private float _currentSpeed = 0f;
    private float _verticalVelocity = 0f;

    /// <summary>Forward push applied while attacking: where it points.</summary>
    private Vector3 _lungeDirection = Vector3.zero;
    /// <summary>How many meters of the push are still left to travel.</summary>
    private float _lungeRemaining = 0f;
    private Quaternion _originalRotation;

    /// <summary>Flat direction the player is still turning to. Zero when there is no turn left.</summary>
    private Vector3 _facingTarget = Vector3.zero;
    /// <summary>Diagonal that lost one of its two keys, and when: see <see cref="FaceReleasedDiagonal"/>.</summary>
    private Vector3 _brokenDiagonal = Vector3.zero;
    private float _brokenDiagonalTime;

    /// <summary>Two keys let go within this time (s) count as let go together.</summary>
    private const float DiagonalReleaseWindow = 0.1f;

    /// <summary>How far the model is tipped into the current turn (degrees, positive = right).</summary>
    private float _lean;
    private ILeanListener[] _leanListeners = System.Array.Empty<ILeanListener>();

    /// <summary>
    /// How fast a knockback can throw the player upwards (m/s). With the project's gravity
    /// of 25 m/s^2 this caps the lift at about 0.5 m - a hop, not a launch into the sky.
    /// </summary>
    private const float MaxKnockbackLift = 5f;

    private Player _player;

#endregion
#region Methods

    public void Initialize(Player player)
    {
        _player = player;
        if (modelTransform == null) modelTransform = player.transform;
        _originalRotation = modelTransform.localRotation;
        _leanListeners = player.GetComponentsInChildren<ILeanListener>(true);
    }

    public void Tick()
    {
        if (Controller == null || !Controller.enabled)
        {
            Sfx.Loop(this, SoundId.PlayerRun, false);
            StopLean();
            return;
        }

        float gravity = _player.gravity;
        Player.PlayerState state = _player.currentState;

        float yawBefore = transform.eulerAngles.y;
        TickTurn(state);
        TickLean(Mathf.DeltaAngle(yawBefore, transform.eulerAngles.y));

        // Stick to ground
        if (Controller.isGrounded && _verticalVelocity < 0)
            _verticalVelocity = -2f;

        // Apply gravity and move the player
        if (state != Player.PlayerState.Attacking && state != Player.PlayerState.SpecialAttacking)
        {
            // Only apply gravity if the player is not dashing
            if (state != Player.PlayerState.Dashing)
                _verticalVelocity -= gravity * Time.deltaTime;
            else
                _verticalVelocity = 0;

            // The dash sets its own velocity, so the ramp must not overwrite it.
            if (state != Player.PlayerState.Dashing)
                UpdateSpeed();

            Vector3 finalMove = _moveDirection;
            finalMove.y = _verticalVelocity;
            Controller.Move(finalMove * Time.deltaTime);
            Sfx.Loop(this, SoundId.PlayerRun, state != Player.PlayerState.Dashing && _currentSpeed > 0.5f);
        }
        else
        {
            // Attacking: the player cannot steer, but the attack pushes them forward a little.
            _verticalVelocity -= gravity * Time.deltaTime;
            Controller.Move(new Vector3(0, _verticalVelocity * Time.deltaTime, 0));
            Sfx.Loop(this, SoundId.PlayerRun, false);

            Vector3 lungeStep = ConsumeLungeStep();
            if (lungeStep != Vector3.zero)
            {
                Controller.Move(lungeStep);
            }
        }
    }

    /// <summary>
    /// Pushes the player forward along a direction. The distance is the spec: the push travels
    /// that many meters in total, whatever the attack animation does.
    /// </summary>
    public void StartLunge(Vector3 direction, float distance)
    {
        if (distance <= 0f) return;

        _lungeDirection = new Vector3(direction.x, 0f, direction.z).normalized;
        _lungeRemaining = distance;
    }

    /// <summary>Cancels a push that is still travelling.</summary>
    public void StopLunge()
    {
        _lungeRemaining = 0f;
        _lungeDirection = Vector3.zero;
    }

    /// <summary>
    /// Returns how far the push travels this frame and consumes it. The push is a displacement
    /// rather than a velocity, so the player travels exactly the requested distance.
    /// </summary>
    private Vector3 ConsumeLungeStep()
    {
        if (_lungeRemaining <= 0f) return Vector3.zero;

        float step = _player.lungeSpeed * Time.deltaTime;
        if (step >= _lungeRemaining) step = _lungeRemaining;

        _lungeRemaining -= step;

        if (_lungeRemaining <= 0f) _lungeDirection = Vector3.zero;

        return _lungeDirection * step;
    }

    public void SetMoveDirection(Vector3 direction)
    {
        // The dash and the scripted freezes set the velocity directly, bypassing the ramp.
        _moveDirection = direction;
        _inputDirection = direction == Vector3.zero ? Vector3.zero : direction.normalized;
        _currentSpeed = direction.magnitude;
    }

    /// <summary>
    /// Drops the current velocity back to the ramp, so the player starts from the movement
    /// speed again. Used when the dash ends: the dash velocity must not carry over.
    /// </summary>
    public void ClearMoveOverride()
    {
        _moveDirection = Vector3.zero;
        _inputDirection = Vector3.zero;
        _currentSpeed = 0f;
    }

    /// <summary>
    /// Asks the player to turn to a direction. The turn eases in over the next frames and always
    /// finishes, even if the key that asked for it is already up.
    /// </summary>
    public void UpdateRotation(Vector3 direction)
    {
        Vector3 flat = new Vector3(direction.x, 0f, direction.z);
        if (flat != Vector3.zero) _facingTarget = flat.normalized;
    }

    private void TickTurn(Player.PlayerState state)
    {
        if (_facingTarget == Vector3.zero) return;

        // Attacks and dashes own the facing: a turn left over from before must not resume after them.
        if (state != Player.PlayerState.Idle && state != Player.PlayerState.Moving)
        {
            _facingTarget = Vector3.zero;
            return;
        }

        Quaternion target = Quaternion.LookRotation(_facingTarget, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, target, Time.deltaTime * _player.Config.rotationSpeed);

        // The ease never quite arrives by itself.
        if (Quaternion.Angle(transform.rotation, target) < 0.5f)
        {
            transform.rotation = target;
            _facingTarget = Vector3.zero;
        }
    }

    /// <summary>
    /// Tips the model into the turn, like a runner taking a corner: the faster the run and the
    /// turn, the more it leans. Only running turns count, so an attack snapping to its aim doesn't.
    /// </summary>
    private void TickLean(float turnedDegrees)
    {
        if (Time.deltaTime <= 0f || _player.Config == null) return;

        PlayerConfig config = _player.Config;
        float turn = Mathf.Clamp(turnedDegrees / Time.deltaTime / config.fullLeanTurnSpeed, -1f, 1f);
        float run = Mathf.Clamp01(_currentSpeed / Mathf.Max(_player.speed, 0.1f));

        SetLean(Mathf.Lerp(_lean, turn * run * config.maxTurnLean, 1f - Mathf.Exp(-config.leanResponse * Time.deltaTime)));
    }

    /// <summary>Stands the model up at once, for when the player stops ticking.</summary>
    public void StopLean() => SetLean(0f);

    private void SetLean(float degrees)
    {
        _lean = degrees;
        foreach (ILeanListener listener in _leanListeners) listener.SetLean(degrees);
    }

    /// <summary>Remembers a diagonal when only one of its two keys is let go.</summary>
    private void TrackDiagonal(Vector3 previous, Vector3 current)
    {
        if (current == previous) return;

        bool wasDiagonal = previous.x != 0f && previous.z != 0f;
        bool isStraight = current.x == 0f || current.z == 0f;
        bool keptOneKey = wasDiagonal && isStraight && Vector3.Dot(previous, current) > 0f;

        _brokenDiagonal = keptOneKey ? previous : Vector3.zero;
        _brokenDiagonalTime = Time.time;
    }

    /// <summary>
    /// Two fingers never lift on the same frame, so letting go of a diagonal ends with a moment of
    /// a single key. Finishing the turn to that key would make it impossible to stay facing diagonally.
    /// </summary>
    private void FaceReleasedDiagonal()
    {
        if (_brokenDiagonal != Vector3.zero && Time.time - _brokenDiagonalTime <= DiagonalReleaseWindow)
            UpdateRotation(_brokenDiagonal);

        _brokenDiagonal = Vector3.zero;
    }

    /// <param name="rotate">False while attacking: the swing keeps the facing it was aimed with.</param>
    public void UpdateFromInput(Vector2 input, bool rotate = true)
    {
        // The input gives a direction and a target speed; the current speed ramps towards it,
        // so the player accelerates into a run and coasts to a stop instead of snapping.
        if (input != Vector2.zero)
        {
            Vector3 previous = _inputDirection;
            _inputDirection = new Vector3(input.x, 0, input.y).normalized;
            TrackDiagonal(previous, _inputDirection);
            if (rotate) UpdateRotation(_inputDirection);
        }
        else
        {
            if (rotate) FaceReleasedDiagonal();
            _inputDirection = Vector3.zero;
        }

        RememberInput(input);

        if (Animator != null)
            Animator.SetBool(PlayerAnimator.IsMovingHash, _inputDirection != Vector3.zero);
    }

    /// <summary>
    /// Keeps the last direction the input pointed at, for a dash pressed with no direction held.
    /// A resting input changes nothing.
    /// </summary>
    public void RememberInput(Vector2 input)
    {
        if (input != Vector2.zero)
            LastInputDirection = new Vector3(input.x, 0f, input.y).normalized;
    }

    /// <summary>
    /// Ramps the current speed towards the speed the input asks for. Accelerating and
    /// decelerating use separate rates, so the player stops quicker than it starts: that
    /// reads as responsive rather than floaty.
    /// </summary>
    private void UpdateSpeed()
    {
        float targetSpeed = _inputDirection == Vector3.zero ? 0f : _player.speed;
        float rate = targetSpeed > _currentSpeed ? _player.acceleration : _player.deceleration;

        _currentSpeed = Mathf.MoveTowards(_currentSpeed, targetSpeed, rate * Time.deltaTime);

        // A tiny leftover would keep the CharacterController creeping after the input stops.
        if (_currentSpeed < 0.01f && targetSpeed == 0f) _currentSpeed = 0f;

        _moveDirection = _inputDirection * _currentSpeed;
    }

    /// <summary>
    /// Applies a knockback: a horizontal push plus a vertical launch.
    /// The vertical part comes from the direction's own Y component, so a caller that wants
    /// the player to stay on the floor just passes a flat direction. It is clamped, because a
    /// big knockback must never launch the player out of the arena.
    /// </summary>
    public void ApplyKnockback(Vector3 direction, float force, float duration, float knockBackForce)
    {
        // Normalised first, so the Y component is a ratio (how much of the push goes up)
        // and does not depend on how long the caller's vector happens to be.
        Vector3 pushDir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.zero;

        Vector3 horizontalDir = new Vector3(pushDir.x, 0f, pushDir.z).normalized;
        _verticalVelocity = Mathf.Clamp(pushDir.y * force, 0f, MaxKnockbackLift);

        if (horizontalDir != Vector3.zero)
            StartCoroutine(KnockbackCoroutine(horizontalDir, knockBackForce, duration));
    }

    private System.Collections.IEnumerator KnockbackCoroutine(Vector3 direction, float force, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            Controller.Move(direction * force * Time.deltaTime);
            t += Time.deltaTime;
            yield return null;
        }
    }

    public void ResetToIdle()
    {
        _facingTarget = Vector3.zero;
        _brokenDiagonal = Vector3.zero;
        _moveDirection = Vector3.zero;
        _inputDirection = Vector3.zero;
        _currentSpeed = 0f;
        _verticalVelocity = 0f;
        StopLunge();
    }

    public void HandleDamageReceived(float dmg)
    {
        ResetToIdle();
    }

#endregion
#region Properties

    public Vector3 MoveDirection => _moveDirection;
    /// <summary>Last direction the input pointed at, normalized. Zero until there is any input.</summary>
    public Vector3 LastInputDirection { get; private set; }
    public float VerticalVelocity => _verticalVelocity;
    /// <summary>Speed the player is actually moving at right now (m/s).</summary>
    public float CurrentSpeed => _currentSpeed;

    private CharacterController Controller => _player.controller;
    private Animator Animator => _player.animator;

#endregion

}
