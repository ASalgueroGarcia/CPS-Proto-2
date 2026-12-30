/// <summary>
/// A player model that can tip sideways while the player turns. Lives in Core so the Player can
/// drive it without depending on the Costume assembly.
/// </summary>
public interface ILeanListener
{
    /// <param name="degrees">How far to tip: positive to the model's right, negative to its left.</param>
    void SetLean(float degrees);
}
