using System.Threading.Tasks;
#if PLAYWRIGHT
using Microsoft.Playwright;
using PlayTestException = Microsoft.Playwright.PlaywrightException;
#else
using CodeBrix.WebPlatform.PlayTest;
#endif

namespace ControlGallery.Tests;

/// <summary>Steps several test classes take, written once.</summary>
public static class GallerySteps
{
    /// <summary>The first demonstration user.</summary>
    public const string Alice = "alice";

    /// <summary>The second demonstration user.</summary>
    public const string Bob = "bob";

    /// <summary>Signs a demonstration user in on the "Sign-in and storage" page, as a visitor would.</summary>
    /// <param name="page">The page to sign in on (it is taken to /state).</param>
    /// <param name="userName">alice or bob.</param>
    /// <returns>The sign-in, finished when the page shows the user.</returns>
    public static async Task SignInAsync(IPage page, string userName)
    {
        await page.GotoAsync("/state");
        var form = page.GetByRole(AriaRole.Form, new() { Name = "Sign in" });
        await form.GetByLabel("User name").FillAsync(userName);
        await form.GetByLabel("Password").FillAsync(userName + "-password");
        await form.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();
        await Assertions.Expect(page.GetByTestId("signed-in-as")).ToHaveTextAsync("Signed in as " + userName);
    }
}
