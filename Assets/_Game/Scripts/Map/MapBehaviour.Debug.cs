#if UNITY_EDITOR || DEVELOPMENT_BUILD
/// <summary>Hook for the rooms debug window (Tools/Debug/Rooms) and dev build companion.</summary>
public partial class MapBehaviour
{
    /// <summary>
    /// Forgets the node being played. Without it, clearing a room opened by hand would count for
    /// that node, and on a final fight it would end the run and save a victory.
    /// </summary>
    public void DropEnteredNode()
    {
        if (entered == null) return;
        entered = null;
        rooms.Clear();
        roomCompleted = false;
        progress.StepBack();
        Refresh();
    }
}
#endif
