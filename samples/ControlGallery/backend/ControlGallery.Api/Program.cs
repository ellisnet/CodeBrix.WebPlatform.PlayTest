using System;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Backend;
using CodeBrix.WebPlatform.Core.Mapping;
using ControlGallery.Api.Controllers;
using ControlGallery.Api.Hubs;
using ControlGallery.Api.State;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ControlGallery.Api;

/// <summary>
/// The backend of the Control Gallery, a CodeBrix.WebPlatform sample with one page per kind of control and
/// interaction: a standard CodeBrix.WebPlatform backend (the platform's two Backend calls, the strict
/// Content-Security-Policy, attribute-routed controllers, a typed hub, a cookie sign-in) that serves the one frontend
/// application at the site root from frontend-built/. What it remembers is the <see cref="GalleryState"/> service; a
/// test that hosts the backend in its own process can read it directly.
/// </summary>
public partial class Program
{
    /// <summary>
    /// The Content-Security-Policy every answer carries, exactly the platform's: scripts, styles and connections
    /// from this site only; <c>'wasm-unsafe-eval'</c> lets the browser compile WebAssembly.
    /// </summary>
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' data:; "
        + "connect-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>Starts the backend.</summary>
    /// <param name="args">Command-line arguments.</param>
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddControllers();
        builder.Services.AddSignalR();
        // Everything the backend remembers, for the pages and for tests (one instance).
        builder.Services.AddSingleton<GalleryState>();
        // The application's own sign-in: a cookie session. An unauthenticated API request answers 401 with an
        // empty body (the platform's rule), never a redirect to a sign-in page.
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = AuthController.SessionCookieName;
                options.Cookie.Path = AuthController.SessionCookiePath;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.Cookie.IsEssential = true;
                options.ExpireTimeSpan = TimeSpan.FromHours(8);
                options.SlidingExpiration = true;
                options.Events.OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
            });
        builder.Services.AddAuthorization();
        builder.Services.AddPlatformBackend(options =>
        {
            options.ContentSecurityPolicy = ContentSecurityPolicy;
        });
        var app = builder.Build();

        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        // The platform's part: the security headers, the request-marker check, the hub Origin check, the error
        // bodies, and the frontend application (no name: served at the site root, every address the API does not
        // answer going to its index.html).
        app.UsePlatformBackend();

        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        // The network page's plain WebSocket echo (WebSocketController) needs the WebSocket middleware.
        app.UseWebSockets();
        app.MapControllers();
        app.MapHub<ChatHub>(WireHubAttribute.GetPath(typeof(ChatHub)));
        app.Run();
    }
}
