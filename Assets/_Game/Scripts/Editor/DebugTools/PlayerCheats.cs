using UnityEditor;

/// <summary>The cheats of the player window. They follow the player from room to room and end with Play Mode.</summary>
[InitializeOnLoad]
public static class PlayerCheats
{
    private const string InvincibleKey = "Spectracle.PlayerCheats.Invincible";
    private const string NoWaitsKey = "Spectracle.PlayerCheats.NoWaits";

    static PlayerCheats()
    {
        EditorApplication.update += Apply;
        EditorApplication.playModeStateChanged += change =>
        {
            if (change != PlayModeStateChange.ExitingPlayMode) return;
            SessionState.EraseBool(InvincibleKey);
            SessionState.EraseBool(NoWaitsKey);
        };
    }

    public static bool Invincible
    {
        get => SessionState.GetBool(InvincibleKey, false);
        set
        {
            SessionState.SetBool(InvincibleKey, value);
            Player player = PlayerTuning.CurrentPlayer;
            if (player != null && player.playerHealth != null) player.playerHealth.AlwaysInvulnerable = value;
        }
    }

    /// <summary>The dash and the special attack are always ready.</summary>
    public static bool NoWaits
    {
        get => SessionState.GetBool(NoWaitsKey, false);
        set => SessionState.SetBool(NoWaitsKey, value);
    }

    private static void Apply()
    {
        if (!EditorApplication.isPlaying || (!Invincible && !NoWaits)) return;

        Player player = PlayerTuning.CurrentPlayer;
        if (player == null) return;

        // A new room brings a new player.
        if (Invincible && player.playerHealth != null) player.playerHealth.AlwaysInvulnerable = true;
        if (!NoWaits) return;
        if (player.Dash != null) player.Dash.ClearCooldown();
        ScissorsWeapon weapon = PlayerTuning.WeaponOf(player);
        if (weapon != null) weapon.ClearCooldowns();
    }
}
