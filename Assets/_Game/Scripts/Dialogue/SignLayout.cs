using UnityEngine;

/// <summary>Where a conversation sign hangs on the canvas.</summary>
public static class SignLayout
{
    /// <summary>
    /// The sign hangs over its speaker, but two people talking stand closer than their signs are
    /// wide: then both are pushed apart from the midpoint, each to its own side.
    /// </summary>
    public static Vector2 KeepApart(Vector2 own, Vector2 other, float minDistance, bool leftWhenAligned)
    {
        if (Mathf.Abs(own.x - other.x) >= minDistance) return own;

        bool left = Mathf.Approximately(own.x, other.x) ? leftWhenAligned : own.x < other.x;
        float middle = (own.x + other.x) * 0.5f;
        return new Vector2(middle + (left ? -0.5f : 0.5f) * minDistance, Mathf.Max(own.y, other.y));
    }

    /// <summary>Keeps the whole board on screen.</summary>
    public static Vector2 Clamp(Vector2 position, Rect canvas, Vector2 boardSize)
    {
        Vector2 half = boardSize * 0.5f;
        return new Vector2(
            Mathf.Clamp(position.x, canvas.xMin + half.x, canvas.xMax - half.x),
            Mathf.Clamp(position.y, canvas.yMin + half.y, canvas.yMax - half.y));
    }
}
