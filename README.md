# dsh-pet-mate

A desktop pet mate for **DeepSeek Harness (DSH)**. Windows first.

## What works now

- Native transparent Windows pet (WPF, .NET 10) with a tray icon
- Status bubble driven by real DSH session events
- Approve / reject from the pet bubble (compact card)
- Pet chat: pick a DSH session, multiline input, streamed reply
- Bring your own character: GIF / PNG manifest; assets stay local
- Custom pet name, completion/error bubbles while hidden, tray quick actions

## Pet chat

Double-click the pet to open a small input bubble. The bubble lists local DSH
sessions (id + title) so you can pick the target; Enter sends, Escape closes.
The input is multiline: it grows with the text, scrolls after 110px, and
Shift+Enter inserts a newline. Assistant text streams into the bubble and the
final turn is marked complete. The model already receives the full session
history — the preview is UI-only. The MVP keeps no persisted history and does
not load old conversation events. Text travels only over the local
stdin/stdout JSON Lines pipe and is never written to disk.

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
status too.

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

- DSH `0.2.2-rc.5` (tested; newer versions may need adapter changes)
- Node.js `>= 22.19` for building the host plugin
- .NET 10 SDK for the desktop helper (planned)

## Development

```bash
npm install
npm run build
```

The host entry is `src/index.ts`; the built output goes to `lib/`.

## Install

Not released yet. Later this will be installed through the DSH plugin page
from a release `.tgz`, or from this repository with a `file:`/`link:` path.

## Distribution and market

This project is not listed in a market yet. The native WPF helper is large, so
the distribution choice matters:

- GitHub Release `.tgz` + installer, like the original `dsh-png-pet`;
- a small npm package that downloads the helper on first run, with the user's
  consent;
- a web-only pet for market listing, with the native Windows pet distributed
  separately.

The bundle layout follows the DSH plugin format. A market index entry needs a
valid `engines.dsh`, a built `lib/`, and an install target (npm, or a
commit-pinned Git URL).

## Privacy

The pet is intended to be local-only. It must not read credentials, prompts,
tool arguments, or conversation history beyond what DSH explicitly exposes for
the selected session. The desktop helper only receives the bounded protocol
messages defined by this project.

## License

MIT. See [LICENSE](LICENSE).
