using System;

/// <summary>
/// The wording of a save slot card, shared by every slot view (the Canvas cards today, an in-world
/// version later) so they all say the same thing. The card shows the performer's name, where they
/// are and how long they have played; currency and dates stay off the card on purpose
/// (GDD > Interface > Menus > Save Slots: "this screen is for telling players apart").
/// </summary>
public static class SlotCardText
{
    private static readonly string[] ActNumerals = { "I", "II", "III" };

    public const string EmptyTitle = "EMPTY";
    public const string UnknownTitle = "UNKNOWN";
    public const string EmptyDetails = "- - - - - - - - - - -\npress to take this place";
    public const string StripAtRest = "SELECT";
    public const string StripTakeTheStage = "TAKE THE STAGE";
    public const string StripTakeThisPlace = "TAKE THIS PLACE";
    public const string StripHoldToErase = "HOLD TO ERASE";
    public const string StripReleaseToKeep = "RELEASE TO KEEP";

    public static string Title(SlotSummary summary)
    {
        if (!summary.Exists) return EmptyTitle;
        return string.IsNullOrEmpty(summary.PerformerName) ? UnknownTitle : summary.PerformerName;
    }

    public static string ActNumeral(int act) => act >= 0 && act < ActNumerals.Length ? ActNumerals[act] : "?";

    public static string Details(SlotSummary summary)
    {
        if (!summary.Exists) return EmptyDetails;
        if (summary.Locked) return "CAN'T OPEN THIS SAVE\nClose other programs and try again";
        if (summary.Unreadable && summary.LastSaved == null) return "DAMAGED SAVE\nPlaying it starts over";

        string text = $"Act {ActNumeral(summary.CurrentAct)} · Scene {summary.CurrentScene + 1}\n" +
                      $"{FormatPlayTime(summary.PlayTimeSeconds)} played";

        return summary.Unreadable ? text + "\nREAD-ONLY" : text;
    }

    /// <summary>The strip under a card: at rest it just says SELECT, focused it says what taking the card does.</summary>
    public static string Strip(SlotSummary summary, bool focused)
    {
        if (!focused) return StripAtRest;
        return summary.Exists ? StripTakeTheStage : StripTakeThisPlace;
    }

    /// <summary>What the player loses when a card is erased; shown while holding erase.</summary>
    public static string EraseConfirm(SlotSummary summary)
    {
        bool named = summary.Exists && !string.IsNullOrEmpty(summary.PerformerName);
        string heading = named ? $"ERASE {Title(summary)}?" : "ERASE THIS CARD?";
        return heading + "\nTickets, upgrades and act progress lost.";
    }

    /// <summary>Gameplay time as the mock writes it: "45 m", "4 h 12 m". Culture-independent.</summary>
    public static string FormatPlayTime(double seconds)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0) return "0 m";

        long totalMinutes = (long)Math.Floor(seconds / 60.0);
        long hours = totalMinutes / 60;
        long minutes = totalMinutes % 60;
        return hours > 0 ? $"{hours} h {minutes:00} m" : $"{minutes} m";
    }
}
