using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using CodeBrix.WebPlatform.PlayTest.Tests.Support;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.PlayTest.Assertions;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Protocols;

/// <summary>
/// The Firefox gaps the locator, action, input and assertion phase meets: each call that needs one fails AT THE CALL
/// with <see cref="PlayTestNotSupportedException"/> and the capability table's exact message.
/// </summary>
[Trait("Category", "Integration")]
public class BiDiBackendTests
{
    private static string Message(Capability capability) => CapabilityTable.NotSupportedMessage(capability, Browser.Firefox);

    [Fact]
    public async Task Firefox_gaps_of_the_locator_phase_fail_at_the_call_with_the_capability_message()
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(Browser.Firefox, "/locators", "Locators");
        await using var owner = context;

        //Act
        Func<Task> includeHidden = () => page.GetByRole(AriaRole.Button, new() { Name = "Hidden by display", IncludeHidden = true }).CountAsync();
        Func<Task> byDescription = () => page.GetByRole(AriaRole.Generic, new() { Description = "A title attribute" }).CountAsync();
        Func<Task> description = () => Expect(page.GetByTestId("title-span")).ToHaveAccessibleDescriptionAsync("A title attribute");
        Func<Task> nameByRegex = () => Expect(page.GetByTestId("icon-button")).ToHaveAccessibleNameAsync(new Regex("Close"));
        Func<Task> property = () => Expect(page.GetByTestId("icon-button")).ToHaveJSPropertyAsync("tagName", "BUTTON");

        //Assert
        await includeHidden.Should().ThrowAsync<PlayTestNotSupportedException>().WithMessage(Message(Capability.LocateByRoleIncludingHidden));
        await byDescription.Should().ThrowAsync<PlayTestNotSupportedException>().WithMessage(Message(Capability.AccessibleNameAndRole));
        await description.Should().ThrowAsync<PlayTestNotSupportedException>().WithMessage(Message(Capability.AccessibleNameAndRole));
        await nameByRegex.Should().ThrowAsync<PlayTestNotSupportedException>().WithMessage(Message(Capability.AccessibleNameAndRole));
        await property.Should().ThrowAsync<PlayTestNotSupportedException>().WithMessage(Message(Capability.ElementProperties));
    }

    [Fact]
    public async Task Firefox_gaps_of_the_input_phase_fail_at_the_call_with_the_capability_message()
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(Browser.Firefox, "/input", "Keyboard and pointer");
        await using var owner = context;

        //Act
        Func<Task> html5Drag = () => page.GetByTestId("drag-item-A").DragToAsync(page.GetByTestId("drop-zone-1"));
        Func<Task> touchContext = () => BrowserTest.NewContextAsync(Browser.Firefox, new BrowserNewContextOptions { HasTouch = true });

        //Assert
        await html5Drag.Should().ThrowAsync<PlayTestNotSupportedException>().WithMessage(Message(Capability.Html5DragAndDrop));
        await touchContext.Should().ThrowAsync<PlayTestNotSupportedException>().WithMessage(Message(Capability.TouchScreenEmulation));
        (await page.GetByTestId("input-log-entry").CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task What_Firefox_can_answer_of_names_roles_and_properties_works()
    {
        //Arrange
        var (context, page) = await BrowserTest.OpenAsync(Browser.Firefox, "/forms", "Forms");
        await using var owner = context;

        //Act
        var password = await page.GetByRole(AriaRole.Textbox, new() { Name = "pass" }).GetAttributeAsync("data-testid");
        var exactName = await page.GetByRole(AriaRole.Checkbox, new() { Name = "Accept the terms", Exact = true }).CountAsync();
        await Expect(page.GetByTestId("subscribe")).ToHaveAccessibleNameAsync("Subscribe to the newsletter");
        await Expect(page.GetByTestId("subscribe")).ToHaveRoleAsync(AriaRole.Checkbox);
        await Expect(page.GetByTestId("quantity")).ToHaveJSPropertyAsync("value", "1");

        //Assert
        password.Should().Be("password");
        exactName.Should().Be(1);
    }
}
