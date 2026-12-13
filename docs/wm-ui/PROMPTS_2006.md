# 2006 风格 UI：给其他 AI 生图用的提示词包

> 配套锚图：`08_anchor_2006_240x320.png`（原尺寸）、`08_anchor_2006_240x320_x2.png`（2 倍，看着更清楚）
> 这两张图**务必一起发给对方**——生图模型看一张参考图，比看 500 字描述管用十倍。

---

## 0. 先认账：我上一版为什么不像 2006

| 元素 | 我上一版（错） | 2006 的真实样子 |
|---|---|---|
| 视觉语言 | 扁平、深色、圆角卡片 | **Win32 3D 斜面**，凸起按钮 + 凹陷输入框 |
| 底色 | `#0E1520` 深蓝黑 | **`#ECE9D8` 灰米色** + 白色列表 |
| 顶栏 | 自绘汉堡菜单 + 标题 | `26px` 蓝渐变 + **左 Start 四色旗 + 右上 OK X** |
| 底栏 | 4 个 tab + 图标 | `26px` **两个软键**：「菜单」「退出」 |
| 行高 | 112px @480 宽 | `36–44px` @240 宽（一屏 6–8 行） |
| 字号 | 25/21/19px | **Tahoma 9pt ≈ 12px** + 11px 副标题 |
| 图标 | 线条、单色 | **16×16 彩色像素图**，带高光/阴影 |
| 分隔 | 无 | **1px 点线** |
| 留白 | 16px 到处留 | 几乎没有留白，贴边 |
| 滚动条 | 4px 细条 | **14px，带上下箭头按钮** |

一句话：我做的是"2010 年 HTC Sense 之后"的样子，你要的是"2005 年 Pocket PC"的样子。

---

## 1. 2006 的硬规格（发提示词前先自己心里有数）

```
分辨率   240×320 QVGA（主流） / 480×640 VGA（高端，如 HTC Universal）
         480×800 是 2009 年 HD2 才有的，2006 年不存在
色深     16bpp（65K），渐变会出色带 → 渐变只用在标题栏、软键栏

顶栏     26px：左 Start 旗(14×14 四色块) / 中 标题(Tahoma 9pt 粗体白字)
                / 右 信号 + 电池 + OK(X) 凸起按钮
工具栏   22px：16×16 彩色图标 + 11px 文字，每个按钮是一个凸起矩形，
                按钮之间有 1px 明暗双线分隔
列表     白底，行高 36–44px，两行文字（12px 黑 + 11px #565656 灰）
                1px 点线分隔，选中行整行 #316AC5 蓝底白字
滚动条   14px：凹槽 + 上下箭头凸起按钮 + 凸起滑块
软键栏   26px：左「菜单/选项」右「退出/完成」，黑字 11px 粗体，前面配 16px 小图标
控件     凸起 = 左上白 1px + 右下 #808080 1px
         凹陷 = 左上 #808080 + 右下白
字体     Tahoma 9pt（西文） / 宋体 12px（中文），没有雅黑
颜色     chrome #ECE9D8 / #D4D0C8，列表 #FFFFFF，选中 #316AC5，
         标题栏 #4C8ED9 → #1A4A8A 垂直渐变
禁止     圆角卡片 / 投影 / 模糊 / 深色模式 / 大留白 / 线性图标 / 手势
```

---

## 2. 生图模型的能力边界（决定了提示词怎么写）

| 能做 | 不能做 |
|---|---|
| 质感、配色、控件形状、"年代味" | 准确的汉字（99% 会糊成乱码） |
| 单屏构图的比例关系 | 准确的像素尺寸（你写 26px 它给你 40px） |
| 模仿参考图的风格 | 四个界面之间保持细节一致 |

所以提示词要写成这样：

1. **一次只要一屏**，不要"生成一套 APP 的 4 个页面"；
2. **要"截图"，不要"手机样机"**——明确说 `flat screenshot, no device frame`；
3. **允许文字乱码**——写 `small UI text may be illegible`，否则它会为了画字把布局搞乱；
4. **给参考图**——图生图/风格参考，比文字描述有效一个数量级；
5. **接受两次迭代**——第一张永远不对，用第一张做 img2img 再修。

---

## 3. 推荐工作流（4 步）

```
Step 1  把锚图当风格参考
        Midjourney:  --sref <锚图URL> --sw 100
        SD/Flux:     IP-Adapter 或 ControlNet，权重 0.6~0.8
        即梦/可梦:   上传参考图，风格强度 高
        GPT-image:  "参考这张图的视觉风格" + 附图

Step 2  一屏一屏生成（每屏只换"内容句"，风格锚不动）

Step 3  用第 7 节的清单打分，挑 2~3 张

Step 4  把挑中的图再喂回去做变体（denoise 0.35~0.5），改局部
```

---

## 4. 英文提示词（Midjourney / SDXL / Flux / DALL·E / GPT-image / Nano Banana）

### 4.1 风格锚（每次都粘这段，放最前面）

```text
A pixel-accurate screenshot of a Windows Mobile 5 Pocket PC application from 2006, QVGA 240x320, 16-bit color. Classic Win32 chrome: 26px blue gradient title bar with the four-color Start flag at the left, centered bold white app title, tiny signal and battery icons plus a beveled OK "X" button at the right. Below it a 22px toolbar of raised gray buttons with 16x16 colored pixel-art icons and 11px labels, separated by 1px highlight/shadow lines. A white list area with 40px rows: 12px black title, 11px gray subtitle, 1px dotted separators, and a classic 14px scrollbar with up/down arrow buttons. A 26px gray softkey bar at the bottom with two soft key labels and small icons. All controls are beveled 3D Win32 style. Gray-beige #ECE9D8 chrome, white list, #316AC5 selection blue. Dense information layout, almost no white space, no rounded corners, no drop shadows, no blur. Legacy PDA software, not a modern app.
```

### 4.2 内容句（换这一句就行）

| 屏幕 | 内容句 |
|---|---|
| 首页/列表 | `Content: a video-sharing app "recommended" list — a 分区 dropdown at the top, six rows of video titles with uploader, view count and duration, the first row highlighted in blue.` |
| 视频详情 | `Content: a video detail page — a small 4:3 thumbnail at top left, long title, uploader line, then a row of three raised buttons, then a "分P" section with numbered episode rows.` |
| 播放器 | `Content: a landscape media player — black video area with a thin 1px border, a raised toolbar strip at the bottom with big beveled play / pause / seek buttons and a time label.` |
| 登录 | `Content: a login screen — two sunken text fields with labels, one raised "登录" button, and a "扫码登录" link at the bottom.` |
| 设置 | `Content: a settings list — rows of checkboxes and dropdowns with Chinese labels, grouped under thin 1px group-box headers.` |

### 4.3 结尾压一句

```text
Small UI text may be illegible placeholder glyphs. Flat screenshot only: no phone mockup, no device frame, no hands, no perspective, no drop shadow around the image, no watermark.
```

### 4.4 参数建议

- **Midjourney**：`--ar 3:4 --style raw --s 50 --v 6.1` + `--sref <锚图>`；不要 `--stylize` 太高，否则会"美化"成现代 UI。
- **SDXL / Flux**：28~32 steps，CFG 4~6，加 IP-Adapter 参考图；分辨率 768×1024 再缩到 240×320 看效果。
- **DALL·E / GPT-image**：直接说"仿照这张参考图的风格，生成 240×320 截图"；它对文字更听话，但会把字号画大。
- **Nano Banana / Seedream**：中文支持最好，用第 5 节的中文提示词 + 锚图。

### 4.5 如果一定要 480×800（HD2 的真实分辨率）

2006 年没有这个分辨率。两种做法，选一种，别混：

**A. 像素放大（推荐给"味道"）**
```text
Same design, but render it as a 240x320 screenshot scaled up 2x with nearest-neighbor,
so every pixel is a crisp 2x2 block. Visible pixel grid, slightly aliased Chinese text,
no smoothing, no anti-aliasing.
```

**B. 2006 密度 ×2（推荐给"能用"）**
```text
Same 2006 Win32 chrome, but the whole layout is scaled 2x for a 480x800 screen at 192dpi:
title bar 52px, toolbar 44px, list rows 80px, Tahoma 18px, softkey bar 52px.
Keep the exact same 2006 proportions and colors — do not modernize anything.
```

---

## 5. 中文提示词（即梦 / 可梦 / 文心 / 豆包 / 通义 / Seedream）

```text
一张 2006 年 Windows Mobile 5 掌上电脑软件的截图，240×320，QVGA，16 位色。

界面结构：顶部 26 像素蓝色渐变标题栏，左边是四色 Windows 开始旗，中间白字粗体标题，
右边是信号、电池图标和一个凸起的 "X" 确定按钮；
下面 22 像素工具栏，一排凸起的灰色按钮，每个按钮里是 16×16 的彩色像素图标加 11 像素文字，
按钮之间有 1 像素的明暗分隔线；
中间是白色列表区，行高 40 像素，每行两行字（12 像素黑色标题 + 11 像素灰色副标题），
行与行之间是 1 像素点线，右侧是带上下箭头的 14 像素经典滚动条；
底部 26 像素灰色软键栏，左边"菜单"右边"退出"，各配一个小图标。

风格要求：所有控件是 Win32 3D 斜面（凸起按钮、凹陷输入框），灰米色 #ECE9D8，
选中行是 #316AC5 蓝底白字，字体是 Tahoma 和宋体，信息很密，几乎没有留白，
没有圆角、没有投影、没有模糊、没有深色模式。

内容：一个视频网站的"推荐"列表，顶部有"分区"下拉框，下面六行视频标题、UP 主、播放量、时长，
第一行是蓝色选中状态。

只要截图，不要手机样机、不要外壳、不要手、不要透视、不要水印。
小号文字可以是乱码。
```

**反向提示词（Negative）**：

```text
flat design, material design, iOS, Android, modern app, rounded cards, drop shadow,
glassmorphism, blur, gradient mesh, thin line icons, hamburger menu, bottom tab bar,
dark mode, neon, large empty margins, smartphone mockup, device frame, hand, perspective,
watermark, logo, 4K photo, depth of field, bokeh
```

---

## 6. 常见翻车与修正

| 翻车 | 原因 | 修正 |
|---|---|---|
| 出来是深色现代 UI | 模型把"video app"联想成 YouTube/Netflix | 删掉 "video app"，改说 "a 2006 Pocket PC file browser listing video files" |
| 出了个 iPhone 外壳 | 没写 "screenshot only" | 加 `flat screenshot, no device frame`，并 `--no phone` |
| 字特别大、行特别少 | 模型按现代触屏习惯画 | 明确 `40px rows, 12px text, 8 rows visible`，并加 `dense, no white space` |
| 圆角/卡片 | 训练集里现代 UI 太多 | 加强 `sharp 1px beveled rectangles, no rounded corners`，参考图权重拉到 0.85 |
| 渐变好看但不像 16bpp | 默认高色深渲染 | 加 `16-bit color banding, visible dithering` |
| 中文全是乱码方块 | 必然 | 接受它；结构和质感对了就行 |

---

## 7. 验收清单（拿到图先打这 10 分）

| # | 检查项 | 分 |
|---|---|---|
| 1 | 顶栏有 Start 四色旗 + 右上 OK(X) | 1 |
| 2 | 底部是两个软键，不是 4 个 tab | 1 |
| 3 | 工具栏按钮是**凸起矩形**，有 1px 明暗边 | 1 |
| 4 | 列表行高看起来只有 36–44px（一屏 6 行以上） | 1 |
| 5 | 列表是**两行文字**（大字 + 小灰字） | 1 |
| 6 | 有 1px 点线分隔 + 经典滚动条 | 1 |
| 7 | 选中行是整行蓝底白字 | 1 |
| 8 | 底色是灰米色，列表是白底 | 1 |
| 9 | 没有任何圆角卡片/投影/模糊 | 1 |
| 10 | 整体"信息很挤"，不是"很有呼吸感" | 1 |

**≥8 分**才算可用，**10 分**基本可以照着写代码了。

---

## 8. 如果你用的是纯文本模型（Claude / GPT / Gemini）

生图模型给不了精确布局，但文本模型可以。下面这段让它输出**能直接实现的规格**：

```text
你现在是一位 2006 年 Windows Mobile 5 的 UI 设计师，为「老版哔哩」（第三方 B 站客户端）设计界面。
硬约束：
- 屏幕 240x320 QVGA（另出一份 480x640 VGA 的 2 倍版本）
- 16bpp 色深，不能用渐变做层次（除了标题栏/软键栏）
- 顶栏 26px（Start 旗 + 标题 + 信号/电池/OK X），底栏 26px 两个软键
- 工具栏 22px，16x16 图标 + 11px 文字，Win32 凸起按钮
- 列表行 36–44px，两行文字：12px 标题 + 11px 灰色副标题，1px 点线分隔
- 字体只有 Tahoma 9pt 和宋体 12px
- 不许圆角、投影、深色模式、大留白

请为「首页/推荐」这一屏输出：
1. 一张 ASCII 线框图（标注每个块的像素坐标和高度）
2. 一个规格表：控件 / 位置(x,y) / 尺寸 / 颜色 / 字号 / 内容
3. 三个"2006 年才有的细节"（例如焦点框、快捷键下划线、ToolTip、状态栏消息）
4. 明确说出你放弃了哪些现代交互，为什么
不要写代码，只要规格。
```

拿到这份规格，我可以直接照着在 .NET CF 里画，误差在 1px 内。

---

## 9. 你回传给我什么（越全，我下一版越准）

1. **用的是哪个模型、哪个版本**（SDXL / Flux.1 / MJ v6.1 / GPT-image / 即梦 3.0…）
2. **完整提示词**（原样复制，别改写）
3. **参考图用了哪张、权重多少**
4. **原图 PNG**（不要发微信/QQ 压过的截图，压过的图没法做风格分析）
5. **你自己觉得哪几张对、哪几张不对，为什么**（一句话就够）
6. 如果有 seed / CFG / steps，一起给

我拿到之后会做三件事：
- 按第 7 节清单给每张图打分，指出是"风格不对"还是"布局不对"；
- 把得分高的图拆成可实现的规格（坐标 + 颜色 + 字号）；
- 如果某张图的风格特别准，我会把它当新的风格锚，反过来重画整套 480×800。

---

## 附：一句话版本（懒人用）

> 生成一张 2006 年 Windows Mobile 5 掌上电脑软件的截图，240×320，16 位色，顶栏 26px 带 Windows 开始旗和右上 OK 按钮，底部两个软键「菜单」「退出」，中间白色列表行高 40px、Tahoma 12px 两行文字、1px 点线分隔、经典滚动条，所有控件都是 Win32 3D 斜面、灰米色 #ECE9D8、选中行蓝底白字，信息很密没有留白，不要圆角、不要投影、不要手机外壳，只要截图。
