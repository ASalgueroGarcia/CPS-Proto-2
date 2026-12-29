using UnityEngine;

/// <summary>
/// Marks an on-screen menu panel for <see cref="MenuCursorMode"/>: while any scope is enabled,
/// keyboard / gamepad navigation hides the pointer and pointer hover; leaving the last menu puts
/// both back.
/// </summary>
public class MenuPointerScope : MonoBehaviour
{
    private bool _entered;

    private void OnEnable()
    {
        if (_entered) return;
        _entered = true;
        MenuCursorMode.EnterScope();
    }

    private void OnDisable()
    {
        if (!_entered) return;
        _entered = false;
        MenuCursorMode.ExitScope();
    }

    /// <summary>Attaches a scope to <paramref name="screen"/> if it doesn't have one yet.</summary>
    public static void Attach(GameObject screen)
    {
        if (screen == null) return;
        if (!screen.TryGetComponent(out MenuPointerScope _))
        {
            screen.AddComponent<MenuPointerScope>();
        }
    }
}
