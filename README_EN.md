<!-- SiaGlobe · AI Document · MANIFEST-DOC-AI · describes: SiaAI-Status v0.1.60 · date: 2026-12-18 · checked: yes -->

**Language:** [Русский](README.md) | English

# SiaAI-Status

🏠 **All SiaGlobe ecosystem programs:** [github.com/SiaGlobe-dev](https://github.com/SiaGlobe-dev)

**DeepSeek Harness status: working or not.** A lightweight desktop app with two roles: on the work PC it watches DeepSeek Harness and sends the status over the network; at home it receives the status, shows it in one word, plays a sound and slides out a toast.

![SiaAI-Status — source](showcase/screen-source.png)

## What it is

One program, two roles — **Source** and **Receiver**. The role is chosen with one large theme-aware **ComboBox** on the left below the status; it shows only the active mode and place name, for example “Source · Work”.

- **Source** takes the state only from the DeepSeek Harness activity plugin (`@local/dsh-activity-api`, `GET /activity`) — the same source that feeds the activity widget.
  - Together with the state the plugin reports the active `provider` and `model`; the source also sends a separate program identifier and name: `program=deepseek-harness`, `program_label=DeepSeek Harness`.
  - `busy=true` — a chat turn is running, status **"Working"**.
  - `busy=false` — the turn is definitely closed, status **"Not working"**.
  - The session file and its modification time are not used: while the model was thinking for a long time, the old method showed "answer ready" even though Harness was still working.
- **Receiver** takes the status from the work PC, shows **"Working"** or **"Not working"**, and plays a sound and shows a toast when the state changes. The large status is left-aligned in the card. To its right is a single-line badge with the program name and model, for example **DeepSeek Harness · deepseek-v4.1-flash**. A long model name is not split in the middle.
  - The program name comes from the activity source, not from `provider`. A gateway such as `opencode-go` is only a model provider inside DeepSeek Harness; it is never shown as the OpenCode program and never replaces the name of the working program.
  - Badge colour indicates only the channel type: emerald — local/free, orange — paid, neutral — no signal. The tooltip explains this on hover.

## Test message

The source window has a **"Message text"** field. The **"Send message"** button sends this text together with the current status. The source journal shows the exact outgoing message:

```
отправка тестового сообщения → …: message="…"; state=…; note=…; machine=…; program=DeepSeek Harness [deepseek-harness]; provider=…; model=…; test=true
```

The receiver gets the text (`message`) and shows it as a separate card **"Message from source"**, as a toast and as a journal line — even when the source is currently "Not working". The toast text wraps onto two lines.

## Appearance — following the SiaPLC-Flasher standard

- **XAML windows**: `Views/MainWindow.axaml` and `Views/SettingsWindow.axaml`; the main window and a separate non-modal settings window.
- **Themes** — from `themes/*.json`: **LUMA-1**, **VECTRA-9**, **KIBER-7**; switched in the header and saved in the config.
- **Language** — from `lang/*.json` (`ru`, `en`, `zh`). Button labels, fields, tooltips and statuses are taken by key through `Localization` / `loc:Loc.*`; there are no button captions in XAML or code. New strings are added to all three language files.
- **Header**: logo, RU/EN/ZH language switch, themes, the "Addresses hidden/visible" button, update check through `SiaUpdater.exe`, settings gear and window buttons.
- **Settings window**: "General", "Display" (text size, scale), "Tray and window", "About and developer". With Hide addresses and names on, config and log paths plus the API address are masked with dots; turning it off reveals them in full. The window height follows the interface scale: at 80 % it opens compactly around its content without a stretched empty bottom, and at larger scales it is limited by the monitor working area.
- **Same as SiaVolumeControl**: "Display" is one full-width card with both sliders side by side in equal columns; "Tray and window" is a separate full-width card below it with two checkboxes side by side in equal columns. Sliders use `Slider.aged`: one flat track in `slider_track` with no fill up to the thumb, thickness `slider_track_thickness` (LUMA-1 14 px, VECTRA-9 8 px, KIBER-7 16 px), accent thumb `slider_thumb_size` (26 / 20 / 28 px) with a 2 px panel-colour border and radius from `button_radius`.
- The source parameters Interval, Name of this place, Message text and Notification delay sit in one horizontal full-width row: short numeric fields are compact while the message and slider take most of the width. The delay uses the canonical `Slider.aged`: a flat `FlSliderTrackBrush` track without colour fill or tick marks, an accent thumb with a 2 px panel-colour border, and the value above the track on the right in accent bold text.
- **Cards** `ThemeCard`, background grid, footer with showcase link and version.

Settings are stored in `config.json` next to the exe (not included in the repository: it contains addresses and machine names of a particular machine).

## Network and API

Default port — **48850**. Local HTTP API:

- `GET /api/state`, `GET /api/status` — state and debugging details; `program` / `program_label` identify the working program, `provider` / `model` identify the provider and model, `channel_label` is the one-line «program · model» form for API clients;
- `POST /api/send` — send a test message (`{"message":"…"}`);
- `GET/POST /api/config` — settings;
- `POST /api/settings` — open the settings window;
- `POST /api/window` — show the window;
- `GET /api/agents` — raw activity plugin data.

Local operations require a token from `%LOCALAPPDATA%\SiaGlobe\SiaAI-Status\api.token`. Web addresses and names are hidden with asterisks by default.

## DeepSeek dependency

The enabled DeepSeek Harness plugin **`@local/dsh-activity-api`** is required — installation and releases are described in a separate repository [ElenaMe-siaglobe/dsh-activity-api](https://github.com/ElenaMe-siaglobe/dsh-activity-api). It writes the hint file `%LOCALAPPDATA%\dsh-activity\endpoint.json` with the address of its `/activity`; the Harness web UI port changes on every launch, so there is no need to search for it manually. If the plugin is unavailable, the source shows "Not working" and writes the reason to the journal — without guessing from file timestamps. A receiver on another PC does not need DSH or the plugin.

## Build and license

The program is released only through **SiaPublish**. The file `build.json` is the internal SiaGlobe build contract and **is not included in the repository** (excluded by `.gitignore`); the archive `SiaAI-Status-<version>-release_*.zip` contains `SiaAI-Status.exe`, `SiaUpdater.exe`, native libraries, `themes/` and `lang/`.

Running requires **.NET 10 Desktop Runtime (x64)** — the build is not self-contained. The installed archive already contains `themes/` and `lang/`; `config.json` and `build.json` are not part of the repository or archive.

### Typography driven by the settings base font

The main window and settings window contain no hardcoded tiny `FontSize` values: every size is a `FlFont*` dynamic resource recalculated from the base font chosen in settings as **K = FontSize / 20**. At the 20 px base, body text is 20 px, inputs and buttons 18 px, dark captions 16 px, the log 18 px and the large status 42 px. At 24 px the entire hierarchy grows by exactly 1.2; at 18 px by 0.9. The status toast uses the same tokens. Interface Zoom controls window geometry only and never multiplies fonts a second time. Explanatory text under card headings uses saturated `FlTextBrush`, not muted grey.

License — [MIT](LICENSE). Author — Elena Me, SiaGlobe.

Showcase: [showcase/](showcase/) — RU/EN/ZH passports, previews and screenshots.

![Settings window](showcase/screen-settings.png)
