================================================================================
MAINTAINER-README: CodeBrix.WebPlatform.PlayTest
Notes for people and agents MAINTAINING this repository - not for package
consumers
================================================================================

If you are CONSUMING the NuGet package, stop reading and open AGENT-README.txt
instead. Everything below is about the repository itself: how it is laid out,
how it builds, how it is tested, how it is packaged, and the conventions the
source follows.


PURPOSE AND SCOPE
=================
This repository produces one NuGet package:

    PackageId:  CodeBrix.WebPlatform.PlayTest.ApacheLicenseForever
    Assembly:   CodeBrix.WebPlatform.PlayTest
    Project:    src/CodeBrix.WebPlatform.PlayTest/CodeBrix.WebPlatform.PlayTest.csproj
    Depends on: Microsoft.AspNetCore.Mvc.Testing (the in-process launch
                mode) and CodeBrix.Imaging.ApacheLicenseForever (PNG
                decoding for the pixel statistics); no CodeBrix.WebPlatform
                package (see "THE LAUNCH LAYER")
    License:    Apache-2.0
    Consumer documentation: AGENT-README.txt (repo root)

The package is for user-level tests of CodeBrix.WebPlatform web applications:
a test drives a real INSTALLED browser (Chrome, Edge or Firefox) directly from
.NET over the browser's own automation protocol. It is referenced from TEST
projects only. It is the web sibling of CodeBrix.Platform.PlayTest.

Version 1 is complete: every contract member the parity record lists as
built works on Chrome, Edge and Firefox (Firefox's declared gaps excepted:
see FIREFOX GAPS), the launch layer runs in its three modes, and the runner
adapter is proved through the packed package. What still waits on the owner
is in WHAT WAITS ON THE OWNER near the end of this file.


ARCHITECTURE
============
The layers, top to bottom. Only the bottom three know which browser runs:

    Test code          the consumer's tests, fixtures, [PlayTestBrowser]
    Runner adapter     buildTransitive/ sources compiled INTO the consuming
                       test project (xUnit v3 on Microsoft.Testing.Platform):
                       [PlayTestFact] / [PlayTestTheory], the switches, the
                       lifecycle hooks
    Launch layer       PlayTestApplication + Hosting/: the backend in
                       process / as a separate program / attached
    Public API         Contracts/ (the familiar shapes) + the additions
                       (Runner/, Evidence/ and Prerendering/ public types,
                       PlayTestApplication)
    Engine             Engine/, Selectors/, Network/, Input/, Emulation/,
                       Evidence/: locator resolution, actionability,
                       auto-waiting, assertions, the event stream, routes,
                       screenshots, failure artifacts
    Browser back end   Protocols/IBrowserBackend and its two implementations
                       (Chromium/ for Chrome and Edge, BiDi/ for Firefox) with
                       the capability table (Protocols/CapabilityTable.cs)
    Protocol clients   the Chromium protocol (flat sessions) and WebDriver
                       BiDi, over one ProtocolConnection
    Transport          System.Net.WebSockets + System.Text.Json
    Browser process    Browsers/: discovery, launch with a temporary profile,
                       teardown, the sweep of leftovers

Every message of a browser passes Protocols/LoneSurrogates before it is
parsed (ProtocolConnection's receive loop): half a surrogate pair - Chromium
cuts long texts by UTF-16 units, and a page's own strings may hold one - is
valid JSON that System.Text.Json refuses to read as a string, so it becomes
U+FFFD there, once, for every text read later. Code that reads a message
needs no care of its own.

Everything above the back end speaks to IBrowserBackend in terms of
capabilities ("find by role and name", "box of this element", "press this
key"); each capability is declared supported or unsupported per back end in
ONE table, and a call that needs an unsupported one throws
PlayTestNotSupportedException at the call ("<What> is not supported on
Firefox; this test cannot pass on Firefox."). The design record of the back
end interface (kept outside the repository, like every project record):
~/ClaudeHome/webplatform-playtest-2026-11-29/phase2-staging/DESIGN_IBrowserBackend.md.

How the page is read ("Option A", the owner's decision): C# asks the browser
over its protocol (accessibility tree, DOM snapshot, boxes, computed styles,
hit tests) and reasons in C#. Script of the library's own is used only where
a protocol has no answer, and only from the one catalogue file (THE
INJECTED-FUNCTION CATALOGUE).

Groundwork for later versions, built in now: an internal event stream of
everything the tool does (Engine/EventStream.cs; failure reports read it);
frame-aware element references internally (only the main frame is public);
interception as a pipeline of handlers; the accessibility and DOM data as
model types; screenshots with fixed settings and a frame-capture hook
(Screenshots.FrameCaptured); one emulation settings object per context; the
back-end interface as the seam for another browser.


THE RULES OF THE REPOSITORY
===========================
  - NO Node.js, anywhere in the library or its tests.
  - JavaScript kept to a bare minimum. Every piece of script the library
    sends to a page is approved by the owner BY NAME before it is added.
  - NOTHING IS DOWNLOADED at build or test time (NuGet restore from nuget.org
    excepted). No browser is shipped or downloaded: the tests use the
    browsers installed on the machine.
  - No preview or beta packages. No GitHub workflow files.
  - Limit third-party NuGets: Microsoft.* and CodeBrix.* packages are fine,
    xUnit and SilverAssertions in the test project are fine; anything else is
    discussed with the owner first.
  - THE NAME OF THE INSPIRATION: the upstream project this library is modelled
    on is named only in README.md (one sentence) and THIRD-PARTY-NOTICES.txt.
    It never appears in what a package consumer meets: type, member,
    parameter or namespace names, exception or log messages, the package
    description or tags, AGENT-README.txt or the XML doc comments. Source
    files adapted from upstream keep their upstream header and provenance
    line (that is allowed in the repository's source).


REPOSITORY LAYOUT
=================
    src/CodeBrix.WebPlatform.PlayTest/          the library (packable)
      PlayTest.cs                               the entry point: PlayTest.CreateAsync
      PlayTestApplication.cs                    the launch layer's entry point
                                                (see "THE LAUNCH LAYER")
      PlayTestException.cs                      the package's exception type
      PlayTestNotSupportedException.cs          a capability the browser lacks
      Browser.cs                                the Browser enum
      InternalsVisibleTo.cs                     the grant to the test project
      Contracts/                                the public API shapes adapted
                                                from upstream (see "THE
                                                CONTRACTS FOLDER" below)
      Engine/                                   the object model: the internal
                                                classes behind IPlayTest,
                                                IBrowserType, IBrowser,
                                                IBrowserContext, IPage,
                                                IResponse, ISelectors; the
                                                event stream; timeouts and the
                                                one waiting loop; URL matching;
                                                the developer's EvaluateAsync
                                                conversions (see "THE OBJECT
                                                MODEL")
      Network/                                  the network model: RequestImpl,
                                                ResponseImpl, RouteImpl and the
                                                route lists, WebSocketImpl,
                                                ConsoleMessageImpl, header lists
                                                (see "THE PAGE'S NETWORK")
      Selectors/                                the locator query model and the
                                                rules locators match by, in C#
                                                (text, labels, attributes, ARIA
                                                roles and states, a short
                                                accessible name), and the query
                                                evaluator (see "LOCATORS")
      Input/                                    the US keyboard layout, the
                                                macOS editing commands and the
                                                key description rules
      Emulation/                                the emulation settings object
                                                and the run's fixed environment
      Hosting/                                  the launch layer's three hosts
                                                (in process, separate program,
                                                attached), the frontend-built
                                                check, the HTTP probe
      Evidence/                                 the pixel statistics (PixelStats
                                                and its companions) and the one
                                                PNG decoder seam (see "PIXEL
                                                STATISTICS"); screenshots, the
                                                evidence observer (failure
                                                artifacts, screenshot recording),
                                                the WebGPU and sound information
                                                (see "EVIDENCE AND ADD-ONS")
      Prerendering/                             PrerenderCheck and its options,
                                                report and outcomes: are a
                                                site's prerendered pages
                                                attached to (see "THE PRERENDER
                                                CHECK")
      Protocols/                                IBrowserBackend and its two
                                                implementations (Chromium/ for
                                                Chrome and Edge, BiDi/ for
                                                Firefox), the transport, the
                                                capability table, the page
                                                lifecycle model
      Browsers/                                 discovery, launch, temporary
                                                profiles, teardown, leftover
                                                sweeping
      Internal/                                 JSON options, the process table
                                                (one per system: Linux,
                                                Windows, portable),
                                                the protocol log, and
                                                InjectedFunctions.cs: THE
                                                catalogue of every piece of
                                                script of the library's own
                                                (see "THE INJECTED-FUNCTION
                                                CATALOGUE")
      Runner/                                   runner-neutral attributes,
                                                preferences, run state and
                                                the browser-availability seam
                                                (see "RUNNER INTEGRATION")
      buildTransitive/                          the package's targets and the
                                                runner adapter SOURCES
                                                compiled into consuming test
                                                projects (never into the
                                                library)

    tests/CodeBrix.WebPlatform.PlayTest.Tests/  the library's tests
    tests/CodeBrix.WebPlatform.PlayTest.Tests.Site/
                                                the FIXTURE APPLICATION the
                                                browser tests drive (its own
                                                MAINTAINER-README.txt)
    samples/ControlGallery/                     the COMPARISON SAMPLE: one
                                                application, the same shared
                                                tests run with the reference
                                                library and with this one (its
                                                own MAINTAINER-README.txt and
                                                own solution; it consumes this
                                                library as a PACKAGE only, the
                                                published one, from nuget.org;
                                                never built from the root).
                                                After a library release: set
                                                its PlayTestPackageVersion, run
                                                its PlayTests on Chrome, Edge
                                                and Firefox (its
                                                MAINTAINER-README, THE PACKAGES
                                                and THE PLAYTESTS PROJECT)

Source is grouped into sub-folders that map to sub-namespaces as it arrives
(Contracts/, Engine/, Browsers/, Protocols/Chromium/, Protocols/BiDi/,
Network/, Input/, Emulation/, Evidence/, Hosting/, Runner/, Internal/ for
internals, and buildTransitive/ for the build logic and runner adapter sources
packed for consuming test projects). A folder is created when it first holds
a file; entry points stay at the project root.

Root files:
    CodeBrix.WebPlatform.PlayTest.slnx   the solution. Its "Solution Items"
                                         folder lists the ten root files
                                         .gitignore, AGENT-README.txt,
                                         EXTRAS-README.txt, global.json,
                                         icon-codebrix-128.png, LICENSE,
                                         MAINTAINER-README.txt,
                                         README-INDEX.txt, README.md and
                                         THIRD-PARTY-NOTICES.txt; its "Tests"
                                         folder holds the library's test project
                                         and the fixture application's backend
                                         and build program (PlayTestSite.Api,
                                         PlayTestSite.BuildFrontend). The
                                         fixture's frontend is Rust, built by
                                         its build program, never by MSBuild
                                         (the fixture's README).
    global.json                          pins the .NET SDK feature band and
                                         selects the Microsoft.Testing.Platform
                                         test runner (the owner's file).
    .gitattributes                       LF line endings everywhere; binary
                                         file types declared explicitly.
    icon-codebrix-128.png                the package icon (family-wide).
    README.md, AGENT-README.txt, MAINTAINER-README.txt, EXTRAS-README.txt,
    README-INDEX.txt, THIRD-PARTY-NOTICES.txt
                                         the authored documents.
    AGENTS.md, CLAUDE.md, .clinerules, .cursorrules, .windsurfrules,
    .cursor/rules/agent-readme.mdc, .github/copilot-instructions.md,
    .junie/guidelines.md                 the family's AI-agent pointer files,
                                         byte-for-byte the canonical copies;
                                         never edit them per repository.


BUILDING
========
    dotnet build --configuration Release CodeBrix.WebPlatform.PlayTest.slnx

The build must report 0 warnings and 0 errors. GenerateDocumentationFile is
on, so a CS1591 warning is fixed by writing the missing XML doc comment, never
with NoWarn. Nullable and ImplicitUsings are both set to "disable".


TESTING
=======
The test project uses xUnit v3 with SilverAssertions. The test runner IS
Microsoft.Testing.Platform, selected by the root global.json: do not delete
that file - without it `dotnet test` falls back to the VSTest bridge, which
fails on the .NET 10 SDK.

    dotnet test --solution CodeBrix.WebPlatform.PlayTest.slnx

If `dotnet test --solution` reports zero tests run although the suite is
fine, run the test assembly directly:

    dotnet tests/CodeBrix.WebPlatform.PlayTest.Tests/bin/Debug/net10.0/CodeBrix.WebPlatform.PlayTest.Tests.dll

THE GATE (after a change; one clean run per touched group plus ONE full pass,
never repeated runs to "make sure"):
    dotnet build --no-incremental CodeBrix.WebPlatform.PlayTest.slnx              0 warnings
    dotnet build --no-incremental -c Release CodeBrix.WebPlatform.PlayTest.slnx   0 warnings
    dotnet tests/CodeBrix.WebPlatform.PlayTest.Tests/bin/Debug/net10.0/CodeBrix.WebPlatform.PlayTest.Tests.dll
        the full suite on Chrome, Edge and Firefox (the browser tests are
        theories over the three); the skips are on purpose
        (Engine/HeadedLaunchTests, opt-in: it opens a window; the tests
        written for another operating system)
  plus, after a change to Runner/ or buildTransitive/, the consumer gate
  (RUNNER INTEGRATION), and after any library change that reaches the
  package, the consumer gate below against the repacked package, and,
  once that release is on nuget.org, the ControlGallery PlayTests on Chrome
  against it (samples/ControlGallery/MAINTAINER-README.txt, THE PACKAGES).

THE BROWSER TESTS AND THE FIXTURE APPLICATION
  Most of the suite drives the INSTALLED Chrome, Edge and Firefox (each
  browser test is a theory over the three) against the fixture application
  in tests/CodeBrix.WebPlatform.PlayTest.Tests.Site. On first use in a test
  process the suite (Support/PlayTestSite.cs):
    - builds the fixture's frontend when backend/PlayTestSite.Api/
      frontend-built/index.html is missing or older than the frontend's
      sources or the backend's sources, by running
          dotnet run --project build/PlayTestSite.BuildFrontend -- build
      in the fixture folder (about 45 s cold, a few seconds when nothing
      changed; the Rust toolchain with the wasm32 target is needed);
    - builds the backend in Release when its dll is missing or stale;
    - hosts the backend INSIDE the test process with the library's own launch
      layer (PlayTestApplication.LaunchAsync<Program>, through the project
      reference with Aliases="PlayTestSiteBackend"; the backend project's
      folder is the content root, so its frontend-built/ is served) on a
      dynamic loopback port, and stops it in order at the end of the run.
      No child process: nothing of the backend can outlive the test process,
      no runtime diagnostic files are left in the temporary folder, and the
      tests can read the backend's state (SiteState) through
      PlayTestSite.Services.
  WATCHING THE SUITE: PLAYTEST_SUITE_HEADED=1 makes the shared browsers
  headed (SlowMo CODEBRIX_PLAYTEST_SLOWMO, else 250 ms); use it with a
  narrowed run and -parallel none. Never for the gate: tests run headless.
  If that build fails, the failing test says so and names the command; run
  it by hand in the fixture folder and read its output. Browsers are
  launched once per process and shared; every test takes a fresh context.
  The browser tests carry the trait Category=Integration.
  The clipboard tests are in Engine/BrowserContextImplTests.Permissions.cs on
  purpose: a test class runs its tests one at a time, and a browser has ONE
  clipboard for all its contexts; a clipboard test elsewhere could see
  another test's text.

  NARROWING A RUN TO SOME BROWSERS (maintainer convenience; the gate runs all
  three): set PLAYTEST_SUITE_BROWSERS to a comma-separated list, for example
      PLAYTEST_SUITE_BROWSERS=Chrome dotnet tests/.../CodeBrix.WebPlatform.PlayTest.Tests.dll -class '*LocatorImplTests'
  The theory rows come from Support/AllBrowsers.cs, which reads it. A few
  Firefox-only facts (the capability messages, Protocols/BiDiBackendTests)
  run whatever the variable says.

  After a run, nothing of it may remain: no browser or backend process,
  nothing under the PlayTest temporary parent folder (the system temporary
  folder's codebrix-playtest/), and no new dotnet-diagnostic-<pid>-* or
  clr-debug-pipe-<pid>-* file of a process that no longer runs. Check with
  ps and ls when in doubt.

No coverage collector is referenced (the family dropped coverlet.collector).
Where an xUnit call accepts a CancellationToken, pass
TestContext.Current.CancellationToken (xUnit1051).


PACKAGING / PUBLISHING
======================
The library csproj carries the family's canonical date-stamped version block:
every build stamps 1.<years since 2026>.<day of year>.<minute of day> (UTC)
and, with GeneratePackageOnBuild, produces a fresh .nupkg under
src/CodeBrix.WebPlatform.PlayTest/bin/<Configuration>/. Never hard-code a
<Version>.

The package contains exactly: lib/net10.0/CodeBrix.WebPlatform.PlayTest.dll
and .xml (no pdb), the icon, README.md, AGENT-README.txt and
THIRD-PARTY-NOTICES.txt, and under buildTransitive/ the targets file (named
after the PackageId, so NuGet imports it automatically) and the three runner
adapter source files. The licence is the Apache-2.0 expression (the family
does not pack LICENSE). Dependencies: Microsoft.AspNetCore.Mvc.Testing and
CodeBrix.Imaging.ApacheLicenseForever, nothing else. The owner publishes.

Use `dotnet build -c Release` to produce the package: with
GeneratePackageOnBuild on, `dotnet pack -o <folder>` fails with NU5026. To
pack into another folder without touching bin/Release, add
-p:PackageOutputPath=<folder>/.

PathMap (in the csproj) writes the paths compiled into the assembly (the PDB
path, caller file paths) relative to the repository root ("/_/src/..."), so
the package carries no path of the build machine.

THE NAMING AUDIT, before every publish: unzip the packed .nupkg into a
scratch folder and search every file in it - the nuspec, README.md,
AGENT-README.txt, the XML documentation file, the buildTransitive files, and
the assembly's metadata and string tables (strings -a and strings -a -el on
the dll) - case-insensitively for the upstream product name, the family's
forbidden names, stale build words (PendingPhase), absolute local paths and
the maintainer's user name. The upstream name is allowed only in THIRD-PARTY-NOTICES.txt and in
the ONE README.md sentence ("This project is inspired by ..."). The XML
documentation file carries INTERNAL members' doc comments too (the compiler
writes them all), so internal "///" comments follow the same rule; upstream
file references belong in ordinary "//" comments. A finding is fixed at its
source (a contract's documentation through the adapter tool), then the
package is packed and searched again. The tests check part of this on every
run (Contracts/PublicSurfaceTests: public and protected names, and the
assembly's string literals; ParityRecordTests: the record's names). The audit script used for Version 1:
~/ClaudeHome/webplatform-playtest-2026-11-29/phase11-check/audit.sh.


CODING CONVENTIONS
==================
  - Target net10.0 only.
  - .cs top-of-file layout: no leading blank line; (an upstream header, only
    for adapted files, kept verbatim); one contiguous using block, System.*
    first, alphabetical; one blank line; a file-scoped namespace line; one
    blank line; the type. No braced namespaces.
  - No `global using`, no `#nullable enable`.
  - No `?` annotation on a reference type and never the `!` operator.
  - A file adapted from an upstream project keeps its upstream header and
    ends its namespace line with `//was previously: <upstream namespace>;`.
    That comment is for upstream provenance only.
  - XML doc comments on every public type and member.
  - Tests: one `<Class>Tests` class per class under test; method names
    `Member_snake_case_description`; //Arrange //Act //Assert in multi-
    statement bodies, expression bodies for single statements; SilverAssertions
    fluent assertions.


PROVENANCE / VENDORED SOURCES
=============================
Pinned upstream release tags (full attribution in THIRD-PARTY-NOTICES.txt):

    microsoft/playwright-dotnet   v1.65.1   commit e71c841893f47e11b0412ba170adcbd6de4ef04b
                                            MIT; the source of Contracts/

    microsoft/playwright          v1.65.1   commit bbd948344ea9a60bf1e6f125c02ca99b2b51593b
                                            Apache-2.0 (NOTICE quoted in
                                            THIRD-PARTY-NOTICES.txt); the
                                            behaviour rules of the locators,
                                            actions, keyboard and assertions

Two kinds of file derive from microsoft/playwright (the list is in
THIRD-PARTY-NOTICES.txt, entry 2):
  - a translation of ONE upstream file (Input/UsKeyboardLayout.cs,
    Input/MacEditingCommands.cs, Protocols/BiDi/BiDiKeys.cs): the upstream
    header verbatim (its "/**" opener written "/*", which C# would read as
    documentation), then "Ported from <path> at v1.65.1" and what changed.
    There was no C# namespace upstream, so no "//was previously:" line;
  - a C# file written by us that follows upstream RULES: an ordinary "//"
    comment names the upstream files. Such references never go into "///"
    comments: the compiler writes internal members' documentation into the
    packed XML file too, and the upstream name must not reach a consumer.
Not taken, by rule: packages/isomorphic/cssTokenizer.ts (CC0) and
packages/injected/src/clock.ts (BSD-3-Clause), and the injected page script
itself (Option A: our logic lives in C#).


THE CONTRACTS FOLDER AND ITS NAMESPACE
======================================
src/CodeBrix.WebPlatform.PlayTest/Contracts/ holds the public API shapes
adapted from playwright-dotnet: the interfaces at the folder root, with
Supplements/ (the hand-written partial halves of some interfaces), Options/
(the <Type><Method>Options classes), Enums/ and Types/ (small data types and
constant classes) beneath it. The exception types and the BrowserType
constants are at the folder root.

DELIBERATE DEPARTURE from the family rule that sub-folders map to
sub-namespaces: EVERY public contract type, whatever its folder, is in the
namespace CodeBrix.WebPlatform.PlayTest itself. The reason is source
compatibility: a test file shared between this library and the upstream one
switches libraries with a single using directive
(`using CodeBrix.WebPlatform.PlayTest;` in place of the upstream namespace),
so all the names it uses must live in that one namespace, as they do
upstream. The sub-folders exist only to keep the folder readable.

The contracts are interfaces and plain data classes only: they compile on
their own and carry no behaviour. A member that is not built yet is ABSENT,
never a stub, so a shared test that uses it fails to compile on our side.


ADAPTING AN UPSTREAM CONTRACT FILE
==================================
Source: the playwright-dotnet tree at the pinned tag (v1.65.1), folders
src/Playwright/API/Generated (interfaces), API/Generated/Options,
API/Generated/Enums, API/Generated/Types, API/Supplements, API/Types and the
exception files in API/. Those upstream API files are machine-generated from
the upstream API documentation and are very regular.

The steps, for every file (one upstream file becomes one file of ours, with
the same file name except for the renamed types below):

  1. Keep the upstream header comment VERBATIM at the top: the MIT licence
     block with its copyright line(s) exactly as that file has them.
  2. After one blank line, add the changed-file note in our words, as `//`
     lines, e.g. "Adapted for CodeBrix.WebPlatform.PlayTest: namespace
     changed, nullable annotations removed, members outside the supported
     scope removed, documentation rewritten." Say only what was done to that
     file.
  3. One blank line, then the family top-of-file layout: one using block
     (System.* first, alphabetical, only the namespaces the file needs), one
     blank line, then the namespace line
         namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;
     one blank line, then the type.
  4. Remove every `?` annotation on a REFERENCE type (string, object,
     interfaces, classes, arrays, generic types, unconstrained T) and every
     `!` (including `= default!` initialisers). KEEP `?` on value types
     (int?, float?, bool?, JsonElement?, every enum?): option initialisers
     in callers' code depend on them. No #nullable directive is needed.
  5. Drop the attributes that serve only upstream's wire protocol:
     [JsonPropertyName], [EnumMember], [Required]; and their using lines.
  6. Keep type names, member names, parameter names, parameter order,
     default values, generic signatures, partial-ness, the option classes'
     copy constructors, and enum member names and ORDER exactly as upstream.
  7. Remove members outside the version 1 scope (the scope list, scope.py),
     and every member marked [Obsolete] upstream. Remove a member that uses
     a type we do not have (frames, element or JavaScript handles, workers,
     the HTTP-only API client, tracing, video, HAR, the clock, raw protocol
     sessions, geolocation, ...). In an options class, remove the property
     and its line in the copy constructor.
  8. Rename the three types whose names carry the upstream product name:
     IPlaywright -> IPlayTest, PlaywrightException -> PlayTestException,
     PlaywrightAssertionException -> PlayTestAssertionException. Everything
     else keeps its name. IPlayTest offers Chromium and Firefox (no WebKit).
  9. Rewrite every XML doc comment in our own plain words, describing what
     this library does (for example: locators search the main frame only).
     Every public type and member is documented; CS1591 is fixed at the
     source. The upstream product name never appears outside the header
     comment and the `//was previously:` line: not in doc comments,
     identifiers or string literals, and there are no links to the upstream
     web site. A cref may point only at something that exists in our
     assembly; overloaded members are named with their full signature.
 10. Build with 0 warnings and run the tests (the naming test checks step 8
     and step 9 over the built assembly).

THE CONTRACTS TOOLING (kept outside the repository, with the project
records): ~/ClaudeHome/webplatform-playtest-2026-11-29/contracts-tooling/.
adapt.py applies steps 1-8 mechanically from the pinned upstream tree (under
~/ClaudeHome/webplatform-playtest-2026-11-29/upstream/), the scope list
(scope.py) and the option grouping (group_options.py), and merges the
hand-written documentation for step 9 (docs/, checked by checkdocs.py
against DOC_RULES.txt). IT REWRITES THE WHOLE Contracts/ FOLDER: never
hand-edit a file there - change the tool's inputs (scope, additions,
documentation entries) and run it again (python3 -I adapt.py --write; without --write it only
checks and reports), then build and run the tests. It also writes the
scratch record PARITY_contracts.md, which the parity generator reads.
THE PARITY RECORD GENERATOR: ~/ClaudeHome/webplatform-playtest-2026-11-29/
phase3-tooling/gen_parity.py writes parity_section.txt beside itself from
the contracts and the additions it knows; paste it between the record's two
marker lines (PARITY RECORD below). Regenerate rather than hand-edit.
When a later version adds an upstream member or file, take its text from the
pinned tag through the same tool, and regenerate the parity record.

PlayTest ADDITIONS to a familiar options class (Stable on
PageScreenshotOptions and LocatorScreenshotOptions) go through the same
helper (its addition list and its own documentation entry), so the
regenerated file carries them: the header note then ends "PlayTest option
added (Stable)." The parity record lists them as "addition" members.

Members that are NOT built are recorded in the PARITY RECORD below.


RUNNER INTEGRATION
==================
The library is runner-neutral, as the desktop PlayTest package is: it has NO
xUnit or Microsoft.Testing.Platform reference (the packed nuspec depends only
on Microsoft.AspNetCore.Mvc.Testing and CodeBrix.Imaging). The
runner-specific parts are source files in
src/CodeBrix.WebPlatform.PlayTest/buildTransitive/, compiled into the
CONSUMING test project, so they bind to that project's own runner versions.

Runner/ (in the library, root namespace)
  - PlayTestBrowserAttribute, MissingBrowser, PlayTestOrientationAttribute,
    ScreenOrientation, ApplicationTheme: plain metadata and enums.
  - PlayTestBrowsers: the static browser resolver (method > class and its
    bases > assembly > project default; attributes at the winning level
    merge), IsInstalled, ResolveWhenMissing, MissingReason.
  - PlayTestOptions (partial: this part holds the preferences),
    PlayTestPreferences, PlayTestPreferenceSource, and the internal
    PreferenceResolver / PreferenceSources: every preference row, priority
    code > switch > environment > project property > default; only the
    selected value is parsed; an invalid one throws ArgumentException naming
    its source. The library's tests drive the resolver through fake sources.
  - PlayTestRun: CurrentBrowser / CurrentOrientation (an AsyncLocal set by
    the adapter), TestAssembly, Preferences (resolved once per process).
  - PlayTestRunnerHooks and PlayTestCaseInfo: [EditorBrowsable(Never)]
    infrastructure the adapter calls (AppContext keys of the switches, test
    assembly registration, current-case hand-off, --screenshotfolder
    validation, run/test/body lifecycle notifications).
  - IPlayTestRunObserver (internal): the run observer the adapter feeds;
    the library's own is Evidence/EvidenceObserver, installed by default
    (see "EVIDENCE AND ADD-ONS"). BrowserAvailability and
    BrowserProbeResult (internal): the installed-browser seam.
  Runner/ is like Contracts/: its public types are in the root namespace, so
  one `using CodeBrix.WebPlatform.PlayTest;` serves a test file (the
  surface test requires it).

buildTransitive/ (packed under buildTransitive/, compiled into consumers)
  - CodeBrix.WebPlatform.PlayTest.ApacheLicenseForever.targets: turns the
    CodeBrixPlayTest* MSBuild properties into [assembly: AssemblyMetadata]
    (and always CodeBrixPlayTestRootNamespace), validates their values at
    build time, and adds the adapter sources to Compile when
    IsTestingPlatformApplication is true (the xUnit ones only when
    XunitTestProject is true and not AOT), plus a TestingPlatformBuilderHook
    item so the generated SelfRegisteredExtensions registers the switches.
  - ...TestingPlatform.cs: the Microsoft.Testing.Platform command-line
    provider (--browser, --missing-browser, --orientation, --theme, --headed,
    --nonheadless, --headless, --audible, --muted, --screenshotfolder). Values
    reach the library as AppContext data under the
    PlayTestRunnerHooks.CommandLine*Setting keys.
  - ...XunitAttributes.cs: [PlayTestFact] and [PlayTestTheory], internal, in
    the library's root namespace.
  - ...Xunit.cs: discoverers that multiply xUnit's own cases per browser
    (trait PlayTestBrowser=<Name>, " [<Name>]" suffix, theories as rows x
    browsers), self-executing case types that check availability BEFORE the
    test class is constructed (fail with PlayTestException, or skip, with
    the same reason text) and publish the current case (with a fresh
    evidence scope), an assembly fixture and a BeforeAfterTestAttribute for
    the lifecycle hooks (its After passes the body's outcome, read from
    TestContext.Current.TestState, which xUnit v3 has already set there -
    proved by a run - and writes the failure-artifacts folder into the
    test's output), and the guard that fails a plain [Fact]/[Theory]
    carrying [PlayTestBrowser] on its method.
  Rules for these files: first line `#nullable disable`, then an
  <auto-generated> comment (keeps the consumer's code-style analyzers off
  them); no `global using`; every type internal; the machinery in
  CodeBrix.WebPlatform.PlayTest.TestingPlatform. They must compile without
  warnings in a consumer with <Nullable>enable</Nullable> and
  TreatWarningsAsErrors. Because they are compiled inside the
  CodeBrix.WebPlatform.PlayTest namespace tree, the library must NEVER add a
  public type named PlayTestFactAttribute or PlayTestTheoryAttribute, nor a
  root-namespace public type whose name the adapter uses from xUnit or the
  test platform (it would shadow the imported one); the consumer gate below
  catches either.
  The library's own test project does NOT import these targets; the adapter
  is proved by the consumer gate.

The consumer gate (run after any change to Runner/ or buildTransitive/)
  A consumer project OUTSIDE the repository references the PACKED package
  (never a project reference) from a local folder feed:
      ~/ClaudeHome/webplatform-playtest-2026-11-29/phase8-consumer/
          pack.sh       Release build of the library, copies the fresh
                        .nupkg into local-feed/ (the only package there),
                        writes package-version.props, and removes
                        ~/.nuget/packages/codebrix.webplatform.playtest.apachelicenseforever
                        so the restore cannot reuse a stale package
          run-gate.sh   builds Phase8Consumer (nullable enabled, warnings as
                        errors) and runs every scenario: rows per browser,
                        trait filters, missing browser fail/skip (simulated
                        with CODEBRIX_PLAYTEST_FIREFOX_PATH=/nonexistent/...),
                        every switch, environment variable and MSBuild
                        property (the consumer's tests assert the resolved
                        values and sources), invalid values, the plain-[Fact]
                        misuse. Output goes to runs/, with runs/00-summary.txt
                        listing expected and actual exit codes.
  When the work is finished, clear that package id from the global NuGet
  cache again.

Browser availability: Runner/BrowserAvailability.cs answers "is this
  browser installed?" from Browsers/BrowserFinder (the
  CODEBRIX_PLAYTEST_<CHROME|EDGE|FIREFOX>_PATH override decides alone - a
  path to a missing file means NOT found - else the platform's install
  locations and PATH names).

Screenshot recording and failure artifacts: the adapter reports
  every run, test and test body to PlayTestRunnerHooks; the default
  observer (Evidence/EvidenceObserver) records and writes the artifacts. See
  "EVIDENCE AND ADD-ONS". The consumer gate's scenarios 80 to 83 prove them
  through the packed package.

AN ALL-SKIPPED RUN (checked with xUnit v3 4.0.3 and
  Microsoft.Testing.Platform 2.5.2): when every selected test is skipped,
  the test executable and dotnet test both exit 0 (dotnet test prints "Zero
  tests ran" in its summary); a run whose filter selects NO test exits 8.
  A project record that says "8 for all skipped" is wrong.


THE LAUNCH LAYER
================
PlayTestApplication.cs (root namespace) and Hosting/ start the application
under test and hand out pages for it. Three modes (PlayTestHostingMode):

  1. InProcess - LaunchAsync<TEntryPoint>(options): the backend's own
     Program hosted INSIDE the test process on a real loopback port, through
     Microsoft.AspNetCore.Mvc.Testing's WebApplicationFactory with Kestrel
     (Hosting/InProcessHost.cs). UseKestrel is called in a SUBCLASS of the
     factory (KestrelApplicationFactory) with
     kestrel.Listen(IPAddress.Loopback, port): called through
     WithWebHostBuilder the port is ignored and it binds localhost:5000
     (proved by a run). Services is the backend's service provider;
     ConfigureServices replaces services (after the application's own
     registrations); ConfigureWebHost reaches the web host builder.
  2. SeparateProcess - LaunchProcessAsync(startInfo, options): the backend as
     a program of its own (Hosting/ProcessHost.cs, PlayTestProcessStartInfo;
     ForProject runs dotnet run --project ... --no-launch-profile). The
     address goes in as ASPNETCORE_URLS and a final --urls argument; the
     launch waits until the address answers. The program's process tree is
     recorded every 500 ms while it runs (dotnet run starts the backend as a
     child that outlives a killed parent) and stopped at disposal: SIGTERM to
     every recorded process (deepest first) on Linux and macOS, a 5 s grace
     period, then a kill of whatever still runs - only recorded processes,
     each by id AND start time (Internal/ProcessTable.cs). Windows has no stop
     request for a console program: there they are killed at once.
  3. Attached - AttachAsync(url, options): a site already running; nothing is
     started or stopped, the address must answer.

THE P/INVOKE FOR STOPPING A PROGRAM: ProcessHost.NativeMethods.kill (libc
kill(pid, SIGTERM)) on Linux and macOS, so ASP.NET Core shuts down in order
and the .NET runtime of the stopped program removes its own temporary files.
.NET has no managed way to send SIGTERM to another process (Process.Kill
sends SIGKILL).

A ZOMBIE MAIN THREAD IS NOT A STOPPED PROCESS: /proc/[pid]/stat
shows the MAIN thread's state. A process whose main thread has ended while
others still run shows 'Z' there and still holds its files and its listening
socket (proved on the laptop with a program whose main thread ended with the
thread-only exit call; a killed multi-threaded process passes through the
same state while its threads are torn down). LinuxProcessTable therefore
counts a 'Z' process as running while /proc/[pid]/task lists a thread that is
not 'Z' or 'X' (tests: Internal/LinuxProcessTableTests, over a fabricated
/proc). This replaced a wait for the address to close in ProcessHost.Stop.

THE PROCESS TABLE, ONE PER SYSTEM (Internal/ProcessTable.cs)
  Linux       LinuxProcessTable: /proc gives every descendant AND the command
              lines, so the recorded set is complete and every kill goes
              through an identity checked by id and start time. It does NOT
              ask .NET to kill the tree (KillsTreeThroughRootHandle is false):
              nothing is left for that to add, and a tree kill checks no
              start times.
  Windows     WindowsProcessTable: one CreateToolhelp32Snapshot gives every
              process with its parent id, and the launch's processes are the
              descendants of the one PlayTest started - on Windows the
              crashpad handler, GPU, network, storage and renderer processes
              are all children of the browser, unlike Linux, where crashpad
              is re-parented at once and is found by its command line. A
              child is accepted only when it started no earlier than the
              root, because Windows reuses process ids and a snapshot keeps a
              parent id after the parent dies - and a recorded process gets
              killed. Command lines are not read (that needs WMI or
              NtQueryInformationProcess); nothing needs them here. It DOES
              also ask .NET to kill the tree, which reaches a child started
              between two snapshots. Tests:
              Internal/WindowsProcessTableTests (Windows only).
  Everything
  else        PortableProcessTable: macOS today. It finds only the root, so
              CanFindRelatedProcesses is false and the suite's assertions
              about helper processes stand down there instead of failing;
              teardown relies on .NET's tree kill through the root's handle.
  THE FOUR KERNEL32 CALLS (CreateToolhelp32Snapshot, Process32FirstW,
  Process32NextW, CloseHandle) sit inside WindowsProcessTable, which is built
  only when OperatingSystem.IsWindows(); P/Invoke binds lazily, so no other
  system ever loads them. They are additional to THE P/INVOKE FOR STOPPING A
  PROGRAM above, which is about stopping a hosted program, not about reading
  processes.

THE DEFAULT ENVIRONMENT IS PRODUCTION (PlayTestOptions.DefaultEnvironmentName)
for the in-process and separate-program modes, unless EnvironmentName says
otherwise: the test then sees what users get (the strict
Content-Security-Policy, headers, error bodies). ASP.NET Core's test host would
otherwise choose Development (developer exception page, the Development
settings file, an application's development-only relaxations). A deliberate
difference from a bare WebApplicationFactory; the consumer guide says so.

NO CodeBrix.WebPlatform PACKAGE REFERENCE: the launch layer needs only two of
the platform's fixed names, the built frontend's folder (frontend-built) and
the frontend build's manifest (codebrix-frontends.toml), repeated as constants
in Hosting/BuiltFrontendCheck.cs. A reference would tie every consumer's test
project to one WebPlatform version and bring the platform's backend
dependencies into test projects; the package stays usable with any
WebPlatform version that keeps those two names.

HOW frontend-built IS FOUND: never built by the launch layer
(EnsureFrontendBuilt lets a fixture run the application's own build program
first). In process, the folder checked is the HOSTED backend's real content
root (IWebHostEnvironment.ContentRootPath after the host started:
Mvc.Testing's MvcTestingAppManifest.json maps the backend assembly to its
project folder, through the package's buildTransitive targets, so the
consuming test project needs no MSBuild of its own). Separate program:
PlayTestProcessStartInfo.ContentRoot, else its working folder
(CheckFrontendBuilt = false skips the check). Attached sites are not checked.
A folder "holds an application" when codebrix-frontends.toml is there and an
index.html at the top or in a sub-folder; otherwise PlayTestException names
the problem and the build program (build/<App>.BuildFrontend/ when found in
the platform layout, else the usual command).

Tests: tests/.../Hosting/ (the fixture backend through the project reference
with Aliases="PlayTestSiteBackend"; extern alias in the files that name its
types). The library's own browser tests use the same in-process mode for their
fixture site (Support/PlayTestSite.cs).


PIXEL STATISTICS
================
Evidence/ holds PixelStats (root namespace, built from the PNG bytes a
screenshot returned) and its companions PixelColor, PixelHalf, PixelAxis,
PixelBounds and PixelDifference (all additions; the desktop package's shapes,
with PixelColor in place of the desktop's platform colour type). Internals:
PngHeader (the signature and IHDR, read before decoding, so a damaged or
oversized file is refused with a clear message), RgbaImage (unpremultiplied
RGBA8888 rows), PngCaptures.

THE ONE DECODER SEAM: Evidence/ImagingPngReader.cs is the only code that
touches CodeBrix.Imaging (Image.Load<Rgba32> with the PNG decoder; every PNG a
browser writes and every other valid PNG decode to RGBA8888). Decoder
failures become PlayTestException with the size and the reason.

Rule for the tests that use PixelStats: assertions over rendered content are
statistical (fractions, bounds, averages with tolerances); exact comparisons
only between two captures of the same run. GPU output differs between
machines and drivers.


THE OBJECT MODEL
================
Engine/ holds one internal class per contract interface (PlayTestImpl,
BrowserTypeImpl, BrowserImpl, BrowserContextImpl, PageImpl (ResponseImpl and
the other network classes are in Network/),
SelectorsImpl). They speak to IBrowserBackend only; no protocol detail
reaches them. Rules they follow:
  - Every public operation runs through one helper: closed check, SlowMo
    pause, an action in the context's event stream with its outcome, and
    the familiar "Target page, context or browser has been closed" failure
    when the target went away (a close Reason replaces that message).
  - Navigation: the back end STARTS a navigation and feeds the page's
    PageLifecycle (Protocols/PageLifecycle.cs) from the protocol's events;
    the engine waits on that model for the stage asked for (commit,
    domcontentloaded, load, networkidle). The waiting logic is written once,
    in the engine, for every protocol. An HTTP error status is a completed
    navigation; the status comes from the network events.
  - Time limits: TimeoutSettings per context and per page (30 s defaults,
    the familiar fallback order), one Deadline per operation, and ONE
    waiting loop (Waiter) used by everything. Expiry throws
    System.TimeoutException with "Timeout <n>ms exceeded.", what was waited
    for, and the operation's call log from the event stream.
  - The event stream (Engine/EventStream.cs): per context, every
    action with target, start, end and result or error, its steps, and the
    page lifecycle; also every request, response, finish,
    failure, route answer, WebSocket and console message (EventKind.Network,
    EventKind.Console), so a call log shows what the network did meanwhile.
    Internal now, plain data shaped to become public.
  - Public events are raised on a queue of their own (EventDispatcher), in
    the order the browser reported them, never on the protocol's dispatch
    task.
  - The fixed environment: a context's emulation settings
    (Emulation/EmulationSettings.cs, one object per context) come from the
    caller's options, else from the run (PlayTestRun.CurrentOrientation,
    else the run's orientation; the run's theme as the colour scheme). The
    back ends apply them to every page BEFORE it runs.
  - EvaluateAsync is the DEVELOPER's script, passed through. The familiar
    rule decides expression or function: the text is trimmed, put in
    parentheses when it starts with the function keyword, evaluated, and
    when the value is a function it is called (from the same text) with the
    one argument. Values come back in the WebDriver BiDi value shape (also
    Chromium's deep serialisation) and are converted once, in C#.
    The library's own script is only the catalogue's (see below).

LOCATORS
========
A locator (Engine/LocatorImpl) is a LAZY query (Selectors/LocatorQuery: a
list of steps) resolved again on every use; nothing is held between uses.
One resolution:
  1. the back end takes a DOM SNAPSHOT of the page (Protocols/DomModel.cs:
     Chromium DOM.getDocument depth -1 with shadow roots; BiDi node
     serialisation of the document node, maxDomDepth null, open shadow
     trees). Keys: Chromium backend node ids, BiDi shared ids. Chromium
     shortens a text node's value to 10,000 UTF-16 units and an ellipsis
     (DomNode.NodeValue then holds that); DOM.getOuterHTML and
     DOMSnapshot.captureSnapshot (InnerHTMLAsync, InnerTextAsync) give texts
     whole;
  2. Selectors/QueryEvaluator applies the steps in C#, from the document (or a
     scope element): CSS through the browser's own engine
     (DOM.querySelectorAll / locateNodes css, on the document and on each
     open shadow root), roles through the browser's accessibility support,
     text, labels, placeholder, alt, title and test id matched in C# on the
     snapshot (Selectors/TextMatching.cs, the familiar rules), filters, nth,
     and / or (evaluated from the query's own root) and chains (with each
     element as the root);
  3. a page that changes mid-request (a stale node) is asked again.
Strict: an operation on one element throws PlayTestException AT ONCE when
the query matches several ("strict mode violation: <locator> matches N
elements ... 1) <button ...> ..."); the page's selector-string shortcuts
take the first match unless the call's Strict or the context's
StrictSelectors says otherwise. Selector strings are CSS only (a "css="
prefix is accepted); other engines ("text=", "xpath=", ">>", "//") fail with
a message. A CSS selector's parts must lie in one tree (the document or one
shadow root): descendant combinators do not cross a shadow boundary, but a
chain (Locator(...).Locator(...)) does.

Roles and names:
  - Chrome and Edge: Accessibility.getFullAXTree once per resolution, matched
    in C# (role, name, description, states from the tree). Hidden elements are
    not in the tree; with IncludeHidden their role, name and states come from
    the DOM by Selectors/AriaRules.cs (the ARIA in HTML rules).
  - Firefox: the accessibility locator gives the elements of a role (hidden
    ones excluded) but no names. THE TWO-STEP MATCH: an exact name is asked of
    the browser directly (locateNodes accessibility {role, name}); any other
    name rule (substring, any case, regular expression) computes each
    candidate's name in C# (a short accessible-name rule:
    AriaRules.AccessibleName) and keeps only the candidates the BROWSER
    confirms by an exact query with that name. A candidate whose C# name
    differs from the browser's is therefore never reported wrongly; it can be
    missed by a non-exact query (then use Exact = true). States (checked,
    pressed, expanded, selected, level, disabled) come from the DOM plus the
    live state. Password inputs (no role in Firefox's locator) are found as
    textbox by their name, confirmed by a name-only query; an unnamed one is
    not found by role. IncludeHidden and Description throw the capability
    message.
  - Accessibility roles: Chromium's tree uses ARIA names except "image" (img),
    "MenuListOption" (option), "MenuListPopup" (listbox) and the internal roles
    of date, time and colour inputs ("Date", "DateTime", "InputTime",
    "ColorWell"), which ARIA in HTML maps to textbox
    (Protocols/Chromium/ChromiumRoles.cs). Firefox's locator takes "image" for
    img.

Element state, read where the protocol has it:
  - attributes, textContent, labels, disabled (attribute, disabled fieldset,
    aria-disabled), read-only and editable: the DOM snapshot, in C#, on both;
  - value, checked, indeterminate, chosen options: Chromium Runtime.getProperties
    (native accessors read without calling a function), Firefox elementState;
  - focus: Chromium the tree's activeElement accessor, Firefox elementState;
  - box: Chromium DOM.getContentQuads, Firefox elementBox; visible = a box
    with an area and computed visibility "visible" (CSS.getComputedStyleForNode
    / computedStyle; opacity does not count; display: contents looks at the
    children);
  - innerText: Chromium assembles it in C# from DOMSnapshot.captureSnapshot
    (Protocols/Chromium/ChromiumInnerText.cs: rendered text boxes, block and
    paragraph line breaks, table tabs); Firefox elementText. innerHTML:
    Chromium DOM.getOuterHTML without the outer tag; Firefox elementText;
  - in viewport: the box clipped by the viewport and by every scrolling
    ancestor (overflow other than visible); the ratio is the visible share.

ACTIONS AND AUTO-WAITING
========================
Engine/Actionability.cs runs every action (the familiar dom.ts rules): resolve
(strict), then for a pointer action check visible, enabled (when needed) and
STABLE (the same box in two reads 16 ms apart), scroll into view (Chromium
DOM.scrollIntoViewIfNeeded; Firefox scrollIntoView, only when not fully in
view, or on a retry), take the point (the middle of the first box fragment
inside the viewport, or Position from the padding box), hit test it
(Chromium DOM.getNodeForLocation in DOCUMENT coordinates, so the scroll offset
from Page.getLayoutMetrics is added; Firefox hitTest) and only then send real
input. A failed check is retried after 0, 20, 100, 100, then 500 ms; missing
elements are polled 0, 20, 50, 100, 100, 500 ms; the call log says why
("element is not enabled", "<div ...> intercepts pointer events", ...).
Force skips the checks and the hit test; Trial does everything but the input.

BEFORE ANY LOCATOR LOOKS AT THE PAGE (LocatorImpl.ResolveAsync; every
read, action and assertion resolves through it):
  - the first paint (Chromium): a document committed less than
    PageLifecycle.FirstPaintLimit (1 s) ago that has not reported its first
    paint (Page.lifecycleEvent "firstPaint" / "firstContentfulPaint" with its
    loader id) is waited for. Before it Chromium may not have laid the page
    out at all: a WebPlatform frontend adds its stylesheet to the head as it
    first renders, Chromium holds rendering for it, and meanwhile elements
    have NO boxes (DOM.getContentQuads gives no quads) and input does not
    reach them. about: documents and back ends without paint reports
    (Firefox) are not waited for; a document that paints nothing costs at
    most the limit, once.
  - stylesheets in flight (both back ends, from the network events only):
    while a stylesheet request of the current document is loading, and for
    PageImpl.StylesheetSettleTime (100 ms) after the last one ended (the
    browser parses and applies it after the response), at most
    PageImpl.StylesheetWaitLimit (2 s) per call (Engine/PageImpl.Stylesheets.cs).
    Firefox lays the page out unstyled at once and moves everything when the
    stylesheet arrives; Chromium does the same when the stylesheet is slow
    (it then paints before it). The set is cleared at every new document.
    The question is asked again AFTER the DOM was read: the application adds
    its elements and its stylesheet in one go, and when that happens while
    the DOM is being read, the answer has the elements and the stylesheet's
    request is reported just before it. The DOM is then read once more, when
    the stylesheet has come (all inside the one limit).
  The reference library has no such rules: its element queries run in the
  page on animation frames, which come after those moments in practice. The
  cost is a few tens of milliseconds after a navigation, and the settling
  time after each stylesheet load.
Every public operation runs through PageImpl.RunAsync (closed check, SlowMo,
event stream, call log); a time limit throws System.TimeoutException with the
call log.

  - Fill: visible, enabled and editable; date, time, month, week, local
    date-time, colour and range inputs take setInputValue (the browser drops a
    malformed value: "Malformed value"); text fields are focused, selected with
    the platform's select-all chord (ControlOrMeta+A, real keys) and replaced
    by inserted text (Chromium Input.insertText, Firefox insertText); "" sends
    Delete. Clear is Fill("").
  - Check / Uncheck / SetChecked: done at once when already right; else a
    click, after which the state must have changed ("Clicking the checkbox did
    not change its state"). A label, or an element inside one, acts for its
    control (the "follow label" rule) for every state read.
  - SelectOption: value or label (string forms), Value / Label / Index
    (SelectOptionValue); waits until every option exists and is enabled; then
    selectOptions on both back ends.
  - Press / PressSequentially focus first (only when not focused).
  - DragTo / DragAndDrop: press on the source, move to the target in Steps,
    release. Chromium takes over an HTML5 drag with Input.setInterceptDrags
    (enabled only around a move with the left button held), dragIntercepted,
    dispatchDragEvent dragEnter / dragOver / drop. Firefox: a pointer drag
    works; a draggable source (draggable="true", a link or an image) fails AT
    ONCE with the Html5DragAndDrop message - checked on the RESOLVED source
    in the first attempt (were it checked before the source exists, a drag
    called right after GotoAsync would run a pointer drag that could never
    drop, until the assertion's time limit).
  - Tap needs a context with HasTouch (Chromium Emulation.setTouchEmulationEnabled
    on every page of the context); Firefox cannot emulate a touch screen, so
    HasTouch = true fails at NewContextAsync with the TouchScreenEmulation
    message.

KEYBOARD, MOUSE, TOUCH
======================
Engine/KeyboardImpl, MouseImpl, TouchscreenImpl, one of each per page, over
Input/KeyDescriptions.cs (the US layout, the familiar input.ts rules):
chords ("Control+Shift+a", "Shift++"), ControlOrMeta (Meta on macOS), no
text while a modifier other than Shift is held, a second DownAsync of a held
key is a repeat (both browsers report repeat = true; neither repeats a held
key over time), macOS editing commands on Chromium. Clicks without a Delay
go as ONE sequence (BiDi counts quick clicks, for detail 2 and dblclick, only
within one action sequence). Raw mouse coordinates never scroll. Held keys
and buttons are released when the context closes (Chromium key-up and
mouse-released events; BiDi input.releaseActions), before the context goes.

ASSERTIONS
==========
Assertions (root, adapted from upstream Assertions.cs) creates
LocatorAssertionsImpl / PageAssertionsImpl; Engine/Expectation.cs polls a
check at once, then after 20, 50, 100, 100, then every 500 ms, until the
time limit (5 s, SetDefaultExpectTimeout, or the call's Timeout), and throws
PlayTestAssertionException: the author's message (Expect(x, message)), what
was expected, the locator, what was last seen, the time limit and the call
log. A missing element fails an assertion, also with Not, except the
presence and visibility assertions (ToBeHidden, Not.ToBeVisible,
ToBeAttached(false) ...), which decide themselves; a strict-mode violation
fails AT ONCE with PlayTestException. Texts are whitespace-normalised;
UseInnerText reads innerText; the list form of ToContainText is an ordered
subsequence; list forms of ToHaveText / ToHaveClass / ToContainClass are one
entry per element. Regular expressions are .NET's, run in C#.
ToHaveAccessibleName / Description / Role: Chromium getPartialAXTree.
Firefox: ToHaveRole asks the role locator whether the element has the role;
ToHaveAccessibleName with an exact string asks a name-only locator; regular
expressions, IgnoreCase and descriptions throw the capability message.
ToHaveAccessibleErrorMessage is computed from the DOM on both (aria-invalid
and the texts aria-errormessage names). ToHaveJSProperty: Chromium
Runtime.getProperties; Firefox only value, checked and indeterminate
(elementState), others throw the ElementProperties message.

THE PAGE'S SURROUNDINGS
=======================
The back ends report popups, dialogs, file choosers and downloads to ONE
sink, IBackendEventSink (Protocols/BackendSurroundings.cs), which BrowserImpl
implements and installs at launch. Calls come on the protocol's dispatch task
and never block; the engine records, serves its waiters and queues the public
events.

Pages and popups
  - Chromium: a command that is on its way when its page closes may get NO
    answer at all (seen with Network.getResponseBody and DOM.getDocument).
    ChromiumBackend.OnTargetDetached therefore ends the calls of that session
    itself (ProtocolConnection.FailSession), after it has marked the page
    closed; without that they wait for the command time limit of 30 s.
  - Chromium: every page target is auto-attached PAUSED. All set-up commands
    (Page, lifecycle, Network, focus emulation, the context's emulation:
    viewport, scheme, touch, locale, time zone) are SENT in order before
    Runtime.runIfWaitingForDebugger, but their answers are awaited only after
    it: a popup without an opener (a target=_blank link) starts in a new
    renderer process and answers Page.enable only once it runs (awaiting
    first hung it). A page whose attach event has no openerId while one of
    PlayTest's own creates is on its way is PlayTest's (NewPageAsync or a
    storage page); every other page is a page the browser opened, reported
    with its opener before the resume.
  - BiDi: browsingContext.contextCreated (top level, a user context of ours):
    the BackendPage is made on the dispatch task, before any other event of
    the tab; originalOpener gives the opener. CreatePageAsync flushes the
    events before it stops counting itself as "on its way". User-context
    emulation (viewport, scheme, locale, time zone) reaches the new tab by
    itself.
  - The engine (BrowserContextImpl.AdoptPage) wraps the page with the
    context's settings and time limits, adds it to Pages, then: the page
    waiters, the context's Page event, the opener's popup waiters and Popup
    event. OpenerAsync gives the opener's PageImpl (the same object).
    Waiters (Engine/EventWaiters.cs) take the first value their predicate
    accepts, time out with "Timeout <n>ms exceeded. Waiting for event
    "popup"." and end with the closed-target failure when the page or context
    closes. A noopener popup has no window.opener in the page but the
    browser still reports its opener (Chromium openerId, BiDi
    originalOpener), so OpenerAsync returns it, as the reference does.
  - CloseAsync(RunBeforeUnload = true): Chromium Page.close on the page's
    session (Target.closeTarget skips beforeunload), BiDi browsingContext.close
    {promptUnload: true}; neither answer is awaited (the familiar rule: the
    call does not wait for the page to close).

Dialogs (Engine/DialogImpl.cs)
  - Chromium Page.javascriptDialogOpening / handleJavaScriptDialog /
    javascriptDialogClosed; BiDi browsingContext.userPromptOpened /
    handleUserPrompt / userPromptClosed (the session leaves prompts open:
    unhandledPromptBehavior ignore).
  - With a Dialog handler on the context or the page, the handlers get the
    dialog (context first, then page) and must answer it; with none, the
    engine answers at once: dismissed, except beforeunload, ACCEPTED (the
    familiar default). Answering twice fails ("Cannot accept dialog which is
    already handled!"). DialogClosed: context, then page.
  - THE SHARED ACTION PATH'S WATCH: every public page operation registers
    itself while it runs (PageImpl.RunAsync); a dialog that opens notes "a
    <type> dialog opened ...; the page waits until it is accepted or
    dismissed" in the call log of every operation in flight on that page.
    Dialogs are answered from the event path, never from the action: on
    Firefox the input command that opened a dialog is not answered until the
    dialog is (the transport keeps replies flowing meanwhile), and an action
    whose dialog a handler never answers times out with that note in its
    call log.

Files (Engine/LocatorImpl.Files.cs, FileChooserImpl.cs, InputFiles.cs)
  - SetInputFilesAsync waits for the element (not for visibility: file
    inputs are often hidden), follows a label to its control, and needs an
    input type=file ("Node is not an HTMLInputElement", "Not an
    input[type=file] element", "Non-multiple file input can only accept
    single file"). Chromium DOM.setFileInputFiles, BiDi input.setFiles; the
    browser fires input and change. An empty list clears the input (Firefox
    input.setFiles []; Chromium the catalogue's setInputValue with "").
  - In-memory FilePayloads are written to <launch folder>/contexts/<n>/files/
    <m>/<Name> (a folder per file keeps every name) and set from disk.
  - File choosers: Chromium Page.setInterceptFileChooserDialog, switched on
    while the page has a FileChooser handler or waiter (sent at once, so a
    click after WaitForFileChooserAsync finds it on; RunAndWait awaits it);
    Page.fileChooserOpened. BiDi input.fileDialogOpened (subscribed for the
    session). IFileChooser.Element is future (no element handles).

Downloads (Engine/DownloadImpl.cs)
  - Chromium Browser.setDownloadBehavior allowAndName (the file is
    <downloads>/<guid>) or deny, per browser context, events enabled;
    Browser.downloadWillBegin / downloadProgress. BiDi
    browser.setDownloadBehavior allowed {destinationFolder} / denied per
    user context; downloadWillBegin / downloadEnd (the file path given).
  - AcceptDownloads defaults to true. With false the download is still
    reported; FailureAsync and the file members say "Pass { acceptDownloads:
    true } when you are creating your browser context." (the reference's
    text).
  - The downloads folder <launch folder>/contexts/<n>/downloads/ goes with
    the context (ContextFolders); unfinished downloads are abandoned at
    context close. CancelAsync: Chromium Browser.cancelDownload; Firefox
    has no command (Capability.CancelDownload); cancelling a download that
    has ended does nothing on every browser.

Cookies, saved state, permissions (Engine/BrowserContextImpl.State.cs)
  - Cookies: Chromium Storage.getCookies / setCookies / clearCookies per
    browser context; BiDi storage.getCookies / setCookie / deleteCookies
    with the user context's storage-key partition. The URL filter, the
    write rules and the clear filter are Engine/CookieRules.cs (written from
    the upstream rules; THIRD-PARTY-NOTICES entry 2). A filtered clear
    writes the matching cookies again, expired (the familiar way). Firefox
    reports "none" for a cookie set without SameSite and refuses to SET
    SameSite=None on a cookie that is not secure: such a cookie is written
    without the attribute.
  - Saved state (Engine/StorageState.cs): {"cookies": [name, value, domain,
    path, expires, httpOnly, secure, sameSite], "origins": [{origin,
    localStorage: [{name, value}]}]} - the familiar format's names, so either
    library loads the other's file; unknown parts (indexedDB) are ignored.
    The origins are those the context's pages committed documents of. An
    origin a page shows is read from that page; any other through a
    STORAGE PAGE: a tab of the context that is never one of its Pages, whose
    every request PlayTest answers through the protocol with "<html></html>"
    (Chromium Fetch.enable + fulfillRequest; BiDi network.addIntercept +
    provideResponse), so none of the site's code runs. localStorage:
    Chromium DOMStorage (Storage.getStorageKeyForFrame; clear, then set);
    Firefox readLocalStorage / writeLocalStorage. Restoring into a NEW
    context (StorageState / StorageStatePath) writes the cookies, then each
    origin's items through one storage page, before the first page opens;
    SetStorageStateAsync clears the cookies and REPLACES the localStorage of
    every origin the context knows.
  - Permissions: Chromium Browser.grantPermissions (names mapped as the
    reference maps them; origin optional) / resetPermissions. BiDi
    permissions.setPermission needs an origin: a grant for every origin is
    applied to the origin of every open page now and to the origin of every
    later navigation before it starts (PrepareNavigationAsync before
    GotoAsync, navigationStarted for the page's own navigations); Clear sets
    "prompt" for every origin granted. clipboard-read / clipboard-write are
    no Firefox permission names and are skipped (Firefox needs none).
  - Locale and time zone are EmulationSettings members (one object per
    context): Chromium Emulation.setLocaleOverride + setUserAgentOverride
    {acceptLanguage} (navigator.language and Accept-Language) and
    setTimezoneOverride per page at set-up ("already in effect" refusals of a
    page sharing a renderer are ignored); BiDi emulation.setLocaleOverride /
    setTimezoneOverride per user context. An unknown time zone is refused at
    NewContextAsync on every browser (TimeZoneInfo), "Invalid timezone ID:
    <id>". Unknown permission names fail with "Unknown permission: <name>".


THE PAGE'S NETWORK
==================
Requests, responses, WebSockets, console messages and uncaught page errors are
reported by the back ends to the same sink as the page's surroundings:
IBackendEventSink inherits IBackendNetworkSink (Protocols/BackendNetwork.cs:
OnRequest, OnRequestHeaders, OnResponseHeaders, OnResponse,
OnRequestFinished, OnRequestFailed, OnWebSocketCreated/Frame/Error/Closed,
OnConsoleMessage, OnPageError). BrowserImpl hands each call to the PageImpl of
the back-end page; a page that is no page of the engine (PlayTest's storage
pages) is dropped, so a storage page's traffic never reaches a test's events
(a paused request of an unknown page is continued at once).

The model (Network/, namespace CodeBrix.WebPlatform.PlayTest.Network)
  - RequestImpl: made at OnRequest; its response, its final headers (Chromium's
    extra-information events, which can come before or after the request:
    kept per request id until it arrives) and its end or failure are set as
    they come. A redirect is a NEW request with the SAME id
    (BackendRequest.IsRedirect): the page links RedirectedFrom/To; a 3xx
    request stays known until its follower arrives. Url, Method, Headers and
    the body show the changes a route passed on (ContinueAsync/FallbackAsync),
    as in the familiar API. AllHeadersAsync waits for the final headers (at
    once for a paused request and on Firefox, where the reported headers are
    final).
  - ResponseImpl: status, text, headers; AllHeadersAsync the headers as they
    arrived (Chromium extra information); BodyAsync waits until the request
    finished, then reads the body from the browser (Chromium
    Network.getResponseBody; Firefox network.getData from the data collector
    every user context gets at creation, network.addDataCollector request and
    response, 50 MB per item); the body a route answered with is kept and
    returned directly. A redirect's body: "Response body is unavailable for
    redirect responses". GotoAsync and the history moves return the SAME
    ResponseImpl the Response event reported (the page maps navigation ids to
    requests); only when the network events did not reach the page is one made
    from the page lifecycle's recorded response.
  - Events: requests and responses raise the context's event first, then the
    page's; console messages the page's first, then the context's (the order
    the familiar client raises them). Waiters are served before the public
    events (EventWaiters, as for popups). The page keeps the last 100 requests
    (RequestsAsync) and the last 200 console messages and page errors, of
    which ConsoleMessagesAsync / PageErrorsAsync return those since the main
    frame's last new document (the familiar default "since-navigation").
  - WebSocketImpl: Chrome and Edge report frames (text and binary; control
    frames are not), errors and closing (also at page close); Firefox only
    the handshake request, which BiDiBackend reports as the WebSocket (never as
    a request; Chromium does not report WebSocket handshakes as requests
    either). On Firefox adding a frame handler fails with WebSocketFrames,
    adding Close/SocketError or reading IsClosed with WebSocketClose.

The interception pipeline
  - Routes: RouteList per page and per context (newest first) of RouteEntry
    (UrlMatcher: glob with the context's BaseURL, Regex, or predicate; the
    handler, Action<IRoute> or Func<IRoute, Task>; Times; the calls in
    progress). While the page or its context has a route, the page's requests
    are PAUSED (IBrowserBackend.SetRequestInterceptionAsync), every one of
    them, and matched in C# (as the familiar client matches them): Chromium
    Fetch.enable {urlPattern "*", Request stage} + Network.setCacheDisabled on
    the page session; Firefox network.addIntercept {beforeRequestSent,
    contexts: [the page]} + network.setCacheBehavior bypass. Updates of the
    pausing run one after another per page (each from the routes as they are
    then); pausing is switched OFF only when no request of the page is still
    in a handler (otherwise the handler's answer would find no pause - seen
    with Times = 1); the last handler to finish switches it off.
  - A paused request (BackendRequest.Interception) goes through
    PageImpl.RouteRequestAsync on a task of its own: the page's routes, then
    the context's; a route whose URL matches runs its handler, which must
    fulfil, abort or continue (RouteImpl releases the request exactly once,
    "Route is already handled!" for a second answer) or fall back (the next
    route; its changes are passed on); when no route releases it, it goes to
    the network with the changes. A handler may await before answering
    (delays work). The request is ALWAYS released: a handler that throws is
    recorded in the event stream ("route handler failed") and the request is
    continued (a blocked Firefox request would otherwise hang). A closed page
    lets its waiting handlers go.
  - Fulfil (RouteImpl.Normalize): Json, or one of Body / BodyBytes / Path;
    content type from ContentType, else application/json for Json, else from
    the Path's extension; content-length added; header names lower case;
    status 200 by default. Chromium Fetch.fulfillRequest (set-cookie split into
    one header per cookie); Firefox network.provideResponse (content-encoding
    dropped). Abort: the familiar codes (RequestAbortErrorCode; another code
    fails "Unknown error code: <code>"): Chromium Fetch.failRequest with the
    matching Network.ErrorReason; Firefox network.failRequest (no reason).
    Continue: Chromium Fetch.continueRequest (never the cookie header);
    Firefox network.continueRequest (content-length corrected for a new
    body). Redirect hops are never routed (continued at once), CORS preflights
    while requests are paused are answered 204 at once (the familiar rule).
  - Chromium pairing: Network.requestWillBeSent and Fetch.requestPaused (by
    networkId) can come in either order; a request seen while the page pauses
    is reported only with its pause (or when it fails or answers first); a
    pause for a request already reported without one is continued. The
    general handler acts only on pages the engine ever paused, so a storage
    page's own Fetch.enable + fulfillRequest are never disturbed.
  - Firefox: a blocked request is ours when its page is one PlayTest pauses (or
    one of PlayTest's intercept ids is in its "intercepts" list); a storage
    page's own intercept is never ours. A request with a body is reported
    after its body was read (network.getData request: IRequest.PostData is a
    property); the later events of that request wait for it (InOrder), so
    each request's events stay in order.
  - Popups: pages the browser opens in a context with routes are paused from
    their start: Chromium in the paused set-up (before
    Runtime.runIfWaitingForDebugger); Firefox at contextCreated, sent before
    any later command, but a popup's very first request can race that
    command (no BiDi intercept scope follows new tabs: addIntercept takes
    browsing contexts only).

Extra headers, offline, Referer
  - Context (option ExtraHTTPHeaders, SetExtraHTTPHeadersAsync) and page
    (SetExtraHTTPHeadersAsync): names in lower case, a later one of the same
    name wins, a page header wins over the context's. Chromium: the merged
    list per page session (Network.setExtraHTTPHeaders), also in the paused
    set-up of every new page. Firefox: network.setExtraHeaders per user
    context and per page (Firefox merges them, the page's winning - proved).
  - Offline (option Offline, SetOfflineAsync): Chromium
    Network.emulateNetworkConditions {offline, latency 0, throughput -1} on
    every page and in the set-up; Firefox emulation.setNetworkConditions
    {type offline} per user context. The options are applied after a saved
    state's storage pages, which must reach their origins.
  - GotoAsync Referer: Chromium Page.navigate {referrer, referrerPolicy
    unsafeUrl}; Firefox's navigate takes none, so the page's extra headers
    carry it until the navigation's request was sent (then the page's own
    headers are put back). A different Referer among the extra headers fails
    with the familiar "\"referer\" is already specified as extra HTTP header".

Console and errors
  - Chromium: Runtime.enable in every page's set-up; Runtime.consoleAPICalled
    (context 0 skipped: DevTools' kept messages of removed contexts); the text
    is the arguments' previews joined with spaces (the familiar
    renderPreview: "{a: 1}", "[1, 2]", descriptions otherwise; no %s
    formatting); argument objects are released at once; Runtime.exceptionThrown:
    an Error's description (its stack), else "Error: <value>".
  - Firefox: log.entryAdded (subscribed for the session): "console" entries
    with the same preview rules computed from the serialised arguments
    (Firefox's own text where an argument has no such preview: an error, a
    function, a node), method "warn" reported as "warning"; "javascript"
    errors as the text plus "    at fn (url:line:column)" lines counted from
    1. Location is "url:line:column" from the top stack frame, counted from 0.

Tests: tests/.../Network/ (RequestImplTests, ResponseImplTests,
RouteImplTests, ConsoleMessageImplTests, WebSocketImplTests - including the
two-context SignalR test: alice and bob signed in in two contexts, a chat
message from one arrives at the other, and on Chrome and Edge alice's sent
and bob's received hub frames carry it) and
Engine/BrowserContextImplTests.Network.cs, Engine/PageImplTests.Network.cs
(extra headers, offline, Referer, waits). The fixture's
/api/test/request-headers shows what the server received;
/api/test/redirect makes redirect chains.


EVIDENCE AND ADD-ONS
====================
Screenshots (Engine/PageImpl.Screenshots.cs, Engine/LocatorImpl.Screenshots.cs,
the shared rules in Evidence/Screenshots.cs, the back ends'
CaptureScreenshotAsync in Protocols/*/...Evidence.cs)
  - Options checked as the reference checks them (written from its
    screenshot rules): Type wins, else the Path's extension (.png, .jpg,
    .jpeg; another extension fails "path: unsupported mime type ..."), a
    Quality with png fails, Quality 0..100 (jpeg 80 and webp 100 by default),
    a clip without an area fails, a viewport clip is trimmed to the viewport
    ("Clipped area is either empty or outside the resulting image"). Scale:
    css and device are the same at the fixed scale 1. Path: the file is
    written (folders made) and the bytes returned.
  - Page: Chromium Page.captureScreenshot with a clip in DOCUMENT
    coordinates (Page.getLayoutMetrics cssVisualViewport pageX/pageY added);
    FullPage = cssContentSize with captureBeyondViewport when it does not fit.
    Firefox browsingContext.captureScreenshot origin viewport or document,
    box clip. Element: waits until visible (as an action does), scrolls into
    view, captures the box; Chromium the enclosing whole pixels of the box
    plus the scroll (the reference's rule: a box at x 930.92 of width 320 is
    321 pixels wide), Firefox an element clip (origin document).
  - Caret (default Hide): Chromium sets the rule "caret-color: transparent
    !important" for everything in an INSPECTOR stylesheet (CSS.createStyleSheet
    without force returns the same sheet of the document each time;
    CSS.setStyleSheetText, emptied after the capture). It is not in
    document.styleSheets nor in the DOM and the page's Content-Security-Policy
    does not apply (proved: no style element appears). Firefox's captures never
    draw the caret (proved), so Hide needs nothing and Initial cannot show one.
  - OmitBackground (not for jpeg): Chromium
    Emulation.setDefaultBackgroundColorOverride transparent, reset after;
    Firefox fails with ScreenshotWithoutBackground (the reference's BiDi
    Firefox throws "Not implemented" too).
  - Animations = Disabled: Chromium Animation.enable (it reports the running
    animations), the document timeline frozen (Animation.setPlaybackRate 0),
    Animation.seekAnimations: finite ones to their end (delay + duration x
    iterations + endDelay), infinite ones (no iterations) to 0, a 60 ms wait
    so the frozen times are in the rendered frame, the capture, then the
    rate put back and Animation.disable. Pausing single animations
    (Animation.setPaused) was tried first and did NOT hold: the infinite one
    kept being drawn where the compositor had it. With the frozen timeline
    (and captures on a new surface, see NEW SURFACE: before that feature the
    fixture's spinner was drawn about 10 degrees in) the picture shows the
    infinite animation at its start, the same on every capture. Finite
    animations stay at their end afterwards, infinite ones run on (the
    reference: finish() and cancel()/play()). Firefox fails with
    ScreenshotAnimationsStopped (no BiDi animation module; a script would be
    needed).
  - Stable (the library's addition, as on the desktop): capture, then again
    every 100 ms (plus the capture time) until two consecutive captures are
    byte-identical (the browsers' encoders give identical bytes for identical
    pixels - proved by a run); a Timeout fails with "Timeout <n>ms
    exceeded. Waiting for two consecutive identical screenshots." An element
    capture reads the box again for every capture.
  - NEW SURFACE (Chromium): the browser is launched with the feature
    CDPScreenshotNewSurface (Browsers/ChromiumArguments.cs; the familiar
    launch switches carry it too), so a capture draws a new surface instead
    of waiting for the page's own next frame. Without it, a page that is not
    its window's front tab (an opener behind its popup) captured in seconds,
    and after a capture beyond the viewport waited for ever (Chrome and Edge
    158). Bringing the page to the front before a capture was tried
    and dropped: before EVERY capture it made captures stall as well, and it
    changes which tab is in front.
  - The frame-capture hook: Screenshots.FrameCaptured (internal
    event) gets every capture a test asked for.

Failure artifacts and screenshot recording (Evidence/EvidenceObserver.cs,
TestScope.cs, TestPaths.cs)
  - EvidenceObserver is PlayTestRunnerHooks.Observer by default. The adapter
    reports run, test, body start and body end (with the body's outcome).
  - Which pages are a test's: a TestScope lives in the test's asynchronous
    flow (PlayTestRun's AsyncLocal): made for every browser case before its
    class is constructed (SetCurrentCase), else at the start of the body
    (PlayTestRunnerHooks.TestBodyStartingAsync calls PlayTestRun.EnsureScope
    synchronously, so the value reaches the body; an AsyncLocal set inside an
    async hook would not - proved). A context made in the flow is the test's
    for certain; every public page operation (PageImpl.RunAsync) claims its
    context for the current test for certain; a context made where no scope
    exists (a fixture, the constructor or InitializeAsync of a plain test) is
    taken PROBABLY by the first test that starts its body after it was made.
    The evidence shows the certain contexts when there are any, else the
    probable ones (exact for tests that run one at a time).
  - A failed body (outcome "failed") of a test that has a context gets, in
    TestResults/PlayTest/<test folder>/ under the working directory (the
    test executable's output folder under Microsoft.Testing.Platform):
    page-<n>.png of each open page (a plain PNG of the viewport, caret
    hidden) and failure.txt (test, browser, errors, the pages with address
    and context, and the last 300 entries of each context's event stream:
    actions with their steps, lifecycle, console, network). The adapter
    writes "PlayTest failure artifacts (...): <folder>" into the test's
    output. A folder already holding files gets a -2, -3 ... sibling. Nothing
    is written for a passed test or for a test without a PlayTest context.
  - --screenshotfolder (or PlayTestOptions.ScreenshotFolder): the desktop
    package's layout and index (schemaVersion 1, screenshot-index.json
    created exclusively, then replaced atomically): per test
    screenshot-start.png (each page at the start of the body; -page-<n> for
    the second page on), screenshot-<n>.png after every OUTERMOST public page
    operation (nested ones and polls add none; an AsyncLocal depth counts
    them), screenshot-final.png (also when the body failed). Tests may run in
    parallel (the desktop package requires serial tests; this one does not).
    Recording errors (a page that went away) are noted in the index, never a
    test failure.
  - Test folders (TestPaths): <namespace below the root>/<Class>/<method>,
    then /<Browser> for a browser case, then /test-case-N for a theory row or
    /attempt-N for a repeated test; unsafe names escaped, long names and
    collisions hashed (the desktop rules).

Headed mode and SlowMo (Headless and SlowMo preferences, --headless=new /
  --headless left out, 250 ms headed by default; the argument tests are in
  Browsers/ChromiumArgumentsTests and FirefoxProfileTests). The library's
  own suite runs headless only. A maintainer may WATCH it:
  PLAYTEST_SUITE_HEADED=1 makes the shared browsers headed (SlowMo from
  CODEBRIX_PLAYTEST_SLOWMO, else 250 ms)
  and enables Engine/HeadedLaunchTests (otherwise skipped: it opens a window).

WebGPU (PlayTestOptions.WebGpu, PlayTestWebGpu, PlayTestApplication.WebGpu /
GetWebGpuAsync, PlayTestWebGpuInfo)
  - A PlayTestApplication's browsers are launched Available unless the
    option says Unavailable: Chrome and Edge --enable-features=Vulkan
    --enable-gpu, or --disable-gpu (Browsers/ChromiumArguments.cs); Firefox
    is never given WebGPU (Unavailable writes dom.webgpu.enabled false;
    Available changes nothing). The raw IBrowserType.LaunchAsync path
    requests nothing (its options have no WebGPU setting).
  - Each browser an application launches is probed once
    (IBrowserBackend.ProbeWebGpuAsync, 30 s limit): Chromium
    SystemInfo.getInfo (gpu.featureStatus.webgpu, the first GPU's vendor,
    device and driver strings) and, on every browser, the catalogue's
    webGpuInfo in a probe tab of a context of its own that shows an empty
    document of the application's origin, served by PlayTest (the storage
    page technique: no application code runs). A non-secure origin has no
    navigator.gpu (the reason says so).
  - The fixture's /canvas draws its WebGPU picture on Chrome and Edge here
    with Available (tested by colour shares) and shows its fallback with
    Unavailable and on Firefox.

Sound (PlayTestApplication.Audio, PlayTestAudio, PlayTestAudioContext)
  - Chromium: WebAudio.enable is SENT in every page's paused set-up (awaited
    after the resume, as every set-up command), contextCreated /
    contextChanged / contextWillBeDestroyed kept per page, cleared on every
    main-frame Page.frameNavigated (contextWillBeDestroyed never comes on
    navigation); WebAudio.getRealtimeData per realtime context at the read.
  - WaitForRunningAsync: a realtime context, running, whose clock moved at
    least 50 ms between two reads 100 ms apart. Never assert an exact sample
    rate (48000 with the desktop's sound server, 44100 without one).
  - Firefox: GetAudioContextsAsync fails with AudioObservation. Sound still
    starts without a gesture there (media.autoplay.default 0; the fixture's
    read-out shows "running").

THE PRERENDER CHECK
===================
Prerendering/ answers one question about a CodeBrix.WebPlatform site: did the
application attach to each prerendered page as it arrived? It is an addition
of our own (nothing in the familiar API corresponds), built from what the
library already had, with NO script: the guard test
(Internal/InjectedFunctionsTests) runs it too. The public types are in the
root namespace like every other.

  PrerenderCheck.cs         the entry points; the workers that share the list
  PrerenderedPageCheck.cs   one page in a tab of its own: open, read, watch
  AttachSignals.cs          the platform's mark and its three console texts, and
                            the reader that finds the mark in a document
  PageAddresses.cs          the address form, the address file, the sitemap
  PrerenderCheckReport.cs   passed or not, and the message

WHAT IT RELIES ON. The browser code of CodeBrix.WebPlatform leaves four
traces of an attach and no other, and AttachSignals holds them as constants.
They are that repository's words: a change there must be made here, and
nothing in either build notices when it is not.
  - the attribute data-attach on the root element, in the document from the
    build on; removed when the application is bound, on an attach AND after
    a redraw;
  - the console warning that begins AttachSignals.DrawnAfreshPrefix, written
    before the attribute goes; the rest of it is the reason;
  - the console warning that begins AttachSignals.StillWaitingPrefix, written
    once when the application still waits for an answer or a piece of its code
    after 30 s; the rest of it is the reason. It is no end: the attribute
    stays, nothing is drawn, and the attach goes on when the answer or the
    piece comes. So the check goes on watching, and uses the reason only when
    its own time limit passes (PrerenderCheckOptions.DefaultTimeout, longer
    than those 30 s for this purpose). What the browser saw - an error, a file
    that did not arrive - is added to it, because the application cannot tell
    a lost piece from a slow one;
  - the console error that begins AttachSignals.StoppedPrefix; the attribute
    then stays.

HOW ONE PAGE IS JUDGED
  1. GotoAsync to "commit"; a redirect or a status other than 200 is
     CouldNotBeOpened. (304 is accepted: in a context that has the page in
     its cache Firefox reports the revalidation's own status, Chrome and Edge
     report 200. All three give the body.)
  2. Was it prerendered? The NAVIGATION RESPONSE'S BODY says, never the DOM:
     an application can be attached before anybody could look at the page. The
     markup is scanned as a tokenizer would, because a page may well write
     about the attribute in a text, a comment or its data block.
  3. After DOMContentLoaded (before it, an element that is not parsed yet
     looks like one whose mark is gone) the DOM snapshot is read until the
     mark is gone or the time limit passes. The snapshot is asked of the back
     end directly, not through a locator: a locator waits for the first paint
     and for stylesheets, which say nothing about the attach.
  4. The mark gone and no warning: looked at a SECOND time before "attached" is
     said. The warning is written first, but console events and the answers to
     commands come through the browser on different ways; one more round trip
     lets the first catch up. Taking a page drawn afresh for an attached one
     is the one mistake this check must not make.
  Console messages are taken from the page's event as well as from
  ConsoleMessagesAsync, which keeps only the latest ones.

Whatever goes wrong with ONE page is that page's outcome (CouldNotBeOpened,
with the exception's message), whatever the exception's type: the other pages
keep theirs. A browser or context that goes away ends the check with the
exception, because that says nothing about any page; so does a cancellation.
A report with no attached page never passes, also
with AllowNotPrerendered: such a check would have shown nothing.

Tests: tests/.../Prerendering/. A page of a real prerendered application is
not among the fixtures (the fixture application does not prerender). In its
place Support/PrerenderedSite.cs serves plain documents WITHOUT script, one
per outcome, and plays the application's part - removing the mark, writing to
the console - from the test through EvaluateAsync, so the suite keeps its rule
that no page carries a script of ours.

THE INJECTED-FUNCTION CATALOGUE
===============================
Internal/InjectedFunctions.cs holds EVERY piece of script of the library's
own, as named entries (name, what it returns, which back ends send it, why
the protocol cannot answer, the code). EVERY ENTRY IS A DRAFT AWAITING THE
OWNER'S APPROVAL BY NAME; NOTHING MAY BE ADDED OR CHANGED WITHOUT IT. The
entries go to the page through ONE method per back end
(ChromiumBackend.CallCatalogueAsync: Runtime.callFunctionOn on an element
resolved in the page's isolated world "codebrix-playtest", one per
document; BiDiBackend.CallCatalogueAsync: script.callFunction in the
sandbox realm "codebrix-playtest"); nothing is ever assembled from strings.
The developer's own EvaluateAsync / EvaluateOnElementsAsync text is the
other, separate path. Internal/InjectedFunctionsTests (the guard) runs a
broad slice of the suite's operations on each browser with every protocol
message recorded and fails if any script text is sent that is neither a
catalogue entry nor the test author's own text.
Entries as built: elementBox, computedStyle, hitTest, elementText,
elementState, scrollIntoView, focusElement (Firefox); selectOptions,
setInputValue (both; on Chromium it also clears a file input, because
DOM.setFileInputFiles with no files leaves the input unchanged); insertText
(Firefox); elementArray (Chromium, main world: the one array of elements
EvaluateAllAsync hands the developer's function); readLocalStorage and
writeLocalStorage (Firefox: BiDi's storage module has no
localStorage; writeLocalStorage REPLACES the origin's items, clearing it
first, so SetStorageStateAsync can empty an origin); webGpuInfo (both:
whether a page is given a WebGPU adapter; sent only in PlayTest's
own probe tab, once per browser a PlayTestApplication launches). The
screenshot options send NO script: the caret is hidden by a protocol-made
inspector stylesheet (CSS, Chromium only) and animations are stopped
through the Animation domain. No
clipboard function: the familiar API has no clipboard member, and tests read
the clipboard with their own EvaluateAsync. The review sheet for the owner:
~/ClaudeHome/webplatform-playtest-2026-11-29/CATALOGUE_for_Jeremy.md.

NO UNBUILT MEMBERS
==================
An unbuilt member is ABSENT, never a stub (no <Class>.Pending.cs file, no
member that throws until it is built, no marker type): a member that is not
built goes out of the contracts (through the adapter tool) and into the
parity record as future. Contracts/ContractImplementationTests guards it:
every public interface has an implementation, no *.Pending.cs file exists
under src/, and no PendingPhase type is in the assembly.

BROWSER DIFFERENCES MET (and the decision taken)
================================================
  - Back-forward cache: switched off in both (Chrome/Edge feature
    BackForwardCache, Firefox browser.sessionhistory.max_total_viewers=0),
    so a back or forward move always loads the document and can be waited
    for the same way.
  - Firefox's JSON viewer is switched off (devtools.jsonview.enabled=false):
    a JSON response is shown as text, as in Chrome and Edge.
  - An error status with an empty body: Chrome and Edge show their own error
    page (net::ERR_HTTP_RESPONSE_CODE_FAILURE). Firefox refuses the navigate
    command with NS_ERROR_NET_ERROR_RESPONSE for an error status whose body
    it will not display (a 404 with a JSON body), after the response
    arrived. Both are completed navigations: GotoAsync returns the response.
  - Reload: Firefox revalidates the cached document and its protocol reports
    the server's 304; Chrome and Edge report 200. As the ControlGallery
    comparison asserts 200, a navigation's 304 is reported as the STORED
    response it stands for (the Fetch standard's response, which is what
    Chrome reports): the status and status text of this page's latest 2xx
    response of that address, its headers updated by the 304's
    (BiDiBackend.DocumentResponse, for the navigation's IResponse and the
    lifecycle record). Without such a stored response the 304 is reported.
    Subresource responses are reported as the browser reported them.
  - Chrome and Edge commit a document on Page.frameNavigated (it carries the
    address); the "init" lifecycle event can arrive before it.
  - EvaluateAsync of a function on Chrome and Edge: the function is called
    with the evaluated function object as `this` (the protocol needs an
    object to call on, and no script of the library's own is sent); on
    Firefox `this` is undefined. Arrow functions, the normal case, see no
    difference.
  - Firefox's networkidle is computed from the network events (500 ms with
    no request after the load event); Chrome and Edge report their own.
  - Firefox's browsingContext.create of a tab without a reference tab can
    fail with DiscardedBrowsingContextError while another context's tabs are
    being closed (seen with parallel tests); that one error is retried.
    Every Firefox page is a WINDOW of its own (browsingContext.create type
    window), not a tab beside Firefox's first tab: the tabs of one window
    hide each other, so with tests in parallel another test's new tab or
    BringToFrontAsync would make a page "hidden" (document.visibilityState).
    A window's tabs are its page and that page's own popups.
  - History moves and reloads do not say which document they start (both
    protocols, except a BiDi reload): the engine waits for the next document,
    or for a same-document change that really changes the address (and, on
    Chrome and Edge, reaches the history entry's address). A page's own
    history update while the move runs (a router replacing its address as
    it starts) does not end the wait.

  - Firefox's accessibility locator matches exact names only and
    reports no names, roles or descriptions: the two-step name match
    ("LOCATORS"); IncludeHidden, Description, ToHaveAccessibleDescription and
    non-exact ToHaveAccessibleName fail with the capability message.
  - With Shift held, a key named by its VALUE ("d") is reported as
    "D" by Firefox (WebDriver applies the shift) but as "d" by Chrome and Edge
    (the familiar layout rule: a key named by its value has no shifted form).
    Name the code ("KeyD") for the same result everywhere.
  - Firefox counts quick clicks (detail 2, dblclick) only within one
    action sequence: clicks without a Delay are sent as one sequence on both
    back ends; with a Delay they are separate calls.
  - Firefox's touch events stay off on a desktop and BiDi has no
    touch-screen emulation: HasTouch = true fails at NewContextAsync
    (TouchScreenEmulation). Chrome and Edge emulate one touch point.
  - A synthesized HTML5 drag never drops in Firefox: DragTo /
    DragAndDrop with a draggable source fail at once (Html5DragAndDrop);
    pointer-event drags work everywhere.
  - Chromium's DOM.getNodeForLocation takes document coordinates, not
    viewport ones: the hit test adds the scroll offset (Page.getLayoutMetrics).
  - Chromium pages run with Emulation.setFocusEmulationEnabled, so
    focus and blur work in every tab at once (parallel tests).
  - A Chromium popup without an opener (target=_blank) answers its
    set-up commands only after it is resumed: set-up commands are sent
    before the resume and awaited after it ("THE PAGE'S SURROUNDINGS").
  - Chromium refuses a second locale override in a renderer that
    already has one (a popup with an opener shares its opener's): ignored.
  - Chromium's DOM.setFileInputFiles with no files does nothing;
    clearing goes through setInputValue. Firefox's input.setFiles [] clears.
  - Firefox cannot cancel a download (CancelDownload); BiDi grants
    permissions per origin only (applied per origin as pages navigate);
    clipboard needs no permission in Firefox; localStorage needs the
    catalogue; a cookie without SameSite reads back "None" and is written
    back without the attribute.
  - Chromium answers DOM.getContentQuads of a node the page has
    REMOVED since the snapshot with the same "Could not compute content
    quads" as for a node that is not rendered: the box read then checks the
    node's isConnected (Runtime.getProperties) and reports a stale element,
    so the locator resolves again (seen once per full run under load, as a
    null BoundingBoxAsync right after a page appeared). The fixture's
    stylesheet is added by the WebAssembly while it renders, so the suite's
    BrowserTest.OpenAsync also waits for it to load.
  - Firefox rejects an invalid time zone when the context is made,
    Chromium only when a page is set up: PlayTest refuses it at
    NewContextAsync on both.
  - Firefox reports a WebSocket only as its handshake request (an
    http: URL, headers Sec-WebSocket-*): reported as the WebSocket (ws:), never
    as a request; no frames, errors or closing (WebSocketFrames,
    WebSocketClose).
  - Firefox ends a navigation to an error response it does not
    display (a 404 with JSON) with fetchError NS_ERROR_NET_ERROR_RESPONSE after
    the whole response: reported as FINISHED (as the navigation is, above);
    its body is not kept by the data collector ("aborted"), so BodyAsync fails
    with UndisplayedErrorBody. Chrome and Edge keep it.
  - Chromium aborts a 204 subresource response (loadingFailed); it is
    reported as finished, as other browsers do.
  - Firefox's network.addIntercept is scoped by browsing contexts
    only: a popup of a context with routes is intercepted at contextCreated,
    and its first request can race that.
  - Firefox's network.getData gives a request body only through a
    data collector: every user context gets one at creation (request and
    response bodies).
  - Chrome's Page.navigate trims a referrer to its origin under the
    default policy: PlayTest sends referrerPolicy unsafeUrl (the familiar
    choice), so the Referer is sent as given.
  - Chromium captures of a page behind another tab of its window
    stalled until the browser was launched with CDPScreenshotNewSurface (see
    "EVIDENCE AND ADD-ONS", NEW SURFACE). Firefox pages are windows of their
    own.
  - Chromium dropped a raw mouse move sent right after a page
    appeared (no "mousemove" reached the page; the flake "Last move: none",
    see FLAKES SEEN AND THEIR STATUS): the browser is launched
    with --allow-pre-commit-input (the familiar switch too), so input is not
    dropped while the new document has not painted yet.
  - Firefox's captures never show the text caret; Chromium's do
    (blinking): hidden by default through an inspector stylesheet.
  - Firefox cannot omit the default background or stop animations
    for a capture (ScreenshotWithoutBackground, ScreenshotAnimationsStopped);
    it has no WebGPU here and no audio observation.
  - Chromium element captures enclose the box in whole pixels (one
    pixel wider for a fractional position); Firefox's element clip takes the
    element's own box.
  - Window focus: Chrome and Edge emulate focus for every page;
    Firefox pages are windows of their own and only one has the window
    focus, so a parallel test's new window can take it. The focused element
    stays document.activeElement (focus reads and ToBeFocusedAsync hold), but
    the focus ring and focus-dependent styles can leave the picture.

DIFFERENCES FROM THE REFERENCE BEHAVIOUR (locators, actions and assertions,
and the decision taken)
==========================================================================
The reference is the familiar library at the pinned tag, as observed through
the ControlGallery sample on Chrome (scratch
NOTES_reference_behaviour_from_ControlGallery.md); every behaviour listed
there is matched. Where ours differs:
  - FillAsync selects the field's text with the platform's select-all chord
    (real ControlOrMeta+A key events) before inserting; the reference selects
    by script. A page that logs key events sees those keys. DECISION: kept
    (real input before script, the catalogue stays small).
  - Selector strings are CSS only, run by the browser's own engine: no
    "text=", "xpath=", ">>" or the familiar CSS extensions (":has-text",
    ":visible"), and a selector's parts do not cross a shadow-root boundary
    (a chain does). DECISION: by the plan; the GetBy... locators cover the rest.
  - Regular expressions are .NET's, run in C# (the reference converts them
    to JavaScript ones). DECISION: kept.
  - Accessible names, descriptions and roles are the BROWSER's (Chromium's
    tree), not computed by the library; on Firefox see the two-step match.
    DECISION: Option A, as approved.
  - Matches inside shadow roots come in tree order with the shadow tree right
    after its host; the reference's role query lists light-tree matches first.
    DECISION: kept (it only changes First/Nth across a host).
  - "Stable" is the same box in two reads 16 ms apart (the reference: two
    animation frames; there is no script-free frame clock). DECISION: kept.
  - Chromium's innerText is assembled from the layout tree in C#; generated
    content and unusual white-space settings may differ from the browser's own
    innerText. DECISION: kept (protocol only); Firefox uses the browser's.
  - Strict-mode, timeout and assertion messages are worded by this library
    (each strict message contains "strict mode violation" and lists the
    matches). DECISION: kept.
  - ToHaveCSSAsync with Pseudo is built (Chromium's pseudo-element nodes,
    Firefox computedStyle with the pseudo-element) but the fixture has no
    element with a ::before or ::after rule, so it is not covered by a test.

DIFFERENCES FROM THE REFERENCE BEHAVIOUR (the page's surroundings, and the
decision taken)
==========================================================================
  - In-memory file payloads are written to the context's temporary folder
    and set from disk; the reference builds File objects by script. So the
    page's File.type comes from the file name's extension (the payload's
    MimeType is not used) and lastModified is the time the file was written.
    DECISION: kept (protocol only, no script).
  - Saved state covers cookies and localStorage; the reference's indexedDB
    option is not in the contract (future). DECISION: by the plan.
  - An unknown time zone fails at NewContextAsync on every browser (checked
    with the system's time-zone database). DECISION: kept.
  - Firefox: CancelAsync of a download in progress fails with the capability
    message; the reference does nothing there. DECISION: a declared gap, not
    a silent no-op.
  - Messages for dialogs answered twice, file inputs and refused downloads
    are the reference's texts; timeouts of event waits use this library's
    timeout wording ("Timeout <n>ms exceeded. Waiting for event "popup".").

DIFFERENCES FROM THE REFERENCE BEHAVIOUR (the page's network, and the
decision taken)
==========================================================================
  - A route handler that throws: the request is continued and the failure is
    recorded in the event stream; the reference leaves the request paused
    (the page hangs until the time limit). DECISION: kept (the plan: the
    pipeline always releases a paused request).
  - Firefox: WebSocket frames, errors and closing fail with the capability
    messages (the installed Firefox's protocol has no such events).
    DECISION: declared gaps.
  - Firefox: the Referer of GotoAsync travels as an extra header of the page
    until the navigation request is sent; the reference ignores the option on
    its BiDi Firefox. DECISION: kept (the header reaches the server - tested).
  - Firefox: IRequest.PostData comes from the data collector, read before the
    request is reported; the reference's BiDi Firefox reports no request body.
    DECISION: kept.
  - Chromium: a request body the browser does not include in its events (a
    large upload) is not fetched separately: PostData is null then. DECISION:
    kept for version 1 (the reference asks the protocol for it).
  - Redirect hops are continued unchanged; the reference re-applies the header
    changes a route made to the first request to every hop. DECISION: kept
    for version 1 (noted for a later version).
  - Set-Cookie headers of a fulfilled response on Firefox go as ordinary
    headers (the reference parses them into BiDi cookie objects). DECISION:
    kept; not covered by a test.
  - Console text on Firefox where an argument has no simple preview (an
    Error, a function, a node): Firefox's own text ("Error: boom") instead of
    Chromium's description ("Error: boom" plus the stack). DECISION: kept.
  - Error messages of waits keep this library's wording ("Timeout <n>ms
    exceeded. Waiting for event "response"."); route errors are the
    reference's ("Route is already handled!", "Unknown error code: <code>",
    "Response body is unavailable for redirect responses", "\"referer\" is
    already specified as extra HTTP header"). DECISION: kept.

DIFFERENCES FROM THE REFERENCE BEHAVIOUR (screenshots, and the decision
taken)
==========================================================================
  - Caret hiding and stopping animations are done by protocol (an inspector
    stylesheet; the Animation domain with a frozen timeline), the reference by
    a page script. The pictures are the same (finite animations at their end,
    infinite ones at their start). DECISION: kept (no script).
  - Firefox: Caret = Initial cannot show the caret (the browser never draws
    it in captures); OmitBackground and Animations = Disabled fail with the
    capability messages (the reference's BiDi Firefox fails "Not
    implemented" for OmitBackground). DECISION: declared gaps.
  - Captures do not wait for document.fonts.ready (the reference does, by
    script); the library's Stable option waits for a settled picture
    instead. DECISION: kept.
  - Stable is the library's own addition (an option property added to the
    two screenshot options classes through the adapter tool).

DIFFERENCES FROM THE REFERENCE BEHAVIOUR (the ControlGallery comparison,
and the decision taken)
==========================================================================
The shared suite of samples/ControlGallery (the tests in tests/Shared, the
reference passing all of them on Chrome) passes UNCHANGED under this library
on Chrome and Edge; on Firefox every failure is a declared capability gap with
its "cannot pass on Firefox" message (the sample's MAINTAINER-README lists
them). What the comparison found, all FIXED in the library (each with a
regression test against the fixture application):
  - Locators read the page before Chromium had laid it out (a null
    BoundingBoxAsync, a raw click that never arrived) or, on Firefox, before
    the frontend's stylesheet had moved the elements (a click where a button
    had been): the first-paint and stylesheet waits ("BEFORE ANY LOCATOR LOOKS
    AT THE PAGE"). Tests: LocatorImplTests.BoundingBoxAsync_right_after_
    GotoAsync_is_the_laid_out_box_so_a_raw_click_there_lands,
    LocatorImplTests.BoundingBoxAsync_waits_for_a_stylesheet_the_page_is_
    still_loading, PageLifecycleTests (first paint). The earlier Chrome/Edge
    one-off "empty box" of MouseImplTests.Mouse_ClickAsync_DblClickAsync... is
    most likely this cause (the suite's OpenAsync waits for the stylesheet, not
    for the paint).
  - Firefox: DragTo / DragAndDrop called before the draggable source existed
    skipped the Html5DragAndDrop check (see "ACTIONS AND AUTO-WAITING"). Test:
    MouseImplTests.DragToAsync_called_before_the_draggable_item_is_rendered_
    still_checks_for_HTML5_drag_and_drop.
  - Firefox: ReloadAsync answered 304 (see "BROWSER DIFFERENCES MET",
    Reload). Tests: PageImplTests.ReloadAsync_loads_the_document_again (now
    200 everywhere), PageLifecycleTests.StoredResponseFor_...
  - Edge 158 on Linux CRASHED (the browser process, exit code 139, seen at
    the next Target.createBrowserContext) when a context was closed while a
    download was still being written. BrowserContextImpl.CloseAsync now
    cancels running downloads first where the browser can
    (Browser.cancelDownload; not on Firefox, which cannot cancel and does not
    crash); such a download ends as abandoned with the closed-context failure,
    as before. Test: DownloadImplTests.CloseAsync_right_after_a_download_
    began_leaves_the_browser_working (failed on Edge every time without the
    fix). DECISION: kept; it is also tidier for every browser.
  - Edge RELAUNCHES ITSELF on Windows (its compat layer; seen on the
    installed Edge 158, and not on Chrome 158. Which earlier Edge first does
    it was not established - only one Edge was on the machine): msedge.exe
    starts, spawns a second msedge.exe
    with the same command line plus --edge-skip-compat-layer-relaunch, and
    the process PlayTest started exits with code 0 at once. The second
    process is the real browser - it owns the profile and writes
    DevToolsActivePort - so the launch layer, which watches the process it
    started, saw it exit before any endpoint appeared and failed every Edge
    launch ("exited with code 0 before it opened its automation endpoint";
    275 of the suite's tests at once). FIXED: the flag is passed at launch,
    so Edge does not relaunch and the process we started IS the browser.
    Passed to Edge on every system (it is inert where there is no relaunch);
    never to Chrome. Test: ChromiumArgumentsTests.Build_keeps_edge_from_
    relaunching_itself.
  - The SIMULATED OS THEME was not fixed for Chrome and Edge, only for
    Firefox: a Chromium followed the HOST's theme, so prefers-color-scheme -
    and with it ColorScheme.NoPreference, which resolves to light - answered
    dark on a dark-themed desktop (PageImplTests.Context_colour_scheme_no_
    preference_matches_light_on_chromium failed on Windows 11 in the dark
    theme, and would fail the same way on a dark-themed Linux or Mac).
    FIXED: --blink-settings=preferredColorScheme=1, or 0 when
    DarkColorScheme is set, which is the same numbering Firefox's
    layout.css.prefers-color-scheme.content-override uses. NOTE
    --force-light-mode and --force-dark-mode do NOT do this: they colour the
    browser's own UI and leave the media query on the host's theme (proved on
    Chrome and Edge 158). A per-context ColorScheme still overrides it
    through the protocol.
Differences that stay (not fixed, by decision):
  - The waits above are this library's own; a test never needs to know them.
  - The reference was observed on Chrome WITHOUT a WebGPU adapter (its launch
    has no GPU switches), so the WebGPU branch of the shared MediaTests test
    ran only under this library (WebGpu Available by default). That branch
    looked the canvas up by role img, which the canvas did not have in either
    library (the WebGpu package's decorative canvas carries an aria-label and
    no role): the SAMPLE was fixed (its canvas page sets role="img" on the
    canvas with its first frame); the shared test is unchanged.

FIREFOX GAPS
============
Every "unsupported" cell of Protocols/CapabilityTable.cs is on the Firefox
side (Chrome and Edge share one column and support everything). Each was
PROVED unsupported on the installed Firefox (nothing declared from memory);
the reason text is in the table. A call that needs one throws
PlayTestNotSupportedException with "<phrase> is not supported on Firefox;
this test cannot pass on Firefox." The consumer guide (AGENT-README.txt,
WHAT FIREFOX CANNOT DO) lists the ones a public call can meet:

  Capability                     where it is required
  LocateByRoleIncludingHidden    QueryEvaluator (IncludeHidden)
  AccessibleNameAndRole          QueryEvaluator (Description, non-exact
                                 names where the browser reports none),
                                 LocatorAssertionsImpl (accessible
                                 description; name with regex/IgnoreCase),
                                 BiDiBackend.Elements
  ElementProperties              BiDiBackend.Elements (ToHaveJSProperty
                                 beyond value/checked/indeterminate)
  TouchInput                     TouchscreenImpl, LocatorImpl.TapAsync
  TouchScreenEmulation           BrowserImpl (HasTouch at NewContextAsync)
  Html5DragAndDrop               LocatorImpl.Actions (draggable source,
                                 checked on the RESOLVED source)
  CancelDownload                 BiDiBackend.Surroundings (running download;
                                 BrowserContextImpl skips it at close)
  ColorSchemeNoPreference        BrowserImpl, BiDiBackend (EmulateMedia)
  WebSocketFrames, WebSocketClose
                                 Network/WebSocketImpl
  UndisplayedErrorBody           BiDiBackend.Network (body of an error
                                 navigation Firefox does not display)
  ScreenshotWithoutBackground, ScreenshotAnimationsStopped
                                 Evidence/Screenshots, BiDiBackend.Evidence
  WebGpu                         Evidence/PlayTestWebGpu (RequireAdapter)
  AudioObservation               BiDiBackend.Evidence (app.Audio)
Declared but not reachable from the version 1 API (no public member needs
them yet): FullAccessibilityTree, PenInput, OtherMediaFeatures (the
contracts' EmulateMediaAsync has ColorScheme only), ReplaceStartedResponse,
ChangeResponseContentType (routes act at the request stage only). They wait
for the future members that would need them.
Known Firefox limitation that is NOT a capability: a popup's very first
request can race the intercept PlayTest adds at contextCreated (BiDi cannot
scope an intercept to tabs that do not exist yet), so it can slip past a
CONTEXT route. Documented for consumers; no fix without a protocol change.


FLAKES SEEN AND THEIR STATUS
============================
Every intermittent failure met while Version 1 was built, and what became of
it. A new one goes here with its message (capture it: the failure artifacts
and the test output hold it).
  - Edge: a history move raced the application's router (the router replaced
    the address as the move started). FIXED: a page's own history
    update during a move does not end the wait.
  - Firefox: creating a tab raced another context's tab closes
    (DiscardedBrowsingContextError). FIXED: retried; also, every Firefox
    page is a window of its own.
  - The fixture's stylesheet applied after the title; Chromium "no box" for
    a node removed since the snapshot; Firefox BringToFront hiding another
    test's page. FIXED: see BROWSER DIFFERENCES MET.
  - Firefox LocatorImplTests.HoverAsync_shows_the_tooltip_and_moving_away_
    hides_it failed ONCE (message not captured). UNEXPLAINED; not seen
    again in later full passes. Most likely the same cause as
    BoundingBoxAsync_waits_for_a_stylesheet_... below (the tooltip test
    hovers right after a navigation), but that is not proved.
  - Edge and Chrome MouseImplTests.Mouse_MoveAsync_with_
    steps_moves_continuously: "Last move: none". FIXED: the cause
    was input dropped before the new document's first paint; Chrome and
    Edge are launched with --allow-pre-commit-input.
  - Chrome + Edge MouseImplTests.Mouse_ClickAsync_DblClickAsync... (an empty
    box), once. Most likely FIXED by the first-paint wait
    (BEFORE ANY LOCATOR LOOKS AT THE PAGE); not seen since.
  - A test with a 400 ms default assertion time limit disturbed a parallel
    test (the default is process-wide). FIXED: moved to its own
    class, AssertionsTests, which runs alone.
  - A separate-program hosting test failed once before the shutdown change;
    the zombie-thread cause was confirmed and FIXED (LinuxProcessTable); the
    hosting tests then passed three runs in a row.
  - Firefox PageImplTests.ScreenshotAsync_hides_the_text_caret_unless_Caret_
    is_Initial failed once and again in a later full pass,
    where the message held the two captures: the field WITH its focus ring
    in one, WITHOUT it in the next. CAUSE: on Firefox every page is a window
    of its own, and another parallel test's new window took the window
    focus (the element stays the document's active element; the ring goes).
    Not a caret problem. FIXED in the test: it captures the
    inside of the field only, away from the border and the ring. The
    consumer guide mentions the behaviour (WHAT FIREFOX CANNOT DO).
  - Firefox LocatorImplTests.BoundingBoxAsync_waits_for_a_stylesheet_the_
    page_is_still_loading failed now and then, on a fast machine most of the
    time: the box read was the UNSTYLED one (x 8, y 692.6, 1904 x 0 instead
    of 417, 556, 1086 x 192). CAUSE (from the protocol log): the locator
    asked for stylesheets in flight, found none and sent its DOM read; the
    application drew its elements and its stylesheet link while Firefox was
    reading; the stylesheet's network.beforeRequestSent came some
    milliseconds BEFORE the DOM's answer, but nothing looked at it any more.
    FIXED: the question is asked again after the DOM read (BEFORE ANY
    LOCATOR LOOKS AT THE PAGE). The test opens the page several times.
  - Firefox LocatorAssertionsImplTests.A_failed_assertion_says_what_it_
    expected_what_it_saw_... failed once in a full pass with "Last seen:
    (nothing could be read)": its time limit of 500 ms ended before Firefox
    had answered the first read, under the load of the parallel tests. FIXED
    in the test: a limit of 2 s.
  - WINDOWS, the first full run there: BrowserLifecycleGateTests left the
    launch folder behind ("The process cannot access the file 'DIPS' /
    'CrashpadMetrics-active.pma' / '000003.log' because it is being used by
    another process") and PlayTestApplicationTests/the gate saw only the main
    process recorded. Each passed alone and failed under the parallel run.
    CAUSE: not a flake but the portable process table - it cannot see
    descendants, so after a protocol close (main process already gone) the
    teardown had nothing to wait for and deleted the folder while the
    helpers still held files in it, which Windows refuses and Linux allows;
    the helpers then outlived the test process. FIXED: WindowsProcessTable
    (see THE LAUNCH LAYER), plus a 10 s delete budget on Windows for the
    handles the kernel releases just AFTER a killed process is reported gone.
  - WINDOWS, under the parallel run only: LocatorImplTests.PressSequentially
    AsyncAndPressAsync_send_keys_with_their_chords on Firefox expected the
    forms-status readout to be "change: xyz" and found "keydown: Tab (Tab)".
    CAUSE (measured, not guessed, with a second page deliberately holding the
    system focus): the readout shows only the LAST event, and WHEN a field
    commits its value differs between browsers. Chrome and Edge commit it
    when Tab moves the focus, so change is last there. On Firefox every page
    is a window of its own, and a parallel test's window taking the focus
    deactivates this one, which already blurs the field and fires
    change: xyz - Tab's keydown then lands after it. Both orders are correct.
    FIXED in the test: the change is read from forms-log, which holds every
    event, instead of from the last-event readout, and the Tab keydown is
    asserted too.
    AND a second, separate cause in the same test, which is NOT fixed: a
    field typed into while its window does NOT hold the system focus fires NO
    change event at all, then or ever - Firefox never records the value to
    commit. Every Firefox page is a window of its own, so any parallel test
    opening a page takes the focus away at a moment this test cannot control.
    BringToFrontAsync before the typing DOES make the change fire (measured
    with a second page deliberately holding the focus: without it the log had
    no "change: xyz", with it the change fired) but it only narrows the
    window - the focus can still go DURING the typing, and the assertion
    still failed in the full parallel run, so that call was taken out again
    rather than leave this test stealing the focus from its neighbours for no
    gain. STANDS DOWN FOR NOW: the test takes a second theory parameter,
    assertCommitOnBlur, from AllBrowsers.EachWithCommitOnBlur - true for
    Chrome and Edge, false for Firefox, with the reason on that member. The
    chords themselves, and the key and input events, are still asserted on
    all three browsers, and commit-on-interaction (a checkbox, a select) is
    asserted on all three by the tests around it, so only commit-on-blur on
    Firefox is uncovered. TO REVISIT if Firefox gains a way to hold the focus
    for one context, or if the suite ever runs its Firefox tests one at a
    time. NOTE two earlier attempts changed nothing and are not worth
    repeating: blurring the field explicitly before the assertion, and asking
    for the focus just before the Tab - by then the commit is already lost.
  - WINDOWS: BrowserLifecycleGateTests.CloseAsync_cleans_up_after_the_
    browser_is_killed_mid_session expected "exited unexpectedly" and got the
    bare "the connection dropped". CAUSE: the socket drops before the exit is
    reported, and BackendSupport.CloseReasonResolver waited only 500 ms for
    the exit - not enough on a loaded machine. FIXED: it waits up to 5 s, and
    returns as soon as the exit is seen, so nothing is slower in the normal
    case.
  - Firefox PageImplTests.ScreenshotAsync_with_Stable_waits_until_the_area_
    has_settled failed ONCE in a full pass on Linux (2026-12-06, after the
    family's package versions were moved to the published ones; nothing in
    this repository's library or tests had changed): "Expected later to be
    equal to" the Stable capture (a 647-byte PNG) "but" a 704-byte PNG of
    the same size - the plain capture taken right after the Stable one
    showed a different picture of the slider's track. It passed alone
    straight afterwards (all three browsers) and in the next full pass.
    OPEN, UNEXPLAINED: either the Stable wait ended before the slide had
    finished on a loaded machine, or (as with the caret test) another
    parallel test's Firefox window took the focus between the two captures
    and changed the slider's look.
  - PixelStatsTests.FromPng_and_typical_measurements_of_a_full_hd_capture_
    are_fast ("Expected timings.Typical to be less than 1000.0, but found
    3178.106") and Firefox BrowserContextImplTests.WaitForPageAsync_takes_
    the_page_its_predicate_accepts (the popup's marker still "hidden" after
    5000 ms, its WebAssembly just loaded) failed together ONCE in a full pass
    on Linux, on a machine whose processors another program was using
    completely. Both passed alone straight afterwards, the measurements in
    297 ms. Both assert a time; most likely the machine's load, which is not
    proved.


NOT YET PROVED: WINDOWS, MACOS, ARM64
=====================================
Everything was built and proved on Linux x64 (Debian-family) with the
installed Chrome, Edge and Firefox. Still to be run on the owner's machines:
  - Browser discovery on Windows (registry App Paths, Program Files) and
    macOS (application bundles): Browsers/BrowserFinder.cs is written from
    the vendors' documentation. The probe program for it is
    ~/ClaudeHome/webplatform-playtest-2026-11-29/proof-discovery/BrowserFinder.
  - Launch and teardown on macOS: the process-tree code there is
    PortableProcessTable (written from documentation); the temporary-profile
    and Chromium singleton clean-up; Firefox's update lock file is handled on
    Linux only. WINDOWS IS NOW PROVED: the full suite passes on Windows 11
    x64 with the installed Chrome, Edge 158 and Firefox, over
    WindowsProcessTable (see THE LAUNCH LAYER and FLAKES SEEN). What Windows
    still does differently and knowingly: no Chromium singleton folder (it
    uses a named object, not the symbolic links Linux makes, so those three
    ChromiumSingletonTests skip there) and no Firefox update lock file.
  - The separate-program mode: on Windows the program is killed at once (no
    stop request for a console program) - proved; on macOS SIGTERM goes
    through the one P/Invoke (libc kill) - unproved.
  - WebGPU Available: the launch adds the Linux recipe (--enable-features=
    Vulkan --enable-gpu) on every platform; whether that gives a real
    adapter on Windows (Direct3D) and macOS (Metal), or needs other
    switches, is unproved (Browsers/ChromiumArguments.cs says so).
  - Key handling on macOS (Meta for ControlOrMeta, the macOS editing
    commands on Chromium) is unit-tested, not run on a Mac.
  - The fixture application and ControlGallery were built on Linux x64
    only. Their CodeBrix.WebPlatform packages, the host-tools package of
    every platform included, are on nuget.org.
  - Linux ARM64 (the Raspberry Pi 5): whether Google Chrome exists there,
    and the whole suite on it, are unchecked (Edge and Firefox there too).


TEMPORARY THINGS TO REMOVE
==========================
(The order of publishing is the owner's; these follow it.)
  - Clear the NuGet cache entries of the temporary versions:
    ~/.nuget/packages/codebrix.webplatform.playtest.apachelicenseforever and
    the locally built CodeBrix.WebPlatform (1.0.333.404), WebGpu
    (1.0.333.1244) and Audio (1.0.333.609) entries.


WHAT WAITS ON THE OWNER
=======================
  - Approval BY NAME of every injected function (THE INJECTED-FUNCTION
    CATALOGUE); the review sheet is
    ~/ClaudeHome/webplatform-playtest-2026-11-29/CATALOGUE_for_Jeremy.md.
    When an entry is approved, the "DRAFT" status lines (the catalogue
    file's header, this file) change; a refused entry becomes a declared
    gap.
  - The decisions taken in his absence, recorded in the plan and in the
    DIFFERENCES FROM THE REFERENCE BEHAVIOUR sections.
  - The macOS runs and the rest of NOT YET PROVED above.
  - The remaining TEMPORARY THINGS TO REMOVE.
  - Open technical choices: the stylesheet settle time (PageImpl.
    StylesheetSettleTime, 100 ms) is a heuristic - an exact "stylesheet
    applied" check would need a new injected function; the WebGpu
    package's canvas has an aria-label but no role (the ControlGallery
    sample sets role="img" itself; the cleaner fix is in that package).


PARITY RECORD
=============
Every type and member of the familiar API at the pinned tag, in OUR names,
with its status here; the PlayTest additions are listed too. ParityRecordTests
compares this section with the built assembly (types present or absent,
interface members, implemented interfaces, absent option properties, the
statuses used) and fails on any drift. The section between the two marker
lines is GENERATED (phase3-tooling/gen_parity.py, see ADAPTING AN UPSTREAM
CONTRACT FILE): regenerate it with every contract change.

Type lines:   <Type>: present | future | never | addition
              (present: in the assembly; addition: PlayTest's own type)
Member lists: built (works), future (absent; may come in a later version),
              never (absent, not planned), addition (a PlayTest member of a
              familiar options class, such as the screenshot options'
              Stable). Overloads share their member's line.

[parity-record]
IAPIRequest: never
IAPIRequestContext: never
IAPIResponse: never
IAPIResponseAssertions: never
IBrowser: present
  built: BrowserType CloseAsync Context Contexts Disconnected IsConnected
      NewContextAsync NewPageAsync Version
  never: BindAsync NewBrowserCDPSessionAsync UnbindAsync
IBrowserContext: present
  built: AddCookiesAsync Browser ClearCookiesAsync ClearPermissionsAsync Close
      CloseAsync Console CookiesAsync Dialog DialogClosed Download
      GrantPermissionsAsync IsClosed NewPageAsync Page PageClose PageLoad
      Pages Request RequestFailed RequestFinished Response RouteAsync
      RunAndWaitForConsoleMessageAsync RunAndWaitForPageAsync
      SetDefaultNavigationTimeout SetDefaultTimeout SetExtraHTTPHeadersAsync
      SetOfflineAsync SetStorageStateAsync StorageStateAsync UnrouteAllAsync
      UnrouteAsync WaitForConsoleMessageAsync WaitForPageAsync
  future: AddInitScriptAsync Clock Credentials ExposeBindingAsync
      ExposeFunctionAsync FrameAttached FrameDetached FrameNavigated
      RouteFromHARAsync RouteWebSocketAsync SetGeolocationAsync Tracing
      WebError
  never: APIRequest BackgroundPage BackgroundPages Debugger NewCDPSessionAsync
IBrowserType: present
  built: ExecutablePath LaunchAsync Name
  future: LaunchPersistentContextAsync
  never: ConnectAsync ConnectOverCDPAsync
ICDPSession: never
ICDPSessionEvent: never
IClock: future
IConsoleMessage: present
  built: Location Page Text Timestamp Type
  future: Args Worker
ICredentials: future
IDebugger: never
IDialog: present
  built: AcceptAsync DefaultValue DismissAsync Message Page Type
IDownload: present
  built: CancelAsync CreateReadStreamAsync DeleteAsync FailureAsync Page
      PathAsync SaveAsAsync SuggestedFilename Url
IElementHandle: future
IFileChooser: present
  built: IsMultiple Page SetFilesAsync
  future: Element
IFormData: never
IFrame: future
IFrameLocator: future
IJSHandle: future
IKeyboard: present
  built: DownAsync InsertTextAsync PressAsync TypeAsync UpAsync
ILocator: present
  built: AllAsync AllInnerTextsAsync AllTextContentsAsync And BoundingBoxAsync
      CheckAsync ClearAsync ClickAsync CountAsync DblClickAsync Describe
      Description DragToAsync EvaluateAllAsync EvaluateAsync FillAsync Filter
      First FocusAsync GetAttributeAsync GetByAltText GetByLabel
      GetByPlaceholder GetByRole GetByTestId GetByText GetByTitle HoverAsync
      InnerHTMLAsync InnerTextAsync InputValueAsync IsCheckedAsync
      IsDisabledAsync IsEditableAsync IsEnabledAsync IsHiddenAsync
      IsVisibleAsync Last Locator Nth Or Page PressAsync
      PressSequentiallyAsync ScreenshotAsync ScrollIntoViewIfNeededAsync
      SelectOptionAsync SetCheckedAsync SetInputFilesAsync TapAsync
      TextContentAsync UncheckAsync Visible WaitForAsync WaitForFunctionAsync
      Within
  future: AriaSnapshotAsync BlurAsync ContentFrame DispatchEventAsync DropAsync
      ElementHandleAsync ElementHandlesAsync EvaluateHandleAsync FrameLocator
      NormalizeAsync SelectTextAsync
  never: HideHighlightAsync HighlightAsync TypeAsync
ILocatorAssertions: present
  built: Not ToBeAttachedAsync ToBeCheckedAsync ToBeDisabledAsync
      ToBeEditableAsync ToBeEmptyAsync ToBeEnabledAsync ToBeFocusedAsync
      ToBeHiddenAsync ToBeInViewportAsync ToBeVisibleAsync ToContainClassAsync
      ToContainTextAsync ToHaveAccessibleDescriptionAsync
      ToHaveAccessibleErrorMessageAsync ToHaveAccessibleNameAsync
      ToHaveAttributeAsync ToHaveClassAsync ToHaveCountAsync ToHaveCSSAsync
      ToHaveIdAsync ToHaveJSPropertyAsync ToHaveRoleAsync ToHaveTextAsync
      ToHaveValueAsync ToHaveValuesAsync
  future: ToMatchAriaSnapshotAsync
IMouse: present
  built: ClickAsync DblClickAsync DownAsync MoveAsync UpAsync WheelAsync
IPage: present
  built: BringToFrontAsync CheckAsync ClickAsync Close CloseAsync Console
      ConsoleMessagesAsync ContentAsync Context DblClickAsync Dialog
      DialogClosed DOMContentLoaded Download DragAndDropAsync
      EmulateMediaAsync EvaluateAsync FileChooser FillAsync FocusAsync
      GetAttributeAsync GetByAltText GetByLabel GetByPlaceholder GetByRole
      GetByTestId GetByText GetByTitle GoBackAsync GoForwardAsync GotoAsync
      HoverAsync InnerHTMLAsync InnerTextAsync InputValueAsync IsCheckedAsync
      IsClosed IsDisabledAsync IsEditableAsync IsEnabledAsync IsHiddenAsync
      IsVisibleAsync Keyboard Load Locator Mouse OpenerAsync PageError
      PageErrorsAsync Popup PressAsync ReloadAsync Request RequestFailed
      RequestFinished RequestsAsync Response RouteAsync
      RunAndWaitForConsoleMessageAsync RunAndWaitForDownloadAsync
      RunAndWaitForFileChooserAsync RunAndWaitForPopupAsync
      RunAndWaitForRequestAsync RunAndWaitForRequestFinishedAsync
      RunAndWaitForResponseAsync RunAndWaitForWebSocketAsync ScreenshotAsync
      SelectOptionAsync SetCheckedAsync SetDefaultNavigationTimeout
      SetDefaultTimeout SetExtraHTTPHeadersAsync SetInputFilesAsync
      SetViewportSizeAsync TapAsync TextContentAsync TitleAsync Touchscreen
      UncheckAsync UnrouteAllAsync UnrouteAsync Url ViewportSize
      WaitForConsoleMessageAsync WaitForDownloadAsync WaitForFileChooserAsync
      WaitForLoadStateAsync WaitForPopupAsync WaitForRequestAsync
      WaitForRequestFinishedAsync WaitForResponseAsync WaitForTimeoutAsync
      WaitForURLAsync WaitForWebSocketAsync WebSocket
  future: AddInitScriptAsync AddLocatorHandlerAsync AddScriptTagAsync
      AddStyleTagAsync AriaSnapshotAsync ClearConsoleMessagesAsync
      ClearPageErrorsAsync Clock Crash DispatchEventAsync EvaluateHandleAsync
      ExposeBindingAsync ExposeFunctionAsync Frame FrameAttached FrameByUrl
      FrameDetached FrameLocator FrameNavigated Frames GetByRef LocalStorage
      MainFrame QuerySelectorAllAsync QuerySelectorAsync
      RemoveLocatorHandlerAsync RouteFromHARAsync RouteWebSocketAsync
      RunAndWaitForWorkerAsync Screencast SessionStorage SetContentAsync Video
      WaitForFunctionAsync WaitForSelectorAsync WaitForWorkerAsync Worker
      Workers
  never: APIRequest CancelPickLocatorAsync EvalOnSelectorAllAsync
      EvalOnSelectorAsync HideHighlightAsync PauseAsync PdfAsync
      PickLocatorAsync RequestGCAsync RunAndWaitForNavigationAsync TypeAsync
      WaitForNavigationAsync Webmcp
IPageAssertions: present
  built: Not ToHaveTitleAsync ToHaveURLAsync
  future: ToMatchAriaSnapshotAsync
IPlayTest: present
  built: Chromium Firefox Item Selectors
  future: Devices
  never: APIRequest Webkit
IPlayTestAssertions: future
IRequest: present
  built: AllHeadersAsync ExistingResponse Failure Headers HeadersArrayAsync
      HeaderValueAsync IsNavigationRequest Method PostData PostDataBuffer
      PostDataJSON RedirectedFrom RedirectedTo ResourceType ResponseAsync Url
  future: Frame SizesAsync Timing
IResponse: present
  built: AllHeadersAsync BodyAsync FinishedAsync Headers HeadersArrayAsync
      HeaderValueAsync HeaderValuesAsync JsonAsync Ok Request Status
      StatusText TextAsync Url
  future: Frame FromServiceWorker HttpVersionAsync SecurityDetailsAsync
      ServerAddrAsync
IRoute: present
  built: AbortAsync ContinueAsync FallbackAsync FulfillAsync Request
  never: FetchAsync
IScreencast: future
ISelectors: present
  built: SetTestIdAttribute
  never: RegisterAsync
ITouchscreen: present
  built: TapAsync
ITracing: future
IVideo: future
IWebError: future
IWebMCP: never
IWebSocket: present
  built: Close FrameReceived FrameSent IsClosed SocketError Url
IWebSocketFrame: present
  built: Binary Text
IWebSocketRoute: future
IWebStorage: future
IWorker: future
APIRequestContextClearCookiesOptions: never
APIRequestContextOptions: never
APIRequestContextStorageStateOptions: never
APIRequestNewContextOptions: never
BrowserBindOptions: never
BrowserCloseOptions: present
BrowserContextClearCookiesOptions: present
BrowserContextCloseOptions: present
BrowserContextGrantPermissionsOptions: present
BrowserContextRouteFromHAROptions: future
BrowserContextRouteOptions: present
BrowserContextRunAndWaitForConsoleMessageOptions: present
BrowserContextRunAndWaitForPageOptions: present
BrowserContextStorageStateOptions: present
  future: Credentials IndexedDB Opfs
BrowserContextUnrouteAllOptions: present
BrowserContextWaitForConsoleMessageOptions: present
BrowserContextWaitForPageOptions: present
BrowserNewContextOptions: present
  future: BypassCSP ClientCertificates Contrast DeviceScaleFactor ForcedColors
      Geolocation HttpCredentials HttpCredentialsList IgnoreHTTPSErrors
      IsMobile Proxy RecordHarContent RecordHarMode RecordHarOmitContent
      RecordHarPath RecordHarUrlFilter RecordHarUrlFilterRegex
      RecordHarUrlFilterString RecordVideoDir RecordVideoFps RecordVideoSize
      ReducedMotion ScreenSize ServiceWorkers UserAgent
  never: JavaScriptEnabled
BrowserNewPageOptions: present
  future: BypassCSP ClientCertificates Contrast DeviceScaleFactor ForcedColors
      Geolocation HttpCredentials HttpCredentialsList IgnoreHTTPSErrors
      IsMobile Proxy RecordHarContent RecordHarMode RecordHarOmitContent
      RecordHarPath RecordHarUrlFilter RecordHarUrlFilterRegex
      RecordHarUrlFilterString RecordVideoDir RecordVideoFps RecordVideoSize
      ReducedMotion ScreenSize ServiceWorkers UserAgent
  never: JavaScriptEnabled
BrowserTypeConnectOptions: never
BrowserTypeConnectOverCDPOptions: never
BrowserTypeLaunchOptions: present
  future: Args ArtifactsDir DownloadsPath Env FirefoxUserPrefs Proxy TracesDir
  never: ChromiumSandbox HandleSIGHUP HandleSIGINT HandleSIGTERM
      IgnoreAllDefaultArgs IgnoreDefaultArgs
BrowserTypeLaunchPersistentContextOptions: future
CDPSessionSendOptions: never
ClockInstallOptions: future
CredentialsCreateOptions: future
CredentialsGetOptions: future
ElementHandleCheckOptions: future
ElementHandleClickOptions: future
ElementHandleDblClickOptions: future
ElementHandleFillOptions: future
ElementHandleHoverOptions: future
ElementHandleInputValueOptions: future
ElementHandlePressOptions: future
ElementHandleScreenshotOptions: future
ElementHandleScrollIntoViewIfNeededOptions: future
ElementHandleSelectOptionOptions: future
ElementHandleSelectTextOptions: future
ElementHandleSetCheckedOptions: future
ElementHandleSetInputFilesOptions: future
ElementHandleTapOptions: future
ElementHandleTypeOptions: future
ElementHandleUncheckOptions: future
ElementHandleWaitForElementStateOptions: future
ElementHandleWaitForSelectorOptions: future
FileChooserSetFilesOptions: present
  never: NoWaitAfter
FrameAddScriptTagOptions: future
FrameAddStyleTagOptions: future
FrameCheckOptions: future
FrameClickOptions: future
FrameContentOptions: future
FrameDblClickOptions: future
FrameDispatchEventOptions: future
FrameDragAndDropOptions: future
FrameEvalOnSelectorOptions: future
FrameFillOptions: future
FrameFocusOptions: future
FrameGetAttributeOptions: future
FrameGetByAltTextOptions: future
FrameGetByLabelOptions: future
FrameGetByPlaceholderOptions: future
FrameGetByRoleOptions: future
FrameGetByTextOptions: future
FrameGetByTitleOptions: future
FrameGotoOptions: future
FrameHoverOptions: future
FrameInnerHTMLOptions: future
FrameInnerTextOptions: future
FrameInputValueOptions: future
FrameIsCheckedOptions: future
FrameIsDisabledOptions: future
FrameIsEditableOptions: future
FrameIsEnabledOptions: future
FrameIsHiddenOptions: future
FrameIsVisibleOptions: future
FrameLocatorGetByAltTextOptions: future
FrameLocatorGetByLabelOptions: future
FrameLocatorGetByPlaceholderOptions: future
FrameLocatorGetByRoleOptions: future
FrameLocatorGetByTextOptions: future
FrameLocatorGetByTitleOptions: future
FrameLocatorLocatorOptions: future
FrameLocatorOptions: future
FramePressOptions: future
FrameQuerySelectorOptions: future
FrameRunAndWaitForNavigationOptions: future
FrameSelectOptionOptions: future
FrameSetCheckedOptions: future
FrameSetContentOptions: future
FrameSetInputFilesOptions: future
FrameTapOptions: future
FrameTextContentOptions: future
FrameTypeOptions: future
FrameUncheckOptions: future
FrameWaitForFunctionOptions: future
FrameWaitForLoadStateOptions: future
FrameWaitForNavigationOptions: future
FrameWaitForSelectorOptions: future
FrameWaitForURLOptions: future
KeyboardPressOptions: present
KeyboardTypeOptions: present
LocatorAriaSnapshotOptions: future
LocatorAssertionsToBeAttachedOptions: present
LocatorAssertionsToBeCheckedOptions: present
LocatorAssertionsToBeDisabledOptions: present
LocatorAssertionsToBeEditableOptions: present
LocatorAssertionsToBeEmptyOptions: present
LocatorAssertionsToBeEnabledOptions: present
LocatorAssertionsToBeFocusedOptions: present
LocatorAssertionsToBeHiddenOptions: present
LocatorAssertionsToBeInViewportOptions: present
LocatorAssertionsToBeVisibleOptions: present
LocatorAssertionsToContainClassOptions: present
LocatorAssertionsToContainTextOptions: present
LocatorAssertionsToHaveAccessibleDescriptionOptions: present
LocatorAssertionsToHaveAccessibleErrorMessageOptions: present
LocatorAssertionsToHaveAccessibleNameOptions: present
LocatorAssertionsToHaveAttributeOptions: present
LocatorAssertionsToHaveCSSOptions: present
LocatorAssertionsToHaveClassOptions: present
LocatorAssertionsToHaveCountOptions: present
LocatorAssertionsToHaveIdOptions: present
LocatorAssertionsToHaveJSPropertyOptions: present
LocatorAssertionsToHaveRoleOptions: present
LocatorAssertionsToHaveTextOptions: present
LocatorAssertionsToHaveValueOptions: present
LocatorAssertionsToHaveValuesOptions: present
LocatorAssertionsToMatchAriaSnapshotOptions: future
LocatorBlurOptions: future
LocatorBoundingBoxOptions: present
LocatorCheckOptions: present
  never: NoWaitAfter
LocatorClearOptions: present
  never: NoWaitAfter
LocatorClickOptions: present
  never: NoWaitAfter
LocatorDblClickOptions: present
  never: NoWaitAfter
LocatorDispatchEventOptions: future
LocatorDragToOptions: present
  never: NoWaitAfter
LocatorDropOptions: future
LocatorElementHandleOptions: future
LocatorEvaluateHandleOptions: future
LocatorEvaluateOptions: present
LocatorFillOptions: present
  never: NoWaitAfter
LocatorFilterOptions: present
LocatorFocusOptions: present
LocatorGetAttributeOptions: present
LocatorGetByAltTextOptions: present
LocatorGetByLabelOptions: present
LocatorGetByPlaceholderOptions: present
LocatorGetByRoleOptions: present
LocatorGetByTextOptions: present
LocatorGetByTitleOptions: present
LocatorHighlightOptions: never
LocatorHoverOptions: present
  never: NoWaitAfter
LocatorInnerHTMLOptions: present
LocatorInnerTextOptions: present
LocatorInputValueOptions: present
LocatorIsCheckedOptions: present
LocatorIsDisabledOptions: present
LocatorIsEditableOptions: present
LocatorIsEnabledOptions: present
LocatorIsHiddenOptions: present
  never: Timeout
LocatorIsVisibleOptions: present
  never: Timeout
LocatorLocatorOptions: present
LocatorPressOptions: present
  never: NoWaitAfter
LocatorPressSequentiallyOptions: present
  never: NoWaitAfter
LocatorScreenshotOptions: present
  addition: Stable
  future: Mask MaskColor Style
LocatorScrollIntoViewIfNeededOptions: present
LocatorSelectOptionOptions: present
  never: NoWaitAfter
LocatorSelectTextOptions: future
LocatorSetCheckedOptions: present
  never: NoWaitAfter
LocatorSetInputFilesOptions: present
  never: NoWaitAfter
LocatorTapOptions: present
  never: NoWaitAfter
LocatorTextContentOptions: present
LocatorTypeOptions: never
LocatorUncheckOptions: present
  never: NoWaitAfter
LocatorWaitForFunctionOptions: present
LocatorWaitForOptions: present
MouseClickOptions: present
MouseDblClickOptions: present
MouseDownOptions: present
MouseMoveOptions: present
MouseUpOptions: present
PageAddLocatorHandlerOptions: future
PageAddScriptTagOptions: future
PageAddStyleTagOptions: future
PageAriaSnapshotOptions: future
PageAssertionsToHaveTitleOptions: present
PageAssertionsToHaveURLOptions: present
PageAssertionsToMatchAriaSnapshotOptions: future
PageCheckOptions: present
  never: NoWaitAfter
PageClickOptions: present
  never: NoWaitAfter
PageCloseOptions: present
PageConsoleMessagesOptions: present
  future: Filter
PageContentOptions: present
PageDblClickOptions: present
  never: NoWaitAfter
PageDispatchEventOptions: future
PageDragAndDropOptions: present
  never: NoWaitAfter
PageEmulateMediaOptions: present
  future: Contrast ForcedColors Media ReducedMotion
PageEvalOnSelectorOptions: never
PageFillOptions: present
  never: NoWaitAfter
PageFocusOptions: present
PageGetAttributeOptions: present
PageGetByAltTextOptions: present
PageGetByLabelOptions: present
PageGetByPlaceholderOptions: present
PageGetByRoleOptions: present
PageGetByTextOptions: present
PageGetByTitleOptions: present
PageGoBackOptions: present
PageGoForwardOptions: present
PageGotoOptions: present
PageHoverOptions: present
  never: NoWaitAfter
PageInnerHTMLOptions: present
PageInnerTextOptions: present
PageInputValueOptions: present
PageIsCheckedOptions: present
PageIsDisabledOptions: present
PageIsEditableOptions: present
PageIsEnabledOptions: present
PageIsHiddenOptions: present
  never: Timeout
PageIsVisibleOptions: present
  never: Timeout
PageLocatorOptions: present
PagePdfOptions: never
PagePressOptions: present
  never: NoWaitAfter
PageQuerySelectorOptions: future
PageReloadOptions: present
PageRouteFromHAROptions: future
PageRouteOptions: present
PageRunAndWaitForConsoleMessageOptions: present
PageRunAndWaitForDownloadOptions: present
PageRunAndWaitForFileChooserOptions: present
PageRunAndWaitForNavigationOptions: never
PageRunAndWaitForPopupOptions: present
PageRunAndWaitForRequestFinishedOptions: present
PageRunAndWaitForRequestOptions: present
PageRunAndWaitForResponseOptions: present
PageRunAndWaitForWebSocketOptions: present
PageRunAndWaitForWorkerOptions: future
PageScreenshotOptions: present
  addition: Stable
  future: Mask MaskColor Style
PageSelectOptionOptions: present
  never: NoWaitAfter
PageSetCheckedOptions: present
  never: NoWaitAfter
PageSetContentOptions: future
PageSetInputFilesOptions: present
  never: NoWaitAfter
PageTapOptions: present
  never: NoWaitAfter
PageTextContentOptions: present
PageTypeOptions: never
PageUncheckOptions: present
  never: NoWaitAfter
PageUnrouteAllOptions: present
PageWaitForConsoleMessageOptions: present
PageWaitForDownloadOptions: present
PageWaitForFileChooserOptions: present
PageWaitForFunctionOptions: future
PageWaitForLoadStateOptions: present
PageWaitForNavigationOptions: never
PageWaitForPopupOptions: present
PageWaitForRequestFinishedOptions: present
PageWaitForRequestOptions: present
PageWaitForResponseOptions: present
PageWaitForSelectorOptions: future
PageWaitForURLOptions: present
PageWaitForWebSocketOptions: present
PageWaitForWorkerOptions: future
RouteContinueOptions: present
RouteFallbackOptions: present
RouteFetchOptions: never
RouteFulfillOptions: present
  never: Response
ScreencastShowActionsOptions: future
ScreencastShowChapterOptions: future
ScreencastShowOverlayOptions: future
ScreencastStartOptions: future
SelectorsRegisterOptions: never
TracingGroupOptions: future
TracingStartChunkOptions: future
TracingStartHarOptions: future
TracingStartOptions: future
TracingStopChunkOptions: future
TracingStopOptions: future
WebMCPCallToolOptions: never
WebMCPToolsOptions: never
WebSocketRouteCloseOptions: future
BrowserBindResult: never
BrowserContextCookiesResult: present
ClientCertificate: future
Clip: present
Cookie: present
DebuggerPausedDetails: never
DropPayload: future
ElementHandleBoundingBoxResult: future
FilePayload: present
Geolocation: future
Header: present
HttpCredentials: future
Location: future
LocatorBoundingBoxResult: present
Margin: future
PageViewportSizeResult: present
Position: present
Proxy: future
RecordVideoSize: future
RequestSizesResult: future
RequestTimingResult: never
ResponseSecurityDetailsResult: never
ResponseServerAddrResult: never
ScreenSize: future
ScreencastActionStyle: future
ScreencastFrame: future
ScreencastSize: future
SelectOptionValue: present
SourcePosition: present
TargetPosition: present
ViewportSize: present
VirtualCredential: future
WebErrorLocation: future
WebMCPTool: never
WebMCPToolAnnotations: future
WebStorageItem: future
AnnotatePosition: future
AriaRole: present
AriaSnapshotMode: future
ColorScheme: present
ConsoleMessagesFilter: future
Contrast: future
ElementState: future
ForcedColors: future
HarContentPolicy: future
HarMode: future
HarNotFound: future
HttpCredentialsSend: future
KeyboardModifier: present
LoadState: present
Media: future
MouseButton: present
PseudoElement: present
ReducedMotion: future
RouteFromHarUpdateContentPolicy: future
SameSiteAttribute: present
ScreencastCursor: future
ScreenshotAnimations: present
ScreenshotCaret: present
ScreenshotScale: present
ScreenshotType: present
ScrollMode: present
ServiceWorkerPolicy: future
UnrouteBehavior: present
WaitForSelectorState: present
WaitUntilState: present
BrowserType: present
  never: Webkit
DialogType: present
RequestAbortErrorCode: present
PlayTestException: present
PlayTestAssertionException: present
PlayTest: present
  built: CreateAsync
Assertions: present
  built: Expect SetDefaultExpectTimeout
IPlayTestAssertions: future
PlayTestNotSupportedException: addition
Browser: addition
MissingBrowser: addition
ScreenOrientation: addition
ApplicationTheme: addition
PlayTestPreferenceSource: addition
PlayTestBrowserAttribute: addition
PlayTestOrientationAttribute: addition
PlayTestBrowserRequest: addition
PlayTestBrowsers: addition
PlayTestOptions: addition
PlayTestPreferences: addition
PlayTestRun: addition
PlayTestRunnerHooks: addition
PlayTestCaseInfo: addition
PlayTestApplication: addition
PlayTestHostingMode: addition
PlayTestProcessStartInfo: addition
PixelStats: addition
PixelColor: addition
PixelHalf: addition
PixelAxis: addition
PixelBounds: addition
PixelDifference: addition
PlayTestWebGpu: addition
PlayTestWebGpuInfo: addition
PlayTestAudio: addition
PlayTestAudioContext: addition
PrerenderCheck: addition
PrerenderCheckOptions: addition
PrerenderCheckReport: addition
PrerenderedPageResult: addition
PrerenderOutcome: addition
[end of parity-record]
