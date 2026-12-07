# CodeBrix.WebPlatform.PlayTest Blueprints: Backend and build

These recipes cover the two .NET programs around a CodeBrix.WebPlatform
frontend. The build program registers the crate bundles of an add-in,
finds the site's folder wherever it runs, and offers check, generate,
build, run and serve around the FrontendBuilder; its project file names the
FrontendBuilder, an add-in package and the host tools for each machine, and
beside it sit the backend project that serves exactly the built frontend,
a solution and global.json of the application's own, the cargo
configuration the FrontendBuilder writes, and the frontend's release
profile. The backend's recipes go from its pipeline - cookie sign-in that
answers 401 rather than redirecting, the request marker and the refresh
action behind the one set-up call - through REST actions and what the
generator makes of them (a JSON model, an optional query value, a request
body, a dictionary, an optional nested model, a whole form), the standard
problem body and field-by-field validation, files uploaded as base64 inside
JSON and downloads in three forms, to a SignalR hub that broadcasts and a
raw WebSocket that checks its Origin.

Every recipe is built on the ControlGallery sample - where a block comes from
another repository's sample, the recipe says so - and most show the backend
declaration, the generated Rust it becomes, and the page that calls it.
Reach for this file when you set up the build program or the backend's
project, add an action, a hub or a file endpoint, or decide how an error or
a sign-in should reach the page.

This file is one of the CodeBrix.WebPlatform.PlayTest blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Let the build program register crate bundles and offer check, generate, build, run and serve](#let-the-build-program-register-crate-bundles-and-offer-check-generate-build-run-and-serve)
- [Find the site's folder from the build program wherever it runs](#find-the-sites-folder-from-the-build-program-wherever-it-runs)
- [Reference the FrontendBuilder, an add-in package and the host tools in the build program](#reference-the-frontendbuilder-an-add-in-package-and-the-host-tools-in-the-build-program)
- [Let the build program run on a newer .NET than it targets](#let-the-build-program-run-on-a-newer-net-than-it-targets)
- [Keep the backend project serving exactly the built frontend](#keep-the-backend-project-serving-exactly-the-built-frontend)
- [Give a sample its own solution and global.json](#give-a-sample-its-own-solution-and-globaljson)
- [Know what the FrontendBuilder writes into .cargo](#know-what-the-frontendbuilder-writes-into-cargo)
- [Set the frontend's release profile and leave strip out](#set-the-frontends-release-profile-and-leave-strip-out)
- [Configure cookie authentication to answer 401 instead of redirecting](#configure-cookie-authentication-to-answer-401-instead-of-redirecting)
- [Make the one set-up call the backend's declarations generate](#make-the-one-set-up-call-the-backends-declarations-generate)
- [Sign in with a cookie session and tell the hubs](#sign-in-with-a-cookie-session-and-tell-the-hubs)
- [Answer one JSON model from a GET action](#answer-one-json-model-from-a-get-action)
- [Make a query value optional with a default value](#make-a-query-value-optional-with-a-default-value)
- [Send a request body and read the answer](#send-a-request-body-and-read-the-answer)
- [Submit a form through the generated client and show the answer](#submit-a-form-through-the-generated-client-and-show-the-answer)
- [Answer a dictionary and read it as a BTreeMap](#answer-a-dictionary-and-read-it-as-a-btreemap)
- [Answer an optional nested model](#answer-an-optional-nested-model)
- [Answer a failure with the standard problem body and show it](#answer-a-failure-with-the-standard-problem-body-and-show-it)
- [Show a validation answer beside each field](#show-a-validation-answer-beside-each-field)
- [Choose files and upload them as base64 inside a JSON body](#choose-files-and-upload-them-as-base64-inside-a-json-body)
- [Offer downloads: an attachment, a download link, and one that starts later](#offer-downloads-an-attachment-a-download-link-and-one-that-starts-later)
- [Broadcast from a hub call and answer the caller too](#broadcast-from-a-hub-call-and-answer-the-caller-too)
- [Connect to a typed SignalR hub from a page and show every message](#connect-to-a-typed-signalr-hub-from-a-page-and-show-every-message)
- [Serve a raw WebSocket from the backend with an Origin check](#serve-a-raw-websocket-from-the-backend-with-an-origin-check)

## Related blueprints

- [BLUEPRINTS-ApplicationStructure.md](BLUEPRINTS-ApplicationStructure.md) - the root component that makes the one set-up call, and the routes and styling of the pages
- [BLUEPRINTS-ControlsAndBrowserBehaviours.md](BLUEPRINTS-ControlsAndBrowserBehaviours.md) - the form controls, file chooser and web-sys socket on the page side
- [BLUEPRINTS-PlayTest-SetupAndFixtures.md](BLUEPRINTS-PlayTest-SetupAndFixtures.md) - hosting this backend in a test run and building the frontend first
- [BLUEPRINTS-PlayTest-NetworkAndRealTime.md](BLUEPRINTS-PlayTest-NetworkAndRealTime.md) - testing these calls, the hub and the socket from the browser
- [BLUEPRINTS-PlayTest-MakingPagesTestable.md](BLUEPRINTS-PlayTest-MakingPagesTestable.md) - the backend state, test hooks and deliberate slow or failing answers the tests use
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - large uploads as multipart data or a stream, which the sample does not show

---

## The build program and the project files

### Let the build program register crate bundles and offer check, generate, build, run and serve

**Also seen in.** CodeBrix.WebPlatform samples' build programs; CodeBrix.WebPlatform.WebGpu GraphicsDemo

**When you want this.** Every platform application has a small build
program around the FrontendBuilder. This one also uses an add-in's Rust
crates (the WebGpu graphics library), whose crate bundles must be
registered before anything is materialized.

**The shape.** `GraphicsCrates.Register()` first (it registers the WebGpu
package's bundle too). The options name the frontend folder, the backend
project, `CrateMode.PlatformCratesOnly` and the `devtools` serve feature.
The commands: `check` (prerequisites), `generate` (materialize), `build`
(materialize, build into the backend's folder, write the notices of the
platform, WebGpu and graphics crates), `run` (build, then start the
backend) and `serve` (dx with hot reload).

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/build/ControlGallery.BuildFrontend/Program.cs
public static class Program
{
    private const string Url = "http://127.0.0.1:5270";

    private const string Usage = """
        Usage: dotnet run --project build/ControlGallery.BuildFrontend -- <command>

          check            say what this machine has and what it lacks for a build
          generate         write the generated client code, the shared crate and the crates into the
                           frontend (after this, plain cargo works there)
          build [--debug]  generate, then build the frontend into the backend project's
                           frontend-built folder
          run [--debug]    build, then start the backend (http://127.0.0.1:5270/)
          serve            generate, then run `dx serve` (hot reload)
        """;

    /// <summary>Runs one command.</summary>
    /// <param name="args">The command and its options.</param>
    /// <returns>0 when it worked.</returns>
    public static async Task<int> Main(string[] args)
    {
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stop.Cancel();
        };

        // The crate bundles, registered BEFORE anything is materialized (the Graphics package registers the WebGpu
        // package's bundle first).
        GraphicsCrates.Register();

        var root = FindSiteRoot();
        var frontend = new PlatformFrontend(CreateOptions(root, Console.Out));
        var configuration = args.Contains("--debug") ? FrontendConfiguration.Debug : FrontendConfiguration.Release;
        try
        {
            switch (args.FirstOrDefault())
            {
                case "check":
                    var report = await frontend.CheckPrerequisitesAsync(stop.Token);
                    foreach (var item in report.Items)
                    {
                        Console.WriteLine($"  {item.Kind,-12} {item.Status,-8} {item.Message}");
                    }

                    return report.Items.All(i => i.Status != PrerequisiteStatus.Missing) ? 0 : 1;

                case "generate":
                    await frontend.MaterializeAsync(stop.Token);
                    return 0;

                case "build":
                    await BuildAsync(frontend, root, configuration, stop.Token);
                    return 0;

                case "run":
                    await BuildAsync(frontend, root, configuration, stop.Token);
                    return Run("dotnet", $"run --project \"{BackendProject(root)}\" --configuration Release --no-launch-profile --urls {Url}", root);

                case "serve":
                    await frontend.MaterializeAsync(stop.Token);
                    return await frontend.ServeAsync(stop.Token);

                default:
                    Console.WriteLine(Usage);
                    return args.Length == 0 ? 0 : 2;
            }
        }
        catch (FrontendBuildException exception)
        {
            Console.Error.WriteLine();
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }

    /// <summary>
    /// The site's one frontend application, frontend/, without a name: it is served at the site root, and the
    /// backend answers every path its API does not with the application's page.
    /// </summary>
    /// <param name="root">The site's folder.</param>
    /// <param name="output">Where progress is written.</param>
    /// <returns>The options for the platform's FrontendBuilder.</returns>
    public static PlatformFrontendOptions CreateOptions(string root, TextWriter output) => new PlatformFrontendOptions
    {
        FrontendDirectory = Path.Combine(root, "frontend"),
        BackendProjectPath = BackendProject(root),
        CrateMode = CrateMode.PlatformCratesOnly,
        ServeFeatures = { "devtools" },
        Output = output,
    };

    /// <summary>
    /// Builds the application into the backend project's frontend-built folder, and writes the site's notices file
    /// beside it (the platform's crates and the WebGpu and graphics crates are compiled into the WebAssembly). The
    /// gallery's own picture was made for this sample and needs no notice.
    /// </summary>
    private static async Task BuildAsync(PlatformFrontend frontend, string root, FrontendConfiguration configuration, CancellationToken cancellationToken)
    {
        var started = Stopwatch.StartNew();
        await frontend.MaterializeAsync(cancellationToken);
        var backendDirectory = Path.GetDirectoryName(BackendProject(root));
        var built = await frontend.BuildAsync(configuration, backendDirectory, cancellationToken);
        frontend.WriteBuiltFile(backendDirectory, "THIRD-PARTY-NOTICES.txt",
            PlatformCrates.ReadNotices() + "\n\n\n" + WebGpuCrates.ReadNotices() + "\n\n\n" + GraphicsCrates.ReadNotices(),
            configuration, cancellationToken);
        Console.WriteLine($"  built {built.BuiltFileCount} files into {built.BuiltApplicationDirectory} in {started.Elapsed.TotalSeconds:0.0} s");
        foreach (var warning in built.CompilerWarnings)
        {
            Console.WriteLine("  COMPILER WARNING: " + warning);
        }
    }
```

**Watch for.**
- `FrontendBuildException` carries a message meant for the user; print it
  and return 1 rather than a stack trace.
- Every crate set compiled into the WebAssembly contributes its notices to
  the built site's `THIRD-PARTY-NOTICES.txt`.

**See also.** "Find the site's folder from the build program wherever it runs"
for `FindSiteRoot` and `BackendProject`; "Build the frontend before the tests
run" in BLUEPRINTS-PlayTest-SetupAndFixtures.md for the order of build and
tests.

### Find the site's folder from the build program wherever it runs

**When you want this.** The build program is started with `dotnet run
--project build/...` from the site's folder, but its own files live under
`bin/`. It must find the folder that holds the backend project either way.

**The shape.** Walk up from `AppContext.BaseDirectory`, then from the
current folder, until `backend/<App>.Api/<App>.Api.csproj` exists; fail
with a sentence saying where to run it.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/build/ControlGallery.BuildFrontend/Program.cs
    private static string BackendProject(string root)
        => Path.Combine(root, "backend", "ControlGallery.Api", "ControlGallery.Api.csproj");

    /// <summary>
    /// The site's folder (the one holding backend/ControlGallery.Api/ControlGallery.Api.csproj): above the program's own
    /// folder, or - when the program was built elsewhere - the current folder or one above it.
    /// </summary>
    private static string FindSiteRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var directory = new DirectoryInfo(start); directory != null; directory = directory.Parent)
            {
                if (File.Exists(BackendProject(directory.FullName)))
                {
                    return directory.FullName;
                }
            }
        }

        throw new InvalidOperationException("The site's folder (the one holding backend/ControlGallery.Api) was not found above " + AppContext.BaseDirectory + " or the current folder. Run the build program from inside the site's folder.");
    }
```

### Reference the FrontendBuilder, an add-in package and the host tools in the build program

**Also seen in.** CodeBrix.WebPlatform samples' build program project files

**When you want this.** The build program's project file: the
FrontendBuilder, the packages whose crate bundles the frontend uses, and
the host-tools package for the machine it runs on.

**The shape.** One version property per package family; the FrontendBuilder
and the WebGpu.Graphics package; one host-tools package per platform, each
in an `ItemGroup` conditioned on the operating system and process
architecture. The project file is the source of truth for the versions and
package identifiers.

**Code.**

```xml
<!-- Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/build/ControlGallery.BuildFrontend/ControlGallery.BuildFrontend.csproj -->
<PropertyGroup>
  <WebPlatformPackageVersion>...</WebPlatformPackageVersion>
  <WebGpuPackageVersion>...</WebGpuPackageVersion>
</PropertyGroup>

<ItemGroup>
  <!--
    CodeBrix.WebPlatform.FrontendBuilder brings Core, BackendMapper, WasmShrink (wasm-opt), CodeBrix.LibGit2 and
    CodeBrix.RustTools with it, and copies the platform's crates beside this program (frontend-crates/).
  -->
  <PackageReference Include="CodeBrix.WebPlatform.FrontendBuilder" Version="$(WebPlatformPackageVersion)" />
  <!--
    The canvas page's graphics: codebrix-webgpu-graphics as a crate bundle, and through its dependency the WebGpu
    package's bundle (wgpu, glam and the canvas host codebrix-webgpu). Program registers both.
  -->
  <PackageReference Include="CodeBrix.WebPlatform.WebGpu.Graphics" Version="$(WebGpuPackageVersion)" />
</ItemGroup>

<!--
  dx and wasm-bindgen: the host-tools package of the machine this program is built and run on. All five are named,
  each only on its own platform; the package copies its programs beside this program (frontend-tools/<rid>/).
-->
<ItemGroup Condition="$([MSBuild]::IsOSPlatform('Linux')) And '$([System.Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture)' == 'X64'">
  <PackageReference Include="CodeBrix.WebPlatform.FrontendBuilder.LinuxX64" Version="$(WebPlatformPackageVersion)" />
</ItemGroup>
<!-- ... the same for LinuxArm64, WindowsX64, MacOSArm64 and MacOSX64 ... -->
```

**Watch for.**
- The WebGpu packages pin CodeBrix.WebPlatform.Core exactly at a platform
  version; keep the two version properties in step as the project file's
  comment says.

### Let the build program run on a newer .NET than it targets

**When you want this.** The build program targets one .NET version, but a
developer's machine may have only a newer runtime; the build program is a
tool, not a deployed application, so letting it roll forward costs nothing.

**The shape.** `RollForward` Major in the build program's project file, as
the CodeBrix.WebPlatform AGENT-README's MINIMUM VIABLE PROJECT TEMPLATE
sets it.

**Code.**

```xml
<!-- From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/build/ControlGallery.BuildFrontend/ControlGallery.BuildFrontend.csproj -->
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <RollForward>Major</RollForward>
    <Nullable>disable</Nullable>
    <ImplicitUsings>disable</ImplicitUsings>
    <AssemblyName>ControlGallery.BuildFrontend</AssemblyName>
    <RootNamespace>ControlGallery.BuildFrontend</RootNamespace>
    <IsPackable>false</IsPackable>
    <IsTestProject>false</IsTestProject>
```

**Watch for.**
- The application still needs a global.json that pins the SDK the
  projects are built with (the same template);
  ControlGallery keeps its own beside its solution (see "Give a sample its
  own solution and global.json").

### Keep the backend project serving exactly the built frontend

**Also seen in.** CodeBrix.WebPlatform samples' API project files

**When you want this.** The backend serves the built frontend from
`frontend-built/`, and a development or test host must serve exactly that
folder.

**The shape.** `StaticWebAssetsEnabled` false in the API project, one
version property for the platform packages, and the Backend library as the
only package reference.

**Code.**

```xml
<!-- Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/ControlGallery.Api.csproj -->
<PropertyGroup>
  <TargetFramework>net10.0</TargetFramework>
  <!-- ... -->
  <!--
    The built frontend application is build output in frontend-built/ (written by the build program; it ignores
    itself in git), which the Backend package serves and carries into the build and publish output. The SDK's
    static-web-assets layer is switched off so that a development or test host serves exactly that folder.
  -->
  <StaticWebAssetsEnabled>false</StaticWebAssetsEnabled>
  <!-- ... -->
</PropertyGroup>

<ItemGroup>
  <!-- The platform's backend library; it brings CodeBrix.WebPlatform.Core with it. -->
  <PackageReference Include="CodeBrix.WebPlatform.Backend" Version="$(WebPlatformPackageVersion)" />
</ItemGroup>
```

**Watch for.**
- The backend reads the built frontend once at start: restart it (and
  rerun browser tests) after every frontend build. PlayTest never builds the
  frontend and fails with a message when `frontend-built/` holds no
  application (PlayTest AGENT-README "THE FRONTEND-BUILT RULE").

### Give a sample its own solution and global.json

**Also seen in.** CodeBrix.WebPlatform samples

**When you want this.** An application that lives inside a library's
repository but must be built on its own, with its own SDK pin and test
runner.

**The shape.** A `.slnx` at the application's folder with the build
program, the backend and the test projects (and the maintainer file as a
solution item), and a `global.json` beside it selecting the SDK and the
Microsoft.Testing.Platform runner. Commands run from that folder so its
`global.json` applies.

**Code.**

```xml
<!-- Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/ControlGallery.slnx -->
<Solution>
  <Folder Name="/Solution Items/">
    <File Path="global.json" />
    <File Path="MAINTAINER-README.txt" />
  </Folder>
  <Folder Name="/Build/">
    <Project Path="build/ControlGallery.BuildFrontend/ControlGallery.BuildFrontend.csproj" />
  </Folder>
  <Project Path="backend/ControlGallery.Api/ControlGallery.Api.csproj" />
  <Folder Name="/Tests/">
    <Project Path="tests/ControlGallery.PlayTests/ControlGallery.PlayTests.csproj" />
    <!-- ... -->
  </Folder>
</Solution>
```

```json5
// Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/global.json
{
    "sdk": {
        "version": "...",
        "rollForward": "latestFeature",
        "allowPrerelease": false
    },
    "test": {
        "runner": "Microsoft.Testing.Platform"
    }
}
```

**Watch for.**
- The SDK version in `global.json` is the file's to state; treat the file
  as the source of truth.
- `"test": { "runner": "Microsoft.Testing.Platform" }` is what lets
  `dotnet test --project ...` run the PlayTest project from this folder.

### Know what the FrontendBuilder writes into .cargo

**Also seen in.** every platform sample (build output)

**When you want this.** Understanding why the frontend builds offline and
where the shared crate comes from. `.cargo/config.toml` is build output,
written by the FrontendBuilder from the build program's `CrateMode`; never
edit or commit it (its folder ignores itself).

**The shape.** With `CrateMode.PlatformCratesOnly`, crates.io is replaced by
the vendored folder, cargo is offline, and the shared crate is patched by
name to the frontend's own copy.

**Code.**

```toml
# Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/.cargo/config.toml
# CrateMode.PlatformCratesOnly: every crate comes from the vendored folder (the platform's crates
# and those of the crate bundles the build program registered) and cargo never uses the network.
# A crate that is not in that folder is an error; to add crates of the application's own, switch
# the build program to CrateMode.ApplicationAddsCrates.
[source.crates-io]
replace-with = "codebrix-webplatform-crates"

[source.codebrix-webplatform-crates]
directory = "platform/vendor"

[net]
offline = true
# ...
```

**Watch for.**
- The crates the canvas page uses are in the vendored folder because the
  build program registered their bundles; a crate of the application's own
  needs `CrateMode.ApplicationAddsCrates`.

### Set the frontend's release profile and leave strip out

**Also seen in.** every sample frontend's Cargo.toml (the same four settings and the same `strip` comment)

**When you want this.** Setting `[profile.release]` in a frontend's
Cargo.toml: the settings that make the WebAssembly small, and the one
setting to leave alone.

**The shape.** Optimize for size (`opt-level = "z"`), link-time
optimisation, one code generation unit and `panic = "abort"`; no `strip`.
ControlGallery's copy says what `panic = "abort"` means for a page and why
`strip` is left out:

```toml
# From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/Cargo.toml
[profile.release]
opt-level = "z"
lto = true
codegen-units = 1
# A panic ends the WebAssembly: the panic hook (main.rs) writes "panicked: ..." to the console as an error, then the
# browser reports WebAssembly's "RuntimeError: unreachable" as an uncaught error.
panic = "abort"
# No `strip`: wasm-bindgen needs the custom sections the linker writes; wasm-opt shrinks the file afterwards.
```

**Watch for.**
- With `panic = "abort"` the browser reports only WebAssembly's
  "RuntimeError: unreachable"; a panic hook that writes the message first
  makes the reason visible (see "Send a panic's message to the console" in
  BLUEPRINTS-ControlsAndBrowserBehaviours.md).
- Leave `strip` out, as the samples do: wasm-bindgen needs the custom
  sections the linker writes, and wasm-opt shrinks the file afterwards.
- `opt-level = "z"` is the compiler's setting; wasm-opt's level is a
  separate one in Dioxus.toml (`[web.wasm_opt]`), "z" when unset.

**See also.** "Make a profiling build that names the crates in each piece" in
the CodeBrix.WebPlatform blueprints for the one `strip` setting (`"debuginfo"`)
the CodeBrix.WebPlatform AGENT-README names.

## The backend's pipeline and sign-in

### Configure cookie authentication to answer 401 instead of redirecting

**Also seen in.** CodeBrix.WebPlatform WorkSite.Api Program

**When you want this.** A backend that serves an API to its own frontend:
an unauthenticated API request must answer 401 with an empty body (the
platform's rule, which drives the client's session refresh), never a
redirect to a sign-in page.

**The shape.** `AddCookie` with an HttpOnly, SameSite=Strict cookie scoped
to `/api`, sliding expiration, and `OnRedirectToLogin` /
`OnRedirectToAccessDenied` replaced by status codes. Then the platform's
two calls, with the platform's exact Content-Security-Policy kept as a
constant.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Program.cs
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
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/WireDeclarations.cs
using CodeBrix.WebPlatform.Core.Mapping;

//What this backend declares about itself for the generated frontend code: the value every
//state-changing request must carry in X-Requested-With. The platform's backend library reads it
//back from here, and the generated client code of the frontend application sends it. A test that
//calls a POST endpoint itself (POST /api/test/reset) sends the same header.
[assembly: WireRequestMarker("ControlGallery")]
```

**Watch for.**
- The cookie path `/api` covers the hubs (`/api/hubs/...`) too, so hubs see
  the user.
- The HttpOnly cookie is never visible to the page; show its effect (who is
  signed in) instead.
- `app.UsePlatformBackend()` comes before routing, authentication and the
  controllers, as the comment says: it adds the security headers, the
  request-marker check, the hub Origin check, the error bodies and the
  frontend application.

**See also.** "Sign in with a cookie session and tell the hubs" for the actions
this configuration serves; "Set and read a cookie from the page" in
BLUEPRINTS-ControlsAndBrowserBehaviours.md for what the page itself can see of
cookies.

### Make the one set-up call the backend's declarations generate

**Also seen in.** CodeBrix.WebPlatform WorkSite main.rs (`session::update_user`, `session::session_ended`); every other sample's main.rs (`use_hook(generated::configure_platform)`)

**When you want this.** Always: the frontend's first render, before any
request.

**The shape.** The backend declares its request marker
(`[assembly: WireRequestMarker]`) and, when it has sign-in, the one
`[WireSessionRefresh]` action (POST, `[AllowAnonymous]`, takes nothing, 401
with an empty body when it cannot renew). The generator writes
`configure_platform` in `generated/mod.rs`; its parameters follow what the
backend declares, so a backend without a refresh action gets
`configure_platform()` with no hooks.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/AuthController.cs
    /// <summary>
    /// Renews the session: the cookie session needs no renewal, so this answers the signed-in user while the cookie
    /// is valid, and 401 with an empty body when it is not (the platform's client then ends the session).
    /// </summary>
    /// <returns>200 with the user, or 401 with an empty body.</returns>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [WireSessionRefresh]
    [ProducesResponseType(typeof(SignedInUser), StatusCodes.Status200OK)]
    public IActionResult Refresh()
    {
        var user = User?.Identity?.IsAuthenticated == true ? GalleryUsers.Find(User.Identity.Name) : null;
        return user == null ? Unauthorized() : Ok(user);
    }
```

Generated for that backend:

```rust
// Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/generated/mod.rs
pub const REQUEST_MARKER: &str = "ControlGallery";

/// Where an expired session is renewed: `ControlGallery.Api.Controllers.AuthController.Refresh` (`[WireSessionRefresh]`).
pub const SESSION_REFRESH_PATH: &str = "/api/auth/refresh";

/// Sets up the platform's REST and SignalR clients for this backend, in one call: the request
/// marker, where an expired session is renewed, and what the application does when that happens.
/// Call it once, on the application's first render (for example in `use_hook`), before any
/// request. Both hooks run inside the application's Dioxus runtime.
///
/// - `on_session_refreshed` is handed the answer of a successful refresh (`SignedInUser`).
/// - `on_session_ended` is called when the server refuses the refresh (a 4xx other than 408 and
///   429), or a request that needs sign-in is still refused after one refresh: the session is
///   gone. It is not called when the refresh gets no answer or the server cannot deal with it now
///   (a 5xx such as 503 while the site is offline, 408 or 429); the request then fails with that
///   error.
pub fn configure_platform(on_session_refreshed: impl Fn(SignedInUser) + 'static, on_session_ended: impl Fn() + 'static) {
    codebrix_webplatform::configure(PlatformConfig {
        request_marker: Some(REQUEST_MARKER.to_string()),
        session_refresh_path: Some(SESSION_REFRESH_PATH.to_string()),
        on_session_refreshed: Some(codebrix_webplatform::setup::json_hook(on_session_refreshed)),
        on_session_ended: Some(Rc::new(on_session_ended)),
    });
}
```

And for a backend with no refresh action (PlotterDemo):

```rust
// Adapted from CodeBrix.WebPlatform.Plotter/samples/PlotterDemo/frontend/src/generated/mod.rs
/// The value the backend demands in `X-Requested-With` on every request that changes state
/// (its `[assembly: WireRequestMarker]`).
pub const REQUEST_MARKER: &str = "PlotterDemo";

/// Sets up the platform's REST and SignalR clients for this backend, in one call. Nothing of the
/// backend needs sign-in, so there is no session to renew. Call it once, on the application's
/// first render (for example in `use_hook`), before any request.
pub fn configure_platform() {
    codebrix_webplatform::configure(PlatformConfig {
        request_marker: Some(REQUEST_MARKER.to_string()),
        ..PlatformConfig::default()
    });
}
```

ControlGallery's call, whose hooks write the application's own signal, is in
"Set up the platform and ask who is signed in, in the root component" in
BLUEPRINTS-ApplicationStructure.md; the hook-free form is one line:

```rust
// From CodeBrix.WebPlatform.Plotter/samples/PlotterDemo/frontend/src/main.rs
    use_hook(generated::configure_platform);
```

**Watch for.** ControlGallery's actions are all `[AllowAnonymous]`, yet it
declares a refresh action, so its generated set-up still takes the two hooks:
what the generator writes follows the declarations, not whether anything
needs sign-in.

### Sign in with a cookie session and tell the hubs

**Also seen in.** CodeBrix.WebPlatform WorkSite (session, Auth)

**When you want this.** A sign-in form, a sign-out button and pages that
know who is signed in, with hubs that reconnect under the new session.

**The shape.** The state page posts a `SignInRequest` through the generated
`auth::sign_in_user`; on success it sets the `SIGNED_IN` global signal and
calls `signalr::session_started()`; a refusal's message goes into a
`role="alert"` line. Sign-out calls `signalr::session_ended()` first, then
the generated `sign_out_user`, then clears the signal. The page asks
`auth::session()` when shown.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/state.rs
    // Ask the backend who is signed in (the session cookie decides) when the page is shown.
    use_hook(move || {
        spawn(async move {
            match auth::session().await {
                Ok(session) => {
                    match session.user.as_ref() {
                        Some(user) => note(log, format!("Session: {}", user.user_name)),
                        None => note(log, "Session: none"),
                    }
                    *SIGNED_IN.write() = session.user;
                }
                Err(error) => note(log, format!("Session unknown: {}", error.message())),
            }
        });
    });
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/state.rs
                if user.is_none() {
                    form {
                        class: "flex flex-wrap items-end gap-2",
                        "aria-label": "Sign in",
                        "data-testid": "sign-in-form",
                        novalidate: true,
                        onsubmit: move |e| {
                            e.prevent_default();
                            let request = SignInRequest { user_name: user_name(), password: password() };
                            spawn(async move {
                                match auth::sign_in_user(&request).await {
                                    Ok(user) => {
                                        note(log, format!("Signed in: {}", user.user_name));
                                        message.set(String::new());
                                        password.set(String::new());
                                        *SIGNED_IN.write() = Some(user);
                                        codebrix_webplatform::signalr::session_started();
                                    }
                                    Err(error) => {
                                        note(log, format!("Sign-in failed: {}", error.message()));
                                        message.set(error.message());
                                    }
                                }
                            });
                        },
                        label { class: "flex flex-col text-sm",
                            "User name"
                            input { class: INPUT, name: "username", autocomplete: "username", "data-testid": "user-name", value: "{user_name}", oninput: move |e| user_name.set(e.value()) }
                        }
                        label { class: "flex flex-col text-sm",
                            "Password"
                            input { class: INPUT, r#type: "password", name: "password", autocomplete: "current-password", "data-testid": "password", value: "{password}", oninput: move |e| password.set(e.value()) }
                        }
                        button { r#type: "submit", class: BUTTON, "data-testid": "sign-in", "Sign in" }
                    }
                    p { role: "alert", class: "h-5 text-sm text-red-700 dark:text-red-400", "data-testid": "sign-in-message", "{message}" }
                } else {
                    button {
                        class: BUTTON,
                        "data-testid": "sign-out",
                        onclick: move |_| {
                            codebrix_webplatform::signalr::session_ended();
                            spawn(async move {
                                let _ = auth::sign_out_user().await;
                                *SIGNED_IN.write() = None;
                                note(log, "Signed out");
                            });
                        },
                        "Sign out"
                    }
                }
```

The backend actions (cookie authentication; `[WireSessionRefresh]` on the
refresh the platform's client calls after a 401):

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/AuthController.cs
    /// <summary>Signs a test user in and sets the session cookie.</summary>
    /// <param name="request">The user name and password.</param>
    /// <returns>200 with the user; 401 invalid_credentials (with a body) for a wrong name or password.</returns>
    [HttpPost("sign-in")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SignedInUser), StatusCodes.Status200OK)]
    public async Task<IActionResult> SignInUser([FromBody] SignInRequest request)
    {
        var user = GalleryUsers.Check(request?.UserName, request?.Password);
        if (user == null)
        {
            return new ApiProblemResult(new ApiProblem
            {
                Title = InvalidCredentialsTitle,
                Status = StatusCodes.Status401Unauthorized,
                Code = ApiProblemCodes.InvalidCredentials,
            });
        }

        var identity = new ClaimsIdentity(new List<Claim> { new Claim(ClaimTypes.Name, user.UserName) },
            CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
        state.NoteSignIn(user.UserName);
        return Ok(user);
    }

    /// <summary>Signs out: the session cookie is removed.</summary>
    /// <returns>204.</returns>
    [HttpPost("sign-out")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SignOutUser()
    {
        var name = User?.Identity?.IsAuthenticated == true ? User.Identity.Name : null;
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        state.NoteSignOut(name);
        return NoContent();
    }

    /// <summary>Who is signed in. Open to everyone: it answers 200 whether or not anybody is signed in.</summary>
    /// <returns>200 with the session.</returns>
    [HttpGet("session")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SessionInfo), StatusCodes.Status200OK)]
    public IActionResult Session()
    {
        Response.Headers.CacheControl = "no-store";
        var user = User?.Identity?.IsAuthenticated == true ? GalleryUsers.Find(User.Identity.Name) : null;
        return Ok(new SessionInfo { SignedIn = user != null, User = user });
    }

    /// <summary>
    /// Renews the session: the cookie session needs no renewal, so this answers the signed-in user while the cookie
    /// is valid, and 401 with an empty body when it is not (the platform's client then ends the session).
    /// </summary>
    /// <returns>200 with the user, or 401 with an empty body.</returns>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [WireSessionRefresh]
    [ProducesResponseType(typeof(SignedInUser), StatusCodes.Status200OK)]
    public IActionResult Refresh()
    {
        var user = User?.Identity?.IsAuthenticated == true ? GalleryUsers.Find(User.Identity.Name) : null;
        return user == null ? Unauthorized() : Ok(user);
    }
```

**Watch for.**
- `autocomplete` "username" and "current-password" let password managers
  fill the form.
- The session question always answers 200 (with `User` optional), so a
  visitor who is not signed in causes no failed request.
- Call `session_ended()` before the sign-out request; the
  CodeBrix.WebPlatform AGENT-README says that is fine and keeps hubs that
  need sign-in from retrying.

**See also.** "Configure cookie authentication to answer 401 instead of
redirecting" for the backend's cookie set-up; "Make the one set-up call the
backend's declarations generate" for what the refresh action gives the frontend;
"Sign in through the page and check a refused sign-in" in
BLUEPRINTS-PlayTest-StateAndEnvironment.md for the test side.

## REST actions and the generated client

### Answer one JSON model from a GET action

**Also seen in.** CodeBrix.WebPlatform samples WorkSite (MetaController, DashboardController) and ApplicationSplitter (SalesController.Summary)

**When you want this.** The page needs a piece of data the backend owns: a
status, a summary, a record. This is the plainest endpoint the platform has,
and every other kind is a variation on it.

**The shape.** A controller with `[ApiController]`, `[Route]`, a who-may-call
attribute and one `[HttpGet]` action whose success answer is declared with
`[ProducesResponseType(typeof(T), 200)]` (the action returns `IActionResult`,
which tells the mapper nothing by itself). The generator writes one `async fn`
in a module named after the controller; the page awaits it and gets
`ApiResult<T>`.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/NetworkController.cs
[ApiController]
[AllowAnonymous]
[Route("api/network")]
public sealed class NetworkController : ControllerBase
{
    /// <summary>The longest delay the delayed endpoints wait, in milliseconds.</summary>
    public const int MaximumDelayMs = 30000;

    /// <summary>The title of the 500 answer of <see cref="Fail"/>.</summary>
    public const string FailTitle = "The call failed on purpose.";

    /// <summary>The title of the 404 answer of <see cref="Missing"/>.</summary>
    public const string MissingTitle = "There is nothing at this address.";

    private readonly GalleryState state;

    /// <summary>Creates the controller.</summary>
    /// <param name="state">The backend's state.</param>
    public NetworkController(GalleryState state)
    {
        this.state = state;
    }

    /// <summary>A fast JSON answer.</summary>
    /// <returns>200 with the message "fast" and the call count.</returns>
    [HttpGet("fast")]
    [ProducesResponseType(typeof(FastAnswer), StatusCodes.Status200OK)]
    public IActionResult Fast()
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(new FastAnswer { Message = "fast", Count = state.NextFast() });
    }
```

The generator writes (generated code, never edited) one function per action:
the path, the method, and `Auth::Public` because the controller is
`[AllowAnonymous]`:

```rust
// Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/generated/api.rs
/// `ControlGallery.Api.Controllers.NetworkController`
pub mod network {
    use super::*;

    /// `GET /api/network/fast` (open to everyone).
    pub async fn fast() -> ApiResult<FastAnswer> {
        client::send_json(Method::GET, "/api/network/fast", None, Auth::Public).await
    }
```

The page calls it from a task and shows either the answer or the error's
sentence:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/network.rs
                    button {
                        class: BUTTON,
                        "data-testid": "call-fast",
                        onclick: move |_| {
                            spawn(async move {
                                let text = match network::fast().await {
                                    Ok(answer) => format!("{} #{}", answer.message, answer.count),
                                    Err(error) => problem(&error),
                                };
                                note(log, format!("fast: {text}"));
                                fast.set(text);
                            });
                        },
                        "Fetch fast JSON"
                    }
                    output { class: READOUT, "data-testid": "result-fast", "{fast}" }
```

**Watch for.**
- The model class carries `[WireRequired]`, so every reference-type property
  is a plain `String` (not `Option<String>`) in Rust; a null there would make
  the page fail with `ApiError::Decode`.
- A controller with `[Authorize]` gets `Auth::Session` instead, and its calls
  renew an expired session once and retry.
- `Cache-Control: no-store` here is the action's own choice (the answer
  changes on every call); every generated JSON call is sent with the fetch
  cache mode "no-store" anyway.

**See also.** CodeBrix.WebPlatform AGENT-README: DECLARING A REST ACTION; WHAT THE GENERATED CODE
LOOKS LIKE.

### Make a query value optional with a default value

**Also seen in.** `NetworkController.SlowPicture` in the same controller (the same `ms` on a `[WireFile]` action)

**When you want this.** A tuning value most callers leave alone.

**The shape.** A query parameter with a default value is optional: the
generated function takes `Option<i32>` and leaves the value out of the
address when it is `None`, so the backend's default applies.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/NetworkController.cs
    /// <summary>Answers after a delay.</summary>
    /// <param name="ms">The delay in milliseconds (clamped to 0..<see cref="MaximumDelayMs"/>).</param>
    /// <param name="cancellationToken">Ends the wait when the browser gives up.</param>
    /// <returns>200 with the delay used.</returns>
    [HttpGet("slow")]
    [ProducesResponseType(typeof(SlowAnswer), StatusCodes.Status200OK)]
    public async Task<IActionResult> Slow([FromQuery] int ms = 1000, CancellationToken cancellationToken = default)
    {
        var delay = Math.Clamp(ms, 0, MaximumDelayMs);
        await Task.Delay(delay, cancellationToken);
        return Ok(new SlowAnswer { DelayMs = delay });
    }
```

Generated:

```rust
// Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/generated/api.rs
    /// `GET /api/network/slow` (open to everyone).
    pub async fn slow(ms: Option<i32>) -> ApiResult<SlowAnswer> {
        let query_string = QueryString::new().push_opt("ms", ms).build();
        client::send_json(Method::GET, &format!("/api/network/slow{}", query_string), None, Auth::Public).await
    }
```

The page passes what the user typed, or `None` when it is not a number:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/network.rs
                    div { class: "flex gap-2",
                        input { class: INPUT, r#type: "number", "aria-label": "Delay in milliseconds", "data-testid": "slow-ms", value: "{slow_ms}", oninput: move |e| slow_ms.set(e.value()) }
                        button {
                            class: BUTTON,
                            "data-testid": "call-slow",
                            onclick: move |_| {
                                let ms = slow_ms().parse::<i32>().ok();
                                slow.set("waiting...".to_string());
                                spawn(async move {
                                    let text = match network::slow(ms).await {
                                        Ok(answer) => format!("waited {} ms", answer.delay_ms),
                                        Err(error) => problem(&error),
                                    };
                                    note(log, format!("slow: {text}"));
                                    slow.set(text);
                                });
                            },
                            "Call slow endpoint"
                        }
                    }
                    output { class: READOUT, "data-testid": "result-slow", "{slow}" }
```

**Watch for.**
- The `CancellationToken` parameter is skipped by the mapper; it is
  cancelled when the browser gives up on the request.
- Set the "waiting..." text before spawning, so the waiting state is
  visible while the call is under way.

**See also.** "Answer a failure with the standard problem body and show it" for
the `problem` helper that turns an error into one line.

### Send a request body and read the answer

**Also seen in.** CodeBrix.WebPlatform WorkSite (its create and update actions)

**When you want this.** The page sends a model and gets one back.

**The shape.** A `[FromBody]` parameter (or a class-type parameter with no
attribute) is the body; at most one per action. The generated function takes
it by reference and serializes it with `client::body`.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/NetworkController.cs
    /// <summary>Echoes the text it is sent.</summary>
    /// <param name="request">The text.</param>
    /// <returns>200 with the same text, its length and the echo count.</returns>
    [HttpPost("echo")]
    [ProducesResponseType(typeof(EchoAnswer), StatusCodes.Status200OK)]
    public IActionResult Echo([FromBody] EchoRequest request)
    {
        var text = request?.Text ?? "";
        var count = state.NoteEcho(text);
        return Ok(new EchoAnswer { Text = text, Length = text.Length, Count = count });
    }
```

Generated:

```rust
// Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/generated/api.rs
    /// `POST /api/network/echo` (open to everyone).
    pub async fn echo(request: &EchoRequest) -> ApiResult<EchoAnswer> {
        client::send_json(Method::POST, "/api/network/echo", Some(client::body(request)?), Auth::Public).await
    }
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/network.rs
                        button {
                            class: BUTTON,
                            "data-testid": "call-echo",
                            onclick: move |_| {
                                let request = EchoRequest { text: echo_text() };
                                spawn(async move {
                                    let text = match network::echo(&request).await {
                                        Ok(answer) => format!("{} ({} characters, echo #{})", answer.text, answer.length, answer.count),
                                        Err(error) => problem(&error),
                                    };
                                    note(log, format!("echo: {text}"));
                                    echo.set(text);
                                });
                            },
                            "Post echo"
                        }
                    }
                    output { class: READOUT, "data-testid": "result-echo", "{echo}" }
```

**Watch for.** A body that cannot be read (malformed JSON, a wrong type) is
answered 400 `validation_failed` by the Backend library's model-binding
answer, with one message per camelCase field; the field name "body" names the
body as a whole.

**See also.** "Submit a form through the generated client and show the answer"
for a larger request model built from a form's signals.

### Submit a form through the generated client and show the answer

**Also seen in.** CodeBrix.WebPlatform WorkSite (every form)

**When you want this.** A form whose data goes to the backend as JSON.

**The shape.** The `form` element has `onsubmit` and `novalidate`. The
handler calls `event.prevent_default()` (no page load), checks the
required field, builds the generated model (`FormSubmission`) from the
signals, and spawns the generated `forms::submit` call; the answer or the
`ApiError` message goes into a read-out (`form-result`) and the log.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
    let submit = move |event: FormEvent| {
        event.prevent_default();
        if full_name().trim().is_empty() {
            name_error.set(Some(FULL_NAME_REQUIRED.to_string()));
            note(log, "submit: refused (full name required)");
            return;
        }
        name_error.set(None);
        let submission = FormSubmission {
            full_name: full_name(),
            email: email(),
            quantity: quantity(),
            comments: comments(),
            subscribe: subscribe(),
            plan: plan(),
            country: country(),
            toppings: toppings(),
            volume: volume(),
            date: date(),
            time: time(),
            colour: colour(),
        };
        note(log, "submit: sent");
        spawn(async move {
            match forms::submit(&submission).await {
                Ok(receipt) => {
                    let mut fields: Vec<String> = receipt.fields.iter().map(|(k, v)| format!("{k}={v}")).collect();
                    fields.sort();
                    result.set(format!("{} | {}", receipt.summary, fields.join("; ")));
                    note(log, format!("submit: {}", receipt.summary));
                }
                Err(error) => {
                    result.set(format!("error: {}", error.message()));
                    note(log, format!("submit: error {}", error.message()));
                }
            }
        });
    };
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
            form {
                class: "space-y-3",
                "data-testid": "order-form",
                "aria-label": "Order form",
                novalidate: true,
                onsubmit: submit,
                onreset: reset,
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
                div { class: "flex gap-2",
                    button { r#type: "submit", class: BUTTON, "data-testid": "submit", "Submit" }
                    button { r#type: "reset", class: BUTTON, "data-testid": "reset", "Reset" }
                }
                p { class: READOUT, "data-testid": "form-result", "aria-live": "polite", "{result}" }
            }
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Contracts/FormContracts.cs
/// <summary>
/// What the forms page posts (<c>POST /api/forms/submit</c>): every control of the form, as the page read it. The
/// backend keeps it (<see cref="State.GalleryState.FormPosts"/>) and echoes it back.
/// </summary>
[WireRequired]
public sealed class FormSubmission
{
    /// <summary>The full name (the required field).</summary>
    public string FullName { get; set; }

    /// <summary>The email address.</summary>
    public string Email { get; set; }

    /// <summary>The number field, as typed.</summary>
    public string Quantity { get; set; }

    /// <summary>The multi-line comments.</summary>
    public string Comments { get; set; }

    /// <summary>The "subscribe" checkbox.</summary>
    public bool Subscribe { get; set; }

    /// <summary>The chosen radio button of the plan group ("" when none).</summary>
    public string Plan { get; set; }

    /// <summary>The single select (the country).</summary>
    public string Country { get; set; }

    /// <summary>The options chosen in the multiple select.</summary>
    public List<string> Toppings { get; set; }

    /// <summary>The range slider's value.</summary>
    public int Volume { get; set; }
```

**Watch for.**
- The generated function sends the request marker header for you; a POST
  without it is refused.
- `r#type: "submit"` on the submit button, `r#type: "reset"` on the reset
  button.

**See also.** "Answer a dictionary and read it as a BTreeMap" for the receipt
this form gets back; "Show a required-field message the browser and a screen
reader both know about" and "Reset a form whose state lives in signals" in
BLUEPRINTS-ControlsAndBrowserBehaviours.md for the rest of the form.

### Answer a dictionary and read it as a BTreeMap

**When you want this.** An answer whose keys are data rather than fixed
property names: per-field echoes, per-language labels, counts by category.

**The shape.** `Dictionary<string, T>` (and its interfaces) maps to
`BTreeMap<String, T>`; its values are always present, so they need no
`[WireRequired]`. A dictionary with keys that are not strings is a mapping
problem.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Contracts/FormContracts.cs
/// <summary>The backend's answer to a form post.</summary>
[WireRequired]
public sealed class FormReceipt
{
    /// <summary>The post's number since the start (or the last reset), from 1.</summary>
    public int Number { get; set; }

    /// <summary>A one-line summary the page shows ("Received #1 from Ada Lovelace").</summary>
    public string Summary { get; set; }

    /// <summary>Every field as the backend received it, by camelCase name, as text.</summary>
    public Dictionary<string, string> Fields { get; set; }
}
```

Generated:

```rust
// Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/generated/models.rs
/// `ControlGallery.Api.Contracts.FormReceipt`
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct FormReceipt {
    pub number: i32,
    pub summary: String,
    pub fields: BTreeMap<String, String>,
}
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/forms.rs
        spawn(async move {
            match forms::submit(&submission).await {
                Ok(receipt) => {
                    let mut fields: Vec<String> = receipt.fields.iter().map(|(k, v)| format!("{k}={v}")).collect();
                    fields.sort();
                    result.set(format!("{} | {}", receipt.summary, fields.join("; ")));
                    note(log, format!("submit: {}", receipt.summary));
                }
                Err(error) => {
                    result.set(format!("error: {}", error.message()));
                    note(log, format!("submit: error {}", error.message()));
                }
            }
        });
```

### Answer an optional nested model

**Also seen in.** CodeBrix.WebPlatform WorkSite TimerState (`Guid? ProjectId`, `DateTime? StartedAt` to `Option<String>`)

**When you want this.** A model holds another model that is sometimes absent:
the signed-in user, or nobody.

**The shape.** The class carries `[WireRequired]` and the one property that
may be null carries `[WireOptional]`; the generated field is `Option<T>` with
`#[serde(default)]`, so a missing or null value reads as `None`.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Contracts/AuthContracts.cs
/// <summary>
/// Who is signed in, as every page asks when the application starts (<c>GET /api/auth/session</c>). It always answers
/// 200, so a visitor who is not signed in causes no failed request.
/// </summary>
[WireRequired]
public sealed class SessionInfo
{
    /// <summary>True when a user is signed in.</summary>
    public bool SignedIn { get; set; }

    /// <summary>The signed-in user, or null when nobody is.</summary>
    [WireOptional]
    public SignedInUser User { get; set; }
}
```

Generated:

```rust
// Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/generated/models.rs
/// `ControlGallery.Api.Contracts.SessionInfo`
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct SessionInfo {
    pub signed_in: bool,
    #[serde(default)]
    pub user: Option<SignedInUser>,
}
```

The application stores the `Option` as it comes, in its root component:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/main.rs
        spawn(async move {
            if let Ok(session) = auth::session().await {
                *SIGNED_IN.write() = session.user;
            }
        });
```

**Watch for.** An endpoint like this one answers 200 whether or not anybody is
signed in, so a visitor causes no failed request at start-up.

**See also.** "Set up the platform and ask who is signed in, in the root
component" in BLUEPRINTS-ApplicationStructure.md for the whole root component.

## Errors

### Answer a failure with the standard problem body and show it

**Also seen in.** AudioDemo, PlotterDemo and GraphicsDemo (`ApiProblems.NotFound` with the list of names that exist); CodeBrix.WebPlatform WorkSite.Api controllers

**When you want this.** An action must fail in a way the page can show and
tell apart: not found, a server failure, an application code of its own.

**The shape.** Every error answer is an `ApiProblem` (title fit to show,
status, stable code, optional per-field errors) written as
`application/problem+json`. An action returns `new ApiProblemResult(problem)`,
built from `ApiProblems` helpers or by hand. Error answers need no
declaration; these two actions declare 204, which they never answer,
because the mapper needs a success shape for every action, so the generated
functions return `ApiResult<()>`. In the frontend every failure is an
`ApiError` with `status()`, `code()` and a `message()` fit to show.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/NetworkController.cs
    /// <summary>Always fails with 500 and the standard problem body (code server_error).</summary>
    /// <remarks>
    /// The 204 declaration is never sent: the backend mapper needs every action to declare a success answer, and a
    /// 204 with no body gives the generated client a function that returns nothing on success.
    /// </remarks>
    /// <returns>500.</returns>
    [HttpGet("fail")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Fail()
        => new ApiProblemResult(new ApiProblem
        {
            Title = FailTitle,
            Status = StatusCodes.Status500InternalServerError,
            Code = ApiProblemCodes.ServerError,
        });

    /// <summary>Always answers 404 with the standard problem body (code not_found).</summary>
    /// <remarks>
    /// The 204 declaration is never sent: the backend mapper needs every action to declare a success answer (see
    /// <see cref="Fail"/>).
    /// </remarks>
    /// <returns>404.</returns>
    [HttpGet("missing")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Missing() => new ApiProblemResult(ApiProblems.NotFound(MissingTitle));
```

An error of the application's own is an `ApiProblem` built by hand with a
code from `ApiProblemCodes`; the title is a constant, because the page shows
it and a test asserts it:

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/AuthController.cs
    /// <summary>The title of the 401 answer to wrong credentials.</summary>
    public const string InvalidCredentialsTitle = "The user name or password is wrong.";
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/AuthController.cs
        var user = GalleryUsers.Check(request?.UserName, request?.Password);
        if (user == null)
        {
            return new ApiProblemResult(new ApiProblem
            {
                Title = InvalidCredentialsTitle,
                Status = StatusCodes.Status401Unauthorized,
                Code = ApiProblemCodes.InvalidCredentials,
            });
        }
```

Generated:

```rust
// Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/generated/api.rs
    /// `GET /api/network/fail` (open to everyone).
    pub async fn fail() -> ApiResult<()> {
        client::send_empty(Method::GET, "/api/network/fail", None, Auth::Public).await
    }

    /// `GET /api/network/missing` (open to everyone).
    pub async fn missing() -> ApiResult<()> {
        client::send_empty(Method::GET, "/api/network/missing", None, Auth::Public).await
    }
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/network.rs
                    button {
                        class: BUTTON,
                        "data-testid": "call-fail",
                        onclick: move |_| {
                            spawn(async move {
                                let text = match network::fail().await {
                                    Ok(()) => "unexpected success".to_string(),
                                    Err(error) => problem(&error),
                                };
                                note(log, format!("fail: {text}"));
                                failed.set(text);
                            });
                        },
                        "Call failing endpoint"
                    }
                    output { class: READOUT, "data-testid": "result-fail", "{failed}" }
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/network.rs
/// An error answer as one line: "error 500 server_error: <title>".
fn problem(error: &codebrix_webplatform::api::ApiError) -> String {
    match error.status() {
        Some(status) => format!("error {status} {}: {}", error.code(), error.message()),
        None => format!("error {}: {}", error.code(), error.message()),
    }
}
```

**Watch for.**
- `code()` is `network` when the server could not be reached and `not_sent`
  when the request could not even be built; `status()` is `None` for both.
- A 401 that means "not signed in" has an EMPTY body (`ApiError::Unauthorized`).
- `cause()` is for the developer's log, never for the page.
- Outside MVC (a raw WebSocket action), `ApiProblemWriter.WriteAsync` writes
  the same body; see "Serve a raw WebSocket from the backend with an Origin
  check".
- Put user-facing titles in constants; the page shows them and tests
  assert them (`"The user name or password is wrong."`).

**See also.** "Show a validation answer beside each field" for
`ApiProblems.Validation`. CodeBrix.WebPlatform AGENT-README: CORE API REFERENCE:
THE STANDARD ERROR BODY; BACKEND API REFERENCE: THE ERROR BODIES.

### Show a validation answer beside each field

**Also seen in.** CodeBrix.WebPlatform WorkSite register, account, clients, projects and entry forms

**When you want this.** A form posts to the backend and the backend's checks
must appear under the fields they are about.

**The shape.** The backend answers `ApiProblems.Validation(field, message)`
(400 `validation_failed`, messages by camelCase field name). The page asks the
error for each field it shows (`err.field("password")`) and shows
`err.form_message(&[..fields it shows..])`: the title plus any messages for
fields the form does not show. `is_offline()` picks out the maintenance answer
(503 with code `offline`).

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/FormsController.cs
    /// <summary>Receives the form.</summary>
    /// <param name="submission">Every control of the form.</param>
    /// <returns>200 with the receipt; 400 validation_failed (field fullName) when the full name is blank.</returns>
    [HttpPost("submit")]
    [ProducesResponseType(typeof(FormReceipt), StatusCodes.Status200OK)]
    public IActionResult Submit([FromBody] FormSubmission submission)
    {
        if (submission == null || string.IsNullOrWhiteSpace(submission.FullName))
        {
            return new ApiProblemResult(ApiProblems.Validation("fullName", FullNameRequired));
        }
```

ControlGallery's pages never read a validation answer field by field, so
the page-side block below comes from the WorkSite sample of the
CodeBrix.WebPlatform repository: its sign-in page sends each field's message
to that field and the rest to the form.

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/sign_in.rs
        spawn(async move {
            let result = api::auth::login(&LoginRequest { identifier: id_text, password: pw_text }).await;
            busy.set(false);
            match result {
                Ok(user) => {
                    toast::success(format!("Welcome back, {}.", user.first_name));
                    session::signed_in(user);
                }
                Err(err) if err.is_offline() => {
                    // The backend is offline for maintenance (its app-offline.html is in place):
                    // nothing is wrong with what was typed, so say only that.
                    form_error.set(Some("WorkSite is down for maintenance. Please try again in a few minutes.".to_string()));
                }
                Err(err) => {
                    if err.code() == "invalid_credentials" {
                        password.set(String::new());
                    }
                    identifier_error.set(err.field("identifier"));
                    password_error.set(err.field("password"));
                    form_error.set(Some(err.form_message(&["identifier", "password"])));
                }
            }
        });
```

**Watch for.** `err.code()` tells the application's own codes apart (here
`invalid_credentials`, a 401 that does carry a body).

**See also.** "Show a required-field message the browser and a screen reader
both know about" in BLUEPRINTS-ControlsAndBrowserBehaviours.md for the same
rule checked in the page first, with the message tied to its field.

## Files

### Choose files and upload them as base64 inside a JSON body

**When you want this.** The user picks files in the browser and the backend
needs their bytes.

**The shape.** The platform maps JSON bodies only (`[FromForm]` is not
supported). A `byte[]` property is written as base64 text
by System.Text.Json and maps to `String` in Rust, so the page reads each file,
base64-encodes it and posts one request model holding the files.
`[RequestSizeLimit]` raises the action's limit; a larger body is answered 413
with the standard body.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Contracts/FileContracts.cs
/// <summary>One file the files page uploads: its name, its content type and its bytes (base64 in the JSON).</summary>
[WireRequired]
public sealed class UploadFile
{
    /// <summary>The file's name as the browser gave it.</summary>
    public string Name { get; set; }

    /// <summary>The content type the browser gave ("" when it gave none).</summary>
    public string ContentType { get; set; }

    /// <summary>The file's bytes.</summary>
    public byte[] Content { get; set; }
}

/// <summary>What the files page posts (<c>POST /api/files/upload</c>): the files chosen in one input.</summary>
[WireRequired]
public sealed class UploadRequest
{
    /// <summary>
    /// Which input the files came from: "single", "multiple", or "button" (the hidden input whose chooser a button
    /// opens from code).
    /// </summary>
    public string Input { get; set; }

    /// <summary>The files.</summary>
    public List<UploadFile> Files { get; set; }
}
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/FilesController.cs
    /// <summary>Receives the files chosen in one input and answers what it saw of each.</summary>
    /// <param name="request">The files.</param>
    /// <returns>200 with name, size and SHA-256 per file; 400 when no file was sent.</returns>
    [HttpPost("upload")]
    [RequestSizeLimit(64 * 1024 * 1024)]
    [ProducesResponseType(typeof(UploadReceipt), StatusCodes.Status200OK)]
    public IActionResult Upload([FromBody] UploadRequest request)
    {
        if (request?.Files == null || request.Files.Count == 0)
        {
            return new ApiProblemResult(ApiProblems.Validation("files", "Choose at least one file."));
        }

        var received = new List<ReceivedFile>();
        foreach (var file in request.Files)
        {
            var bytes = file?.Content ?? Array.Empty<byte>();
            received.Add(new ReceivedFile
            {
                Name = file?.Name ?? "",
                Size = bytes.LongLength,
                Sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)),
            });
        }

        state.NoteUploads(received);
        return Ok(new UploadReceipt { Input = request.Input ?? "", Files = received });
    }
```

Generated (the bytes are a `String` in Rust):

```rust
// Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/generated/models.rs
/// `ControlGallery.Api.Contracts.UploadFile`
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct UploadFile {
    pub name: String,
    pub content_type: String,
    pub content: String,
}
```

```rust
// Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/generated/api.rs
    /// `POST /api/files/upload` (open to everyone).
    pub async fn upload(request: &UploadRequest) -> ApiResult<UploadReceipt> {
        client::send_json(Method::POST, "/api/files/upload", Some(client::body(request)?), Auth::Public).await
    }
```

Each file input has a label and an `onchange` that hands the chosen files
(Dioxus `FileData`) to `choose`; the second input takes several:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/files.rs
            Section { title: "Choosing and uploading", id: "upload-section",
                div { class: "grid grid-cols-[10rem_1fr] items-center gap-2",
                    label { r#for: "single-file", "Single file" }
                    input {
                        id: "single-file",
                        r#type: "file",
                        "data-testid": "single-file",
                        onchange: move |e| choose(log, "single", e.files(), chosen_single, uploaded_single),
                    }
                    label { r#for: "multiple-files", "Several files" }
                    input {
                        id: "multiple-files",
                        r#type: "file",
                        multiple: true,
                        "data-testid": "multiple-files",
                        onchange: move |e| choose(log, "multiple", e.files(), chosen_multiple, uploaded_multiple),
                    }
                }
                p { class: READOUT, "data-testid": "chosen-single", "Chosen (single): {chosen_single}" }
                p { class: READOUT, "data-testid": "uploaded-single", "Uploaded (single): {uploaded_single}" }
                p { class: READOUT, "data-testid": "chosen-multiple", "Chosen (several): {chosen_multiple}" }
                p { class: READOUT, "data-testid": "uploaded-multiple", "Uploaded (several): {uploaded_multiple}" }
            }
```

`choose` shows each file's name and size, reads its bytes, encodes them and
posts them together:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/files.rs
/// Shows the files chosen in an input (name and size) and uploads them, showing the backend's answer.
fn choose(log: Log, input: &'static str, chosen: Vec<FileData>, shown: Signal<String>, uploaded: Signal<String>) {
    let (mut shown, mut uploaded) = (shown, uploaded);
    let text = chosen.iter().map(|f| format!("{} ({} bytes)", f.name(), f.size())).collect::<Vec<_>>().join(", ");
    note(log, format!("Chosen ({input}): {text}"));
    shown.set(text);
    uploaded.set("uploading...".to_string());
    if chosen.is_empty() {
        uploaded.set(String::new());
        return;
    }
    spawn(async move {
        let mut sent = Vec::new();
        for file in chosen {
            match file.read_bytes().await {
                Ok(bytes) => sent.push(UploadFile {
                    name: file.name(),
                    content_type: file.content_type().unwrap_or_default(),
                    content: web::base64(&bytes),
                }),
                Err(error) => {
                    uploaded.set(format!("error: could not read {}: {error}", file.name()));
                    return;
                }
            }
        }
        match files::upload(&UploadRequest { input: input.to_string(), files: sent }).await {
            Ok(receipt) => {
                let text = receipt.files.iter().map(|f| format!("{} {} {}", f.name, f.size, f.sha256)).collect::<Vec<_>>().join(", ");
                note(log, format!("Uploaded ({input}): {text}"));
                uploaded.set(text);
            }
            Err(error) => {
                note(log, format!("Upload failed ({input}): {}", error.message()));
                uploaded.set(format!("error: {}", error.message()));
            }
        }
    });
}
```

The encoder is a few lines of the sample's own:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/web.rs
/// The bytes as standard base64 (with padding): how the JSON of a .NET byte[] carries them.
pub fn base64(bytes: &[u8]) -> String {
    const ALPHABET: &[u8; 64] = b"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
    let mut text = String::with_capacity(bytes.len().div_ceil(3) * 4);
    for chunk in bytes.chunks(3) {
        let b = [chunk[0], *chunk.get(1).unwrap_or(&0), *chunk.get(2).unwrap_or(&0)];
        let n = ((b[0] as u32) << 16) | ((b[1] as u32) << 8) | b[2] as u32;
        text.push(ALPHABET[(n >> 18) as usize & 63] as char);
        text.push(ALPHABET[(n >> 12) as usize & 63] as char);
        text.push(if chunk.len() > 1 { ALPHABET[(n >> 6) as usize & 63] as char } else { '=' });
        text.push(if chunk.len() > 2 { ALPHABET[n as usize & 63] as char } else { '=' });
    }
    text
}
```

**Watch for.**
- Base64 makes the body about a third larger than the files, and the whole
  body is read into memory on both sides: suited to modest files.
  `[RequestSizeLimit]` on the action sets how large an upload may be.
- The answer here (name, size, SHA-256 per file) lets the page show what
  arrived.
- Clearing a file input fires `onchange` with no files; the page then shows
  nothing uploaded instead of posting an empty request (the backend would
  answer a validation problem).
- The base64 helper has a native unit test beside it in web.rs (`cargo test`
  on the host); keep small pure helpers testable that way.

**See also.** "Open a file chooser from code" in
BLUEPRINTS-ControlsAndBrowserBehaviours.md for a styled button that opens the
same chooser.

### Offer downloads: an attachment, a download link, and one that starts later

**Also seen in.** CodeBrix.WebPlatform WorkSite (CSV export); CodeBrix.WebPlatform.GameEngine GoddessTempleDiscovery (journal download); `network::slow_picture_url` in an `img` (frontend/src/pages/navigation.rs)

**When you want this.** The user saves a file the backend produces, or a
link or an `img` points at a file the backend answers.

**The shape.** Backend actions marked `[WireFile]` answer `File(...)`; the
generated client gives each a `<name>_url()` function (and `_bytes` /
`_stream` ones). Three forms:
an attachment (the action passes a file name, so the answer carries
`Content-Disposition: attachment`) linked with a plain `a href`; a plain
file without a disposition, linked with the `download` attribute naming the
file; and a button that waits, then hands the address to
`codebrix_webplatform::browser::navigate`.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/FilesController.cs
    /// <summary>A text file answered as an attachment (the browser downloads it as gallery-attachment.txt).</summary>
    /// <returns>200 text/plain with Content-Disposition: attachment.</returns>
    [HttpGet("attachment.txt")]
    [WireFile]
    public IActionResult Attachment()
    {
        Response.Headers.CacheControl = "no-store";
        return File(Encoding.UTF8.GetBytes(AttachmentText), "text/plain", AttachmentFileName);
    }

    /// <summary>The file a button downloads after a delay (saved as gallery-delayed.txt).</summary>
    /// <returns>200 text/plain with Content-Disposition: attachment.</returns>
    [HttpGet("delayed.txt")]
    [WireFile]
    public IActionResult Delayed()
    {
        Response.Headers.CacheControl = "no-store";
        return File(Encoding.UTF8.GetBytes(DelayedText), "text/plain", DelayedFileName);
    }

    /// <summary>A plain CSV file WITHOUT Content-Disposition; the page's link carries the download attribute.</summary>
    /// <returns>200 text/csv.</returns>
    [HttpGet("report.csv")]
    [WireFile]
    public IActionResult Report()
    {
        Response.Headers.CacheControl = "no-store";
        return File(Encoding.UTF8.GetBytes(ReportText), "text/csv");
    }
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/files.rs
/// How long the delayed download waits, in milliseconds.
pub const DOWNLOAD_DELAY_MS: u32 = 1500;

/// The file name the `a download` link asks the browser to save under.
pub const REPORT_DOWNLOAD_NAME: &str = "gallery-report.csv";
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/files.rs
            Section { title: "Downloads", id: "download-section",
                ul { class: "list-disc space-y-1 pl-6",
                    li {
                        a { href: files::attachment_url(), class: "text-sky-800 underline dark:text-sky-300", "data-testid": "download-attachment",
                            "Download the attachment"
                        }
                    }
                    li {
                        a { href: files::report_url(), download: REPORT_DOWNLOAD_NAME, class: "text-sky-800 underline dark:text-sky-300", "data-testid": "download-report",
                            "Download the report"
                        }
                    }
                }
                button {
                    class: BUTTON,
                    "data-testid": "download-delayed",
                    onclick: move |_| {
                        note(log, "Delayed download requested");
                        spawn(async move {
                            web::sleep(DOWNLOAD_DELAY_MS).await;
                            codebrix_webplatform::browser::navigate(&files::delayed_url());
                            note(log, "Delayed download started");
                        });
                    },
                    "Download after a delay"
                }
            }
```

The generated functions for one such action (generated build output, shown
so the reader sees what `[WireFile]` produces):

```rust
// Adapted from CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/generated/api.rs
    /// The address of `GET /api/files/attachment.txt` (open to everyone), a file for the browser to fetch.
    pub fn attachment_url() -> String {
        "/api/files/attachment.txt".to_string()
    }

    /// `GET /api/files/attachment.txt` (open to everyone), the file read as bytes.
    pub async fn attachment_bytes() -> ApiResult<Vec<u8>> {
        client::send_bytes(Method::GET, "/api/files/attachment.txt", None, Auth::Public).await
    }

    /// `GET /api/files/attachment.txt` (open to everyone), the file's body in pieces as they arrive.
    pub async fn attachment_stream() -> ApiResult<client::ByteStream> {
        client::send_stream(Method::GET, "/api/files/attachment.txt", None, Auth::Public).await
    }
```

The address goes to an anchor's `href`, an `img`'s `src` or
`codebrix_webplatform::browser::navigate`; `_bytes` and `_stream` are for a
page that reads the file itself.

**Watch for.**
- `Cache-Control: no-store` on these per-request files keeps a browser from
  answering a second download from its cache.
- An address handed to the browser cannot renew an expired session: for a
  `[WireFile]` action that needs sign-in, make one generated call first (see
  "Download a file built from the signed-in user's data" in the
  CodeBrix.WebPlatform blueprints).
- In a browser test, wait for a delayed download with
  `WaitForDownloadAsync()` started before the click; downloads are deleted
  with their context, so `SaveAsAsync` what you keep.

**See also.** "Check a download's name and content" in
BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md for the test side.
CodeBrix.WebPlatform AGENT-README.txt "[WireFile]".

## Live updates and sockets

### Broadcast from a hub call and answer the caller too

**When you want this.** A chat: one page sends, every page sees it, and the
sender learns the number its message got.

**The shape.** A public hub method sends to `Clients.All` and returns the
message; the sender gets it both as the call's answer and as a message like
everyone else. The author is the signed-in user when the session cookie
reached the hub (it sits below /api), otherwise "guest".

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Hubs/ChatHub.cs
/// <summary>What the chat hub sends to every connected page.</summary>
[WireRequired]
public interface IChatClient
{
    /// <summary>A message someone sent (the sender receives it too).</summary>
    /// <param name="message">The message.</param>
    /// <returns>The send.</returns>
    Task Message(ChatMessage message);
}

/// <summary>
/// The chat hub of the network page: a page sends a message, every connected page (every browser, signed in or not)
/// receives it. The author is the signed-in user (the session cookie reaches the hub, which sits below /api), or
/// "guest". Open to everyone; the platform's backend checks the Origin of every request below /api/hubs.
/// </summary>
[WireHub("/api/hubs/chat")]
[AllowAnonymous]
[WireRequired]
public sealed class ChatHub : Hub<IChatClient>
{
    private readonly GalleryState state;

    /// <summary>Creates the hub.</summary>
    /// <param name="state">The backend's state.</param>
    public ChatHub(GalleryState state)
    {
        this.state = state;
    }

    /// <summary>The author of a message sent by a visitor who is not signed in.</summary>
    public const string GuestAuthor = "guest";

    /// <summary>Sends a message to every connected page, in the name of the signed-in user (or "guest").</summary>
    /// <param name="text">The text.</param>
    /// <returns>The message as it was sent, with its number.</returns>
    public async Task<ChatMessage> Send(string text)
    {
        var user = Context.User;
        var author = user?.Identity?.IsAuthenticated == true ? user.Identity.Name : GuestAuthor;
        var message = state.NoteChatMessage(author, text);
        await Clients.All.Message(message);
        return message;
    }
}
```

The page's send button awaits the hub method and gets the numbered message
back as the call's answer:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/network.rs
                div { class: "flex flex-wrap items-center gap-2",
                    input { class: INPUT, "aria-label": "Chat message", "data-testid": "chat-text", value: "{chat_text}", oninput: move |e| chat_text.set(e.value()) }
                    button {
                        class: BUTTON,
                        "data-testid": "chat-send",
                        onclick: move |_| {
                            let hub = send_hub.clone();
                            let text = chat_text();
                            spawn(async move {
                                match hub.send(&text).await {
                                    Ok(message) => note(log, format!("Chat sent #{}", message.number)),
                                    Err(error) => note(log, format!("Chat failed: {}", error.message())),
                                }
                            });
                        },
                        "Send to chat"
                    }
                }
```

**Watch for.**
- The sender receives its own message twice over: as the answer of `Send`
  and, like every other page, through `Message`. Use the answer for "sent"
  feedback and the broadcast for the list.

**See also.** "Connect to a typed SignalR hub from a page and show every
message" for the page side: the connection, its state and the message list.

### Connect to a typed SignalR hub from a page and show every message

**Also seen in.** CodeBrix.WebPlatform WorkSite (live/)

**When you want this.** Live updates every open page sees at once (a chat,
a notification feed).

**The shape.** `ChatHub::use_hub()` (generated) holds the connection while
the page is mounted; `hub.use_state()` gives the connection state as a
signal; `use_subscription(|| hub.on_message(...))` pushes each message into
a signal list; sending calls the generated `hub.send(&text).await`, which
returns the hub method's answer. The author is decided by the backend.

**Code.**

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/network.rs
    // The chat hub: connected while the page is shown; every message any page sends arrives here.
    let hub = ChatHub::use_hub();
    let hub_state = hub.use_state();
    let chat = use_signal(Vec::<String>::new);
    let mut chat_text = use_signal(|| "Hello from a page".to_string());
    use_subscription(|| {
        hub.on_message(move |message| {
            let mut chat = chat;
            chat.write().push(format!("#{} {}: {}", message.number, message.author, message.text));
        })
    });
    let send_hub = hub.clone();
```

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/network.rs
            Section { title: "Chat hub (SignalR)", id: "chat-section",
                p { class: READOUT, "data-testid": "hub-state", "Hub: {hub_state:?}" }
                p { class: READOUT, "data-testid": "chat-as",
                    match SIGNED_IN() {
                        Some(user) => rsx! { "Sending as {user.user_name}" },
                        None => rsx! { "Sending as guest (sign in on the Sign-in and storage page)" },
                    }
                }
                div { class: "flex flex-wrap items-center gap-2",
                    input { class: INPUT, "aria-label": "Chat message", "data-testid": "chat-text", value: "{chat_text}", oninput: move |e| chat_text.set(e.value()) }
                    button {
                        class: BUTTON,
                        "data-testid": "chat-send",
                        onclick: move |_| {
                            let hub = send_hub.clone();
                            let text = chat_text();
                            spawn(async move {
                                match hub.send(&text).await {
                                    Ok(message) => note(log, format!("Chat sent #{}", message.number)),
                                    Err(error) => note(log, format!("Chat failed: {}", error.message())),
                                }
                            });
                        },
                        "Send to chat"
                    }
                }
                ul { "data-testid": "chat-messages", "aria-label": "Chat messages", class: "h-24 overflow-y-auto font-mono text-xs",
                    for (index, line) in chat().iter().enumerate() {
                        li { key: "{index}", "data-testid": "chat-message", "{line}" }
                    }
                }
            }
```

The hub and its typed client interface are in "Broadcast from a hub call
and answer the caller too".

**Watch for.**
- Handlers run inside the application's Dioxus runtime, so they may write
  signals directly; a signal is `Copy`, rebind it `mut` inside the closure.
- The session cookie's path is `/api`, which covers `/api/hubs/chat`, so
  the hub sees the signed-in user; anyone else is "guest".
- Show the hub state ("Hub: Connected") so a test waits for the connection
  before sending.

**See also.** CodeBrix.WebPlatform AGENT-README.txt
`codebrix_webplatform::signalr`.

### Serve a raw WebSocket from the backend with an Origin check

**Also seen in.** `TestHooksController.cs` in the same backend (a test-only endpoint left out of the generated client); CodeBrix.WebPlatform WorkSite HealthController (a health probe)

**When you want this.** The backend side of a plain WebSocket next to the
platform's hubs - or any endpoint the frontend reaches without the
generated client: a raw WebSocket, a probe, an endpoint only tests call.

**The shape.** `app.UseWebSockets()` in the pipeline. `[WireIgnore]` on the
controller leaves it out of the generated code entirely, so it needs no
success declaration and may answer as it likes; it still sits below /api,
so it keeps the platform's answers. Because the Backend library checks the
Origin only below /api/hubs, the action checks it itself: it answers a
validation problem when the request is not a WebSocket request, refuses
another origin with `ApiProblems.ForbiddenOrigin()`, writing both refusals
with `ApiProblemWriter`, then accepts the socket and loops: read a whole
message, note it in the state, send the echo; answer a close with a normal
close.

**Code.**

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Controllers/WebSocketController.cs
/// <summary>
/// A plain WebSocket that echoes every text message back as "echo: &lt;text&gt;" (the network page opens it with
/// the browser's WebSocket, through web-sys). Not part of the generated code ([WireIgnore]): the platform generates
/// no client for a raw WebSocket. Like the hubs, it accepts only a page of this site (its Origin is checked).
/// </summary>
[ApiController]
[AllowAnonymous]
[WireIgnore]
[Route("api/ws")]
public sealed class WebSocketController : ControllerBase
{
    /// <summary>What the echo puts before every text it sends back.</summary>
    public const string EchoPrefix = "echo: ";

    private readonly GalleryState state;

    /// <summary>Creates the controller.</summary>
    /// <param name="state">The backend's state.</param>
    public WebSocketController(GalleryState state)
    {
        this.state = state;
    }

    /// <summary>The echo socket.</summary>
    /// <param name="cancellationToken">Ends the socket when the request ends.</param>
    /// <returns>Nothing; a request that is not a WebSocket request gets 400, another origin 403.</returns>
    [HttpGet("echo")]
    public async Task Echo(CancellationToken cancellationToken)
    {
        if (!HttpContext.WebSockets.IsWebSocketRequest)
        {
            await ApiProblemWriter.WriteAsync(HttpContext, ApiProblems.Validation("request", "Open this address as a WebSocket."));
            return;
        }

        var origin = Request.Headers.Origin.ToString();
        var own = Request.Scheme + "://" + Request.Host.Value;
        if (origin.Length > 0 && !string.Equals(origin, own, StringComparison.OrdinalIgnoreCase))
        {
            await ApiProblemWriter.WriteAsync(HttpContext, ApiProblems.ForbiddenOrigin());
            return;
        }

        using var socket = await HttpContext.WebSockets.AcceptWebSocketAsync();
        var buffer = new byte[16 * 1024];
        while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
        {
            var text = new StringBuilder();
            WebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", cancellationToken);
                    return;
                }

                text.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
            }
            while (!result.EndOfMessage);

            var message = text.ToString();
            state.NoteWebSocketMessage(message);
            var answer = Encoding.UTF8.GetBytes(EchoPrefix + message);
            await socket.SendAsync(new ArraySegment<byte>(answer), WebSocketMessageType.Text, true, cancellationToken);
        }
    }
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Program.cs
        // The network page's plain WebSocket echo (WebSocketController) needs the WebSocket middleware.
        app.UseWebSockets();
        app.MapControllers();
        app.MapHub<ChatHub>(WireHubAttribute.GetPath(typeof(ChatHub)));
```

**Watch for.**
- Accept only your own origin: a WebSocket is not covered by the browser's
  same-origin rules.
- Messages can arrive in several frames; read until `EndOfMessage`.
- The platform's SignalR client is for hubs only; the page opens this
  socket with web-sys and keeps its handlers alive itself.

**See also.** "Open a raw WebSocket from Rust and keep its handlers alive" in
BLUEPRINTS-ControlsAndBrowserBehaviours.md for the page side.
