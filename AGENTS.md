<!-- Version: 1.1.0 -->

# AGENTS.md

## Project overview

BreakwaterTool is a C# mod for Cities: Skylines II.
A mod has two halves talking over cohtml bindings: the C# logic in `BreakwaterTool`, running as ECS systems in the game's world, and the React UI in `BreakwaterTool/UI/src`, hooking onto the game's own React UI.

## Standing goals

Four bars every change is held to, in a review as much as in the work:

- **Exemplary UI/UX**: the tool and its panel read as part of the game; drawing, picking and editing work the way the game's own tools do, every panel element is reachable and operable from the keyboard, and all of it is intuitive: nothing a player has to learn. When a change can be verified by driving the running UI, it is.
- **Exemplary performance**: a gesture never hitches, a breakwater is laid again as the player lets go, and the tool and its stones cost nothing idle. Measure in the running game before claiming a cost, and resolve a reflection lookup once, at load, never per call.
- **Exemplary robustness**: Anarchy is foreign code, and the stones depend on it. A bridge that is missing or has changed, a stone it skips, or a call that throws is isolated and logged once with Anarchy's version; the tool then lays nothing rather than unprotected stones, and the rest keeps working. Anarchy and the game update under the mod.
- **Exemplary code shape**: the code reads as if built for each change from the start. What is in the way is rewritten or removed, never wrapped, and a compatibility path stays only where a released save or the public API obliges it.

## Tech stack

- [mise-en-place](https://mise.jdx.dev): manages dev tools, env vars, and tasks for this repo.
- C# 14 on `net48`, built with the CS2 modding toolchain; the off-engine tests are xUnit v3 on .NET 10, the in-game scenarios run in the game's own test framework.
- React 18 and TypeScript with SCSS modules, bundled, packaged and tested with bun (`BreakwaterTool/UI/build.ts`), formatted with `bun fmt` on an oxfmt configuration, and linted with oxlint.
- The UI runs in Coherent Gameface (cohtml), not a browser: web features can be missing or behave differently, so check the `gameface` skill before relying on one.
- The csmodding plugins are a prerequisite: `coherent-gameface` (the `gameface` skills and the `game_*` MCP tools), `cs2-modding`, and `unity-devtools`. When any of them is missing from a session that touches the game, the UI, or the decompile, stop before starting work and ask the user to load it.

## Project settings

C#, same in `BreakwaterTool` and `BreakwaterTool.Tests` (`Directory.Build.props` and `Directory.Build.targets`):

- `LangVersion` 14, overriding the toolchain's 9.0. The mod targets `net48`, PolySharp polyfilling what it lacks; the tests target `net10.0`.
- `Nullable` and `TreatWarningsAsErrors` enabled: fix a warning or suppress it inline with a justification.
  The game's assemblies carry no nullable annotations: before using a game API new to the code, check in the decompile whether each reference it returns can be null.
- `ImplicitUsings` off: write every `using` explicitly.
- Every build fails on a `:warning` IDE rule of `.editorconfig` (`EnforceCodeStyleInBuild`).
- Never `ConfigureAwait(false)`: continuations touch ECS and cohtml bindings, so awaits resume on Unity's main thread.

TypeScript, one root `tsconfig.json` covering `BreakwaterTool/UI` and `scripts`:

- TypeScript 7, tsconfig strictest, minus `noPropertyAccessFromIndexSignature`.
- `verbatimModuleSyntax` off, `isolatedModules` on.
- The bundle runs in Coherent Gameface; tests and scripts run under bun, the UI tests with happy-dom.

## Repository structure

- `BreakwaterTool`: the mod's C# project. `Mod.cs` and `Settings.cs` are its entry point and settings.
  - `Systems`: ECS systems, the UI systems among them, which own the C# side of the bindings.
  - `Breakwaters`: the feature's ECS side; its systems live here, not in `Systems`.
  - `Layout`: engine-free, with `ILayoutHost` as its only door to the game.
  - `Gestures`: the tool's drawing and editing rules, engine-free: pointer events in, edits out.
  - `Protection`: everything that stamps or converts a stone's protection.
  - `Logging`: the mod-owned logging seam (`IModLog` + `ModLog`, reached through `Mod.Log`), testable off-engine.
  - `Reflection`: accessors reaching into private game internals by reflection.
  - `Utils`: helpers and extensions (localization, input bindings).
  - `Scenarios`: the in-game test scenarios, compiled in Debug only; `ProgressOverlay` draws their progress panel.
  - `Locales`: one JSON per game locale, `en-US.json` the source.
  - `Properties`: the Paradox Mods publish configuration, its profiles and images; `ChangeLog.md` and `LongDescription.md` beside the csproj are the sources the build copies into it.
- `BreakwaterTool/UI/src`: the React frontend. `utils/bindings` is the typed C#↔TS binding facade, one module per binding group; `vanilla-modules` holds typed stubs for game UI internals; `components` the shared components; `testing` the UI test harness. UI tests are colocated `*.test.ts` / `*.test.tsx` files.
- `BreakwaterTool/UI/cs2-types`: the game's own `cs2/*` type declarations, copied as they are. Copy them again after a game update, never edit them by hand.
- `BreakwaterTool.Tests`: the off-engine C# tests, with the native-call shim (`Shim`) and the float64 pass (`Float64`).
- `scripts`: bun scripts behind mise tasks, their tests colocated.
- `docs/agents`: `dependency-updates.md`, the packages a sweep left behind and why; `cantrips-loop.md`, where the cantrips skills keep their specs and tickets.

## Commands

- `mise build`: Build and deploy the whole mod, C# and UI both (the csproj runs `build:ui` itself). The game must be closed, since it holds the deployed assembly open. Anything outside `UI/src` needs this, locale files included. A compile check with the game open (`dotnet build -t:Compile`) writes `obj/Debug/net48/BreakwaterTool.dll` without the embedded ground patches, which the next incremental `mise build` deploys ("The patch <site> is not a resource of the assembly"): delete that DLL after.
- `mise build:ui`: Build the UI alone and deploy it to the game's Mods folder. This is the one to run while iterating with the game open: reload the UI afterwards and the change is live.
- `mise build:css-types`: Regenerate the gitignored `*.module.scss.d.ts` files. `mise check` and `mise fix` run this automatically.
- `mise check:agents`: Verify type checking, linting, and formatting read-only, with optimized output. Writes nothing.
- `mise check:agents:tsc`: Only type-checks the code, optimized output.
- `mise check:agents:oxlint`: Only lints the code, optimized output.
- `mise fix`: Apply the auto-fixes in place (oxlint `--fix`, oxfmt, then the C# cleanup of `fix:cs`).
- `mise fix:cs`: Format the C# code in place with jb (ReSharper) cleanupcode. There is no read-only C# formatting check; the build gates the IDE rules.
  Run it right before each commit that touches C#, and only then, as it is slow. Files it reformats outside your change go in their own `style` commit. Edit no C# file while it runs: it writes each file back as it read it at its start.
- `mise dev`: Watch and rebuild the UI (bundle and CSS module types) on change.
- `mise test`: Run the off-engine C#, UI and scripts tests.
- `mise test:cs`: Run the C# tests, in a float32 pass then a float64 pass. Always run them this way, never with a bare `dotnet test` or the IDE: those build the mod in full, post-processed and deployed, which fails while the game holds the DLL, and run the float32 pass alone. `mise test:cs:float32` and `mise test:cs:float64` run one pass, a test filter appended.
- `mise test:ui`: Run the UI tests.
- `mise setup:linux`: Install the modding toolchain on Linux, where the in-game installer cannot run. Idempotent, rerun it after a game update; the game must be closed.
- `mise l10n:pull`: Preview Crowdin's current translations of the source keys added or changed since `--base`, or of every key with `--all`; `--write` puts them into the files. Needs `CROWDIN_PROJECT_ID` and `CROWDIN_PERSONAL_TOKEN`.
- `mise l10n:push`: Preview which locale-file edits would be pushed to Crowdin; `--push` writes them, which the Boundaries below gate. Needs `CROWDIN_PROJECT_ID` and `CROWDIN_PERSONAL_TOKEN`.
- `mise images:optimize`: Shrink the Paradox Mods images in `BreakwaterTool/Properties`, previews quantized by pngquant, everything recompressed by oxipng. Rerunning changes no pixel.
- `mise publish:page`: Push `PublishConfiguration.xml` to the Paradox Mods page (description, tags, thumbnail, screenshots) without shipping a version; runs `images:optimize` first.
- `mise publish`: Build in Release and publish a new version on Paradox Mods.
- `mise dev:deps-upgrade`: Upgrade the tools and packages interactively; record a package left behind in `docs/agents/dependency-updates.md`.

Run `mise tasks` to see the full shortcut list; append arguments freely, mise passes them through (ex. `mise some:task --some-arg`).
Do NOT use npx to run commands; prefer mise shortcuts, or bun/bunx when no shortcut exists.

Always run the appropriate check/test commands after changes, at the end of the editing session rather than mid-flight.

## Glossary

- **Vanilla**: the unmodded game's own code and UI (`vanilla-modules`, `vanilla-vars.scss`).
- **Debug entry point**: a Debug-only static member an agent calls from the unity eval to run a C# action or read its state.

## End-to-end contract

One agent builds a feature and verifies it in the running game, so every feature exposes what that takes:

- Every C# action has a Debug entry point, `#if DEBUG` and static, callable from the unity eval, and the state it changes is readable from there too. A system's Debug entry points sit in a `<System>.Debug.cs` partial, as `BreakwaterSystem.Debug.cs` does.
- Every interactive UI element carries a stable class from its stylesheet, which an agent or a test selects by its prefixed BEM name with the hash left out: `[class*="bwt-<block>-<element>_"]`. No test ids.
- Every UI↔C# path is a named binding, declared in a `utils/bindings` module on the TS side and in a UI system on the C# side.
- A behaviour of the game a feature relies on or works around, which a game update can change with no build error and no logged failure, is pinned by a test that turns red when it does, its failure message saying what to change: an off-engine test where the game's assemblies or files show the behaviour, a scenario otherwise. A check that nothing happened carries its control, the same input where it does happen. The candidates are listed before they are written, each with what turns it red and what it costs, and a `cantrips:deputy`, the session's or a fresh one, weighs each one's value against the complexity it adds, in rounds: its verdicts are applied and it judges again, until a round keeps every test as it stands.
- A defect found on a player's city is tested as the smallest synthetic case that breaks the rule, never as that city.
- A feature is done when an agent has driven it in the running game (the unity eval for C#, the gameface `game_*` tools for the UI, the `cs2-dev` tools around both) and pinned what is stable as an in-game scenario or a UI test.

Drive the running game yourself to verify a change, during a review or simplify pass as much as during the work itself.
The `cs2-dev` tools restart the game and read its logs, `mod` set to `BreakwaterTool`: read the `cs2-modding` skill's game cycle before the first call.
The mod logs to `Logs/BreakwaterTool.log` in the game's user data folder, and `mise build` deploys it to `BreakwaterTool/` in the local Mods folder.
When the game's debugger port (unity) or its UI debugging port (gameface) is unavailable, the `cs2-modding-setup` skill sets them up.

## Save safety

A save outlives the mod: what the mod writes into one stays harmless with the mod removed, and readable by every later release.

- **Removal**: with the mod removed, a save it wrote loads with no error dialog, the objects it laid stay as they were, and its own components drop out silently.
- **Format**: every serialized type of the mod writes its format version first, the game versioning no mod data, and reads every version a release has written. A change of format is a major version of the mod.
- **Identity**: a save names a serialized type by its assembly-qualified name. Once released, its namespace, name and assembly stay fixed; a rename carries `[FormerlySerializedAs]` with the old name.
- **Proof**: a change to a serialized type, or to the entities a save keeps, is done when the running game has shown both loads: a save written with the mod, loaded without it, and a save written by the previous release, loaded by the new build.

## Guidelines

- Fix a layout defect by a rule that holds on every outline, or leave it; never by a case fitted to one site or picture. A defect left is recorded as a limit, by its cause, in `docs/solutions/layout-dead-ends.md`.
- Build UI from the game's own components and chrome: the `cs2/ui` exports, and the components and class modules the game does not export, reached through `utils/vanilla-modules.ts` with a typed stub under `vanilla-modules` added on demand (its module path from the `cs2-modding-ui` skill). Write custom SCSS only for what vanilla cannot express, so the mod looks native and follows the game's restyles.
- Every C#↔TS binding goes through a `BreakwaterTool/UI/src/utils/bindings` module, which owns its `const GROUP`, keeps its `bindValue`/`trigger` calls private, and exports typed hooks and command functions. Components call those, never raw `bindValue`/`trigger`.
- Create value bindings with `lazyBindValue` (not eager `bindValue`) so that importing a module or component does not instantiate engine bindings; call the returned accessor inside the hook, e.g. `useValue(foo$())`.
- A type's outbound UI wire format lives in a `BreakwaterTool/Utils/Writers` writer. A writer whose properties vary between writes encodes which are present in its `TypeBegin` name: cohtml caches one shape per type name and crashes the game on another (`gameface` skill, data binding).
- One `*.module.scss` per component file, colocated with its `*.tsx`, class names following the BEM-derived convention in `.claude/rules/css-modules-bem.md`.
- Every layout length is in `rem` or `em`, which scale with the viewport: `px` is only correct at 1920 wide, where `1rem` happens to equal `1px`, and drifts both ways at every other resolution.
- SCSS reaches a vanilla color only through its `vanilla.$…` variable in `BreakwaterTool/UI/src/vanilla-vars.scss`, never a raw `var(--…)` nor its value copied as a literal: add a missing one there with its latest known value in a trailing comment, so a game update that moves a color shows in one file. A tint is `color.change(vanilla.$…, $alpha: …)`, which Sass computes at build time: the variable it tints holds the literal value, its `var(--…)` in the comment.
- Tooltips come from `BreakwaterTool/UI/src/components/tooltip.tsx`, never from `cs2/ui`: the vanilla one silently drops `direction` and `alignment`, so every tooltip placed through it opens upwards.
- Focus keys are compared by value, so a plain string like `` `row-${id}` `` keeps a list row attached across re-renders, where a `FocusSymbol` memoized per row costs more for the same result.
- A `vanilla-modules` stub may declare more of the vanilla API than the mod calls today: its unused members are kept on purpose, for the next consumer.
- User-facing strings are localized: add their keys to `BreakwaterTool/Locales/en-US.json`. Every change to `en-US.json`, a key added, removed or reworded, is ported to the other 11 locale files in the same change, through the `bwt-translate` skill.
- A key binding's rebinding dialog reads its title and the mod's name under keys of their own, which `LocaleLoader.ListAliases` fills from the binding's option label and the options section's name: a binding needs its option label in the locale files, never those keys. Strings the same in every locale and not for translators live in `LocaleLoader.ListCodeStrings`.
- With Crowdin set up, nothing moves between Crowdin and the repo but `mise l10n:push`, which carries the source and the repo's translations out, and `mise l10n:pull`, which brings volunteers' work in.
- The decompiled game source, the third-party mod corpus, and the readable copy of the game's UI bundle are machine-local: read their paths from `~/.cs2-modding/setup.md` instead of hardcoding them here. A missing key or a `(none)` value means that source does not exist.
- Reading that source settles what the engine does, never what it costs. Measure a claim about the running game before asserting one.
- A change made for performance carries one short comment opening on `[PERF]`, then its intent where the code does not show it and what the code used before, so no one restores the obvious form: the one place a comment speaks of replaced code. It names no caller, since callers move.
- The mod patches no game code. When a change cannot be made through systems, prefabs or bindings, follow the `cs2-modding` skill's working loop, which keeps Harmony for last.
- The toolchain's `CSII_*` variables are Windows user-scope environment variables, a scope Linux lacks: read one from the user scope with a process-environment fallback, the shape `BreakwaterTool.csproj` and `BreakwaterTool.Tests.csproj` use.
- The mod's version follows semantic versioning: a major is a change to the save's serialization format or an incompatible change to the mod's public .NET API, which other mods can call. Keep a member `internal` unless another mod is meant to call it.
- Commit messages follow [Conventional Commits](https://www.conventionalcommits.org): `<type>(<optional scope>): <summary>`, with the types `feat`, `fix`, `perf`, `refactor`, `test`, `docs`, `style`, `build`, `chore`. The release changelog is written from them.

## Boundaries

Never:

- Commit secrets, tokens, `.env` files, dumps, credentials (`CROWDIN_PERSONAL_TOKEN` belongs in the environment or `mise.local.toml`).
- Modify generated files unless the generation command was run.

Ask first before:

- Changing the bindings wire format shared with the UI.
- Changing what a released version writes into a save: a serialized type's fields, name, namespace or assembly.
- Running `mise l10n:push --push`. It writes to the shared Crowdin project, and the approvals it adds stamp a proofreading verdict volunteer translators see and cannot easily undo. Preview first, and keep `--base` to the commits you wrote: a base reaching back across a pull commit pushes volunteers' translations as though they were yours.
- Running `mise publish` or `mise publish:page`: both write to the live Paradox Mods page every player sees.

## Template origin

This mod was made from [Greenfield Mod Template](https://github.com/CitiesSkylinesModding/greenfield-mod-template).
`.template.json` records the template commit it was made from, the parts it kept, the template names it replaced, and where its skills and rules live; the update skill, run from a clone of the template, reads it.
A part this mod lacks may exist in its initial commit, `initialCommit` there, the template unmodified: `git ls-tree -r --name-only <initialCommit>` lists its files and `git show <initialCommit>:<path>` reads one, under the template names `names` maps to this mod's.
