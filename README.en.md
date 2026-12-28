# dsh-pet-mate

English | [中文](README.md)

A desktop pet mate for **DeepSeek Harness (DSH)**. Windows first.

## What works now

- Native transparent Windows pet (WPF, .NET 10) with a tray icon
- Status bubble driven by real DSH session events
- Approve / reject from the pet bubble (compact card); concurrent approvals
  queue up in the card instead of being pushed back to the DSH UI
- Pet chat: pick a DSH session, multiline input, streamed reply
- Bring your own character: GIF / PNG manifest; assets stay local
- Custom pet name, completion/error bubbles while hidden, tray quick actions
- Remembers its screen position; approval cards show which session asked
- Clicking a completion bubble opens the chat preselected to that session
- Helper watchdog: if the pet process dies, the plugin respawns it

## Pet chat

Double-click the pet to open a small input bubble. The bubble lists local DSH
sessions (id + title) so you can pick the target; Enter sends, Escape closes.
Tick **固定跟随此会话** to pin the pet to one session: the status then only
follows that session and sends go there, instead of jumping to whichever session
was touched last. The pin is stored in `settings.json` and cleared if the session
disappears. The input is multiline: it grows with the text, scrolls after 110px, and
Shift+Enter inserts a newline. Assistant text streams into the bubble and the
final turn is marked complete. **停止** cancels the turn with the same cause as
DSH's own stop button (`agent.cancel({ kind: 'user' })`). The last six
exchanges are kept in memory only (never written to disk) and shown above the
input. The model already receives the full session history — the preview is
UI-only. Text travels only over the local stdin/stdout JSON Lines pipe.

## Notifications and tray

The pet can be hidden while work continues. Hiding it replaces it with a small
status bubble in the tray corner: it shows the current status, stays while the
agent is working, and fades out about five seconds after a terminal state
(已完成 / 出错). Click the bubble to bring the pet back. An approval request
either reveals the pet (default) or keeps a sticky 需要审批 bubble, according to
**设置 → 审批请求时自动显示桌宠** — an approval blocks the agent, so it is never
silent. Notification sound is off by default and follows the Windows sound
scheme once enabled.

The tray menu offers **打开聊天**, **设置…**, **显示/隐藏**, **重新加载角色**,
**退出**; a single left click toggles the pet, and the tooltip mirrors the latest
status too. The pet remembers where you put it (设置 → 记住并恢复桌宠位置), and
clicking a completion bubble opens the chat preselected to the session that
finished. Approval cards can show their source session (设置 → 审批卡显示来源会话).

Settings groups the sounds explicitly: **事件通知音（完成 / 出错 / 审批）** with its
own switch and folder, and **启动问候音（独立开关）** which can be muted on its own.

Without character assets the pet is a compact dark card (name + status only);
drop `character.json`, `character.gif` or `frames/*.png` into the character
folder and the character appears automatically.

## Interactions

Three quick clicks on the pet make it say one random line in a small bubble
above its name; the bubble hides itself after a few seconds. Clicking once
cycles the character variant and double-clicking opens the chat — a third click
turns the gesture into the random line instead of opening the chat.

The lines live in `%LOCALAPPDATA%\dsh-pet-mate\lines.txt` (plain text, one line
each, up to 200 lines, 80 characters each) and can also be edited under
**设置 → 互动台词**. Without that file the built-in defaults are used. This is
the placeholder for a later local-AI reply: the same bubble can show generated
text.

## Local AI (Ollama, optional)

Off by default. Under **设置 → 本地 AI** choose the endpoint
(`http://127.0.0.1:11434` by default) and the model — the picker lists the
installed models, **刷新** re-reads them, and the box accepts any name. With it
on, three clicks ask the local model for one short line instead of picking from
`lines.txt`; any error, timeout or empty reply falls back to those lines.

Only the pet's own chit-chat is sent (system prompt plus the last two
exchanges); DSH sessions, tool output, files and credentials are never sent, and
the endpoint is a local address by default. Measured on this machine:
`qwen2.5vl:3b` (the lightest installed chat model) answers in ~5 s cold
including load, 2.7 GB VRAM, 100% GPU; warm replies are faster. Switch to
`qwen2.5:7b-instruct` for better Chinese, or a 1.5B-class model when memory is
tight.

## Notification sounds (optional, local)

The pet never bundles or downloads audio. Put `greeting.wav`, `completed.wav`,
`error.wav` and `approval.wav` (also `.mp3` / `.wma`) into
`%LOCALAPPDATA%\dsh-pet-mate\sounds`, or pick another folder under **设置 →
通知音效**. `greeting` plays once when the pet connects to DSH; the others fire on
completion, error and approval. **启动问候音** is an independent switch (default
on), so the startup line can be muted while keeping the other sounds; **通知声音**
(default off) gates completion/error/approval. Missing files fall back to the
Windows system beep and **试听** plays the first one found.

The clips in this machine's folder were generated with `edge-tts` (Microsoft
Xiaoyi neural voice — the same voice airvoz.com offers) from the `localai` conda
environment; `sounds-bright` holds a brighter variant, while the older Windows
system-TTS sets live in `sounds-yaoyao` and `sounds-huihui`. Any file can be
replaced with any recording.

## Icon

The bundle exports `icon.png` (visible in Plugin Manager / Settings) and the
desktop helper ships `icon.ico` for the tray (16/24/32 use a face close-up, larger
sizes the full tile). The tray icon is user-selectable under **设置 → 托盘图标**
(a local `.ico` path stored in `settings.json`), so a personal icon survives
reinstalls; the plugin-page icon always comes from the bundle.

The artwork in this repository was supplied by the project owner; confirm
redistribution rights before publishing it, and replace the files if you use
different art.

## Character assets

This repository does **not** bundle any character art. Users place their own
GIF / PNG on the local machine; those files stay local and are never part of a
release. Do not redistribute artwork you do not own.

The first implementation reads:

- `%LOCALAPPDATA%\dsh-pet-mate\character\character.json` + its PNG
  `actions` (preferred; this is the format made by the earlier pet tooling),
- `%LOCALAPPDATA%\dsh-pet-mate\character\character.gif`, or
- `%LOCALAPPDATA%\dsh-pet-mate\character\frames\*.png` (sorted by name).

The manifest's action names map to DSH states: `idle`, `thinking`, `working`,
`responding`, `waiting`, `success`, `error`, `disconnected`.

To give one state several animations, make that action an **array of clips**
or add a `variants` object. One clip is chosen at random each time the state is
entered:

```json
"variants": {
  "idle": [
    { "frames": ["idle/001.png", "idle/002.png"], "frameDurationMs": 83 },
    { "frames": ["yawn/001.png", "yawn/002.png"], "frameDurationMs": 100 }
  ]
}
```

The character is transparent on the desktop. Use the mouse wheel over the pet
to resize it from 80 to 360 px. Right-click the pet for **设置…**: pet name,
character size, background color, background opacity, show name/status,
**更换角色…** (pick any folder with a character manifest), notification sound,
**审批请求时自动显示桌宠**, and **重新加载角色** (after adding frames without
restarting DSH). Settings are stored in
`%LOCALAPPDATA%\dsh-pet-mate\settings.json`.

A five-state package is enough: `idle`, `thinking`, `working`, `waiting`,
`success`. Missing `responding`/`thinking-working`/`question`/`error`/
`disconnected` actions fall back as documented in
[`docs/character-states.md`](docs/character-states.md). Do **not** convert the
PNG sequences to GIF for the plugin — GIF has only 1-bit transparency and
causes jagged edges; use GIF only for sharing.

The `DSH_PETMATE_CHARACTER_DIR` environment variable overrides that directory for
development. Without an asset the pet shows the placeholder circle.

## Requirements

- DSH 0.4.x (the bundle declares `>=0.4.0-rc.1 <0.5.0`)
- Node.js `>= 22.19` for building the host plugin
- .NET 10 SDK only when rebuilding the desktop helper (the release is self-contained)

## Development

```bash
npm install
npm run build
```

The host entry is `src/index.ts`; the built output goes to `lib/`.

## Install

Windows 10/11 (x64). For DSH 0.4.x; the bundle declares
`>=0.4.0-rc.1 <0.5.0`. The desktop helper is self-contained, so no .NET runtime
is needed.

1. Install from npm: `npm install @yunhaibeidu/dsh-pet-mate` (recommended), or get `dsh-pet-mate-0.1.5.tgz` from the GitHub release (or build it yourself).
2. Install it through the DSH plugin page, or add it as a `file:` dependency of
   the profile, and enable **dsh-pet-mate**.
3. Restart DSH. The pet appears; right-click it for **设置…**, double-click for
   chat.

### Install via a DSH custom plugin index

The DSH **Discover** tab reads custom plugin indexes; DSH ships no index source. This repository provides one:

`https://raw.githubusercontent.com/yunhaibeidu/dsh-pet-mate/main/market/index.json`

In DSH open **Plugins → Experimental plugins → enable “Custom plugin index” → Discover → Add index source**, paste the URL, then search **DSH Pet Mate** / `dsh-pet-mate` and install `@yunhaibeidu/dsh-pet-mate@0.1.5`. This is a self-published index, not an official reviewed marketplace listing; users must add the index source themselves.

The helper is unsigned, so Windows SmartScreen may prompt on the first launch.
The plugin makes no network calls; the optional local AI talks to Ollama on
`127.0.0.1` only.

## Distribution and market

- npm: `@yunhaibeidu/dsh-pet-mate` (includes the self-contained Windows helper; ~70 MB tarball).
- Or get the `.tgz` from the GitHub release (or build it yourself).

DSH ships no index source; this repository provides a self-published custom index (see above) that users must add manually. It is not an official reviewed marketplace listing. The bundle follows the DSH plugin format;
`engines.dsh` is `>=0.4.0-rc.1 <0.5.0`, and the built `lib/` is included.

## Privacy

The pet is intended to be local-only. It must not read credentials, prompts,
tool arguments, or conversation history beyond what DSH explicitly exposes for
the selected session. The desktop helper only receives the bounded protocol
messages defined by this project.

## License

MIT. See [LICENSE](LICENSE).

