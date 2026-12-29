# dsh-pet-mate — maintainer handoff

Updated: 2026-12-29 (Asia/Shanghai)

Read `README.md` (Chinese, primary) / `README.en.md` first, then `docs/STATUS.md` for the current
release state. This file is the short workflow for a new maintainer session. Older batch-by-batch
notes (Batch A, etc.) are preserved in git history.

## State at handoff

- Public GitHub `main` = `482a8a8` plus the 2026-12-29 docs refresh; tag **`v0.1.5`**;
  npm **`@yunhaibeidu/dsh-pet-mate@0.1.5`** is `latest`.
- `engines.dsh`: `>=0.4.0-rc.1 <0.5.0`; verified on DSH **0.4.0-rc.2**.
- `market/index.json` lists only 0.1.5 (0.1.4 and earlier lack the DSH 0.4 approval-listener fix).
- The private personal edition (0.4.x) is a separate repository and is not synced code-for-code
  with this public package.

## Build and test

```bash
npm install
npm run build        # tsc -p tsconfig.json
npm test             # node --test test/approval-bridge.test.mjs test/status-bridge.test.mjs test/dialogue-bridge.test.mjs
```

- Host tests: **25/25** as of 2026-12-29. On sandboxed Windows, `node --test` may fail with
  `spawn EPERM` because the mock helper cannot be spawned; rerun with full access.
- WPF helper (only when `desktop/` changed; needs .NET 10 SDK):

```powershell
dotnet publish desktop/DshPetMate.Desktop.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=false -p:DebugType=None `
  -o runtime/bin/win32-x64
```

`runtime/` is built output; do not hand-edit it. `lib/` is generated and git-ignored.

## Packaging and release

1. Bump `version` in `package.json` (and README install/version strings that name a version).
2. `npm run build` and run the tests.
3. Stage `package.json`, `cordis.patch.yml`, `README.md`, `README.en.md`, `LICENSE`, `NOTICE`,
   `locale/`, `lib/`, `runtime/`, `icon.png` and create `tar -czf <staging>/dsh-pet-mate-<ver>.tgz -C <staging> package`.
   Never ship character art, audio packs, local settings, or personal paths.
4. Commit, tag `v<ver>`, push `main` and the tag, create the GitHub Release if desired.
5. Publish to npm with a **temporary** granular token (Bypass 2FA), then **revoke it in
   npmjs.com → Access Tokens and remove `_authToken` from `~/.npmrc`**. Granular Bypass 2FA tokens
   cannot be revoked through the npm CLI (`npm token revoke` returns 403); the account holder has to
   delete it on the website. Do this immediately after publishing.
6. Update `market/index.json`: add an entry to `plugins[0].versions` with `version`,
   `publishTimestamp` (Unix seconds), `source: { "type": "npm" }` and `engines.dsh`; remove versions
   that are not safe/supported. Push the index together with `main`.
7. Verify: npm dist-tags, GitHub tag, `main` HEAD and raw `market/index.json` all agree.

The custom index is **not** an official marketplace; users must add its URL manually under
**插件 → 实验性插件 → 自定义插件索引 → 发现 → 添加索引源**.

## DSH 0.4 compatibility notes

- Cordis event listeners take an options object: use
  `ctx.on('approval/request', handler, { prepend: true })`. The older boolean third argument is no
  longer treated as `prepend` (DSH 0.4.0-alpha.1 change), which would let DSH's own approval UI win
  before the pet. The `PetContext` listener type uses `new (...args) => { options?: { prepend?: boolean } }`.
- After a DSH upgrade, check the installed `docs/upgrade-guide/` in the DSH app for changed event
  options or service surfaces before releasing.
- `ask_user_question` is surfaced as the `question` state; the answer is still given in the DSH Web UI
  (only a connected web client can answer a live question).

## Known limitations

- End-to-end approval takeover inside the pet still deserves a real approval prompt after release;
  unit tests cover the bridge, not a live DSH permission dialog.
- Character animation depends on the user's manifest; missing actions fall back per
  `docs/character-states.md`.
- The public package is the early public feature set; the author's personal edition is much larger.
- Keep the two repos separate: do not copy personal-only code or the personal icon into this repo.

## Troubleshooting

- No pet appears: confirm the bundle is installed/enabled in the `desktop` profile, `dsh-pet-mate`
  shows active, and `lib/` + `runtime/` are present in the installed package.
- Helper exits repeatedly: check the watchdog limit (3 consecutive retries) and the host log;
  rebuild the self-contained runtime if `desktop/` changed.
- Chat tests use a mock host over stdin/stdout; write UTF-8 and filter windows by process id so a
  running real pet is not mistaken for the test instance.
