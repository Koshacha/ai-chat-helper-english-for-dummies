# AI Chat Helper — Technical Documentation

This file contains implementation details, build instructions, and release information. See [README.md](README.md) for the user guide.

## Endpoint resolution

The OpenAI preset keeps `https://openai.com` as its visible default endpoint. When a request is sent, that address is normalized to `https://api.openai.com/v1/chat/completions`. In general:

- a bare host or base URL gets `/v1/chat/completions` (or `/chat/completions` when a path is already present);
- a URL that already ends in `/chat/completions` is used as-is.

The resolved address is always shown under the endpoint field in settings.

## Privacy and safety implementation

- Uses only standard Dalamud services: `IDalamudPluginInterface`, `IChatGui`, `ICommandManager`, and `IPluginLog` through `[PluginService]`.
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
  Configuration.cs              # Saved settings and defaults
  Assets/                       # Bundled Noto Sans font and its license
  Chat/
    ChatChannels.cs             # Supported channels, labels and defaults
    ChatContextBuffer.cs        # 20-message ring buffer
  Llm/
    ApiEndpointPresets.cs       # OpenAI, DeepSeek, Gemini, OpenRouter, Custom
    EndpointResolver.cs         # Base URL -> /chat/completions resolution
    DefaultPrompts.cs           # Built-in Translate and Ask prompts
    PromptBuilder.cs            # Character Facts + Recent Chat Context blocks
    ResponseParser.cs           # Strict JSON parsing with fallback
    LlmClient.cs                # Stateless async HttpClient client
  Windows/
    MainWindow.cs               # History, context controls, input, copy feedback
    MiniBarWindow.cs            # Compact Translate-only HUD mini bar
    ConfigWindow.cs             # API, facts, prompts, mini bar options, channels
.github/workflows/build.yml     # CI build, packaging and releases
.github/scripts/pluginmaster.py # Custom repository manifest generator
repo.json                       # Static stable plugin repository manifest served from main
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

## CI and releases

`.github/workflows/build.yml` runs on every push to `main`, on tags matching `v*`, and on manual dispatch:

- **Push to `main`:** builds and publishes a rolling `nightly` prerelease with version `0.1.<run_number>`; plugin updates see each new nightly build.
- **Tag `v*`:** builds and publishes a stable GitHub Release (for example `git tag v0.1.0 && git push origin v0.1.0`), then regenerates `repo.json` on `main` so the stable custom repository URL serves the new version.
- Each run uploads `AiChatHelper.zip` (the packaged plugin) and a generated `pluginmaster.json` for Custom Plugin Repositories.
- The workflow uses .NET 10 on `windows-latest` and downloads a pinned Dalamud distribution archive, so local and CI builds use the same API surface.
- Publishing requires the repository to be public and the workflow token to have `contents: write` permission (configured in the workflow).

Repository URLs:

| Channel | Repository URL |
| --- | --- |
| Stable (static file on `main`) | `https://raw.githubusercontent.com/Koshacha/ai-chat-helper-english-for-dummies/main/repo.json` |
| Stable (latest release asset) | `https://github.com/Koshacha/ai-chat-helper-english-for-dummies/releases/latest/download/pluginmaster.json` |
| Nightly (latest push to `main`) | `https://github.com/Koshacha/ai-chat-helper-english-for-dummies/releases/download/nightly/pluginmaster.json` |

## Third-party notices

The bundled `AiChatHelper/Assets/NotoSans-Regular.ttf` font is licensed under the SIL Open Font License 1.1. The license text is included in `AiChatHelper/Assets/NotoSans-LICENSE.txt` and in the packaged plugin.
