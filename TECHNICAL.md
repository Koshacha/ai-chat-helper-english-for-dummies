# AI Chat Helper — Technical Documentation

This file contains implementation details, build instructions, and release information. See [README.md](README.md) for the user guide.

## Endpoint resolution

The OpenAI preset keeps `https://openai.com` as its visible default endpoint. When a request is sent, that address is normalized to `https://api.openai.com/v1/chat/completions`. In general:

- a bare host or base URL gets `/v1/chat/completions` (or `/chat/completions` when a path is already present);
- a URL that already ends in `/chat/completions` is used as-is.

The resolved address is always shown under the endpoint field in settings.

## Translation variants

- `Configuration.TranslationVariants` is a persisted `List<TranslationVariant>` (`Id`, `Label`, `Description`). Natural is not stored in the list and is always required; the list holds only extra variants. Its initializer creates one default entry with `Id = "short"`, `Label = "Short"`, and `DefaultPrompts.DefaultShortDescription`, so configs that lack the property get the default while an explicit `[]` (Natural only) stays empty after `Normalize()`.
- `Configuration` is version `2`. `Normalize()` migrates an existing `TranslateSystemPrompt` that exactly equals `DefaultPrompts.LegacyTranslateSystem` (the old built-in prompt with the hardcoded natural/short output block) to the new base `DefaultPrompts.TranslateSystem`. Customized prompts are preserved verbatim.
- `Normalize()` also sanitizes variant entries: it drops null entries, clamps the list to `Configuration.MaxExtraVariants` (8) while preserving order, null-coalesces labels/descriptions, and preserves valid unique IDs. Null/blank/reserved (`natural`, case-insensitive)/duplicate/invalid IDs get a fresh unique identifier produced by `Configuration.CreateUniqueVariantId` (`variant1`, `variant2`, ...), avoiding all IDs preserved in a first pass. User-visible labels and descriptions are stored and rendered verbatim; blank labels fall back to a localized generic label at render time.
- Only entries with non-blank descriptions are effective (`GetEffectiveTranslationVariants()`), but blank-description entries remain in the editable settings list. Effective entries become immutable `TranslationVariantSpec` snapshots passed into both `PromptBuilder` and `LlmRequest`, so an in-flight request keeps the definitions/labels from when it was sent even if settings change meanwhile.
- `DefaultPrompts` keeps the fixed `NaturalDescription` and `DefaultShortDescription` constants and `AskSystem` unchanged. `TranslateSystem` is now only the translation guidance; it contains no hardcoded output-format block.
- `PromptBuilder.BuildSystemPrompt` appends a generated `## Output Format` block in Translate mode after the base prompt and before Character Facts / Recent Chat Context. The block lists exactly the JSON string fields (`natural` with the fixed description, then each effective extra variant ID with its user description), requires returning only valid JSON with those exact fields, caps each variant at 250 characters, forbids line breaks, requires escaping quotes/backslashes, includes a generated shape-only example, and explicitly overrides any earlier output-format instructions. With no extras, only `natural` is listed. Ask mode is unchanged.
- `ConfigWindow` has a localized **Translation Variants** section after Prompts with a Name field, multiline Description, deferred Remove, and Add Variant disabled at the cap. Widgets are scoped by the stable internal variant ID so renaming a label does not change ImGui IDs; additions are saved immediately.

## Response parsing and results

- `ResponseParser.ParseTranslation(rawContent, extraVariantIds)` parses JSON objects case-insensitively. `natural` is required for a usable structured result; requested extra fields are matched by variant ID (case-insensitively), unknown keys are ignored, and missing/blank requested extras stay null without turning the result into a fallback.
- If no usable JSON with a non-blank `natural` exists, cleaned raw content (code fences stripped and trimmed) becomes the fallback natural text and `IsFallback` is true, preserving the old raw-fallback UI section. Empty content and error handling are unchanged.
- `AssistantResult.Variants` is an ordered `IReadOnlyList<TranslationVariantResult>` of `(Id, Label, Text)`: natural first with an ID of `natural` and the localized `NaturalLabel`, then the snapshotted configured extras in configured order with their snapshotted labels. `LlmClient` builds this list from the request snapshot and parser output.
- `MainWindow` history cards and `MiniBarWindow` render `AssistantResult.Variants` dynamically instead of hardcoding Short. Labels come from the snapshotted variant label (with a localized fallback if blank), missing text renders the localized empty-response label, copy keys are based on variant IDs, the first Mini Bar block keeps the close button, and the fallback/Ask/error paths, Mini Bar collapse, result timer, auto-hide, and localization are unchanged.
- The old fixed Short localization entries were removed; the localized empty-history hint no longer claims there are exactly two variants.

## Localization

- `Configuration.Language` is a persisted `UiLanguage` enum (`English` or `Russian`, default `English`). `Configuration.Normalize()` resets unknown values to English.
- `ILocalization` defines every plugin-owned user-facing string, including formatted status/error methods. `EnglishLocalization` and `RussianLocalization` both implement it, and `LocalizationCatalog.For(language)` selects the implementation. Because both catalogs are strongly typed, adding a string without translating it fails compilation instead of silently falling back.
- UI code reads `Plugin.Localization` while drawing, so changing the language updates MainWindow, ConfigWindow, MiniBarWindow, tooltips, buttons, hints, statuses, and plugin-generated validation/errors immediately. Window titles are rebuilt from localized text plus their stable `###` IDs, and command help messages are refreshed in place.
- `Windows/LanguageFlagSelector.cs` is a reusable widget that draws the UK flag and Russian tricolor with ImGui draw lists (no external images or emoji) and shows selected and hovered states.
- `EndpointResolver` returns an `EndpointResolutionError` code that is mapped to localized text by the UI/LLM client. `LlmClient.SendAsync` receives the active `ILocalization` for validation/network/timeout/API-failure messages, while API-returned error details are kept verbatim. `DefaultPrompts` and `PromptBuilder` stay English because they are AI prompt content, not UI.

## Mini Bar visibility

`Configuration.ShowMiniBar` stores the user's preference, while `MiniBarWindow.IsOpen` is the effective visibility. `Plugin.OnDraw` (subscribed to `UiBuilder.Draw` before `WindowSystem.Draw`) calls `UpdateCutsceneState()` and `UpdateWindowVisibility()` every UI frame, setting `MiniBarWindow.IsOpen` to `ShowMiniBar && IsInGameWorld` unless a cutscene is active with auto-collapse disabled. `IsInGameWorld` requires `IClientState.IsLoggedIn` and neither `ConditionFlag.BetweenAreas` nor `BetweenAreas51`, so the bar is hidden on menus, character selection, loading/zoning screens, and when logged out without modifying the saved preference. `SetMiniBarVisible` only updates and saves the preference and refreshes effective visibility, so enabling the bar outside the world shows it as soon as the player enters it.

## Mini Bar opacity

- `Configuration.MiniBarFocusedOpacity` and `Configuration.MiniBarUnfocusedOpacity` are persisted floats in `Configuration.MinMiniBarOpacity`..`Configuration.MaxMiniBarOpacity` (0..1), both defaulting to `1.0`. `Normalize()` clamps out-of-range values and resets NaN to the corresponding default.
- The Mini Bar settings section exposes both values as percentage sliders (0..100%) that save immediately, plus a hint clarifying that only the background changes while text, input, icons and buttons stay fully opaque.
- `MiniBarWindow.ApplyBackgroundOpacity()` runs from `Update()` and `Draw()` each frame and sets Dalamud's `Window.BgAlpha` from the focused or unfocused value based on `IsFocused`, so focus, setting, collapse and cutscene auto-collapse changes apply live in both expanded and collapsed states without reopening the window.

## Mini Bar cutscene auto-collapse

- `Configuration.AutoCollapseMiniBarInCutscene` is a persisted bool defaulting to `false`, shown as a localized checkbox and hint in the Mini Bar settings section.
- To let the Mini Bar's arrow stay visible during a cutscene when this option is enabled, `Plugin` sets `PluginInterface.UiBuilder.DisableCutsceneUiHide = true` and resets it to `false` on `Dispose`. Because Dalamud's automatic cutscene hiding is then off, `Plugin` manually hides `MainWindow` and `ConfigWindow` during cutscenes, remembering whether each was open (and applying any command toggles during the cutscene to that remembered state) and restoring them when the cutscene ends. The Mini Bar is hidden during cutscenes when the option is disabled, matching the old auto-hide behavior.
- Cutscene state is tracked only while `IsInGameWorld`, using `UiBuilder.CutsceneActive` and the `WatchingCutscene`/`WatchingCutscene78` condition flags. The start time uses `Environment.TickCount64`; auto-collapse triggers only after `CutsceneAutoCollapseDelayMilliseconds` (2000 ms) of continuous cutscene time, once per cutscene. The timer and one-shot/suppression flags reset when the cutscene ends or the player leaves the world, and all transient fields are reset on plugin dispose.
- `MiniBarWindow` keeps a transient `autoCollapsed` flag that is OR'd with `Configuration.MiniBarCollapsed` for the effective collapsed state; it is never saved. If the bar was manually collapsed before the cutscene, it remains collapsed at the end. If it was expanded when auto-collapse triggered, it auto-expands when the cutscene ends. A manual arrow click clears `autoCollapsed`, saves the manual preference as usual, and suppresses further auto-collapse for the current cutscene. Toggling the setting off immediately clears `autoCollapsed`. Input/result state is untouched, and the 15-second result timer continues while auto-collapsed.

## Mini Bar result lifetime

When `MiniBarWindow.DrainCompletions()` publishes a completion, it records `resultExpiresAt = Environment.TickCount64 + 15000` (monotonic clock, started when the result is ready rather than at `Submit`). `MaybeExpireResult()` runs every draw before the collapsed early-return and calls `ClearResult()`, which clears the result, copy feedback, and auto-hide state but never touches `inputText`. A new `Submit` or any manual close clears the timer, copying does not reset it, and optional auto-hide after copy can still clear the result earlier. While the window is expanded and a timed result is shown, `DrawResultTimerBar()` uses the window draw list clipped to the window rect to paint a 2px-scaled track and `TranslateAccent` fill proportional to remaining time on the result block's outer edge (window bottom edge when results are below the input, window top edge when they are above); it is skipped when collapsed or when no result is displayed.

## Mini Bar adaptive layout

- `MiniBarWindow` classifies its quadrant from the window center relative to the main ImGui viewport center. Upper half: results appear below the input row; lower half: results appear above the input row. Left half: the collapse/expand button is left of the row; right half: it is right of the row. The arrows mirror too: on the left, expanded/collapse points left and collapsed/expand points right; on the right, expanded/collapse points right and collapsed/expand points left.
- The window anchors the viewport corner matching its quadrant (top or bottom edge, left or right edge). `PreDraw` updates result/expiry state, measures the content, and calls `SetNextWindowSize` plus `SetNextWindowPos(..., ImGuiCond.Always, pivot)` before `Begin`, so result appearance/removal, auto-hide, 15-second expiry, manual close, and collapse/expand keep the anchored edge and the input/button stationary in the same frame. Anchor offsets are stored relative to the relevant viewport edges so viewport changes preserve the chosen edges, and the window is clamped into the main viewport.
- Dragging is handled by tracking actual mouse movement and keeping the window rectangle unchanged when the dragged center crosses a viewport center axis; only the quadrant and anchored edges switch. Programmatic size changes never reclassify, avoiding oscillation. ImGui's built-in `NoMove` flag is always set so its native dragging cannot fight the anchored custom drag; `LockMiniBarPosition` disables the custom drag.
- Drawing is refactored so the separator between the input row and results is drawn in both orders and skipped if a result was cleared by its close button before the separator would be drawn. Result content width and wrapping are unchanged, and the timer bar is attached to the result block's outer edge: window bottom edge in top mode, window top edge in bottom mode.

## Privacy and safety implementation

- Uses only standard Dalamud services: `IDalamudPluginInterface`, `IChatGui`, `ICommandManager`, `IPluginLog`, `IClientState`, and `ICondition` through `[PluginService]`.
- No `FFXIVClientStructs`, no `unsafe` code, no memory reads/writes, and no direct chat sending. The only output action is `ImGui.SetClipboardText`.
- Chat is read from `IChatGui.ChatMessage` for checked channels only and stored in memory (20 lines, cleared when the plugin reloads).
- When you send a request, the plugin sends the active prompt, Character Facts, the recent chat buffer (unless **Ignore chat context** is checked), and your message to the endpoint you configured. No other server is involved.
- The API key is sent only in the `Authorization` header to that endpoint. It is stored locally in the Dalamud plugin configuration as plain text, is not logged, and is redacted from error messages.
- Session history is never persisted.

## Project structure

```text
AiChatHelper/
  AiChatHelper.csproj
  Plugin.cs                     # Services, commands, chat hook, composition root
  Configuration.cs              # Saved settings, defaults, prompt migration and translation variant normalization
  Assets/                       # Bundled Noto Sans font and its license
  Chat/
    ChatChannels.cs             # Supported channels, labels and defaults
    ChatContextBuffer.cs        # 20-message ring buffer
  Localization/
    UiLanguage.cs               # Persisted language enum (English, Russian)
    ILocalization.cs            # Strongly typed UI string contract
    EnglishLocalization.cs      # English catalog
    RussianLocalization.cs      # Russian catalog
    LocalizationCatalog.cs      # Language -> catalog selection
  Llm/
    ApiEndpointPresets.cs       # OpenAI, DeepSeek, Gemini, OpenRouter, Custom
    EndpointResolver.cs         # Base URL -> /chat/completions resolution
    DefaultPrompts.cs           # Built-in prompts, variant descriptions and legacy Translate prompt for migration
    PromptBuilder.cs            # Generated Translate Output Format + Character Facts + Recent Chat Context blocks
    Models.cs                   # Request, variant spec/result and AssistantResult models
    ResponseParser.cs           # Case-insensitive dynamic JSON parsing with fallback
    LlmClient.cs                # Stateless async HttpClient client and dynamic variant result mapping
  Windows/
    MainWindow.cs               # History, context controls, input, copy feedback
    MiniBarWindow.cs            # Compact Translate-only HUD mini bar (manual collapse plus transient cutscene auto-collapse)
    ConfigWindow.cs             # Language, API, facts, prompts, translation variants, mini bar options, channels
    LanguageFlagSelector.cs     # Reusable draw-list UK/Russian flag buttons
.github/workflows/build.yml     # CI build, packaging and releases
.github/scripts/pluginmaster.py # Custom repository manifest generator
repo.json                       # Plugin repository manifest served from main, updated by CI
assets/plugin-icon.png          # Placeholder plugin installer icon (not bundled in the package)
assets/plugin-icon-LICENSE.txt  # Attribution and license for the placeholder icon
```

## Building from source

Requirements:

- .NET 10 SDK
- Dalamud development libraries matching the current API level (see the CI workflow for the exact distribution used)

The project references `Dalamud.dll` and `Dalamud.Bindings.ImGui.dll` from `$(DalamudLibPath)` and enables Windows targeting, so it compiles on macOS and Linux as well:

```bash
cp Directory.Build.props.example Directory.Build.props
# Edit Directory.Build.props if Dalamud is not in .dalamud/ on your machine.

dotnet build AiChatHelper.sln -c Debug
dotnet build AiChatHelper.sln -c Release
```

`Directory.Build.props` is git-ignored. `DalamudLibPath` can also be supplied through an environment variable, and the built-in Windows fallback points to the default XIVLauncher development folder.

Release builds run `DalamudPackager`, which writes the manifest and package to:

```text
AiChatHelper/bin/x64/Release/AiChatHelper/latest.zip
```

For a development plugin, add `AiChatHelper/bin/x64/Debug/AiChatHelper.dll` to the dev plugin locations in `/xlsettings` (or install the packaged `latest.zip` from a Release build).

The bundled Noto Sans font is copied to `Assets/` inside the package and loaded at runtime for all plugin windows. It covers Latin, Greek, Cyrillic and common punctuation, so Cyrillic input stays readable even though the game's default AXIS font does not reliably include Cyrillic glyphs. If the font file is missing, the plugin falls back to the default Dalamud font.

The plugin installer icon is a placeholder at `assets/plugin-icon.png` (512x512 PNG) in the repository root, served to the Dalamud manifest through the `IconUrl` property in `AiChatHelper.csproj`:

```text
https://raw.githubusercontent.com/Koshacha/ai-chat-helper-english-for-dummies/main/assets/plugin-icon.png
```

`IconUrl` is manifest metadata only; the file is intentionally not copied into `latest.zip`. To replace the placeholder, overwrite `assets/plugin-icon.png` (keep the same path, or update `IconUrl` if you move it) and update `assets/plugin-icon-LICENSE.txt` with the new source and license. The current placeholder is based on the Lucide "languages" icon under the ISC License; see `assets/plugin-icon-LICENSE.txt` for attribution.

## CI and releases

`.github/workflows/build.yml` builds, versions and publishes the plugin automatically:

- **Triggers:** pushes to `main` (ignoring commits that only change `repo.json` or `README.md`), a schedule every 6 hours (`0 */6 * * *`), and manual `workflow_dispatch`.
- **Change detection (`check-changes`):** pushes and manual runs always build. Scheduled runs download the current `latest.zip` from `goatcorp/dalamud-distrib`, read the Dalamud API level from the major version of `Dalamud.dll`, and compare it with `DalamudApiLevel` in the published `repo.json` on `main`. The build runs only when the Dalamud API level has increased.
- **Versioning:** every build gets the version `1.0.0.<github.run_number>` (base `1.0.0` is defined by `BASE_VERSION` in the workflow). It is passed to MSBuild as `Version`, `AssemblyVersion` and `FileVersion`, so it ends up in the plugin assembly and manifest.
- **Dalamud libraries:** the build uses the current unpinned Dalamud distribution (`main/latest.zip`), extracts its API level, and verifies that the packaged manifest matches both the build version and the extracted API level.
- **Repository manifest:** `.github/scripts/pluginmaster.py` generates `repo.json` with the current `AssemblyVersion`, extracted `DalamudApiLevel`, fresh `LastUpdate`, three download links to `latest.zip` in the new release, and a cumulative `DownloadCount` summed over all `latest.zip` release assets via the GitHub Releases API.
- **Release:** each build publishes a GitHub Release tagged `v1.0.0.<run_number>` with `latest.zip` and `repo.json` assets and marks it as the latest release.
- **Commit back to `main`:** the generated `repo.json` is committed back to `main` by `github-actions[bot]` with the message `chore(release): update repo.json to v<version> [skip ci]`, so the Raw repository URL always serves the newest build.
- The workflow uses .NET 10 on `windows-latest` and mirrors the local package layout (`latest.zip` inside `AiChatHelper/latest.zip`).
- Publishing requires the repository to be public and the workflow token to have `contents: write` permission (configured in the workflow).

Repository URLs:

| Channel | Repository URL |
| --- | --- |
| Raw file on `main` (always latest) | `https://raw.githubusercontent.com/Koshacha/ai-chat-helper-english-for-dummies/main/repo.json` |
| Latest release asset | `https://github.com/Koshacha/ai-chat-helper-english-for-dummies/releases/latest/download/repo.json` |
| Versioned release asset | `https://github.com/Koshacha/ai-chat-helper-english-for-dummies/releases/download/v<version>/repo.json` |

## Third-party notices

The bundled `AiChatHelper/Assets/NotoSans-Regular.ttf` font is licensed under the SIL Open Font License 1.1. The license text is included in `AiChatHelper/Assets/NotoSans-LICENSE.txt` and in the packaged plugin.

The placeholder plugin icon `assets/plugin-icon.png` is based on the Lucide "languages" icon and is licensed under the ISC License. The attribution and license text are included in `assets/plugin-icon-LICENSE.txt`.
