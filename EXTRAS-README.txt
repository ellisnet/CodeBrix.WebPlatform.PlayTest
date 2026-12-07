================================================================================
EXTRAS-README: CodeBrix.WebPlatform.PlayTest
Samples, tools and other content in this repository that is not part of a NuGet
package
================================================================================

Exactly one project is packable: src/CodeBrix.WebPlatform.PlayTest. Everything
listed below exists to test, demonstrate or document it. None of it is
included in the CodeBrix.WebPlatform.PlayTest.ApacheLicenseForever package.


THE CONTROL GALLERY SAMPLE
==========================
    samples/ControlGallery/

A normal CodeBrix.WebPlatform application - an ASP.NET Core backend
(ControlGallery.Api), its build program (ControlGallery.BuildFrontend) and a
Rust / Dioxus frontend under the platform's strict Content-Security-Policy -
with one page per group of controls and interactions: buttons, links, text
inputs, checkboxes, radio groups, select lists, sliders, date inputs, file
inputs, dialogs, menus, tabs, tables and lists; click, hover, typing and key
chords, drag and drop, scrolling, the clipboard, uploads and downloads;
navigation, sign-in, live updates over a SignalR hub for two users, delayed
and failing responses, light and dark themes, landscape and portrait
layouts, a WebGPU canvas and a page with plain browser audio. Every control
has a role, an accessible name and a test id.

It is also the COMPARISON SAMPLE: the same C# test files (tests/Shared) are
compiled into two test projects and pass both ways, which shows how close
writing tests with this library is to writing them with the familiar
browser-testing API:

    tests/ControlGallery.PlayTests/
        the shared tests with CodeBrix.WebPlatform.PlayTest, consumed as a
        PACKAGE exactly as a consumer does (never a project reference), plus
        PlayTestOnly/ - what this library adds: [PlayTestBrowser] across
        Chrome, Edge and Firefox, [PlayTestOrientation], Stable screenshots
        measured with PixelStats, WebGPU and sound. The worked examples a
        consumer copies from.
    tests/ControlGallery.*.Tests/  (the one other test project, named after
                                   the reference library)
        the same shared tests with the reference library, on Google Chrome.
        This one project is the family's single, fenced exception to the
        no-Node.js rule (its reference package carries a Node.js driver);
        nothing of it is part of this package.

The sample has its own solution (ControlGallery.slnx), global.json and
documentation; build and run it from its own folder, never from the
repository root: samples/ControlGallery/MAINTAINER-README.txt.


THE FIXTURE APPLICATION
=======================
    tests/CodeBrix.WebPlatform.PlayTest.Tests.Site/

The application the library's own tests drive in real browsers: a standard
CodeBrix.WebPlatform application (backend PlayTestSite.Api, build program,
Rust / Dioxus frontend, strict Content-Security-Policy, no JavaScript of its
own), with pages built so that every test has a visible, deterministic
outcome. The test project hosts its backend in process with this library's
own launch layer. Its pages, test ids, users and endpoints are in its
MAINTAINER-README.txt. Its backend and build program are in the root solution;
its Rust frontend is built by its build program (see MAINTAINER-README.txt at
the repository root).


TEST PROJECT
============
    tests/CodeBrix.WebPlatform.PlayTest.Tests/

The library's tests: xUnit v3 with SilverAssertions on Microsoft.Testing.Platform.
Most of them drive the installed Chrome, Edge and Firefox against the fixture
application; run them as described in MAINTAINER-README.txt (TESTING).
The "WORKING EXAMPLES ON GITHUB" section of AGENT-README.txt maps feature
areas to the sample's and the tests' files.
================================================================================
