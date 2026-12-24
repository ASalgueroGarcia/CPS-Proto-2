#if UNITY_EDITOR || DEVELOPMENT_BUILD
public sealed partial class AliceStateMachine
{
    /// <summary>
    /// Starts an attack now, whatever the stage, the distance and the cooldowns. Ignored while she
    /// changes stage or is underground: her invulnerability ends with those.
    /// </summary>
    public AliceEventFlags StartAttack(AlicePhase phase)
    {
        if (Phase == AlicePhase.Dead || Phase == AlicePhase.StageTransition || Phase == AlicePhase.Teleporting)
            return AliceEventFlags.None;

        _subPhaseTimer = 0f;
        switch (phase)
        {
            case AlicePhase.ScytheAttack:
                return BeginScythe();

            case AlicePhase.TeaGunAttack:
                Phase = AlicePhase.TeaGunAttack;
                SubPhase = AliceAttackSubPhase.Anticipation;
                return AliceEventFlags.StartedTeaGunAnticipation;

            case AlicePhase.SlammingAttack:
                Phase = AlicePhase.SlammingAttack;
                SubPhase = AliceAttackSubPhase.Anticipation;
                _slamWindowDamageTaken = 0f;
                return AliceEventFlags.StartedSlamCharge;

            case AlicePhase.Summoning:
                _forceNextSummon = true;
                return EnterSummoning();

            case AlicePhase.Teleporting:
                Phase = AlicePhase.Teleporting;
                SubPhase = AliceAttackSubPhase.BurrowDigging;
                return AliceEventFlags.StartedTeleportDig;

            default:
                return AliceEventFlags.None;
        }
    }
}
#endif
