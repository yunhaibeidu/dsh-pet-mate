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
- `success`：原开心 + `tsundere`（傲娇）

当前包的 `question` 是挥手版（`wave_01`），半透明比例约 14.3%，有已知手指半透明帧，容易显得软；`headpat` 已改为从旧 V1 的 `question` 复制出来的 60 张摸头帧，放在工作区副本的 `headpat\` 目录。待机的挥手改用旧 `responding`（`speaking`），alpha 约 11.4%，发丝正常。

本机 `%LOCALAPPDATA%` 配置可能仍是旧版本；在设置里「更换角色…」选中工作区副本即可切换过去。

随机规则：**进入该状态时**等概率抽一个；之后每完成 **10 轮循环**，如果该状态有多个候选，会再随机换一个不同动作；单击角色（不拖动）会立即切到下一个候选。每帧不会重抽，没有权重。

工作区副本的待机有 4 个候选（含原待机），安静待机占 25%；错误有 2 个候选（傲娇/叹气），success 有 2 个候选（开心/傲娇），各 50%。备份：
`assets\pet-character-shared\character.json.bak-before-success-tsundere`；更早的 `.bak-before-headpat-clean`、`.bak-before-idle-tsundere`、`.bak-before-idle-wave` 也在同一目录。

## 自动换 / 点击换

- 每个状态候选 >1 时，每完成 10 轮循环自动随机换一个（避免连续重复）。
- 61 帧 × 83ms ≈ 5.1s/轮，所以 10 轮约 51 秒换一次。
- 单击角色（左键按下后没有拖动）立即切到下一个候选；拖动仍是移动窗口。
- 只是本地解码/切换帧，不发请求、不耗 token；每次切换会解码新动作的 61 张 PNG，短时占用 CPU，随后释放旧帧。
- 审批面板打开时，点击由按钮/滚动条处理，不会触发换动作。

随机只发生在**进入状态时**、**每 10 轮循环**或**单击**；不会每帧乱跳。

## 头发虚化 / alpha 检查

- 当前包和旧 V1 都是 **300×571 色键版**，可见像素中约 9–11% 是半透明边缘，属于正常抗锯齿，不是整片发丝 alpha 掉到 0.8。
- `question` 的半透明比例约 14%，来自已知的 16 张手指半透明帧（`docs\待修帧清单.md`），不是头发。
- V3（RVM）才是文档里“发丝发灰、虚化”的版本，不推荐；V2 带房间背景，不是透明版。
- 加载器原先按 360px 解码 300px 源图，等于先放大再缩小，会额外软化发丝；现在已改为**按原图分辨率解码**，只在显示阶段缩放。

所以不需要为头发重新生成整套素材；如果重生成，仍应走色键、不要用 RVM。
