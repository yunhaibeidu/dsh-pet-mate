中文 | [English](README.en.md)

# dsh-pet-mate

**DeepSeek Harness (DSH)** 的桌面桌宠插件，Windows 优先。

## 现在可用的功能

- 原生透明 Windows 桌宠（WPF, .NET 10）与托盘图标
- 状态气泡由真实 DSH 会话事件驱动
- 在桌宠气泡里批准/拒绝（紧凑卡片）；并发审批在卡片内排队，而不是退回 DSH 界面
- 桌宠聊天：选择 DSH 会话、多行输入、流式回复
- 自带角色：GIF / PNG 清单；素材留在本地
- 自定义名字、隐藏时的完成/出错气泡、托盘快捷操作
- 记忆屏幕位置；审批卡显示来源会话
- 点击完成气泡打开聊天，并预选该会话
- helper 看门狗：桌宠进程崩溃后由插件重新拉起

## 桌宠聊天

双击桌宠打开小型输入气泡。气泡会列出本机 DSH 会话（id + 标题）供选择；Enter 发送，Esc 关闭。
勾选 **固定跟随此会话** 后，桌宠只跟随该会话的状态，发送也发到那里，而不是跳到最近被操作的会话。
固定状态保存在 `settings.json`，会话消失时自动清除。输入框是多行的：随文字增长，超过 110px 滚动，
Shift+Enter 换行。助手文本流式进入气泡，回合结束后标记完成。**停止** 与 DSH 自己的停止按钮使用相同原因
（`agent.cancel({ kind: 'user' })`）。最近 6 条对话只存在内存中（从不写盘），显示在输入框上方；
模型本身仍然收到完整会话历史，这只是 UI 预览。文本仅通过本地 stdin/stdout JSON Lines 管道传输。

## 通知与托盘

桌宠可以隐藏，工作继续进行。隐藏后由托盘角落的小状态气泡代表：显示当前状态，agent 工作期间常驻，
到达终态（已完成 / 出错）约 5 秒后淡出。点击气泡把桌宠叫回来。审批请求要么直接显示桌宠（默认），
要么保持一条「需要审批」气泡，取决于 **设置 → 审批请求时自动显示桌宠**——审批会阻塞 agent，所以不会被静默。
通知声音默认关闭，开启后跟随 Windows 声音方案。

托盘菜单提供 **打开聊天**、**设置…**、**显示/隐藏**、**重新加载角色**、**退出**；左键单击切换桌宠，
悬停提示也会同步最新状态。桌宠会记住位置（设置 → 记住并恢复桌宠位置），点击完成气泡会打开聊天并
预选刚结束的会话。审批卡可显示来源会话（设置 → 审批卡显示来源会话）。

设置里把声音分成两组：**事件通知音（完成 / 出错 / 审批）** 有独立开关和目录，
**启动问候音（独立开关）** 可以单独静音。

没有角色素材时，桌宠是紧凑的深色卡片（只有名字 + 状态）；把 `character.json`、`character.gif`
或 `frames/*.png` 放进角色目录，角色会自动出现。

## 互动

快速点三下桌宠，它会在名字上方的小气泡里随机说一句台词，几秒后自动隐藏。单击切换角色变体，
双击打开聊天——第三下会转成随机台词，而不是打开聊天。

台词保存在 `%LOCALAPPDATA%\dsh-pet-mate\lines.txt`（纯文本，每行一句，最多 200 行、每行 80 字），
也可以在 **设置 → 互动台词** 里编辑。没有该文件时使用内置默认台词。这里也是后续本地 AI 回复的占位：
同一个气泡可以显示生成的文本。

## 本地 AI（Ollama，可选）

默认关闭。在 **设置 → 本地 AI** 里选择地址（默认 `http://127.0.0.1:11434`）和模型——
下拉会列出已安装模型，**刷新** 重新读取，也可以手填任意模型名。开启后，三击会向本地模型要一句短话，
而不是从 `lines.txt` 里挑；任何错误、超时或空回复都会回退到台词库。

只会发送桌宠自己的闲聊上下文（系统提示 + 最近两轮）；DSH 会话、工具输出、文件和凭据永远不会发送，
地址默认是本机。本机实测：`qwen2.5vl:3b`（已安装的最轻聊天模型）冷启动约 5 秒（含加载），
显存 2.7 GB，100% GPU；热回复更快。想要更好的中文可以换 `qwen2.5:7b-instruct`，
内存紧张时用 1.5B 级别模型。

## 通知音效（可选，本地）

本项目不打包、不下载任何音频。把 `greeting.wav`、`completed.wav`、`error.wav`、`approval.wav`
（也支持 `.mp3` / `.wma`）放进 `%LOCALAPPDATA%\dsh-pet-mate\sounds`，或在 **设置 → 通知音效**
里选择其他目录。`greeting` 在桌宠连接 DSH 时播放一次；其余在完成、出错、审批时触发。
**启动问候音** 是独立开关（默认开），可以只静音启动问候；**通知声音**（默认关）控制完成/出错/审批。
找不到文件时回退到 Windows 系统提示音，**试听** 会播放第一个找到的文件。

本机目录里的片段是用 `edge-tts`（微软晓伊神经音色，和 airvoz.com 提供的是同一个）在 `localai`
conda 环境生成的；`sounds-bright` 是更明亮的版本，旧的 Windows 系统 TTS 版本在
`sounds-yaoyao` 和 `sounds-huihui`。任何文件都可以替换成你自己的录音。

## 图标

bundle 导出 `icon.png`（插件管理/设置里可见），桌面 helper 自带托盘用 `icon.ico`
（16/24/32 用脸部特写，更大尺寸用整图）。托盘图标可在 **设置 → 托盘图标** 里换成用户自己的 `.ico`
（路径存于 `settings.json`），重装后仍保留；插件页图标始终来自 bundle。

本仓库的图标素材由项目作者提供；发布前请确认你有再分发权，若使用其他素材请替换文件。

## 角色素材

本仓库**不打包**任何角色美术。用户把自己拥有的 GIF / PNG 放在本机；这些文件留在本地，永远不进入发布包。
不要分发你没有权利的素材。

当前实现会读取：

- `%LOCALAPPDATA%\dsh-pet-mate\character\character.json` 及其 PNG `actions`（首选，旧版宠物工具生成的格式），
- `%LOCALAPPDATA%\dsh-pet-mate\character\character.gif`，或
- `%LOCALAPPDATA%\dsh-pet-mate\character\frames\*.png`（按文件名排序）。

清单里的动作名对应 DSH 状态：`idle`、`thinking`、`working`、`responding`、`waiting`、`success`、
`error`、`disconnected`。

想让一个状态有多个动画，可以把该动作写成**片段数组**，或添加 `variants` 对象；每次进入该状态时随机选一个片段：

```json
"variants": {
  "idle": [
    { "frames": ["idle/001.png", "idle/002.png"], "frameDurationMs": 83 },
    { "frames": ["yawn/001.png", "yawn/002.png"], "frameDurationMs": 100 }
  ]
}
```

角色在桌面上是透明背景。把鼠标悬停在桌宠上滚动滚轮可将它从 80px 缩放到 360px。右键桌宠打开
**设置…**：名字、角色大小、背景色、背景不透明度、显示名字/状态、**更换角色…**（选择含清单的任意目录）、
通知声音、**审批请求时自动显示桌宠**、**重新加载角色**（添加帧后无需重启 DSH）。设置保存在
`%LOCALAPPDATA%\dsh-pet-mate\settings.json`。

五个状态的素材包就够用：`idle`、`thinking`、`working`、`waiting`、`success`。缺失的
`responding`/`thinking-working`/`question`/`error`/`disconnected` 会按
[`docs/character-states.md`](docs/character-states.md) 里的回退规则处理。**不要**把 PNG 序列转成 GIF
给插件用——GIF 只有 1 位透明度，边缘会有锯齿；GIF 只用于分享。

开发时可以用环境变量 `DSH_PETMATE_CHARACTER_DIR` 覆盖该目录。没有素材时桌宠显示紧凑卡片。

## 环境要求

- DSH 0.4.x（bundle 声明 `>=0.4.0-rc.1 <0.5.0`）
- Node.js `>= 22.19`（构建宿主插件）
- .NET 10 SDK（仅在重新构建桌面端时需要；发布包已自包含）

## 开发

```bash
npm install
npm run build
```

宿主入口是 `src/index.ts`，构建输出到 `lib/`。

## 安装

Windows 10/11 (x64)。适用于 DSH 0.4.x；bundle 声明 `>=0.4.0-rc.1 <0.5.0`。
桌面 helper 自包含，不需要安装 .NET 运行时。

1. 从 npm 安装 `@yunhaibeidu/dsh-pet-mate`（推荐），或从 GitHub Release 下载 `dsh-pet-mate-0.1.5.tgz`（或自行构建）。
2. 在 DSH 插件页安装，或作为 profile 的 `file:` 依赖，并启用 **dsh-pet-mate**。
3. 重启 DSH。桌宠出现；右键 **设置…**，双击聊天。

### 通过 DSH 自定义插件索引安装

DSH 的“发现”使用**自定义插件索引**，不内置索引源。本仓库提供索引文件：

`https://raw.githubusercontent.com/yunhaibeidu/dsh-pet-mate/main/market/index.json`

在 DSH 中打开 **插件 → 实验性插件 → 开启「自定义插件索引」→ 发现 → 添加索引源**，粘贴上面的 URL 后搜索 **DSH Pet Mate** / `dsh-pet-mate`，安装 `@yunhaibeidu/dsh-pet-mate@0.1.5`。索引收录不是官方审核市场收录，需要使用者手动添加索引源。

helper 未签名，首次启动时 Windows SmartScreen 可能提示。插件不发起网络请求；
可选的本地 AI 只与 `127.0.0.1` 上的 Ollama 通信。

## 分发与市场

- npm：`@yunhaibeidu/dsh-pet-mate`（包含自包含的 Windows helper，压缩包约 70 MB）。
- 或从 GitHub Release 下载 `.tgz`（或自行构建）。

DSH 不内置索引源；本仓库提供一个自定义插件索引（见上文），需要手动添加 URL，并非官方审核市场收录。bundle 结构遵循 DSH 插件格式；`engines.dsh` 为 `>=0.4.0-rc.1 <0.5.0`，包含构建好的 `lib/`。

## 隐私

桌宠设计为本地运行。除了 DSH 针对所选会话显式暴露的内容，它不应读取凭据、提示词、工具参数或对话历史。
桌面 helper 只接收本项目定义的有边界协议消息。

## 许可证

MIT，见 [LICENSE](LICENSE)。
