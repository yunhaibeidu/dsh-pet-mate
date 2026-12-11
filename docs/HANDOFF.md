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

Current helper memory benchmark: ~214–217 MB working set plateau after warmup;
no continuous growth over state switches.

## Recommended next work (split, don't do all in one turn)

### Batch A — low risk, high perceived value

1. Custom pet name: settings text box, persist `petName` in
   `%LOCALAPPDATA%\dsh-pet-mate\settings.json`, apply to `TitleText`.
2. Completion/error/approval notifications: when the pet is hidden, show a
   bubble/tray notification; optional sound off by default.
3. Tray quick actions: open chat, settings, show/hide, quit.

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
> 和 `docs/STATUS.md`，然后做 Batch A：自定义名称 + 完成/错误通知 + 托盘快捷项。
> 构建/安装注意当前 DSH 沙箱不可用，用 danger-full-access 并把 TEMP 指到工作区。
