using UnityEngine;

/// <summary>
/// Pure math for where an attack points. On keyboard and mouse the swing goes towards the
/// cursor, not along the last move: steering the swing with WASD made it hard to tell
/// where the hit would land. Kept free of input and scene state so it can be tested.
/// </summary>
public static class PlayerAimRules
{
    /// <summary>
    /// A cursor closer than this to the player gives no usable direction: the player keeps
    /// the way they face instead of spinning on a pixel of mouse jitter.
    /// </summary>
    public const float MinCursorDistance = 0.1f;

    /// <summary>
    /// Flat direction from the player to the point the cursor ray hits on the ground plane
    /// at the player's feet. False when the ray misses the plane or the cursor sits on the player.
    /// </summary>
    public static bool TryGetCursorDirection(Ray cursorRay, Vector3 playerPosition, out Vector3 direction)
    {
        direction = Vector3.zero;

        // The plane is at the feet, not at the floor of the room: the player can stand on a
        // step, and the swing must still point at the spot under the cursor.
        Plane ground = new Plane(Vector3.up, playerPosition);
        if (!ground.Raycast(cursorRay, out float enter)) return false;

        Vector3 toCursor = cursorRay.GetPoint(enter) - playerPosition;
        toCursor.y = 0f;
        if (toCursor.sqrMagnitude < MinCursorDistance * MinCursorDistance) return false;

        direction = toCursor.normalized;
        return true;
    }

    /// <summary>Flat direction the move stick or keys point at, or zero when they rest.</summary>
    public static Vector3 MoveInputDirection(Vector2 input)
    {
        Vector3 flat = new Vector3(input.x, 0f, input.y);
        return flat.sqrMagnitude > 0.01f ? flat.normalized : Vector3.zero;
    }
}
