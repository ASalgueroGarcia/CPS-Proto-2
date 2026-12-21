using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;

public class InputPromptLabelTests
{
    private const string InputActionsAssetPath = "Assets/_Game/Settings/InputSystem_Actions.inputactions";

    [Test]
    public void Xbox_and_PlayStation_glyphs_use_font_safe_characters()
    {
        Assert.That(InputPromptLabel.FormatGlyph("<Gamepad>/buttonSouth", false), Is.EqualTo("A"));
        Assert.That(InputPromptLabel.FormatGlyph("<Gamepad>/buttonEast", false), Is.EqualTo("B"));
        Assert.That(InputPromptLabel.FormatGlyph("<Gamepad>/buttonWest", false), Is.EqualTo("X"));
        Assert.That(InputPromptLabel.FormatGlyph("<Gamepad>/buttonNorth", false), Is.EqualTo("Y"));

        Assert.That(InputPromptLabel.FormatGlyph("<Gamepad>/buttonSouth", true), Is.EqualTo("X"));
        Assert.That(InputPromptLabel.FormatGlyph("<Gamepad>/buttonEast", true), Is.EqualTo("O"));
        Assert.That(InputPromptLabel.FormatGlyph("<Gamepad>/buttonWest", true), Is.EqualTo("SQ"));
        Assert.That(InputPromptLabel.FormatGlyph("<Gamepad>/buttonNorth", true), Is.EqualTo("TR"));

        Assert.That(InputPromptLabel.FormatGlyph("<Gamepad>/rightTrigger", false), Is.EqualTo("RT"));
        Assert.That(InputPromptLabel.FormatGlyph("<Gamepad>/rightTrigger", true), Is.EqualTo("R2"));
    }

    [Test]
    public void Prompts_follow_the_active_gamepad_bindings()
    {
        InputActionAsset actions = UnityEngine.Object.Instantiate(
            AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsAssetPath));
        Assert.That(actions, Is.Not.Null, $"Missing {InputActionsAssetPath}");
        try
        {
            Assert.That(InputPromptLabel.ResolveGamepadPath(actions, "Attack", "<Gamepad>/buttonNorth"),
                Is.EqualTo("<Gamepad>/buttonSouth"));
            Assert.That(InputPromptLabel.ResolveGamepadPath(actions, "Special", "<Gamepad>/buttonWest"),
                Is.EqualTo("<Gamepad>/buttonNorth"));
            Assert.That(InputPromptLabel.ResolveGamepadPath(actions, "Interact", "<Gamepad>/buttonNorth"),
                Is.EqualTo("<Gamepad>/buttonWest"));

            // Overrides applied by the controller preset service are visible on the same asset.
            InputAction attack = ControllerRebindService.FindAction(actions, "Attack");
            int bindingIndex = ControllerRebindService.FindGamepadBindingIndex(attack);
            Assert.That(bindingIndex, Is.GreaterThanOrEqualTo(0));
            attack.ApplyBindingOverride(bindingIndex, "<Gamepad>/buttonWest");

            Assert.That(InputPromptLabel.ResolveGamepadPath(actions, "Attack", "<Gamepad>/buttonSouth"),
                Is.EqualTo("<Gamepad>/buttonWest"));
            Assert.That(InputPromptLabel.ResolveGamepadPath(actions, "MissingAction", "<Gamepad>/buttonNorth"),
                Is.EqualTo("<Gamepad>/buttonNorth"));
            Assert.That(InputPromptLabel.ResolveGamepadPath(null, "Attack", "<Gamepad>/buttonNorth"),
                Is.EqualTo("<Gamepad>/buttonNorth"));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(actions);
        }
    }

    [Test]
    public void Generic_pads_are_not_playstation_and_dualshock_is()
    {
        Assert.That(InputPromptLabel.IsPlayStation(null), Is.False);

        Gamepad pad = InputSystem.AddDevice<Gamepad>();
        try
        {
            Assert.That(InputPromptLabel.IsPlayStation(pad), Is.False);
        }
        finally
        {
            InputSystem.RemoveDevice(pad);
        }

        DualShockGamepad playStation = InputSystem.AddDevice<DualShockGamepad>();
        try
        {
            Assert.That(InputPromptLabel.IsPlayStation(playStation), Is.True,
                "A DualShock/DualSense pad uses the PlayStation glyph family.");
        }
        finally
        {
            InputSystem.RemoveDevice(playStation);
        }
    }
}
