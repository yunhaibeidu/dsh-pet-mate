# 叹灵桌宠 · 状态与角色包说明

## 现有角色包

| 包 | 路径 | 说明 |
|---|---|---|
| 当前（已复制到本机） | `G:\test-agent\assistant\pet-character` | `build_pet_character.py` 从 `assistant\set` 的 WebP 重新生成；`question` 为挥手（wave_01）；10 状态、609 帧、300×571、约 73.2 MB |
| 旧 V1（文档记录的日常版） | `G:\myfile\叹灵\assistant\pet-character` | 色键 + 手修版；`question` 为摸头；带 `question_backup_7714`、`responding - 副本`；10 状态、609 帧、约 72.3 MB |

两套除 `responding` 外，逐帧哈希都不同（重新编码/不同源），**不是简单的同一套副本**。想用哪套，在桌宠右键 →「设置…」→「更换角色…」选择对应目录即可，路径会保存。

## 状态量与复用

10 个状态全部来自不同源动作，**没有完全重复的帧**，所以不能靠删帧合并；但可以按“常用 5 状态 + 别名回退”收敛：

| 建议保留 | DSH 状态 | 别名回退（动作缺省时） |
|---|---|---|
| `idle` | 空闲 / 已连接 | — |
| `thinking` | 思考 | `thinking-working` → thinking |
| `working` | 工作 / 回复中 | `responding` → working |
| `waiting` | 等待审批 / 提问 | `question` → waiting |
| `success` | 完成 | `error` / `disconnected` → idle（想保留可留第 6 个 `error`） |

如果只保留 5 个目录，加载器会按上表自动回退，不会报错；状态文字仍会显示“发生错误/会话已关闭”，只是动作复用 idle。

## GIF 说明

`CV-learning/20261204121241/docs/桌宠工作记录.md` 明确记录：

> **GIF 只适合分享，不适合插件**：GIF 仅 1 位透明，边缘必锯齿。插件用 PNG 序列（完整 alpha）。

因此不要把这套素材转成 GIF 再喂给插件；当前包本身就是 PNG 序列。`GIF` 只建议用于分享预览。

## 多动作随机

一个状态可以配多个 clip（`actions` 数组或 `variants`），每次进入该状态随机选一个：

```json
"variants": {
  "idle": [
    { "frames": ["yawn/001.png", "yawn/002.png"], "frameDurationMs": 100 }
  ]
}
```

改完在右键菜单点「重新加载角色」，不需要重启 DSH。

## 共享动作（同一段帧给多个状态用）

不想复制帧时，用 `shared` 定义一次，再在 `variants` 里用字符串引用：

```json
"shared": {
  "facepalm": {
    "frames": ["thinking-working/001.png", "...", "thinking-working/061.png"],
    "frameDurationMs": 83
  }
},
"variants": {
  "idle": ["facepalm"],
  "working": ["facepalm"],
  "error": ["facepalm"]
}
```

最新偏好（工作区副本 `assets\pet-character-shared`）：

- `idle`：原待机 + `speaking`（旧 responding 的说话/挥手）+ `hairflip`（撩发）+ `tsundere`（傲娇）；**不使用 `headpat`、不使用叹气**
- `thinking`：原思考 + `headpat`（**旧 V1 question 的真摸头**）+ `facepalm`（叹气）
- `working`：原工作 + `facepalm`（叹气）
- `error`：原傲娇 + `facepalm`（叹气，保留）

当前包的 `question` 是挥手版（`wave_01`），半透明比例约 14.3%，有已知手指半透明帧，容易显得软；`headpat` 已改为从旧 V1 的 `question` 复制出来的 60 张摸头帧，放在工作区副本的 `headpat\` 目录。待机的挥手改用旧 `responding`（`speaking`），alpha 约 11.4%，发丝正常。

本机 `%LOCALAPPDATA%` 配置可能仍是旧版本；在设置里「更换角色…」选中工作区副本即可切换过去。

随机规则：**每次进入该状态时**，把原动作和 variants 放进候选池，等概率抽一个；抽中后一直循环，直到状态改变。不会每帧/每圈重抽，目前没有权重。

工作区副本的待机有 4 个候选（含原待机），安静待机占 25%；错误有 2 个候选（傲娇/叹气），各 50%。备份：
`assets\pet-character-shared\character.json.bak-before-headpat-clean`；更早的 `.bak-before-idle-tsundere`、`.bak-before-idle-wave` 也在同一目录。

随机只发生在**进入该状态时**；如果 idle 持续很久，不会在循环中途自动换动作（需要的话可以后续加“每 N 圈随机”）。

## 头发虚化 / alpha 检查

- 当前包和旧 V1 都是 **300×571 色键版**，可见像素中约 9–11% 是半透明边缘，属于正常抗锯齿，不是整片发丝 alpha 掉到 0.8。
- `question` 的半透明比例约 14%，来自已知的 16 张手指半透明帧（`docs\待修帧清单.md`），不是头发。
- V3（RVM）才是文档里“发丝发灰、虚化”的版本，不推荐；V2 带房间背景，不是透明版。
- 加载器原先按 360px 解码 300px 源图，等于先放大再缩小，会额外软化发丝；现在已改为**按原图分辨率解码**，只在显示阶段缩放。

所以不需要为头发重新生成整套素材；如果重生成，仍应走色键、不要用 RVM。
