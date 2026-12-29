# dsh-pet-mate — status

Updated: 2026-12-29

Repository: <https://github.com/yunhaibeidu/dsh-pet-mate>
License: MIT, Copyright (c) 2026 yunhaibeidu.

## Current release

- **Version 0.1.5** — npm `@yunhaibeidu/dsh-pet-mate@0.1.5` (`latest`), GitHub tag `v0.1.5`.
- **DSH compatibility:** `engines.dsh` is `>=0.4.0-rc.1 <0.5.0`; verified on DSH **0.4.0-rc.2**.
- **Custom plugin index:** <https://raw.githubusercontent.com/yunhaibeidu/dsh-pet-mate/main/market/index.json>
  (currently lists 0.1.5). Users add this URL under
  **插件 → 实验性插件 → 自定义插件索引 → 发现 → 添加索引源**; it is not an official reviewed marketplace.
- **Self-contained Windows helper:** bundled under `runtime/` (Windows 10/11 x64, no .NET install needed).
- **Character art is never bundled.** Users supply their own GIF / PNG frames / `character.json` locally.

## What works

- Native transparent WPF desktop pet with tray icon, drag, wheel resize and remembered position.
- Status bubbles driven by real DSH session events (thinking / working / responding / waiting /
  question / success / error / disconnected), with a compact card when no character art is present.
- Approval card inside the pet: approve/reject with a compact label and optional detail; up to three
  concurrent approvals are queued instead of falling back to the DSH page. Cards can show the source
  session title. The pet can auto-show on approval (default on).
- Pet chat: pick a DSH session, multiline input (Enter sends, Shift+Enter newline), streamed reply,
  stop (same `agent.cancel({ kind: 'user' })` cause as DSH), pin one session, in-memory 6-entry history
  (never written to disk).
- Hidden mode: completion/error bubble in the tray corner that mirrors status; clicking it restores the
  pet and opens chat preselected to the session.
- Custom name, independent notification sound and greeting sound groups, local sound pack.
- Character variants and state→animation fallback; `character.json`, `character.gif` or `frames/*.png`.
- Triple-click random quip lines (`%LOCALAPPDATA%\dsh-pet-mate\lines.txt`, editable in settings).
- Optional local AI (Ollama, off by default) for triple-click replies; falls back to the line library.
- Host-side helper watchdog: a crashed helper is respawned (up to 3 consecutive tries, reset after 30 s).
- Host bridges use JSON Lines over stdin/stdout only; the plugin makes no network requests itself.

## Not in the public package

The author's richer personal edition (screenshot/OCR, phone remote control, themes, help window,
TTS voice library, fan-art icon, etc.) is a separate private project and is not part of 0.1.x.
The public package contains only the early public feature set.

## Verification (2026-12-29)

- Host build: `node node_modules/typescript/bin/tsc -p tsconfig.json` — passes.
- Host tests: `node --test test/approval-bridge.test.mjs test/status-bridge.test.mjs test/dialogue-bridge.test.mjs`
  — **25/25 pass**. On a sandboxed Windows host the tests may need full access because Node cannot
  `spawn` the mock helper under the sandbox (`EPERM`).
- Public main, tag `v0.1.5`, npm `latest` and `market/index.json` were checked and are consistent.
- Earlier 0.1.0–0.1.4 development notes live in the git history; this file was rewritten for 0.1.5
  on 2026-12-29 (the previous content described the 0.1.0 scaffold from 2026-12-12).

## Layout

| Path | Purpose |
|---|---|
| `src/` | TypeScript host plugin (`index.ts`, approval/status/dialogue bridges, helper process, protocol) |
| `desktop/` | C# / .NET 10 WPF helper (window, character animation, tray, chat, settings, sounds) |
| `shared/protocol.ts` | JSON Lines protocol v1 shared between host and helper |
| `test/` | Host unit tests (approval queue, status mapping, dialogue/cancel) |
| `scripts/` | Mock-host / E2E helper scripts |
| `runtime/` | Built self-contained helper (not hand-edited) |
| `lib/` | Built host output (generated, git-ignored) |
| `market/index.json` | DSH custom plugin index entry for the npm package |

See `README.md` / `README.en.md` for the user guide and `docs/HANDOFF.md` for maintainer workflow.
