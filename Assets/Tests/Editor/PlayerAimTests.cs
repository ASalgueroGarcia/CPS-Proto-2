using NUnit.Framework;
using UnityEngine;

/// <summary>Where a keyboard-and-mouse attack points: towards the cursor on the ground.</summary>
public class PlayerAimTests
{
    private static void AssertClose(Vector3 expected, Vector3 actual) =>
        Assert.That(Vector3.Distance(expected, actual), Is.LessThan(0.0001f), $"expected {expected}, got {actual}");

    // A top-down camera looking down at a slant, like the game's.
    private static Ray RayFromAboveTo(Vector3 groundPoint) =>
        new Ray(groundPoint + new Vector3(0f, 10f, -6f), (new Vector3(0f, -10f, 6f)).normalized);

    [Test]
    public void Cursor_to_the_right_of_the_player_aims_right()
    {
        Vector3 player = new Vector3(2f, 0f, 3f);

        Assert.IsTrue(PlayerAimRules.TryGetCursorDirection(RayFromAboveTo(player + new Vector3(4f, 0f, 0f)), player, out Vector3 aim));
        AssertClose(Vector3.right, aim);
    }

    [Test]
    public void Aim_is_flat_even_when_the_player_stands_above_the_floor()
    {
        Vector3 player = new Vector3(0f, 1.5f, 0f);

        Assert.IsTrue(PlayerAimRules.TryGetCursorDirection(RayFromAboveTo(player + new Vector3(-3f, 0f, 3f)), player, out Vector3 aim));
        Assert.AreEqual(0f, aim.y, 0.0001f);
        AssertClose(new Vector3(-1f, 0f, 1f).normalized, aim);
    }

    [Test]
    public void Cursor_on_the_player_gives_no_direction()
    {
        Vector3 player = Vector3.zero;

        Assert.IsFalse(PlayerAimRules.TryGetCursorDirection(RayFromAboveTo(player), player, out Vector3 aim));
        Assert.AreEqual(Vector3.zero, aim);
    }

    [Test]
    public void Ray_that_never_reaches_the_ground_gives_no_direction()
    {
        Ray skyward = new Ray(new Vector3(0f, 5f, 0f), Vector3.up);

        Assert.IsFalse(PlayerAimRules.TryGetCursorDirection(skyward, Vector3.zero, out _));
    }

    [Test]
    public void Resting_move_input_gives_no_direction()
    {
        Assert.AreEqual(Vector3.zero, PlayerAimRules.MoveInputDirection(Vector2.zero));
        AssertClose(Vector3.forward, PlayerAimRules.MoveInputDirection(new Vector2(0f, 0.5f)));
    }

    [Test]
    public void Keyboard_and_mouse_attack_aims_at_the_cursor_not_the_move_keys()
    {
        AssertClose(Vector3.right, PlayerAimRules.AttackAim(true, true, Vector3.right, new Vector2(0f, 1f)));
    }

    [Test]
    public void Keyboard_and_mouse_attack_without_a_cursor_aim_keeps_facing_instead_of_following_WASD()
    {
        // The cursor sits on the player (or there is no camera): the swing must not fall back
        // to the move keys, which is what the cursor aim replaced.
        Assert.AreEqual(Vector3.zero, PlayerAimRules.AttackAim(true, false, Vector3.zero, new Vector2(0f, 1f)));
    }

    [Test]
    public void Pad_attack_aims_with_the_move_stick()
    {
        AssertClose(Vector3.forward, PlayerAimRules.AttackAim(false, false, Vector3.zero, new Vector2(0f, 1f)));
        Assert.AreEqual(Vector3.zero, PlayerAimRules.AttackAim(false, false, Vector3.zero, Vector2.zero));
    }
}
