<!-- SiaGlobe · AI Document · MANIFEST-DOC-AI · describes: SiaAI-Status v0.1.49 · date: 2026-12-17 · checked: yes -->

**Language:** [Русский](README.md) | English

# SiaAI-Status

**DeepSeek status: working or not.** A lightweight desktop app with two roles: on the work PC it watches DeepSeek Harness and sends the status over the network; at home it receives the status, shows it in one word, plays a sound and slides out a toast.

![SiaAI-Status — source](showcase/screen-source.png)

## What it is

One program, two roles — **Source** and **Receiver**. The role is selected by the horizontal switch in the middle of the window.

- **Source** takes the DeepSeek state only from the DeepSeek Harness activity plugin (`@local/dsh-activity-api`, `GET /activity`) — the same source that feeds the activity widget.
  - `busy=true` — a chat turn is running, status **"Working"**.
  - `busy=false` — the turn is definitely closed, status **"Not working"**.
  - The session file and its modification time are not used: while the model was thinking for a long time, the old method showed "answer ready" even though Harness was still working.
- **Receiver** takes the status from the work PC, shows only **"Working"** or **"Not working"**, and plays a sound and shows a toast when the state changes.

## Test message

The source window has a **"Message text"** field. The **"Send message"** button sends this text together with the current status. The source journal shows the exact outgoing message:

```
отправка тестового сообщения → …: message="…"; state=…; note=…; machine=…; test=true
```

The receiver gets the text (`message`) and shows it as a separate card **"Message from source"**, as a toast and as a journal line — even when the source is currently "Not working". The toast text wraps onto two lines.

## Appearance — following the SiaPLC-Flasher standard

- **XAML windows**: `Views/MainWindow.axaml` and `Views/SettingsWindow.axaml`; the main window and a separate non-modal settings window.
- **Themes** — from `themes/*.json`: **LUMA-1**, **VECTRA-9**, **KIBER-7**; switched in the header and saved in the config.
- **Language** — from `lang/*.json` (`ru`, `en`, `zh`). Button labels, fields, tooltips and statuses are taken by key through `Localization` / `loc:Loc.*`; there are no button captions in XAML or code. New strings are added to all three language files.
- **Header**: logo, RU/EN/ZH language switch, themes, the "Addresses hidden/visible" button, update check through `SiaUpdater.exe`, settings gear and window buttons.
- **Settings window**: "General", "Display" (text size, scale), "Tray and window", "About and developer".
- **Cards** `ThemeCard`, background grid, footer with showcase link and version.

Settings are stored in `config.json` next to the exe (not included in the repository: it contains addresses and machine names of a particular machine).

## Network and API

Default port — **48850**. Local HTTP API:

- `GET /api/state`, `GET /api/status` — state and debugging details;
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

License — [MIT](LICENSE). Author — Elena Me, SiaGlobe.

Showcase: [showcase/](showcase/) — RU/EN/ZH passports, previews and screenshots.

![Settings window](showcase/screen-settings.png)
