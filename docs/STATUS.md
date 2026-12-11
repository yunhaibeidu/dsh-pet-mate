# dsh-pet-mate — status and handoff

Updated: 2026-12-11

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
  `G:\test-agent\20261211182412\tmp\dotnet` (workspace-scoped).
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
   unit-tested, not yet installed.
5. Status bubble from DSH session events.
6. Compact approval card: helper UI exists; end-to-end install test next.
7. Package a `.tgz`, install into DSH, test on DSH 0.2.2-rc.5.

## Environment facts

- DSH: `0.2.2-rc.5`, Desktop profile `desktop`.
- Node: 24.21.0; pnpm: 11.28.5 (bundled with DSH).
- .NET: only 3.1.426 installed as of this writing; .NET 10 SDK is required for
  the WPF helper.
- The workspace `G:\test-agent` had a DSH sandbox ACL fix; see the session
  handoff in `G:\test-agent\20261211182412\docs\` for details.
- The existing `dsh-png-pet` profile entry is separate and uses
  `approvalSurface: pet`; it is not part of this project.

## How to resume

Read `README.md`, `docs/architecture.md`, then this file. Do not copy
`dsh-png-pet` code or character assets. Start from milestone 1.
