# CodeBrix.WebPlatform.PlayTest Blueprints

These blueprints are a set of how-tos for testing CodeBrix.WebPlatform
applications in a real browser with CodeBrix.WebPlatform.PlayTest, and for
building the application so that it is easy to test, drawn from ControlGallery,
the sample application in this repository. Each blueprint says when you want
it, gives the code, and names the files it came from, so you can open the real
thing and read the rest of it. Nothing here is invented: every code block comes
from a file of ControlGallery or, where another sample of the family shows the
same thing more clearly, from that sample, named with its repository. The
blueprints are grouped into files by topic, and this index is where to start:
pick the file that covers what you are building, or go to the full recipe list
below and jump straight to the one you need.

The blueprints are written in the shape the CodeBrix.WebPlatform family
teaches: a C#/.NET backend on ASP.NET Core; a Rust frontend compiled to
WebAssembly that reaches the browser through web-sys, with as little
JavaScript as possible and none of the application's own; and a .NET build
program that generates the frontend's client code, materializes the crates and
builds, serves and runs the site, with no Node.js anywhere. PlayTest is the
add-in for the tests: an xUnit v3 test project hosts the application's backend
in the test process with one call, drives an installed Chrome, Edge or Firefox
over its own automation protocol, and finds elements by role, name, label and
test id with actions and assertions that wait by themselves. ControlGallery has
one page per kind of control and interaction, each writing what happened into
a status line and a log, and a test project that exercises the whole PlayTest
API against those pages, so many subjects appear twice: once as the page
feature, and once as the test that proves it.

A code block introduced by a `// From` comment (`# From` or `<!-- From -->` in
files with another comment form) is verbatim from the file it names. A block
introduced by `// Adapted from` was trimmed or recast, and the file it names is
the original. Packages are referred to by library or add-in name rather than
by package identifier or version. The application's own project file is the
source of truth for the exact package it references.

The framework-level subjects - the backend contract and the generated client,
routing, state, styling, live updates, testing in general and
deployment - are the subject of the CodeBrix.WebPlatform repository's
blueprints; the files here show them as far as ControlGallery uses them.

## The blueprint files

**Writing browser tests with PlayTest**

- [BLUEPRINTS-PlayTest-SetupAndFixtures.md](BLUEPRINTS-PlayTest-SetupAndFixtures.md) - Getting browser tests off the ground: the xUnit v3 test project on Microsoft.Testing.Platform with its reference to the backend, the built frontend the tests need, one fixture that hosts the backend in the test process for the whole run, a base class that hands every test a fresh context and page and clears the backend first, shared steps, and running the suite headless or headed, on another browser, in slow motion, in portrait, one test on several browsers, without the browser that cannot do what a test needs, and with one test file compiling against two libraries
- [BLUEPRINTS-PlayTest-LocatorsAndActions.md](BLUEPRINTS-PlayTest-LocatorsAndActions.md) - The core of every test: opening addresses and checking response, title and address, history and late or moving pages, finding elements by role, text, label, test id and CSS - in open shadow roots too - with strict mode, filters and chaining, hidden versus missing elements, the retrying assertions and their time limits, and clicks, hovers, focus and scrolling with the readiness checks every action waits for
- [BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md) - Input beyond a click: filling every kind of form control, submitting a form and checking what the backend received, a required field's error message and a reset, typed text, key chords and held keys, the mouse at exact positions and moving continuously, the wheel, HTML5 drag and drop and a pointer-dragged slider
- [BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md](BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md) - When an action opens something the page does not own: the browser's alert, confirm and prompt answered by a handler or by default, the warning before leaving, the page's own dialog, menu and tabs, uploads from memory or disk, a file chooser opened from code, downloads checked by name and content, the clipboard and new tabs
- [BLUEPRINTS-PlayTest-NetworkAndRealTime.md](BLUEPRINTS-PlayTest-NetworkAndRealTime.md) - What passes between page and backend while a test runs: waiting for and reading responses, inspecting requests, error statuses as responses, loading states and the start-the-wait-first rule, routes that stub, abort, hold back, fall back and change headers, extra headers and offline, the console and page errors, WebSocket frames and a live chat between two signed-in users
- [BLUEPRINTS-PlayTest-StateAndEnvironment.md](BLUEPRINTS-PlayTest-StateAndEnvironment.md) - What the browser keeps and what the page sees of it: signing in and a refused sign-in, a preference that survives a reload, cookies, a saved signed-in state for new contexts, the fixed viewport and colour scheme, the dark scheme, a context's own language, time zone and permissions, and an expression evaluated in the page
- [BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md](BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md) - Pages that draw and play: a canvas tested through the state it publishes and measured with PixelStats, a WebGPU adapter required or its fallback tested, sound checked through the page and the audio context, screenshots of the page, an element or an area measured statistically, and the evidence a failing test leaves

**Making the application testable**

- [BLUEPRINTS-PlayTest-MakingPagesTestable.md](BLUEPRINTS-PlayTest-MakingPagesTestable.md) - The page and backend side of browser testing: native roles, accessible names and test ids, a page frame with title and heading, one navigation table, a status line and event log, state published as text or attributes - who is signed in, a slow page's progress, a popup's opener, a canvas's frames, a fallback, an audio context - controls and endpoints that are slow, late or failing on purpose, an echoing backend, one state singleton a test reads and clears, hooks for a backend in another process, and fixed demonstration users

**The application under test**

- [BLUEPRINTS-ApplicationStructure.md](BLUEPRINTS-ApplicationStructure.md) - The frontend as a whole: the root component that makes the one set-up call and asks who is signed in, Dioxus.toml and index.html, the web-sys features listed one per type, a module of browser helpers, one Route enum in one layout with a not-found page, a kept query string, a page that moves on by itself, and styling under the platform's policy that follows light or dark and the screen's shape with variants alone
- [BLUEPRINTS-ControlsAndBrowserBehaviours.md](BLUEPRINTS-ControlsAndBrowserBehaviours.md) - What the pages are made of: every form control bound to signals with an accessible required-field message and a reset, mouse, wheel, key, pointer and touch events, HTML5 drag and drop, an ARIA dialog, menu button and tabs, labels and hidden elements for role queries, and the browser reached from Rust alone - dialogs, the leave warning, new tabs, a file chooser, the clipboard, storage and cookies, the environment and permissions, callbacks in the Dioxus runtime, a raw WebSocket, the console and panics, a 2D canvas, a WebGPU picture with its fallback, a Web Audio tone and an open shadow root
- [BLUEPRINTS-BackendAndBuild.md](BLUEPRINTS-BackendAndBuild.md) - The two .NET programs around the frontend: the build program with its crate bundles and commands, the backend project that serves exactly the built frontend, the solution, cargo configuration and release profile, cookie sign-in that answers 401, the one set-up call, REST actions and the Rust the generator makes of them, the standard problem body and field validation, base64 uploads and three kinds of download, a SignalR hub that broadcasts and a raw WebSocket that checks its Origin

**Beyond the sample**

- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - Lists the testing topics that ControlGallery and its tests do not demonstrate yet - other hosting modes, the low-level entry point, run preferences, touch and game-style input, picture comparisons, prerendered pages and more - with the AGENT-README section that documents each, so a reader looking for one of them knows the gap is known rather than hidden in another file

## Every recipe

### PlayTest-SetupAndFixtures

- [Set up a PlayTest test project](BLUEPRINTS-PlayTest-SetupAndFixtures.md#set-up-a-playtest-test-project)
- [Build the frontend before the tests run](BLUEPRINTS-PlayTest-SetupAndFixtures.md#build-the-frontend-before-the-tests-run)
- [Start the application once per run in a collection fixture](BLUEPRINTS-PlayTest-SetupAndFixtures.md#start-the-application-once-per-run-in-a-collection-fixture)
- [Give every test a fresh page and close it afterwards](BLUEPRINTS-PlayTest-SetupAndFixtures.md#give-every-test-a-fresh-page-and-close-it-afterwards)
- [Read and reset the backend's state directly through its services](BLUEPRINTS-PlayTest-SetupAndFixtures.md#read-and-reset-the-backends-state-directly-through-its-services)
- [Write a step several test classes share](BLUEPRINTS-PlayTest-SetupAndFixtures.md#write-a-step-several-test-classes-share)
- [Run the tests headless, headed, on another browser or in slow motion](BLUEPRINTS-PlayTest-SetupAndFixtures.md#run-the-tests-headless-headed-on-another-browser-or-in-slow-motion)
- [Run one test on several browsers](BLUEPRINTS-PlayTest-SetupAndFixtures.md#run-one-test-on-several-browsers)
- [Leave out a browser that cannot do what a test needs](BLUEPRINTS-PlayTest-SetupAndFixtures.md#leave-out-a-browser-that-cannot-do-what-a-test-needs)
- [Run a test in portrait](BLUEPRINTS-PlayTest-SetupAndFixtures.md#run-a-test-in-portrait)
- [Keep browser tests stable](BLUEPRINTS-PlayTest-SetupAndFixtures.md#keep-browser-tests-stable)
- [Compile one test file against PlayTest and another browser-testing library](BLUEPRINTS-PlayTest-SetupAndFixtures.md#compile-one-test-file-against-playtest-and-another-browser-testing-library)

### PlayTest-LocatorsAndActions

- [Open a page and check the response, title and address](BLUEPRINTS-PlayTest-LocatorsAndActions.md#open-a-page-and-check-the-response-title-and-address)
- [Follow links, go back and forward, and reload](BLUEPRINTS-PlayTest-LocatorsAndActions.md#follow-links-go-back-and-forward-and-reload)
- [Wait for a page that moves on or loads late by itself](BLUEPRINTS-PlayTest-LocatorsAndActions.md#wait-for-a-page-that-moves-on-or-loads-late-by-itself)
- [Run one test over every page of the application](BLUEPRINTS-PlayTest-LocatorsAndActions.md#run-one-test-over-every-page-of-the-application)
- [Check the page-not-found route](BLUEPRINTS-PlayTest-LocatorsAndActions.md#check-the-page-not-found-route)
- [Find elements by role and accessible name](BLUEPRINTS-PlayTest-LocatorsAndActions.md#find-elements-by-role-and-accessible-name)
- [Find elements by their visible text](BLUEPRINTS-PlayTest-LocatorsAndActions.md#find-elements-by-their-visible-text)
- [Find form fields by their label, placeholder, alternative text or title](BLUEPRINTS-PlayTest-LocatorsAndActions.md#find-form-fields-by-their-label-placeholder-alternative-text-or-title)
- [Find elements by test id or CSS selector](BLUEPRINTS-PlayTest-LocatorsAndActions.md#find-elements-by-test-id-or-css-selector)
- [Handle several matches: strict mode, First, Last and Nth](BLUEPRINTS-PlayTest-LocatorsAndActions.md#handle-several-matches-strict-mode-first-last-and-nth)
- [Narrow a list with Filter](BLUEPRINTS-PlayTest-LocatorsAndActions.md#narrow-a-list-with-filter)
- [Combine and chain locators](BLUEPRINTS-PlayTest-LocatorsAndActions.md#combine-and-chain-locators)
- [Find headings, list items and table cells](BLUEPRINTS-PlayTest-LocatorsAndActions.md#find-headings-list-items-and-table-cells)
- [Reach into an open shadow root](BLUEPRINTS-PlayTest-LocatorsAndActions.md#reach-into-an-open-shadow-root)
- [Tell hidden elements from missing ones](BLUEPRINTS-PlayTest-LocatorsAndActions.md#tell-hidden-elements-from-missing-ones)
- [Check disabled and read-only controls](BLUEPRINTS-PlayTest-LocatorsAndActions.md#check-disabled-and-read-only-controls)
- [Read text, attributes and markup from an element](BLUEPRINTS-PlayTest-LocatorsAndActions.md#read-text-attributes-and-markup-from-an-element)
- [Assert text with strings, regular expressions, lists and options](BLUEPRINTS-PlayTest-LocatorsAndActions.md#assert-text-with-strings-regular-expressions-lists-and-options)
- [Assert attributes, classes, ids and computed styles](BLUEPRINTS-PlayTest-LocatorsAndActions.md#assert-attributes-classes-ids-and-computed-styles)
- [Assert role, accessible name and state with options and Not](BLUEPRINTS-PlayTest-LocatorsAndActions.md#assert-role-accessible-name-and-state-with-options-and-not)
- [Assert the page's title and address](BLUEPRINTS-PlayTest-LocatorsAndActions.md#assert-the-pages-title-and-address)
- [Wait for an element to appear, go hidden or leave the page](BLUEPRINTS-PlayTest-LocatorsAndActions.md#wait-for-an-element-to-appear-go-hidden-or-leave-the-page)
- [Give a locator a description for failure messages](BLUEPRINTS-PlayTest-LocatorsAndActions.md#give-a-locator-a-description-for-failure-messages)
- [Control time limits and expect a timeout](BLUEPRINTS-PlayTest-LocatorsAndActions.md#control-time-limits-and-expect-a-timeout)
- [Click, double-click and right-click a control](BLUEPRINTS-PlayTest-LocatorsAndActions.md#click-double-click-and-right-click-a-control)
- [Hover to show a tooltip](BLUEPRINTS-PlayTest-LocatorsAndActions.md#hover-to-show-a-tooltip)
- [Move the focus with FocusAsync and Tab](BLUEPRINTS-PlayTest-LocatorsAndActions.md#move-the-focus-with-focusasync-and-tab)
- [Let actions wait for a control that is not ready yet](BLUEPRINTS-PlayTest-LocatorsAndActions.md#let-actions-wait-for-a-control-that-is-not-ready-yet)
- [Use click options: a click count, a trial click, a position and modifier keys](BLUEPRINTS-PlayTest-LocatorsAndActions.md#use-click-options-a-click-count-a-trial-click-a-position-and-modifier-keys)
- [Scroll an element into view, in the page or in a scrolling box](BLUEPRINTS-PlayTest-LocatorsAndActions.md#scroll-an-element-into-view-in-the-page-or-in-a-scrolling-box)

### PlayTest-FormsKeyboardAndPointer

- [Fill and clear text fields](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md#fill-and-clear-text-fields)
- [Check, uncheck and read checkboxes, including the indeterminate state](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md#check-uncheck-and-read-checkboxes-including-the-indeterminate-state)
- [Choose a radio button in a group](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md#choose-a-radio-button-in-a-group)
- [Choose options in single and multiple select lists](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md#choose-options-in-single-and-multiple-select-lists)
- [Set sliders, dates, times, colours and editable text](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md#set-sliders-dates-times-colours-and-editable-text)
- [Submit a form and check what the backend received](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md#submit-a-form-and-check-what-the-backend-received)
- [Check a required field's error message](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md#check-a-required-fields-error-message)
- [Reset a form](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md#reset-a-form)
- [Type keys, chords and text into a field](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md#type-keys-chords-and-text-into-a-field)
- [Send key chords and hold keys like a game player](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md#send-key-chords-and-hold-keys-like-a-game-player)
- [Use the page's selector shortcuts](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md#use-the-pages-selector-shortcuts)
- [Press, release and click the mouse at exact positions](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md#press-release-and-click-the-mouse-at-exact-positions)
- [Move the mouse continuously and turn the wheel](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md#move-the-mouse-continuously-and-turn-the-wheel)
- [Drag and drop with HTML5 drag and drop](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md#drag-and-drop-with-html5-drag-and-drop)
- [Drag a slider with the pointer](BLUEPRINTS-PlayTest-FormsKeyboardAndPointer.md#drag-a-slider-with-the-pointer)

### PlayTest-DialogsFilesAndPopups

- [Answer alert, confirm and prompt dialogs](BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md#answer-alert-confirm-and-prompt-dialogs)
- [Rely on the default answer when no handler is attached](BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md#rely-on-the-default-answer-when-no-handler-is-attached)
- [Test a warning before leaving the page](BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md#test-a-warning-before-leaving-the-page)
- [Test the page's own modal dialog, menu and tabs](BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md#test-the-pages-own-modal-dialog-menu-and-tabs)
- [Upload files from memory or from disk](BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md#upload-files-from-memory-or-from-disk)
- [Answer a file chooser the page opens](BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md#answer-a-file-chooser-the-page-opens)
- [Check a download's name and content](BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md#check-a-downloads-name-and-content)
- [Use the clipboard from a test](BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md#use-the-clipboard-from-a-test)
- [Follow a popup or a new tab](BLUEPRINTS-PlayTest-DialogsFilesAndPopups.md#follow-a-popup-or-a-new-tab)

### PlayTest-NetworkAndRealTime

- [Wait for a backend response and read it](BLUEPRINTS-PlayTest-NetworkAndRealTime.md#wait-for-a-backend-response-and-read-it)
- [Inspect a request's method, body and headers](BLUEPRINTS-PlayTest-NetworkAndRealTime.md#inspect-a-requests-method-body-and-headers)
- [Treat an HTTP error status as a response](BLUEPRINTS-PlayTest-NetworkAndRealTime.md#treat-an-http-error-status-as-a-response)
- [Check a loading state while a slow call is under way](BLUEPRINTS-PlayTest-NetworkAndRealTime.md#check-a-loading-state-while-a-slow-call-is-under-way)
- [Start waiting before the action that causes the event](BLUEPRINTS-PlayTest-NetworkAndRealTime.md#start-waiting-before-the-action-that-causes-the-event)
- [Record every request and response of a page](BLUEPRINTS-PlayTest-NetworkAndRealTime.md#record-every-request-and-response-of-a-page)
- [Stub a backend call with a route](BLUEPRINTS-PlayTest-NetworkAndRealTime.md#stub-a-backend-call-with-a-route)
- [Abort a request and check the page's error path](BLUEPRINTS-PlayTest-NetworkAndRealTime.md#abort-a-request-and-check-the-pages-error-path)
- [Hold a request back to test the waiting state](BLUEPRINTS-PlayTest-NetworkAndRealTime.md#hold-a-request-back-to-test-the-waiting-state)
- [Route every call of a context and fall back for the rest](BLUEPRINTS-PlayTest-NetworkAndRealTime.md#route-every-call-of-a-context-and-fall-back-for-the-rest)
- [Continue a request with changed headers](BLUEPRINTS-PlayTest-NetworkAndRealTime.md#continue-a-request-with-changed-headers)
- [Add a header to every request, or take the context offline](BLUEPRINTS-PlayTest-NetworkAndRealTime.md#add-a-header-to-every-request-or-take-the-context-offline)
- [Watch console messages and uncaught page errors](BLUEPRINTS-PlayTest-NetworkAndRealTime.md#watch-console-messages-and-uncaught-page-errors)
- [Observe WebSocket frames](BLUEPRINTS-PlayTest-NetworkAndRealTime.md#observe-websocket-frames)
- [Test live updates between two signed-in users](BLUEPRINTS-PlayTest-NetworkAndRealTime.md#test-live-updates-between-two-signed-in-users)

### PlayTest-StateAndEnvironment

- [Sign in through the page and check a refused sign-in](BLUEPRINTS-PlayTest-StateAndEnvironment.md#sign-in-through-the-page-and-check-a-refused-sign-in)
- [Check that a preference survives a reload](BLUEPRINTS-PlayTest-StateAndEnvironment.md#check-that-a-preference-survives-a-reload)
- [Read, add and clear cookies](BLUEPRINTS-PlayTest-StateAndEnvironment.md#read-add-and-clear-cookies)
- [Start a new context from a saved sign-in state](BLUEPRINTS-PlayTest-StateAndEnvironment.md#start-a-new-context-from-a-saved-sign-in-state)
- [Check the fixed viewport, scale and colour scheme](BLUEPRINTS-PlayTest-StateAndEnvironment.md#check-the-fixed-viewport-scale-and-colour-scheme)
- [Switch the page to the dark colour scheme](BLUEPRINTS-PlayTest-StateAndEnvironment.md#switch-the-page-to-the-dark-colour-scheme)
- [Give a context its own language, time zone and permissions](BLUEPRINTS-PlayTest-StateAndEnvironment.md#give-a-context-its-own-language-time-zone-and-permissions)
- [Evaluate an expression in the page](BLUEPRINTS-PlayTest-StateAndEnvironment.md#evaluate-an-expression-in-the-page)

### PlayTest-CanvasAudioAndEvidence

- [Test a canvas page through the state it publishes](BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md#test-a-canvas-page-through-the-state-it-publishes)
- [Measure a canvas picture with PixelStats](BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md#measure-a-canvas-picture-with-pixelstats)
- [Require a WebGPU adapter, or test the fallback](BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md#require-a-webgpu-adapter-or-test-the-fallback)
- [Test a page that plays sound](BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md#test-a-page-that-plays-sound)
- [Observe a page's audio context](BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md#observe-a-pages-audio-context)
- [Take screenshots of the page, the whole page, an element or an area](BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md#take-screenshots-of-the-page-the-whole-page-an-element-or-an-area)
- [Measure a whole page screenshot statistically](BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md#measure-a-whole-page-screenshot-statistically)
- [Read the evidence a failing test leaves](BLUEPRINTS-PlayTest-CanvasAudioAndEvidence.md#read-the-evidence-a-failing-test-leaves)

### PlayTest-MakingPagesTestable

- [Give every control a native role, an accessible name and a test id](BLUEPRINTS-PlayTest-MakingPagesTestable.md#give-every-control-a-native-role-an-accessible-name-and-a-test-id)
- [Frame every page with its browser title, one level-1 heading and a description](BLUEPRINTS-PlayTest-MakingPagesTestable.md#frame-every-page-with-its-browser-title-one-level-1-heading-and-a-description)
- [Drive the navigation, its test ids and the home page from one table](BLUEPRINTS-PlayTest-MakingPagesTestable.md#drive-the-navigation-its-test-ids-and-the-home-page-from-one-table)
- [Write what happened on a page into a status line and an event log](BLUEPRINTS-PlayTest-MakingPagesTestable.md#write-what-happened-on-a-page-into-a-status-line-and-an-event-log)
- [Count pointer moves in a read-out instead of the log](BLUEPRINTS-PlayTest-MakingPagesTestable.md#count-pointer-moves-in-a-read-out-instead-of-the-log)
- [Show who is signed in where every test can read it](BLUEPRINTS-PlayTest-MakingPagesTestable.md#show-who-is-signed-in-where-every-test-can-read-it)
- [Show a page's loading as text and say when everything is in](BLUEPRINTS-PlayTest-MakingPagesTestable.md#show-a-pages-loading-as-text-and-say-when-everything-is-in)
- [Say on a page opened in a new tab who opened it](BLUEPRINTS-PlayTest-MakingPagesTestable.md#say-on-a-page-opened-in-a-new-tab-who-opened-it)
- [Publish a canvas's state as attributes on the canvas element](BLUEPRINTS-PlayTest-MakingPagesTestable.md#publish-a-canvass-state-as-attributes-on-the-canvas-element)
- [Give a feature's fallback a test id and a data-state too](BLUEPRINTS-PlayTest-MakingPagesTestable.md#give-a-features-fallback-a-test-id-and-a-data-state-too)
- [Show the state of a browser audio context as text](BLUEPRINTS-PlayTest-MakingPagesTestable.md#show-the-state-of-a-browser-audio-context-as-text)
- [Build controls that are ready only after a moment, to exercise waiting](BLUEPRINTS-PlayTest-MakingPagesTestable.md#build-controls-that-are-ready-only-after-a-moment-to-exercise-waiting)
- [Answer from the backend slowly, with a failure, or with known headers, on purpose](BLUEPRINTS-PlayTest-MakingPagesTestable.md#answer-from-the-backend-slowly-with-a-failure-or-with-known-headers-on-purpose)
- [Echo what the backend received so a test can compare it field by field](BLUEPRINTS-PlayTest-MakingPagesTestable.md#echo-what-the-backend-received-so-a-test-can-compare-it-field-by-field)
- [Keep everything the backend remembers in one singleton a test can read and clear](BLUEPRINTS-PlayTest-MakingPagesTestable.md#keep-everything-the-backend-remembers-in-one-singleton-a-test-can-read-and-clear)
- [Expose state and reset endpoints for a test that runs the backend in another process](BLUEPRINTS-PlayTest-MakingPagesTestable.md#expose-state-and-reset-endpoints-for-a-test-that-runs-the-backend-in-another-process)
- [Give the tests fixed demonstration users](BLUEPRINTS-PlayTest-MakingPagesTestable.md#give-the-tests-fixed-demonstration-users)

### ApplicationStructure

- [Set up the platform and ask who is signed in, in the root component](BLUEPRINTS-ApplicationStructure.md#set-up-the-platform-and-ask-who-is-signed-in-in-the-root-component)
- [Name the application and the page title for dx](BLUEPRINTS-ApplicationStructure.md#name-the-application-and-the-page-title-for-dx)
- [Load the generated stylesheet from the root component](BLUEPRINTS-ApplicationStructure.md#load-the-generated-stylesheet-from-the-root-component)
- [List exactly the web-sys features the pages use](BLUEPRINTS-ApplicationStructure.md#list-exactly-the-web-sys-features-the-pages-use)
- [Collect the application's browser helpers in one module](BLUEPRINTS-ApplicationStructure.md#collect-the-applications-browser-helpers-in-one-module)
- [Declare the pages in one Route enum with one layout and a not-found page](BLUEPRINTS-ApplicationStructure.md#declare-the-pages-in-one-route-enum-with-one-layout-and-a-not-found-page)
- [Keep the query string a page was opened with](BLUEPRINTS-ApplicationStructure.md#keep-the-query-string-a-page-was-opened-with)
- [Send the browser on to another page by itself](BLUEPRINTS-ApplicationStructure.md#send-the-browser-on-to-another-page-by-itself)
- [Put a rule that no utility class can express in tailwind.css](BLUEPRINTS-ApplicationStructure.md#put-a-rule-that-no-utility-class-can-express-in-tailwindcss)
- [Change one value at run time without a style attribute](BLUEPRINTS-ApplicationStructure.md#change-one-value-at-run-time-without-a-style-attribute)
- [Follow the visitor's light or dark setting with dark: variants](BLUEPRINTS-ApplicationStructure.md#follow-the-visitors-light-or-dark-setting-with-dark-variants)
- [Lay out for screen size and orientation with variants alone](BLUEPRINTS-ApplicationStructure.md#lay-out-for-screen-size-and-orientation-with-variants-alone)

### ControlsAndBrowserBehaviours

- [Bind text, email, password, number and multi-line inputs to signals](BLUEPRINTS-ControlsAndBrowserBehaviours.md#bind-text-email-password-number-and-multi-line-inputs-to-signals)
- [Show a required-field message the browser and a screen reader both know about](BLUEPRINTS-ControlsAndBrowserBehaviours.md#show-a-required-field-message-the-browser-and-a-screen-reader-both-know-about)
- [Reset a form whose state lives in signals](BLUEPRINTS-ControlsAndBrowserBehaviours.md#reset-a-form-whose-state-lives-in-signals)
- [Make an editable text area out of a contenteditable element](BLUEPRINTS-ControlsAndBrowserBehaviours.md#make-an-editable-text-area-out-of-a-contenteditable-element)
- [Use a checkbox, and set its indeterminate state from code](BLUEPRINTS-ControlsAndBrowserBehaviours.md#use-a-checkbox-and-set-its-indeterminate-state-from-code)
- [Group radio buttons in a fieldset with a legend](BLUEPRINTS-ControlsAndBrowserBehaviours.md#group-radio-buttons-in-a-fieldset-with-a-legend)
- [Use a single select and a multiple select](BLUEPRINTS-ControlsAndBrowserBehaviours.md#use-a-single-select-and-a-multiple-select)
- [Use a range slider with its value shown beside it](BLUEPRINTS-ControlsAndBrowserBehaviours.md#use-a-range-slider-with-its-value-shown-beside-it)
- [Use date, time and colour inputs](BLUEPRINTS-ControlsAndBrowserBehaviours.md#use-date-time-and-colour-inputs)
- [Show a counter in an output element](BLUEPRINTS-ControlsAndBrowserBehaviours.md#show-a-counter-in-an-output-element)
- [Handle double-click, right-click, hover and focus on ordinary controls](BLUEPRINTS-ControlsAndBrowserBehaviours.md#handle-double-click-right-click-hover-and-focus-on-ordinary-controls)
- [Read the modifier keys held during a click](BLUEPRINTS-ControlsAndBrowserBehaviours.md#read-the-modifier-keys-held-during-a-click)
- [Put controls far down the page and inside a scrolling box](BLUEPRINTS-ControlsAndBrowserBehaviours.md#put-controls-far-down-the-page-and-inside-a-scrolling-box)
- [Read the mouse wheel and a box's scrolling](BLUEPRINTS-ControlsAndBrowserBehaviours.md#read-the-mouse-wheel-and-a-boxs-scrolling)
- [Log key events with their chord, code and auto-repeat](BLUEPRINTS-ControlsAndBrowserBehaviours.md#log-key-events-with-their-chord-code-and-auto-repeat)
- [Make a focusable area that takes keys](BLUEPRINTS-ControlsAndBrowserBehaviours.md#make-a-focusable-area-that-takes-keys)
- [Build a slider dragged with pointer events and stepped with the keys](BLUEPRINTS-ControlsAndBrowserBehaviours.md#build-a-slider-dragged-with-pointer-events-and-stepped-with-the-keys)
- [Drag items onto drop zones with HTML5 drag and drop](BLUEPRINTS-ControlsAndBrowserBehaviours.md#drag-items-onto-drop-zones-with-html5-drag-and-drop)
- [Handle touch events on an element](BLUEPRINTS-ControlsAndBrowserBehaviours.md#handle-touch-events-on-an-element)
- [Open a modal dialog with the dialog element](BLUEPRINTS-ControlsAndBrowserBehaviours.md#open-a-modal-dialog-with-the-dialog-element)
- [Build an accessible menu button with keyboard navigation](BLUEPRINTS-ControlsAndBrowserBehaviours.md#build-an-accessible-menu-button-with-keyboard-navigation)
- [Build tabs with roving focus and the arrow keys](BLUEPRINTS-ControlsAndBrowserBehaviours.md#build-tabs-with-roving-focus-and-the-arrow-keys)
- [Label inputs four ways](BLUEPRINTS-ControlsAndBrowserBehaviours.md#label-inputs-four-ways)
- [Use placeholder, alternative text, title, test id and CSS hooks](BLUEPRINTS-ControlsAndBrowserBehaviours.md#use-placeholder-alternative-text-title-test-id-and-css-hooks)
- [Hide an element in each of the usual ways](BLUEPRINTS-ControlsAndBrowserBehaviours.md#hide-an-element-in-each-of-the-usual-ways)
- [Mark up lists, tables and heading levels for role queries](BLUEPRINTS-ControlsAndBrowserBehaviours.md#mark-up-lists-tables-and-heading-levels-for-role-queries)
- [Show the browser's alert, confirm and prompt from Rust](BLUEPRINTS-ControlsAndBrowserBehaviours.md#show-the-browsers-alert-confirm-and-prompt-from-rust)
- [Warn before the page is left, and take the warning off again](BLUEPRINTS-ControlsAndBrowserBehaviours.md#warn-before-the-page-is-left-and-take-the-warning-off-again)
- [Open another page in a new tab with a link or window.open](BLUEPRINTS-ControlsAndBrowserBehaviours.md#open-another-page-in-a-new-tab-with-a-link-or-windowopen)
- [Open a file chooser from code](BLUEPRINTS-ControlsAndBrowserBehaviours.md#open-a-file-chooser-from-code)
- [Write and read the clipboard from Rust](BLUEPRINTS-ControlsAndBrowserBehaviours.md#write-and-read-the-clipboard-from-rust)
- [Notice copy, cut and paste in a field](BLUEPRINTS-ControlsAndBrowserBehaviours.md#notice-copy-cut-and-paste-in-a-field)
- [Keep a preference in localStorage](BLUEPRINTS-ControlsAndBrowserBehaviours.md#keep-a-preference-in-localstorage)
- [Set and read a cookie from the page](BLUEPRINTS-ControlsAndBrowserBehaviours.md#set-and-read-a-cookie-from-the-page)
- [Read the viewport, orientation and colour scheme, and follow their changes](BLUEPRINTS-ControlsAndBrowserBehaviours.md#read-the-viewport-orientation-and-colour-scheme-and-follow-their-changes)
- [Read the language and time zone, and format an instant in them](BLUEPRINTS-ControlsAndBrowserBehaviours.md#read-the-language-and-time-zone-and-format-an-instant-in-them)
- [Query the state of a browser permission](BLUEPRINTS-ControlsAndBrowserBehaviours.md#query-the-state-of-a-browser-permission)
- [Run a browser callback inside the application's Dioxus runtime](BLUEPRINTS-ControlsAndBrowserBehaviours.md#run-a-browser-callback-inside-the-applications-dioxus-runtime)
- [Open a raw WebSocket from Rust and keep its handlers alive](BLUEPRINTS-ControlsAndBrowserBehaviours.md#open-a-raw-websocket-from-rust-and-keep-its-handlers-alive)
- [Write to the browser console at each level](BLUEPRINTS-ControlsAndBrowserBehaviours.md#write-to-the-browser-console-at-each-level)
- [Send a panic's message to the console](BLUEPRINTS-ControlsAndBrowserBehaviours.md#send-a-panics-message-to-the-console)
- [Throw an uncaught error without stopping the application](BLUEPRINTS-ControlsAndBrowserBehaviours.md#throw-an-uncaught-error-without-stopping-the-application)
- [Draw on a 2D canvas from Rust](BLUEPRINTS-ControlsAndBrowserBehaviours.md#draw-on-a-2d-canvas-from-rust)
- [Draw a still WebGPU picture with a fallback where WebGPU is missing](BLUEPRINTS-ControlsAndBrowserBehaviours.md#draw-a-still-webgpu-picture-with-a-fallback-where-webgpu-is-missing)
- [Play a tone with plain Web Audio and close it when the page goes](BLUEPRINTS-ControlsAndBrowserBehaviours.md#play-a-tone-with-plain-web-audio-and-close-it-when-the-page-goes)
- [Make an open shadow root from Rust](BLUEPRINTS-ControlsAndBrowserBehaviours.md#make-an-open-shadow-root-from-rust)

### BackendAndBuild

- [Let the build program register crate bundles and offer check, generate, build, run and serve](BLUEPRINTS-BackendAndBuild.md#let-the-build-program-register-crate-bundles-and-offer-check-generate-build-run-and-serve)
- [Find the site's folder from the build program wherever it runs](BLUEPRINTS-BackendAndBuild.md#find-the-sites-folder-from-the-build-program-wherever-it-runs)
- [Reference the FrontendBuilder, an add-in package and the host tools in the build program](BLUEPRINTS-BackendAndBuild.md#reference-the-frontendbuilder-an-add-in-package-and-the-host-tools-in-the-build-program)
- [Let the build program run on a newer .NET than it targets](BLUEPRINTS-BackendAndBuild.md#let-the-build-program-run-on-a-newer-net-than-it-targets)
- [Keep the backend project serving exactly the built frontend](BLUEPRINTS-BackendAndBuild.md#keep-the-backend-project-serving-exactly-the-built-frontend)
- [Give a sample its own solution and global.json](BLUEPRINTS-BackendAndBuild.md#give-a-sample-its-own-solution-and-globaljson)
- [Know what the FrontendBuilder writes into .cargo](BLUEPRINTS-BackendAndBuild.md#know-what-the-frontendbuilder-writes-into-cargo)
- [Set the frontend's release profile and leave strip out](BLUEPRINTS-BackendAndBuild.md#set-the-frontends-release-profile-and-leave-strip-out)
- [Configure cookie authentication to answer 401 instead of redirecting](BLUEPRINTS-BackendAndBuild.md#configure-cookie-authentication-to-answer-401-instead-of-redirecting)
- [Make the one set-up call the backend's declarations generate](BLUEPRINTS-BackendAndBuild.md#make-the-one-set-up-call-the-backends-declarations-generate)
- [Sign in with a cookie session and tell the hubs](BLUEPRINTS-BackendAndBuild.md#sign-in-with-a-cookie-session-and-tell-the-hubs)
- [Answer one JSON model from a GET action](BLUEPRINTS-BackendAndBuild.md#answer-one-json-model-from-a-get-action)
- [Make a query value optional with a default value](BLUEPRINTS-BackendAndBuild.md#make-a-query-value-optional-with-a-default-value)
- [Send a request body and read the answer](BLUEPRINTS-BackendAndBuild.md#send-a-request-body-and-read-the-answer)
- [Submit a form through the generated client and show the answer](BLUEPRINTS-BackendAndBuild.md#submit-a-form-through-the-generated-client-and-show-the-answer)
- [Answer a dictionary and read it as a BTreeMap](BLUEPRINTS-BackendAndBuild.md#answer-a-dictionary-and-read-it-as-a-btreemap)
- [Answer an optional nested model](BLUEPRINTS-BackendAndBuild.md#answer-an-optional-nested-model)
- [Answer a failure with the standard problem body and show it](BLUEPRINTS-BackendAndBuild.md#answer-a-failure-with-the-standard-problem-body-and-show-it)
- [Show a validation answer beside each field](BLUEPRINTS-BackendAndBuild.md#show-a-validation-answer-beside-each-field)
- [Choose files and upload them as base64 inside a JSON body](BLUEPRINTS-BackendAndBuild.md#choose-files-and-upload-them-as-base64-inside-a-json-body)
- [Offer downloads: an attachment, a download link, and one that starts later](BLUEPRINTS-BackendAndBuild.md#offer-downloads-an-attachment-a-download-link-and-one-that-starts-later)
- [Broadcast from a hub call and answer the caller too](BLUEPRINTS-BackendAndBuild.md#broadcast-from-a-hub-call-and-answer-the-caller-too)
- [Connect to a typed SignalR hub from a page and show every message](BLUEPRINTS-BackendAndBuild.md#connect-to-a-typed-signalr-hub-from-a-page-and-show-every-message)
- [Serve a raw WebSocket from the backend with an Origin check](BLUEPRINTS-BackendAndBuild.md#serve-a-raw-websocket-from-the-backend-with-an-origin-check)
