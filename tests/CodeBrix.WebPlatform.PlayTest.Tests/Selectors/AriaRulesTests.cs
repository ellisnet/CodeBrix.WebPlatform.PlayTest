using CodeBrix.WebPlatform.PlayTest.Protocols;
using CodeBrix.WebPlatform.PlayTest.Selectors;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Tests.Selectors.DomBuilder;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Selectors;

public class AriaRulesTests
{
    [Fact]
    public void Role_follows_the_implicit_table_and_an_explicit_role()
    {
        //Arrange
        var snapshot = Page(
            E("button", A("data-testid", "button")),
            E("input", A("type", "number", "data-testid", "number")),
            E("input", A("type", "search", "data-testid", "search")),
            E("input", A("type", "password", "data-testid", "password")),
            E("select", A("multiple", "", "data-testid", "listbox")),
            E("section", A("data-testid", "plain-section")),
            E("section", A("aria-label", "Named", "data-testid", "region")),
            E("img", A("alt", "", "data-testid", "decorative")),
            E("div", A("role", "slider", "data-testid", "slider")),
            E("a", A("data-testid", "no-href")));

        //Act
        string Role(string id) => AriaRules.Role(snapshot, ById(snapshot, id));

        //Assert
        Role("button").Should().Be("button");
        Role("number").Should().Be("spinbutton");
        Role("search").Should().Be("searchbox");
        Role("password").Should().Be("textbox");
        Role("listbox").Should().Be("listbox");
        Role("plain-section").Should().BeNull();
        Role("region").Should().Be("region");
        Role("decorative").Should().Be("presentation");
        Role("slider").Should().Be("slider");
        Role("no-href").Should().BeNull();
    }

    [Fact]
    public void Disabled_covers_the_attribute_a_disabled_fieldset_and_aria_disabled()
    {
        //Arrange
        var snapshot = Page(
            E("button", A("disabled", "", "data-testid", "attribute")),
            E("fieldset", A("disabled", ""), E("legend", null, E("input", A("data-testid", "in-legend"))), E("input", A("data-testid", "in-fieldset"))),
            E("div", A("aria-disabled", "true"), E("button", A("data-testid", "aria"))),
            E("button", A("data-testid", "enabled")));

        //Act
        bool Disabled(string id) => AriaRules.Disabled(snapshot, ById(snapshot, id));

        //Assert
        Disabled("attribute").Should().BeTrue();
        Disabled("in-fieldset").Should().BeTrue();
        Disabled("in-legend").Should().BeFalse();
        Disabled("aria").Should().BeTrue();
        Disabled("enabled").Should().BeFalse();
    }

    [Fact]
    public void States_read_checked_pressed_expanded_and_level()
    {
        //Arrange
        var snapshot = Page(
            E("input", A("type", "checkbox", "data-testid", "box")),
            E("button", A("aria-pressed", "true", "aria-expanded", "false", "data-testid", "toggle")),
            E("h3", A("data-testid", "heading")),
            E("div", A("role", "heading", "aria-level", "5", "data-testid", "aria-heading")));
        var box = ById(snapshot, "box");

        //Act
        var mixed = AriaRules.Checked(snapshot, box, new ElementLiveState { Checked = false, Indeterminate = true }, allowMixed: true);
        var withoutMixed = AriaRules.Checked(snapshot, box, new ElementLiveState { Checked = false, Indeterminate = true }, allowMixed: false);
        var notCheckable = AriaRules.Checked(snapshot, ById(snapshot, "heading"), null, allowMixed: true);

        //Assert
        mixed.Should().Be("mixed");
        withoutMixed.Should().Be("false");
        notCheckable.Should().BeNull();
        AriaRules.Pressed(snapshot, ById(snapshot, "toggle")).Should().Be("true");
        AriaRules.Expanded(snapshot, ById(snapshot, "toggle")).Should().BeFalse();
        AriaRules.Level(snapshot, ById(snapshot, "heading")).Should().Be(3);
        AriaRules.Level(snapshot, ById(snapshot, "aria-heading")).Should().Be(5);
    }

    [Fact]
    public void AccessibleName_takes_labelledby_aria_label_labels_alt_and_content_in_that_order()
    {
        //Arrange
        var snapshot = Page(
            E("span", A("id", "x"), "From the reference"),
            E("button", A("aria-labelledby", "x", "aria-label", "ignored", "data-testid", "labelledby"), "content"),
            E("button", A("aria-label", "Close panel", "data-testid", "aria"), "X"),
            E("label", A("for", "f"), "Your name"), E("input", A("id", "f", "data-testid", "labelled")),
            E("img", A("alt", "A picture", "data-testid", "image")),
            E("button", A("data-testid", "content"), "   Extra    spaces   "),
            E("input", A("placeholder", "Type here", "data-testid", "placeholder")));
        var texts = new TextCache();

        //Act
        string Name(string id) => AriaRules.AccessibleName(snapshot, texts, ById(snapshot, id));

        //Assert
        Name("labelledby").Should().Be("From the reference");
        Name("aria").Should().Be("Close panel");
        Name("labelled").Should().Be("Your name");
        Name("image").Should().Be("A picture");
        Name("content").Should().Be("Extra spaces");
        Name("placeholder").Should().Be("Type here");
    }

    [Fact]
    public void AccessibleErrorMessage_needs_aria_invalid()
    {
        //Arrange
        var snapshot = Page(
            E("p", A("id", "m"), "Enter your full name."),
            E("input", A("aria-invalid", "true", "aria-errormessage", "m", "data-testid", "invalid")),
            E("input", A("aria-invalid", "false", "aria-errormessage", "m", "data-testid", "valid")));
        var texts = new TextCache();

        //Act
        var invalid = AriaRules.AccessibleErrorMessage(snapshot, texts, ById(snapshot, "invalid"));
        var valid = AriaRules.AccessibleErrorMessage(snapshot, texts, ById(snapshot, "valid"));

        //Assert
        invalid.Should().Be("Enter your full name.");
        valid.Should().Be("");
    }
}
