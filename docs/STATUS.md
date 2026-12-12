# dsh-pet-mate — status and handoff

Updated: 2026-12-12

Repository: <https://github.com/yunhaibeidu/dsh-pet-mate>
License: MIT, Copyright (c) 2026 yunhaibeidu.

## Current state

- The host bundle scaffold is pushed and builds with `tsc`.
- `src/index.ts` loads and registers a placeholder `approval/request` listener
  that always delegates (`next()`). It does not show UI or approve anything.
- `lib/` is a local build output and is git-ignored.
- Local `main` tracks `origin/main`; the pushed history is
  `Initial commit` (remote LICENSE) + `feat: initial dsh-pet-mate scaffold`.
- .NET 10 SDK `10.0.405` is installed at
  `<workspace>\tmp\dotnet` (workspace-scoped).
- The WPF shell exists in `desktop/`: transparent, borderless, topmost,
  no taskbar, draggable, right-click exit. It builds with
  `dotnet build desktop/DshPetMate.Desktop.csproj -c Release`.
- The WPF helper now speaks protocol v1 over stdin/stdout: `ready`, `state`,
  `approval-request`, `approval-resolved`, `approval-answer`, `closed`.
  `scripts/mock-host.cjs` passed (helper exited 0).
- The host bridge spawns the helper, handshakes on `ready`, claims one approval
  at a time, sends only a coarse action label, and fails closed when the helper
  closes. Unit tests: 5/5 (`node test/approval-bridge.test.mjs`).
- The plugin is not yet installed into DSH; end-to-end approval still needs a
  packaged helper and a profile install test.
- A self-contained helper was published to
  `runtime/bin/win32-x64/` (139.6 MB folder) and packaged as
  `dist/dsh-pet-mate-0.1.0.tgz` (59.4 MB).
- The package was installed into the `desktop` profile as
  `dsh-pet-mate@0.1.0` and enabled. End-to-end test waits for a DSH restart.
- **End-to-end approval verified**: DSH approval request → helper card →
  「允许本次」 → command executed → card shows 「已处理」.
- The first card showed the fallback label because DSH names the field
  `toolName`, not `tool`. `src/approval-bridge.ts` now reads `toolName`; the
  built `lib/` was copied into the installed plugin. A DSH restart is needed
  for the label fix to load.
- `src/status-bridge.ts` maps `session/event`, `agent/assistant-stream`, and
  `session/disposed` to thinking/working/output/completed/error, ignoring
  subagents. Unit tests: 4/4. Installed `lib/` updated; restart pending.
  Status labels: 思考中 / 工作中 / 回复中 / 已完成 / 发生错误.
- Tray icon added (`desktop/PetTrayIcon.cs`): double-click toggles the pet,
  menu offers 显示/隐藏 and 退出. The self-contained runtime was rebuilt and
  copied into the installed package; restart pending.
- The approval card now forwards a bounded (≤160 chars) local `detail` from
  DSH `displayReason`/`reason`, so it can say what the action is. It travels
  only over stdin/stdout and is not persisted. Installed lib/runtime updated;
  restart pending.
- `detail` now strips DSH's “允许本次操作使用 … 权限：” prefix and caps at
  100 characters to fit the card; installed `lib/` updated, restart pending.
- The card uses `SizeToContent="Height"` and a `ScrollViewer` for `detail`
  (max 110px, auto scrollbar), so long explanations are readable without
  clipping. Self-contained runtime rebuilt and installed; restart pending.
- Character loader added (`desktop/AnimatedCharacter.cs`): reads
  `%LOCALAPPDATA%\dsh-pet-mate\character\character.gif` or
  `frames\*.png`; `DSH_PETMATE_CHARACTER_DIR` overrides for development.
  No art is bundled. Self-contained runtime rebuilt; install/restart pending.
- The loader now also reads `character.json` (`png-sequence` actions) and maps
  DSH states to actions: thinking / working / responding / waiting / success /
  error / disconnected. A user character package was copied to
  `%LOCALAPPDATA%\dsh-pet-mate\character`; runtime installed, restart pending.
- Character actions accept arrays or a `variants` object; one clip is chosen
  randomly per state entry. The card background is transparent, and the mouse
  wheel resizes the character 80–360 px (persisted in local `settings.json`).
  Self-contained runtime rebuilt and installed; restart pending.
- Right-click **设置…** opens a settings window: size, background color,
  opacity, show name/status; **重新加载角色** reloads the character without
  restarting DSH. Runtime installed; restart pending.
- Settings now includes **更换角色…** (folder picker, persisted
  `characterDirectory`). A five-state package is supported via alias fallback
  (`responding→working`, `thinking-working→thinking`, `question→waiting`,
  `error/disconnected→idle`). Current vs old character packages and the GIF
  caution are documented in `docs/character-states.md`. Runtime installed;
  restart pending.
- `shared` clips are supported: define a clip once and reference it by name in
  `variants` for several states. The local character config now adds
  `thinking-working` as `facepalm` to `idle`/`working`/`error` (backed up as
  `character.json.bak-before-shared`). Runtime installed; restart pending.
- Dialogue MVP: double-click the pet opens an input bubble; Enter sends the
  text to the most recently active main session through `ctx.agents` /
  `agent.followup`; Escape closes. The bubble shows a bounded preview of the
  latest assistant text (UI-only; the model already has full session history).
  No persisted history, attachments, or streaming replies. Explicit session
  picker is the next step. Runtime installed; restart pending.
- If no session event has been observed yet, the host now asks DSH
  `session.list` and picks the first session with a live agent, so an
  already-open session is usable without sending a message first.
- Fixed a fatal Cordis load error: the plugin must not read `ctx.agents`
  directly without `inject`. It now resolves `agents` and `typertGateway`
  through `ctx.get(...)` and passes plain service objects to the dialogue
  bridge.
- Chat target now tries `agents.get(sessionId)` and falls back to
  `agents.resume({ resumeSessionId })`, so an open but inactive session can be
  used. Diagnostics are appended to `%TEMP%\dsh-pet-mate-chat.log` (flags and
  error categories only, never message text).
- Settings window restyled: dark rounded border, custom title bar, content
  auto-height with a scroll fallback; no large empty area or white chrome.
  Checkbox labels now set an explicit white foreground.
- 55-second benchmark (state switch every 6s): working set rose from ~166 MB to
  ~224 MB during warmup, then plateaued at ~214–217 MB; private memory ~204 MB.
  No continuous growth across state switches.
- Chat now lists local sessions (id + title) in the bubble; the selected id is
  sent with the input. Assistant text streams back into the bubble (60ms
  throttled) and the turn completion updates the status. No history is loaded
  or persisted.
- Added Cordis `export const inject = ['agents', 'typertGateway']`. Without it,
  services disappeared after reloads (`gateway=missing`, empty session list);
  the diagnostic log showed successful sends only while the services happened
  to be present.
- Session labels are read from `session.projections.values.title` (the same
  durable title the DSH sidebar uses), with a `未命名会话` fallback instead of
  exposing encoded session ids.
- The session picker filters `blank` and `archived` sessions, so DSH's
  placeholder/new empty sessions no longer appear as unknown entries.
- Chat input is multiline and auto-grows up to 110px with a vertical
  scrollbar; Enter sends, Shift+Enter inserts a newline.
- Batch A — custom name: the settings window has a 名字 box; `petName` is
  persisted (default `dsh-pet-mate`, control characters stripped, whitespace
  collapsed, max 32 chars) and applied live to the pet title, the tray menu
  header, and the notification bubble title. Typing uses a 400ms debounce so
  `settings.json` is not rewritten on every keystroke.
- Batch A — notifications: the `state` protocol message gained an optional
  `event` (`completed` / `error` / `session-closed`); the status bridge attaches
  it on turn end. Events bypass the status dedupe, so two turns ending with the
  same text both notify. While the pet is hidden, completion/error shows a
  `desktop/ToastWindow.cs` bubble in the tray corner (click returns to the pet);
  a visible pet is not interrupted.
- Batch A — approval while hidden: the pet reveals itself by default
  (`autoShowOnApproval`), because an approval blocks the agent; turning it off
  shows a 「需要审批：…」 bubble instead. Notification sound is off by default;
  when enabled it uses the Windows scheme through `MessageBeep`.
- Batch A — tray quick actions: 打开聊天 / 设置… / 显示隐藏 / 重新加载角色 /
  退出; a single left click toggles the pet, and the tooltip mirrors the latest
  status so a hidden pet still reports progress.
- Hidden pet now keeps a status bubble: hiding replaces the pet with a bubble
  in the tray corner that mirrors the current status, stays while a turn runs
  (thinking/working/waiting) and fades about 5s after 已完成/出错; clicking it
  returns the pet. Previously the bubble only appeared on completion, so a
  hidden pet showed nothing at all.
- Bubble placement now uses the window handle and the physical work area
  instead of `SystemParameters.WorkArea`: on this 3840×2160 / 200% display the
  WPF work area mixed DIP and physical units and pushed the bubble off screen.
- Approval queue: the host claims up to 3 concurrent approvals (from one or
  several sessions) instead of delegating every second one to DSH's own UI;
  anything beyond 3 still delegates. The helper keeps an `approvals` list and
  shows one card at a time, with 「还有 N 个待审批」 while more are queued; an
  approval arriving mid-decision only updates that hint, so it cannot replace a
  card the user is reading. The status line shows 「等待审批（N 个）」. Protocol
  additions: `approval-request.pending`, `approval-resolved.remaining`.
- Verified: unit tests 18/18 (queue depth, delegation past 3, waiting text) and
  a UIA end-to-end test (`<workspace>/tmp/approval-queue-test.ps1`) that
  queues two approvals, checks the card text and hint, clicks 允许本次/拒绝, and
  confirms the host receives the right requestId/outcome for each.
- Fixed: chat Enter did not send. `TextBox` with `AcceptsReturn=true` handles
  Enter in its class handler, so a bubbling `KeyDown` handler never saw it and
  Enter/Shift+Enter both inserted a newline. The input now uses
  `PreviewKeyDown` (Enter sends, Shift+Enter newlines, Esc closes) and an
  env-gated key log (`DSH_PETMATE_DEBUG=1`) records what WPF actually receives.
- Fixed: the pet could not be dragged while an approval card was open, because
  `Window_MouseLeftButtonDown` returned early whenever the card was visible
  (with the chat open as well, the whole window was effectively frozen).
  Interactive children (buttons, scrollbars, text boxes, combo boxes) already
  mark the mouse event handled, so the blanket guard was removed; a real click
  on 允许本次 still answers the card, and dragging works from the character and
  card background. Verified by `<workspace>/tmp/drag-with-card-test.ps1`.
- Chat stop button: the bubble sends `cancel` and the host calls
  `agent.cancel({ kind: 'user' })` (the same cause DSH's own stop uses; see
  `dsh-agent` `lib/index.js`). The host validates the requestId, clears the
  active turn and reports `cancelled`; a cancel for a finished request is
  ignored and reported as `rejected`. Stop is enabled only while a turn runs.
- Bounded chat history: the bubble keeps the last 6 exchanges (user + assistant,
  ≤120 chars each) in memory only — nothing is written to disk, and it is
  cleared when the helper exits. Shown above the input with the newest at the
  bottom. Unit tests 20/20; UIA end-to-end
  (`<workspace>/tmp/chat-stop-test.ps1`) drives 发送 → 停止 → cancelled →
  completed and checks the history lines and button state.
- Triple-click interaction: three quick clicks on the pet show one random line
  in a bubble above its name for ~3.5s. Lines live in
  `%LOCALAPPDATA%\dsh-pet-mate\lines.txt` (one per line, ≤200 lines, 80 chars
  each) and are editable in 设置 → 互动台词; missing file falls back to
  built-in defaults. The second click defers opening the chat by 260ms so a
  third click can turn the gesture into the random line; a drag never counts as
  a click. Verified by `<workspace>/tmp/triple-click-test.ps1`.
- Data directory override `DSH_PETMATE_DATA_DIR` (settings, lines, default
  character dir). Tests previously assumed `LOCALAPPDATA` isolated them, but
  `Environment.GetFolderPath(LocalApplicationData)` ignores that variable and
  used the real user profile; the override makes mock-host tests truly isolated.
- Multi-session pin: the chat bubble has 固定跟随此会话. When pinned, the status
  bridge ignores events from other main sessions (and other sessions' assistant
  streams), the chat always sends to the pinned session, and the pin is stored as
  `pinnedSessionId` in `settings.json`. The helper sends `pin` on startup and on
  every change; a missing/disposed pinned session clears the pin with a status
  hint. Unit tests 23/23 (pinned filter, unpin follows latest, pinned session
  closing); mock test `<workspace>/tmp/pin-test.ps1` covers startup sync,
  checkbox toggle and persistence.
- Local AI (Ollama) on triple-click: 设置 → 本地 AI (enabled off by default,
  endpoint, model picker filled from `/api/tags`). With it on, three clicks ask
  `/api/chat` for one short line (system prompt + last two exchanges, 120 token
  cap, 25s timeout); any failure falls back to `lines.txt`. Only the pet's own
  chit-chat is sent — never DSH sessions, tool output or files. Verified with a
  fake Ollama (`<workspace>/tmp/ai-test.ps1`: AI reply shown, server killed →
  falls back) and one real request to the installed Ollama: `qwen2.5vl:3b`,
  5.2s cold including load, 2.7 GB VRAM, 100% GPU, 6 tokens.
- Gesture timing: the chat-open deferral for double-click was widened from 260ms
  to 400ms so a slightly slower triple click does not open the chat first.
- Position memory: the pet stores `windowLeft` / `windowTop` (WPF units) and
  restores them on start when still on screen; saved after every drag. Toggle:
  设置 → 记住并恢复桌宠位置 (`rememberPosition`, default on). Verified by
  `<workspace>/tmp/position-source-test.ps1` (restored 500,300 DIP = 1000,600
  px at 200% DPI, drag saved 536,324).
- Approval source: the host keeps a session-id → title map fed by session events
  and the session list, and adds `session` to `approval-request`; the card shows
  「来自：标题」. Toggle: 设置 → 审批卡显示来源会话 (`showApprovalSource`,
  default on).
- Notification navigation: completion/error state messages now carry `session`;
  clicking the hidden-pet bubble shows the pet and opens the chat preselected to
  that session (DSH's own view cannot be switched from a plugin).
- Helper watchdog (host side): a closed helper is respawned after 1s, up to 3
  consecutive tries; the counter resets once a helper stayed up 30s. Killing the
  pet no longer needs a DSH restart.
- Handshake order: the helper now sends `pin` only after the host's `hello`, so
  `ready` is always the first line the host reads.
- Local sound pack (音效包): 设置 → 通知音效 picks a folder with
  `greeting` / `completed` / `error` / `approval` files (`.wav`, `.mp3`,
  `.wma`); the pet plays the file through WPF `MediaPlayer` (volume 0.8) and
  falls back to the system beep when a file is missing. `greeting` plays once on
  the host handshake. Nothing is bundled or downloaded, and the existing
  通知声音 toggle gates it. 试听 plays the first file found. Verified by
  `<workspace>/tmp/sound-test.ps1` (greeting + completed files used, then
  beep after deleting one; decisions logged to `dsh-pet-mate-sound.log` with
  `DSH_PETMATE_DEBUG=1`).
- Greeting has its own switch: `greetingSound` (default on) is independent from
  通知声音, so the startup line can be muted alone; changing it needs no restart
  for the files themselves. Verified by `<workspace>/tmp/greeting-toggle-test.ps1`
  (off → no greeting log, on → `file=greeting.wav`).
- Settings are regrouped: one 声音 section with **事件通知音（完成 / 出错 / 审批）**
  (switch + folder + 试听) and **启动问候音（独立开关）**, so the two are no longer
  mixed with unrelated checkboxes.
- Tray icon is user-selectable: 设置 → 托盘图标 picks a local `.ico`
  (`trayIconPath` in `settings.json`), so a personal icon survives reinstalls and
  repacks; the installed bundle still carries its own icon for the plugin page.
  Verified by `<workspace>/tmp/tray-icon-test.ps1` (path loaded, settings page
  shows it, helper exits cleanly).
- Icon: the public icon is the owner-supplied original maid portrait (white
  hair, blue eyes) exported as `icon.png` (package root, `icon` field +
  `./icon` export + `files`), and the helper ships a multi-size `icon.ico`
  (16/24/32 use a face close-up, 48+ the full tile) loaded by the tray with a
  system-icon fallback. Locale files `locale/en.json` / `locale/zh.json` carry
  `meta.title` / `meta.description` for the plugin page. The earlier fan-art
  icon (a derivative of an existing character) is local-only and still present
  in the unpushed history — rewrite/squash it out before publishing.
- Default appearance without assets: the placeholder circle was removed, the
  window minimum height dropped from 330 to 100 (it was reserving character
  space), and the character host collapses when no asset loaded — the pet is a
  compact dark card (name + status). Adding `character.json` / `character.gif` /
  `frames/*.png` brings the character back. Verified by
  `<workspace>/tmp/layout-test.ps1` (bare card 245px tall vs 525px with
  assets, settings groups present, screenshot in `tmp/layout/settings.png`).
- Generated clips for this machine with `edge-tts` (Microsoft Xiaoyi neural voice,
  the same voice airvoz.com exposes) from the `localai` conda env:
  「你好呀！」「已经做完了～」「需要审查一下哦～」「出问题啦，需要看看～」.
  Two sets: `sounds/` (gentle: rate -4%, pitch +3Hz) and `sounds-bright/`
  (rate +6%, pitch +10Hz); the old system-TTS (Yaoyao) wavs are kept in
  `sounds-yaoyao/`. The player prefers `.wav` over `.mp3`, so keep one format per
  event. Files live in the user data dir only, never in the repo.
- Verified with a mock host plus DPI-aware screenshots
  (`<workspace>/tmp/bubble-test.ps1`): bubble appears on thinking, updates to
  回复中…, stays sticky, shows 已完成, fades after ~5s, and a click returns the
  pet. The apparent "garbled text" was the test harness writing stdin in the
  ANSI code page; the helper reads UTF-8 and the real host writes UTF-8.
- Unit tests 17/17, including event carry, repeated completions not deduped,
  and the session-closed event. `lib/` and the self-contained runtime were
  installed into the `desktop` profile; a DSH restart is pending.
- Release artifact rebuilt: `dist/dsh-pet-mate-0.1.0.tgz` (72.6 MB) now carries
  the Batch A `lib/` and runtime; the version stays `0.1.0` until Batch C.

## Decisions

- **Windows first**, native transparent pet with WPF on .NET 10.
- **No upstream code copied.** This is an original implementation, not a fork of
  `dsh-png-pet`.
- The desktop helper talks to the host over **JSON Lines on stdin/stdout**; no
  HTTP, WebSocket, or listening port.
- Approval card (planned): compact, shows only a coarse action label
  ("运行命令 / 写文件 / 访问网络 / 安装插件"); never tool arguments, paths, or
  reasons.
- **Character assets are never bundled.** Users import their own GIF/PNG; files
  stay local. The maintainer's personal character is not committed.
- The project is personal/non-commercial; MIT is kept for sharing.

## Next milestones

1. ~~Install .NET 10 SDK~~ — done (`10.0.405` in `tmp/dotnet`).
2. ~~WPF transparent shell~~ — done (`desktop/`).
3. ~~Versioned JSON Lines protocol~~ — done (`shared/protocol.ts`,
   `desktop/ProtocolReader.cs`).
4. ~~Host bridge~~ — done (`src/helper-process.ts`, `src/approval-bridge.ts`);
   unit-tested.
5. ~~Status bubble from DSH session events~~ — done (`src/status-bridge.ts`,
   tests 4/4); installed `lib/` updated, restart pending.
6. Compact approval card: e2e verified; `toolName` label fix installed;
   card layout/size polish later.
7. ~~Package a `.tgz`~~ — done (`dist/dsh-pet-mate-0.1.0.tgz`), installed and
   verified end-to-end.
8. ~~Tray icon + show/hide~~ — done; installed runtime updated, restart pending.
9. ~~Character loader (GIF / PNG frames)~~ — done; installed runtime updated,
   restart pending. Import UI and state→animation mapping still to do.

## Environment facts

- DSH: `0.2.2-rc.5`, Desktop profile `desktop`.
- Node: 24.21.0; pnpm: 11.28.5 (bundled with DSH).
- .NET: only 3.1.426 installed as of this writing; .NET 10 SDK is required for
  the WPF helper.
- The workspace `<workspace>` had a DSH sandbox ACL fix; see the session
  handoff in `<workspace>\docs\` for details.
- The existing `dsh-png-pet` profile entry is separate and uses
  `approvalSurface: pet`; it is not part of this project.

## How to resume

Read `README.md`, `docs/HANDOFF.md`, then this file. Do not copy `dsh-png-pet`
code or character assets. Batch A is done; continue with Batch B in
`docs/HANDOFF.md`.

