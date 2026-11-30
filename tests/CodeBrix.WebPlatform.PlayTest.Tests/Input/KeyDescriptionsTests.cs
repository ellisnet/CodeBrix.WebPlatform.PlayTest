using System;
using CodeBrix.WebPlatform.PlayTest.Input;
using CodeBrix.WebPlatform.PlayTest.Protocols.BiDi;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Input;

public class KeyDescriptionsTests
{
    [Fact]
    public void Split_takes_a_chord_apart_and_keeps_a_plus_key()
    {
        //Act
        var chord = KeyDescriptions.Split("Control+Shift+a");
        var plus = KeyDescriptions.Split("Shift++");

        //Assert
        chord.Should().Equal("Control", "Shift", "a");
        plus.Should().Equal("Shift", "+");
    }

    [Fact]
    public void Describe_gives_code_key_and_text_and_types_nothing_with_control_held()
    {
        //Act
        var bang = KeyDescriptions.Describe("!", Array.Empty<string>());
        var shifted = KeyDescriptions.Describe("KeyA", new[] { "Shift" });
        var withControl = KeyDescriptions.Describe("a", new[] { "Control" });
        var enter = KeyDescriptions.Describe("Enter", Array.Empty<string>());

        //Assert
        bang.Code.Should().Be("Digit1");
        bang.Key.Should().Be("!");
        bang.Text.Should().Be("!");
        shifted.Key.Should().Be("A");
        withControl.Text.Should().Be("");
        withControl.Code.Should().Be("KeyA");
        enter.Text.Should().Be("\r");
        enter.KeyCode.Should().Be(13);
    }

    [Fact]
    public void Describe_refuses_an_unknown_key()
        => FluentActions.Invoking(() => KeyDescriptions.Describe("NoSuchKey", Array.Empty<string>())).Should().Throw<PlayTestException>().WithMessage("Unknown key: \"NoSuchKey\"");

    [Fact]
    public void ControlOrMeta_is_Meta_on_macOS_and_Control_elsewhere()
        => KeyDescriptions.ResolveSmartModifier("ControlOrMeta").Should().Be(KeyDescriptions.IsMac ? "Meta" : "Control");

    [Fact]
    public void Mask_is_the_protocols_modifier_bits()
        => KeyDescriptions.Mask(new[] { "Alt", "Shift" }).Should().Be(9);

    [Fact]
    public void BiDi_key_values_are_characters_or_webdriver_codes()
    {
        //Act
        var letter = BiDiKeys.Value("a");
        var enter = BiDiKeys.Value("Enter");
        var shift = BiDiKeys.Value("Shift");
        var quote = BiDiKeys.Value("Quote");

        //Assert
        letter.Should().Be("a");
        enter.Should().Be("");
        shift.Should().Be("");
        quote.Should().Be("'");
    }
}
