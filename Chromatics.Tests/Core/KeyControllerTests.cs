using Chromatics.Core;

namespace Chromatics.Tests.Core;

public class KeyControllerTests
{
    [Fact]
    public void Stop_WithoutPriorSetup_DoesNotThrow()
    {
        // Regression: Stop() used to NRE when the hook had never been initialized.
        // Calling before Setup must be a safe no-op so shutdown paths can run
        // unconditionally during application exit.
        var ex = Record.Exception(() => KeyController.Stop());
        Assert.Null(ex);
    }

    [Fact]
    public void Stop_CalledTwice_DoesNotThrow()
    {
        KeyController.Stop();
        var ex = Record.Exception(() => KeyController.Stop());
        Assert.Null(ex);
    }

    [Fact]
    public void LettingGoOfOneShiftLeavesTheOtherHeld()
    {
        const int left = 0xA0, right = 0xA1, leftControl = 0xA2, rightControl = 0xA3;

        var held = KeyController.Update(0, left, true);
        held = KeyController.Update(held, right, true);
        held = KeyController.Update(held, left, false);

        Assert.True(KeyController.IsHeld(held, left, right));
        Assert.False(KeyController.IsHeld(held, leftControl, rightControl));
        Assert.False(KeyController.IsHeld(KeyController.Update(held, right, false), left, right));
    }

    // The sign-in screen hides the release of Ctrl and Alt.
    [Fact]
    public void AModifierThatIsUpAgain_IsForgotten()
    {
        const int leftShift = 0xA0, leftControl = 0xA2, leftAlt = 0xA4;
        var held = new[] { leftShift, leftControl, leftAlt }.Aggregate(0, (keys, key) => KeyController.Update(keys, key, true));

        Assert.Equal(KeyController.Update(0, leftShift, true), KeyController.StillHeld(held, key => key == leftShift));
        Assert.Equal(held, KeyController.StillHeld(held, _ => true));
    }

    [Fact]
    public void OtherKeysAreNotKept() => Assert.Equal(0, KeyController.Update(0, 0x41, true));

    [Fact]
    public void ModifierFlags_DefaultToFalse()
    {
        Assert.False(KeyController.IsCtrlPressed());
        Assert.False(KeyController.IsShiftPressed());
        Assert.False(KeyController.IsAltPressed());
    }
}
