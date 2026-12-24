# AI Chat Helper

A minimal Dalamud plugin for Final Fantasy XIV that brings your own OpenAI-compatible LLM into the game chat workflow.

Type a message and get two English versions to copy into chat, or switch to Ask mode and ask a question about the last 20 messages of your chat context. AI Chat Helper is a copy-only overlay: it never sends anything to the game chat on your behalf.

## Features

- **Translate mode (default):** turns your message into natural FFXIV English and a shorter slang-friendly version, returned as `{"natural": "...", "short": "..."}`. Each variant has its own **Copy** button. If a model ignores the JSON format, the raw answer is shown as a fallback.
- **Ask mode:** answers questions about the recent chat and the current situation in the same language as your question.
- **Chat context:** an in-memory ring buffer of the last 20 tracked chat messages, formatted as `[Channel] Player Name: Message text`. The bar shows `Context: n/20` and has a **Clear Context** button.
- **Character Facts:** static facts about your character (name, race, gender, tone, job, and so on) are sent with every request in both modes.
- **API presets:** OpenAI, DeepSeek, Google Gemini, OpenRouter, and Custom. Choosing a preset fills the endpoint and its default model; both fields stay editable.
- **Flexible prompts:** both system prompts can be edited and reset to their defaults.
- **In-memory history:** requests and answer cards live only until the plugin is reloaded; nothing is written to disk.
- **English UI with Cyrillic support:** all interface text is English, while input fields accept UTF-8/Cyrillic. A bundled Noto Sans font makes Russian text readable in the plugin windows.

## Commands

| Command | Description |
| --- | --- |
| `/tr` | Toggle the AI Chat Helper window. |
| `/trconfig` | Toggle the AI Chat Helper settings window. |

Both windows are also reachable from the Dalamud plugin installer buttons.

## Installation

### Custom Plugin Repository

Once the repository is public and the workflow has published its first release, add the plugin repository in game:

1. Run `/xlsettings` and open the **Experimental** tab.
2. Add one of the URLs below under **Custom Plugin Repositories** and save.
3. Run `/xlplugins`, search for **AI Chat Helper**, and install it.

| Channel | Repository URL |
| --- | --- |
| Stable (latest `v*` tag) | `https://github.com/Koshacha/ai-chat-helper-english-for-dummies/releases/latest/download/pluginmaster.json` |
| Nightly (latest push to `main`) | `https://github.com/Koshacha/ai-chat-helper-english-for-dummies/releases/download/nightly/pluginmaster.json` |

The stable URL starts working after the first tag release; the nightly URL starts working after the first workflow run on `main`.

### Development build

Add `AiChatHelper/bin/x64/Debug/AiChatHelper.dll` to the dev plugin locations in `/xlsettings` (or install the packaged `latest.zip` from a Release build).

## Usage

1. Open the window with `/tr`, then open **Settings** if this is your first run.
2. Pick an **API Preset**, enter your **API Key**, and check the **Requests go to:** line under the endpoint field.
3. Optionally fill **Character Facts**, adjust the prompts, and choose which chat channels to track.
4. Pick **Translate** or **Ask**, type your message, and press `Enter` (without `Shift`) or the **Translate** / **Ask** button.
5. While the request is running, **Thinking...** is shown and sending again is blocked. Use **Copy** on the variant you like; the button shows **Copied!** for 1.5 seconds.
6. Tick **Ignore chat context** when a request should not include the recent chat buffer.

## Configuration

### API presets

| Preset | Endpoint stored in settings | Default model |
| --- | --- | --- |
| OpenAI | `https://openai.com` | `gpt-4o-mini` |
| DeepSeek | `https://api.deepseek.com` | `deepseek-chat` |
| Google Gemini | `https://generativelanguage.googleapis.com/v1beta/openai` | `gemini-2.5-flash` |
| OpenRouter | `https://openrouter.ai/api/v1` | `openai/gpt-4o-mini` |
| Custom | whatever you enter | whatever you enter |

The OpenAI preset keeps `https://openai.com` as its visible default endpoint. When a request is sent, that address is normalized to `https://api.openai.com/v1/chat/completions`. In general:

- a bare host or base URL gets `/v1/chat/completions` (or `/chat/completions` when a path is already present);
- a URL that already ends in `/chat/completions` is used as-is.

The resolved address is always shown under the endpoint field in settings. Default values are endpoint `https://openai.com`, model `gpt-4o-mini`, temperature `0.4` (slider range `0.00`–`2.00`), and an empty API key.

### Character Facts

Example hint shown while the field is empty:

```text
Name: Y'shtola, Race: Miqo'te, Gender: Female, Tone: polite but sarcastic, Main job: White Mage
```

Facts are reference data appended to the system prompt; they are not sent as a separate chat message.

### Prompts

**Translate System Prompt** and **Ask System Prompt** each have a **Reset to Default** button. Leaving a prompt empty falls back to the built-in default at request time. Prompts are written for FFXIV slang, chat etiquette, party roles, duties, and common abbreviations.

### Chat channels

Tracked channels can be toggled individually in **Chat Channels**. Enabled by default:

- Say, Party, Alliance, Free Company
- Tell (incoming), Tell (outgoing)
- Shout, Yell, Cross-world Party
- Linkshell 1–8 and Cross-world Linkshell 1–8

PvP Team and Novice Network are available but disabled by default. Dalamud exposes linkshells as separate enum values (`Ls1`–`Ls8` and `CrossLinkShell1`–`CrossLinkShell8`), so all of them are covered.

Only messages that arrive while their channel is checked are written to the buffer. Disabling a channel does not remove messages already captured; use **Clear Context** to empty the buffer. All settings are saved automatically.

## Privacy and safety

- Uses only standard Dalamud services: `IDalamudPluginInterface`, `IChatGui`, `ICommandManager`, and `IPluginLog` through `[PluginService]`.
- No `FFXIVClientStructs`, no `unsafe` code, no memory reads/writes, and no direct chat sending. The only output action is `ImGui.SetClipboardText`.
- Chat is read from `IChatGui.ChatMessage` for checked channels only and stored in memory (20 lines, cleared when the plugin reloads).
- When you send a request, the plugin sends the active prompt, Character Facts, the recent chat buffer (unless **Ignore chat context** is checked), and your message to the endpoint you configured. No other server is involved.
- The API key is sent only in the `Authorization` header to that endpoint. It is stored locally in the Dalamud plugin configuration as plain text, is not logged, and is redacted from error messages.
- Session history is never persisted.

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

The bundled Noto Sans font is copied to `Assets/` inside the package and loaded at runtime for both plugin windows. It covers Latin, Greek, Cyrillic and common punctuation, so Cyrillic input stays readable even though the game's default AXIS font does not reliably include Cyrillic glyphs. If the font file is missing, the plugin falls back to the default Dalamud font.

## CI and releases

`.github/workflows/build.yml` runs on every push to `main`, on tags matching `v*`, and on manual dispatch:

- **Push to `main`:** builds and publishes a rolling `nightly` prerelease with version `0.1.<run_number>`; plugin updates see each new nightly build.
- **Tag `v*`:** builds and publishes a stable GitHub Release (for example `git tag v0.1.0 && git push origin v0.1.0`).
- Each run uploads `AiChatHelper.zip` (the packaged plugin) and a generated `pluginmaster.json` for Custom Plugin Repositories.
- The workflow uses .NET 10 on `windows-latest` and downloads a pinned Dalamud distribution archive, so local and CI builds use the same API surface.
- Publishing requires the repository to be public and the workflow token to have `contents: write` permission (configured in the workflow).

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
    ConfigWindow.cs             # API, facts, prompts, channels
.github/workflows/build.yml     # CI build, packaging and releases
.github/scripts/pluginmaster.py # Custom repository manifest generator
```

## Third-party notices

The bundled `AiChatHelper/Assets/NotoSans-Regular.ttf` font is licensed under the SIL Open Font License 1.1. The license text is included in `AiChatHelper/Assets/NotoSans-LICENSE.txt` and in the packaged plugin.
