# AI Chat Helper

[![Build and release](https://github.com/Koshacha/ai-chat-helper-english-for-dummies/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/Koshacha/ai-chat-helper-english-for-dummies/actions/workflows/build.yml)

A minimal Dalamud plugin for Final Fantasy XIV that brings your own OpenAI-compatible LLM into the game chat workflow.

Type a message and get a natural English translation plus any extra translation variants you configure to copy into chat, or switch to Ask mode and ask a question about the last 20 messages of your chat context. AI Chat Helper is a copy-only overlay: it never sends anything to the game chat on your behalf.

## Features

- **Translate mode (default):** turns your message into natural FFXIV English (**Natural**, always included) plus any extra translation variants you configure in settings. A fresh install includes one preconfigured extra variant, **Short**; you can edit it, remove it, or configure up to 8 extra variants in total, each with its own name and description of the desired translation style. The response is dynamic JSON such as `{"natural": "...", "short": "..."}` (the extra fields depend on your configured variants). Each variant has its own **Copy** button. If a model ignores the JSON format and returns no usable `natural` field, the raw answer is shown as a fallback.
- **Ask mode:** answers questions about the recent chat and the current situation in the same language as your question.
- **Chat context:** an in-memory ring buffer of the last 20 tracked chat messages, formatted as `[Channel] Player Name: Message text`. The bar shows `Context: n/20` and has a **Clear Context** button.
- **Character Facts:** static facts about your character (name, race, gender, tone, job, and so on) are sent with every request in both modes.
- **API presets:** OpenAI, DeepSeek, Google Gemini, OpenRouter, and Custom. Choosing a preset fills the endpoint and its default model; both fields stay editable.
- **Flexible prompts:** both system prompts can be edited and reset to their defaults. The Translate output format (Natural plus your configured extra variants) is generated and appended automatically to the Translate prompt.
- **In-memory history:** requests and answer cards live only until the plugin is reloaded; nothing is written to disk.
- **Mini Bar:** a compact, draggable quick-translate HUD widget for duties. It is shown only while you are in the game world and is hidden on menus, character selection, and loading/zoning screens; your visibility preference persists across these transitions. It stays collapsed to a single input row until a response arrives, then shows Natural and your configured extra variants with copy buttons. An arrow button on the left collapses it to just that button and expands it again. Visibility, collapsed state, position lock, and optional auto-hide after copying are saved in settings. An optional setting also collapses the Mini Bar to its arrow button after a cutscene has been running for about 2 seconds and expands it again when the cutscene ends.
- **English and Russian UI:** choose the interface language with UK and Russian flag buttons at the top of settings. The switch applies immediately, without reloading the plugin. The default is English; built-in AI prompts stay in English, and AI replies or API-returned error details are not translated. A bundled Noto Sans font makes Cyrillic text readable in the plugin windows.

## Commands

| Command | Description |
| --- | --- |
| `/tr` | Toggle the AI Chat Helper window. |
| `/trmini` | Toggle the compact quick-translate Mini Bar. |
| `/tr bar` | Toggle the compact quick-translate Mini Bar. |
| `/trconfig` | Toggle the AI Chat Helper settings window. |

The main window and settings are also reachable from the Dalamud plugin installer buttons. The Mini Bar can also be toggled with the **Mini Bar** button in the main window header.

## Installation

### Custom Plugin Repository

1. Run `/xlsettings` and open the **Experimental** tab.
2. Copy the repository URL below, add it under **Custom Plugin Repositories**, and save:

```text
https://raw.githubusercontent.com/Koshacha/ai-chat-helper-english-for-dummies/main/repo.json
```

3. Run `/xlplugins`, search for **AI Chat Helper**, and install it.

The manifest is maintained in this repository as [`repo.json`](repo.json) and always points to the latest release. It is updated automatically on every push to `main` and whenever a new Dalamud API level is released. Each release is also published with its own `repo.json` and `latest.zip` assets on the [releases page](https://github.com/Koshacha/ai-chat-helper-english-for-dummies/releases).

### Development build

See [TECHNICAL.md](TECHNICAL.md#building-from-source).

## Usage

1. Open the window with `/tr`, then open **Settings** if this is your first run.
2. Pick the interface language in the **Language** section at the top of settings (English or Russian).
3. Pick an **API Preset**, enter your **API Key**, and check the **Requests go to:** line under the endpoint field.
4. Optionally fill **Character Facts**, adjust the prompts, set up extra **Translation Variants**, and choose which chat channels to track.
5. Pick **Translate** or **Ask**, type your message, and press `Enter` (without `Shift`) or the **Translate** / **Ask** button.
6. While the request is running, **Thinking...** is shown and sending again is blocked. Use **Copy** on the variant you like; the button shows **Copied!** for 1.5 seconds.
7. Tick **Ignore chat context** when a request should not include the recent chat buffer.

### Mini Bar

Open the Mini Bar with `/trmini`, `/tr bar`, or the **Mini Bar** button in the main window header. It is a compact floating widget that can stay on screen during dungeons and raids without opening the main window. The Mini Bar is only visible while you are in the game world; enabling it from a menu or during loading saves the preference and shows it automatically once you enter the world:

1. Click the **Quick translate...** field, type a message (Cyrillic is supported), and press `Enter` or the sparkles button.
2. While the request runs, the button is disabled and shows a spinner. The result area stays hidden until a response arrives.
3. On success, **Natural** and any configured extra variants appear under the input. Use the copy icon next to a variant to copy it; the icon turns into a check mark with **Copied!** feedback. A thin blue bar along the bottom edge shows the remaining 15 seconds before the result clears itself; your typed input is kept, and a new request, manual close, or auto-hide after copying clears the result sooner.
4. Use the `×` button in the result header to clear the result and collapse the bar back to one row.
5. Click the arrow button on the left to collapse the Mini Bar to just that button, and click it again to expand. Input, results, copy state, and in-flight requests are kept while collapsed; the result expiry timer keeps running while collapsed, and the bar is shown again on expand if the result is still live.

The Mini Bar uses Translate mode only and automatically includes Character Facts and the current chat context. Drag it by any empty area to move it; its position is saved automatically. Your visibility preference and manual collapsed state are restored on the next login, and the bar appears automatically whenever you enter the game world with the preference enabled. During cutscenes the main window and settings are hidden, while the Mini Bar is hidden too unless **Auto-collapse Mini Bar during cutscenes** is enabled; when it is enabled, the bar stays visible for the first 2 seconds of a cutscene and then collapses to its arrow button, expanding again when the cutscene ends (clicking the arrow manually during the cutscene overrides this for that cutscene).

## Configuration

### Language

The **Language** section at the top of settings has clickable UK and Russian flag buttons for English and Russian. The selected flag is highlighted, and hovering a flag shows a localized tooltip. The chosen language is saved and applies immediately to all plugin windows, tooltips, buttons, hints, statuses, window titles, and plugin-generated validation/error messages. It defaults to English for existing configurations. Built-in AI prompts are not translated, and API/model-returned error details and AI responses are shown as returned by the model.

### API presets

| Preset | Endpoint stored in settings | Default model |
| --- | --- | --- |
| OpenAI | `https://openai.com` | `gpt-4o-mini` |
| DeepSeek | `https://api.deepseek.com` | `deepseek-chat` |
| Google Gemini | `https://generativelanguage.googleapis.com/v1beta/openai` | `gemini-2.5-flash` |
| OpenRouter | `https://openrouter.ai/api/v1` | `openai/gpt-4o-mini` |
| Custom | whatever you enter | whatever you enter |

Default values are language English, endpoint `https://openai.com`, model `gpt-4o-mini`, temperature `0.4` (slider range `0.00`–`2.00`), an empty API key, and one extra translation variant: **Short**. The resolved request address is always shown under the endpoint field in settings; see [TECHNICAL.md](TECHNICAL.md#endpoint-resolution) for how URLs are normalized.

### Character Facts

Example hint shown while the field is empty:

```text
Name: Y'shtola, Race: Miqo'te, Gender: Female, Tone: polite but sarcastic, Main job: White Mage
```

Facts are reference data appended to the system prompt; they are not sent as a separate chat message.

### Prompts

**Translate System Prompt** and **Ask System Prompt** each have a **Reset to Default** button. Leaving a prompt empty falls back to the built-in default at request time. Prompts are written for FFXIV slang, chat etiquette, party roles, duties, and common abbreviations.

The Translate prompt's `## Output Format` section is generated at request time from **Translation Variants** and always overrides any output-format instructions left in a custom prompt.

### Translation Variants

Natural is always included as the required main translation; it cannot be removed. The **Translation Variants** section in settings lets you manage the extra variants:

- A fresh or updated configuration starts with one variant, **Short**, which uses the original short/slang description. Removed or edited variants stay that way.
- Each extra variant has a **Name** (shown as the variant label in results and copy sections) and a multiline **Description** of the desired translation type. Names and descriptions are stored as you enter them and are not translated by the interface language.
- Non-empty descriptions are appended to the Translate system prompt's generated `## Output Format` section, and each becomes its own JSON field in the model response. A variant with an empty description stays in the list for editing but is omitted from prompts and results.
- Use **Add Variant** to create a new variant (up to **8** extra variants). New variants get an auto-generated internal ID and a localized default name such as `Variant N` / `Вариант N`; the internal ID never changes when you rename the variant.
- **Remove** deletes a variant immediately. Removing every extra variant is a valid choice: only **Natural** is then requested and displayed.

### Mini Bar options

The **Mini Bar** section in settings contains:

- **Show Mini Bar** — same saved visibility preference as `/trmini` and the main window button. While outside the game world the bar stays hidden without changing this preference.
- **Lock Mini Bar position** — prevents accidental dragging in combat.
- The manual collapsed/expanded state is toggled by the arrow button on the Mini Bar itself and is saved automatically.
- **Auto-hide result after Copy** — collapses the result one second after copying a variant.
- **Auto-collapse Mini Bar during cutscenes** — off by default. Once a cutscene has been continuously active for about 2 seconds, the Mini Bar temporarily collapses to its arrow button and expands again when the cutscene ends. Auto-collapse is transient and does not change the saved manual collapsed state; if the bar was manually collapsed before the cutscene it stays collapsed afterward, and clicking the arrow during a cutscene overrides auto-collapse for that cutscene.

### Chat channels

Tracked channels can be toggled individually in **Chat Channels**. Enabled by default:

- Say, Party, Alliance, Free Company
- Tell (incoming), Tell (outgoing)
- Shout, Yell, Cross-world Party
- Linkshell 1–8 and Cross-world Linkshell 1–8

PvP Team and Novice Network are available but disabled by default. Linkshells are exposed by Dalamud as separate enum values (`Ls1`–`Ls8` and `CrossLinkShell1`–`CrossLinkShell8`), so all of them are covered.

Only messages that arrive while their channel is checked are written to the buffer. Disabling a channel does not remove messages already captured; use **Clear Context** to empty the buffer. All settings are saved automatically.

## Privacy and safety

- The plugin never sends anything to game chat on your behalf; the only output action is copying text to your clipboard.
- Chat is read only for the channels you enable and is stored in memory (20 lines, cleared when the plugin reloads).
- When you send a request, the plugin sends the active prompt, Character Facts, the recent chat buffer (unless **Ignore chat context** is checked), and your message to the endpoint you configured. No other server is involved.
- The API key is sent only to that endpoint and is stored locally in the Dalamud plugin configuration as plain text; it is not logged and is redacted from error messages.
- Session history is never written to disk.

Technical details are in [TECHNICAL.md](TECHNICAL.md#privacy-and-safety-implementation).

## Technical documentation

Architecture, project structure, endpoint resolution, build instructions, CI and releases, and third-party notices have moved to [TECHNICAL.md](TECHNICAL.md).
