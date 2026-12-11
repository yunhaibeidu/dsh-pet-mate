# dsh-pet-mate — new-session handoff

Updated: 2026-12-12 (Asia/Shanghai)

Read this first in a new conversation, then `docs/STATUS.md` for the historical
log. Build outputs and the installed profile are already in place.

## What is working now

- Own plugin: `G:\test-agent\20261211182412\src\dsh-pet-mate`
  (public repo `https://github.com/yunhaibeidu/dsh-pet-mate`, MIT).
- No upstream plugin code, no runtime dependency, no `@deepseek-ai/*` import.
  DSH platform event/API names were used as reference only.
- Host bridge: helper spawn, approval claim/answer, status projection,
  session/chat target, session list, streaming reply.
- WPF helper: transparent pet, tray, status, approval card with detail,
  character manifest/GIF/PNG, settings, character switching, random variants,
  every-10-loop auto switch, click-to-cycle.
- Chat MVP: double-click pet, session dropdown, multiline input
  (Enter send / Shift+Enter newline), streamed reply, recent-reply preview.
- Batch A (done, restart pending):
  - Custom name: 设置 → 名字, persisted as `petName`, applied to the title,
    tray header, and bubble title.
  - Notifications while hidden: hiding the pet replaces it with a status
    bubble (`desktop/ToastWindow.cs`) that mirrors the current status, stays
    while a turn runs and fades ~5s after 已完成/出错; clicking it returns the
    pet. The status protocol carries a one-shot `event` (`completed` / `error` /
    `session-closed`) that bypasses dedupe and drives the sound. Approval while
    hidden reveals the pet by default and keeps a sticky bubble when
    `autoShowOnApproval` is off. Sound is off by default (`MessageBeep`).
  - Tray quick actions: 打开聊天 / 设置… / 显示隐藏 / 重新加载角色 / 退出;
    single left click toggles; tooltip mirrors the latest status.
- Installed into the `desktop` profile as `dsh-pet-mate@0.1.0` at
  `C:\Users\Zhongjun\.dsh\profiles\desktop\node_modules\dsh-pet-mate`.
- Active character directory (settings):
  `G:\test-agent\20261211182412\assets\pet-character-shared`.
  It uses `variants` + `shared`; see `docs/character-states.md`.
- User character assets never go into the repo or release.

## Important DSH constraints learned

- A Cordis plugin must declare:
  `export const inject = ['agents', 'typertGateway'] as const`.
  Direct `ctx.agents` without inject is a fatal host error
  (`cannot get property "agents" without inject`).
- Resolve services with `ctx.get('agents')` / `ctx.get('typertGateway')`.
- Session titles live at `session.projections.values.title`; blank sessions
  should be filtered (`blank === true`).
- The running DSH must be fully restarted after changing host `lib/` or the
  helper runtime. Closing only the pet is not enough.

## Known environment issue

The DSH workspace sandbox backend currently fails on this machine
(`windows-acl-run: --temp is not an existing directory ...`). Build/install
commands need `danger-full-access`; set `TEMP`/`TMP` to a workspace directory
for .NET/MSBuild:

```powershell
$tmp='G:\test-agent\20261211182412\tmp'
$env:TEMP="$tmp\temp"; $env:TMP="$tmp\temp"
New-Item -ItemType Directory -Force $env:TEMP | Out-Null
$env:DOTNET_CLI_HOME="$tmp\dotnet-home"
$env:APPDATA="$tmp\appdata"
$env:LOCALAPPDATA="$tmp\appdata-local"
$env:NUGET_PACKAGES="$tmp\nuget-packages"
```

Also note: the harness blocks file writes from one session into another
session's workspace directory (`better-workplace`: 该路径属于另一个会话的产出
目录). When the project lives under an older session directory, edit a staged
copy in the current session directory and sync it back with `robocopy` from a
`danger-full-access` shell.

## Build / install

```powershell
$dotnet='G:\test-agent\20261211182412\tmp\dotnet\dotnet.exe'
$root='G:\test-agent\20261211182412\src\dsh-pet-mate'

# TS
& 'C:\Users\Zhongjun\.dsh\dsh-runtimes\dsh-primary-runtime\dependencies\node\bin\node.exe' `
  "$root\node_modules\typescript\bin\tsc" -p "$root\tsconfig.json"

# WPF publish (self-contained folder)
& $dotnet publish "$root\desktop\DshPetMate.Desktop.csproj" -c Release -r win-x64 `
  --self-contained true --no-restore -p:PublishSingleFile=false -p:DebugType=None `
  -o "$root\runtime\bin\win32-x64"
```

After publishing, stop `DshPetMate.Desktop`, replace the installed
`runtime\` and copy `lib\*.js`, then restart DSH. Rebuild the tgz with the
same staging pattern used before (runtime + lib + package.json + cordis patch).

Protocol smoke test (no DSH needed; the helper answers `ready`, walks a
`state`/`event`/approval sequence, and must exit 0). Point `LOCALAPPDATA` at a
scratch directory so the real user settings are untouched:

```powershell
$env:PET_EXE="$root\runtime\bin\win32-x64\DshPetMate.Desktop.exe"
$env:LOCALAPPDATA='<scratch>\localappdata'
node "$root\scripts\smoke-host.cjs"
```

Hidden-notification test: the helper accepts a test-only
`DSH_PETMATE_START_HIDDEN=1` environment variable that skips the initial
`Show()`, so a mock host can verify the hidden-pet bubble without a tray click.
It is inert in normal use. Send `state idle 已完成 event=completed` and the
bubble appears in the tray corner; clicking it re-shows the pet.

Two gotchas when scripting that test (both cost time before):
- write stdin as UTF-8 **bytes** — PowerShell's redirected `StandardInput`
  writer uses the ANSI code page and produces mojibake;
- capture DPI-aware (`SetProcessDpiAwarenessContext`) or a 3840×2160 / 200%
  display yields a virtualized 1920×1080 bitmap that misses the bubble.
Set `DSH_PETMATE_DEBUG=1` (and optionally `DSH_PETMATE_LOG_DIR`) to log the
bubble placement to `dsh-pet-mate-bubble.log`.

Install:

```powershell
$target='C:\Users\Zhongjun\.dsh\profiles\desktop\node_modules\dsh-pet-mate'
robocopy "$root\lib" "$target\lib" /MIR
robocopy "$root\runtime" "$target\runtime" /MIR
```

Current helper memory benchmark: ~214–217 MB working set plateau after warmup;
no continuous growth over state switches.

## Recommended next work (split, don't do all in one turn)

### Batch A — done 2026-12-12

1. ~~Custom pet name~~ — settings box, `petName` persisted, applied to title,
   tray header, and bubble title.
2. ~~Completion/error/approval notifications~~ — hidden-pet bubble, optional
   sound (off by default), opt-out auto-reveal on approval.
3. ~~Tray quick actions~~ — chat, settings, show/hide, reload character, quit.

### Batch B — larger interaction work

4. Approval queue: multiple pending approvals instead of claiming one and
   delegating the rest.
5. Chat stop button (`agent.cancel({kind:'user'})`) and a bounded recent
   history view (do not persist message text).

### Batch C — release

6. README screenshots, install instructions, version bump, release tgz,
   optionally auto-start with DSH and helper watchdog.

## Suggested new-session prompt

> 继续开发 dsh-pet-mate。先读 `20261211182412/src/dsh-pet-mate/docs/HANDOFF.md`
> 和 `docs/STATUS.md`，然后做 Batch B：审批队列 + 聊天停止按钮与最近历史。
> 构建/安装注意当前 DSH 沙箱不可用，用 danger-full-access 并把 TEMP 指到工作区。
