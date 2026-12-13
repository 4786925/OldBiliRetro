# OldBiliWM：把 OldBiliRetro 挪到 Windows Mobile 的可行性与 UI 方案

> 版本：v0.1（设计稿，尚未开工）
> 日期：2026-12-07
> 目标机器：HTC HD2（Leo），兼带 Windows Mobile 5/6.x 与 Windows CE 5/6/7
> 效果图：`docs/wm-ui/` 目录（`01_home_480x800.png` ~ `07_kit_480x980.png`，`gen_mockups.py` 可重跑）

---

## 0. 一句话结论

**能做，而且比想象中顺**——因为 OldBiliRetro 已经把最难的三件事（WBI 签名、playurl 降级链、双流兜底）跑通了，WM 版主要是换一层"手和脸"。

三个真正的硬点，按难度排序：

| # | 硬点 | 结论 |
|---|---|---|
| 1 | **TLS**：WM6.5 的 Schannel 只到 TLS 1.0，B 站 API 现在要 TLS 1.2+ | 必须自带 TLS 栈。**选 mbedTLS 2.28（Apache-2.0）**，wolfSSL 的 GPLv2 与本项目 GPL-3.0 不兼容 |
| 2 | **播放**：.NET CF 没有可用的解码器，DASH 的 `.m4s` 喂不进 MP4 splitter | 单流走 `durl` MP4 + DirectShow；双流用**两个 DirectShow 图（视频图+音频图）时钟对齐**，绕开 remux |
| 3 | **便携**：CAB 装到 SD 卡、换机不丢登录 | 全部状态放 `<EXE目录>\data\`，不碰注册表；但 **DPAPI 加密会锁设备，绝对不能用** |

UI 上不要复刻 Android。Android 版是"48dp 行高 + 15sp 正文 + ViewPager 横滑 + 长按菜单"，这套在 2010 年的电阻屏上等于自杀：行太矮、字太小、全是指针手势。**重新设计一套 480×800 的"大行高、大字号、一次只做一件事"的界面**，下面第 7 节是完整规范。

---

## 1. 可行性分级

| 功能 | 可行性 | 说明 |
|---|---|---|
| 登录（扫码 / 密码 / 导入 Cookie） | ✅ 容易 | 扫码需要上传轮询 + 显示二维码（项目里已有 Swetake QR 移植） |
| 首页/排行/分区/搜索 列表 | ✅ 容易 | 纯 HTTP + JSON + 自绘列表 |
| 视频详情、分P、评论 | ✅ 容易 | 同上 |
| 单流播放（MP4 H.264+AAC） | ✅ 可做 | DirectShow + HTC ROM 自带 H.264 filter |
| 弹幕 | ⚠️ 有技巧 | 需要独立的分层窗口做覆盖层（见 4.3） |
| 下载（断点续传） | ✅ 容易 | HTTP Range，注意 SD 卡掉电 |
| 双流（DASH 音视频分离） | ⚠️ 可做但要试 | 双图时钟同步，见 4.2 |
| 直播（FLV/HLS） | ❌ 先别做 | WM 没有 HLS，FLV 要自己解；HD2 软解 480p 直播会掉帧 |
| 私信/动态长文 | ✅ 可做 | 建议只做"看"，不做"发"（输入法体验太差） |
| 1080P / 4K | ❌ 没意义 | 480×800 屏，480P 足够，720P 是上限 |

**建议第一版砍到**：登录 + 首页/搜索/详情 + 单流播放 + 弹幕 + 下载 + 设置。评论、动态、私信放第二版。

---

## 2. 目标设备与硬约束

### 2.1 先纠正一个常见的误会：HD2 是电容屏

HTC HD2 是 **4.3 英寸 480×800 电容屏，支持多点触控**——它是当年第一批电容屏 WM 机（[ZDNet 发布稿](https://www.zdnet.com/article/htc-announces-hd2-with-large-capacitive-display-and-1ghz-processor/)、[SlashGear 规格表](https://www.slashgear.com/htc-touch-hd2-full-spec-list-revealed-0558921/)）。所以你手上这台点起来其实很准。

但**设计仍要按电阻屏做**，理由：

- 你要的"插到别的 WM 手机也能用"，那些机器（Touch Diamond2、Touch Pro2、Treo Pro、各种国产 WM）大多是电阻屏，笔尖精度 ±1px、手指精度 ±8px；
- 电阻屏**没有多点**，双指缩放、双指滑动一律不可用；
- 电阻屏要**按下去**才有事件，轻扫（fling）的识别率很差。

所以规范里所有"最小可点 88×88"都是按最差的电阻屏定的，在 HD2 上只会更舒服。

### 2.2 硬件与系统事实

| 项 | 值 | 对设计的影响 |
|---|---|---|
| 屏幕 | 480×800，4.3"，**65K 色（16bpp）** | 不要用渐变/阴影，会出色带；半透明叠加在 16bpp 上很贵 |
| CPU | 骁龙 QSD8250 1GHz 单核 + Adreno 200 | 能硬解 720P H.264；GDI+ 逐帧 alpha 合成会卡 |
| RAM | 448MB，但**单进程虚拟地址只有 32MB 槽** | 图片必须限尺寸 + 落盘缓存，不能一口气解 20 张封面 |
| OS | WM 6.5 / 6.5.5，**.NET CF 3.5 在 ROM 里** | 不用装运行时；CF 3.5 = 没有 LINQ、没有 `Assembly.Location` |
| 输入 | 电容多点 + 4 个硬件键（Home/返回/通话/挂断） | 硬件"返回"键要接管 |
| 存储 | microSD，FAT32，**无日志** | 写入必须"临时文件 + rename"，不能原地改 |

### 2.3 .NET CF 3.5 的几个坑（会直接咬人）

1. **`Assembly.Location` 抛 `NotSupportedException`**，`Application.StartupPath` 在 CAB 安装的机器上返回空串 → 一律用 `GetModuleFileName(IntPtr.Zero, ...)` 拿 EXE 全路径，再 `Path.GetDirectoryName`。
2. 没有 `System.Core`，**没有 LINQ、没有扩展方法**；JSON 继续用项目里那套手写 parser（`org.json` 的移植），别指望 Newtonsoft（能跑但太大）。
3. `System.Net.HttpWebRequest` 是有的，但它走的是系统 Schannel → **TLS 只到 1.0**，见第 3 节。
4. `TextRenderer.DrawText`（GDI）比 `Graphics.DrawString`（GDI+）快很多，中文小字号也更清楚 → **全部文字用 TextRenderer**。
5. 没有 `File.Replace`，`File.Move` 在目标存在时会失败 → 自己写 `WriteAtomic()`：写 `.tmp` → 删旧 → 改名 → 校验长度。
6. 编译器：VS2008 + WM6 SDK 就够（C# 3.0 语法可用，但别用 LINQ）。

### 2.4 字体

- 中文 ROM 自带**宋体（SimSun）**，部分 HTC ROM 带**微软雅黑**；英文 ROM 一个中文字都没有，界面会全是方块。
- 策略：默认 `Font("宋体", size)`；启动时探测 `%windir%\Fonts\*`，找不到中文字体就在 `data\font\` 里找 `*.ttf`，用 `AddFontResource`（coredll）临时加载。
- **不要**把整套雅黑打进 CAB（10MB+）。真要兜底，放一个可选的 `font.cab` 或让用户自己丢字体进去。
- 宋体在 12px/16px 是点阵，很锐；在 22~30px 是矢量，发虚。所以正文用 **20/21px**，标题用 **25/30px**，不要用 14/18 这种"半大不小"的字号。

---

## 3. 网络层：为什么必须自带 TLS

### 3.1 系统栈死在哪

- WM 6.5 的 Schannel 支持 SSL3 / TLS 1.0，**不支持 TLS 1.1/1.2**（后来的 CE 7 更新和 WP7 才有）。
- B 站 `api.bilibili.com` 现在默认协商 TLS 1.3，客户端只报 TLS 1.0 会直接被拒（[2026-12 实测 bilibili.com 默认 TLS 1.3](https://global.v2ex.co/t/1262612)）。
- 换句话说：**不改 TLS，连登录页都打不开**。这不是"优化"，是前置条件。

### 3.2 三选一

| 方案 | 许可 | 体积 | 移植难度 | 结论 |
|---|---|---|---|---|
| **mbedTLS 2.28 LTS** | Apache-2.0 | ~120KB（裁剪后） | 中（纯 C，无 OS 依赖，只需 entropy/time/file 三个回调） | ✅ **首选**，与 GPL-3.0 兼容 |
| OpenSSL 3.x | Apache-2.0 | ~1.5MB+ | 高（要 threads、文件系统、perl 生成，WM 上没人维护 wcecompat 了） | 备选，除非你要 DTLS/OCSP |
| wolfSSL | **GPLv2**（或商业） | ~80KB | 低 | ❌ **GPLv2-only 与 GPL-3.0 不兼容**，除非买商业授权 |

> 这一条很容易踩：wolfSSL 又小又快，很多人第一反应选它，但它的开源许可写死 GPLv2，和 GPL-3.0 项目静态链接是许可冲突。mbedTLS 的 Apache-2.0 没这个问题。

### 3.3 落地要处理的五件事

1. **熵源**：`MBEDTLS_ENTROPY_HARDWARE_ALT` → 调 `CryptGenRandom`（coredll）。
2. **时间**：证书校验要"现在几点"。WM 设备时钟经常是错的（换电池、没同步）。
   - 做法：把"上次成功校时的时间"存进 `data\clock.dat`，每次 HTTP 响应读 `Date` 头校正；
   - 校验时允许 ±7 天偏差；偏差更大就只校验"链 + 域名"，不校验有效期，并在 UI 上提示一次。
3. **证书**：内置一份 CA bundle（`data\cacert.pem`，可热更新），不要用系统的（WM 的根证书库老得可怜）。
4. **内存**：mbedTLS 默认 `SSL_IN_CONTENT_LEN` 16KB，连接一多就爆 32MB 槽 → 配成 4KB，并**限制并发连接数 ≤ 2**。
5. **HTTP 自己写**：不能用 `HttpWebRequest`（它不会走你的 TLS）。写一个最小的 HTTP/1.1 客户端：GET/HEAD、`Range`、`Connection: keep-alive`、gzip（可选，CF 没 zlib，要么带 miniz，要么不要 `Accept-Encoding`）。
   - B 站 CDN 对 HTTP/1.1 完全支持，不需要 HTTP/2。

### 3.4 API 侧不要重新发明

Android 版已经验证过的一套，**原样搬过去**：

- UA：用客户端 UA（不是浏览器 UA），否则 `playurl` 返回的清晰度会被砍；
- `Referer: https://www.bilibili.com`；
- `wbi` 签名（`BiliApi.signWbi` 那套 `mixinKey` + `w_rid`）；
- playurl 参数：`fnval=1` 要单流 `durl`；失败降级 `fnval=4048` 要 DASH；
- 短时缓存：B 站对同一 cid 短时间重复请求 playurl 会降级，Android 版已经做了并集累积，照抄。

---

## 4. 播放层

### 4.1 单流（第一版就做这个）

- 请求 `fnval=1` / `platform=html5` 拿到 **音画一体的 MP4**（H.264 + AAC），这是最省事的路。
- 播放器：**DirectShow**，C++ 写一个 200 行的 `obplayer.dll`，导出 6 个函数给 C# P/Invoke：

```
PlayerOpen(wchar_t* path, HWND hwnd, RECT rc)
PlayerPlay() / PlayerPause() / PlayerSeek(LONGLONG ms)
PlayerGetPos(LONGLONG* out) / PlayerGetDuration(LONGLONG* out)
PlayerSetRect(RECT rc) / PlayerClose()
```

- 内部就是 `IGraphBuilder` → `RenderFile` → `IVideoWindow::put_Owner(hwnd)` + `put_WindowStyle(WS_CHILD)` + `SetWindowPosition`。
- HTC 的 ROM 里有 MP4 splitter + H.264 硬解 filter（WMP 和 HTC Album 用的就是它），HD2 放 720P 无压力。**通用 CE 设备可能没有** → 兜底见 4.4。
- 屏幕 480×800，视频按 16:9 放到 480×270，竖屏看也够；横屏 800×480 全屏。

### 4.2 双流（未来 B 站只剩 DASH 时）

问题：DASH 给的是 `video.m4s` + `audio.m4s`，是 **fragmented MP4（moof）**，WM 的 MP4 splitter 基本不认。

两条路：

**A. 双播放器时钟对齐（推荐，和 Android 版思路一致）**

```
图1：video.m4s  → 只放视频，静音，渲染到窗口
图2：audio.m4s  → 只放音频，不出图
主循环（200ms）：
    pv = 图1.Position, pa = 图2.Position
    if |pv - pa| > 400ms: 图2.Seek(pv)          // 粗对齐
    elif |pv - pa| > 120ms: 图2.Rate = 1 ± 0.03  // 细对齐，微调播放速率
```

- 优点：不用解析 MP4 结构，`.m4s` 只要 splitter 能打开就行（HTC 的能开）；
- 缺点：两路解码 = 两倍 CPU；AAC 软解很轻（<5%），问题不大；
- 风险：seek 时两个图会短暂不同步，用"先暂停音频、seek 视频、再 seek 音频、一起播"规避。

**B. 自己 remux 成 progressive MP4**

- 解析 `moov/moof/trun`，重建 `stbl`（stts/stsc/stsz/stco），把两轨写进一个 MP4。
- 工作量约 1500~2500 行 C#，**可以在 PC 上先写好、用真机文件测**，不依赖设备。
- 优点：一次做好，之后所有播放器都能吃；可以顺便做"边下边播"。
- 缺点：fMP4 的各种边界（多 moof、tfdt、sidx）要处理干净。

**决策**：先做 A（一周内能验证），A 不行再上 B。**别一上来就写 B**。

### 4.3 弹幕：只画"字幕带"

DirectShow 的视频窗口是独立的子窗口，你在父窗口上画什么都盖不住它。方案：

- 开一个 **WS_EX_LAYERED 的顶层无边框窗口**，用 `UpdateLayeredWindow` 逐帧贴 32bpp 位图，位置精确覆盖视频区域；
- 关键优化：**只覆盖上面 1/3（480×300 左右）**，不是整屏。480×800 全屏 32bpp 每帧 1.5MB，HD2 上 20fps 会卡；只做 480×300 就是 576KB，能跑 20~24fps。
- 弹幕渲染用 GDI 画到 DIB 上（不要 GDI+），描边用"上下左右各偏移 1px 画黑字再画白字"，就是当年那一套，快且清楚。
- 密度控制：同屏 ≤ 24 条，滚动 8s 走完，同轨道检测重叠。

### 4.4 兜底：外部播放器

如果本机 DirectShow 打不开 MP4（老 CE 设备常见）：

1. 先试 `\Windows\wmplayer.exe`（几乎都有）；
2. 再试已安装的 CorePlayer / TCPMP（读 `HKLM\Software\Apps` 找，**只读不写**）；
3. 都不行 → 提示"已下载到 \Storage Card\OldBiliWM\download\xxx.mp4，请用系统播放器打开"。

这条兜底必须有，否则在非 HTC 机器上第一版就是"能看列表不能看视频"。

---

## 5. 便携化：这是整个方案里最值钱的部分

### 5.1 目录树

```
\Storage Card\OldBiliWM\
├─ OldBiliWM.exe          ← 主程序（.NET CF）
├─ obplayer.dll           ← DirectShow 薄封装（C++）
├─ mbedtls.dll            ← TLS（C）
├─ zlib.dll（可选）
├─ data\                  ← 唯一的状态目录
│  ├─ session.dat         ← SESSDATA / bili_jct / DedeUserID
│  ├─ settings.ini        ← 明文 INI，人可读可手改
│  ├─ theme.ini           ← 配色/字号覆盖（可选）
│  ├─ cache\              ← 封面缩略图（.raw 480×270 16bpp）
│  ├─ api\                ← 接口 JSON 缓存（带时间戳）
│  ├─ download\           ← 下载的视频
│  ├─ log\                ← 最近 3 个日志，滚动
│  └─ clock.dat           ← 上次校时
└─ font\ui.ttf（可选）
```

**规则：程序只认"自己 EXE 所在目录"，所有路径都从这里拼相对路径。** 这样：

- 卡插到别的机器，盘符叫 `存储卡` / `SD Card` / `Storage Card2` 都无所谓；
- 甚至整个文件夹拷到 `\My Documents\OldBiliWM` 也能跑。

### 5.2 "不碰注册表"的具体清单

| 通常做法 | 本项目做法 |
|---|---|
| 设置存 `HKCU\Software\...` | `data\settings.ini` |
| SESSDATA 存注册表/DPAPI | `data\session.dat`（见 5.5） |
| 用 `%AppData%` | `data\` |
| 关联文件类型（写 `HKCR`） | 不做，不注册任何关联 |
| 写 `HKLM\...\Uninstall` | CAB 安装时系统自己会写，**这是 wceload 干的，不是我们** |

> 唯一无法避免的"系统依赖"是 **.NET CF 3.5 运行时**。WM6.5 在 ROM 里，WM6.1 有些在 ROM、有些要装。CE 设备可能要单独装 `NETCFv35.wce.armv4.cab`。这一条要写进 README，但不要偷偷装。

### 5.3 路径解析（唯一正确写法）

```csharp
[DllImport("coredll.dll", SetLastError = true)]
static extern int GetModuleFileName(IntPtr hModule, StringBuilder buf, int size);

static string AppDir() {
    var sb = new StringBuilder(260);
    GetModuleFileName(IntPtr.Zero, sb, 260);
    return Path.GetDirectoryName(sb.ToString());
}
```

**不要**用 `Assembly.GetExecutingAssembly().Location`（CF 上直接抛异常），**不要**用 `Application.StartupPath`（CAB 安装后可能返回空串）。

### 5.4 换机换卡的五个坑

1. **盘符会变**：同一张卡在同一台机器上重新插，有时会变成 `Storage Card2`（旧挂载点没释放）。所以绝不硬编码 `\Storage Card`。
2. **开始菜单快捷方式会失效**：快捷方式在设备 `\Windows\Start Menu\Programs`，里面写的是绝对路径。换机后指向一个不存在的路径 → 图标还在，点不开。
   - 对策：CAB **不装快捷方式**；第一次运行时在设置里提供"创建开始菜单快捷方式"，用当前真实路径写 `.lnk`。用户换机后自己点一次即可。
3. **SD 卡拔出**：程序必须能扛住"文件句柄突然失效"。所有写操作 try/catch + 提示"存储卡已拔出"，不要把异常抛到顶层。
4. **FAT32 无日志**：写一半掉电会留半截文件。所有状态文件写成 `xxx.tmp` → 校验 → 删旧 → rename。
5. **文件名大小写**：FAT32 不区分，但 WM 的 API 有时区分 → 统一小写，别用中文文件名。

### 5.5 SESSDATA 怎么存（这是个真取舍）

| 方案 | 安全性 | 便携性 | 结论 |
|---|---|---|---|
| DPAPI `CryptProtectData` | 好 | **❌ 设备绑定，换机解不开** | 绝对不能用 |
| 明文文件 | 差 | 好 | 默认方案 |
| 用户 PIN + AES（PBKDF2） | 中 | 好（记住 PIN 就行） | 可选开关 |
| 静态密钥混淆 | 约等于明文 | 好 | 只能防"随手翻文件"，别当安全 |

**默认明文**，但在登录页和设置里说清楚："登录凭据以明文保存在数据目录，SD 卡丢失等于账号泄露"。给愿意折腾的人一个"设置 PIN 加密"开关（PIN 不落盘，PBKDF2-HMAC-SHA1 走 mbedTLS 的 `mbedtls_pkcs5_pbkdf2_hmac`，AES-128-CBC）。

另：`bili_jct`（csrf）也要一起存，不然点赞/收藏全失败。

### 5.6 缓存策略

- 封面：下载原图 → 缩放到 **320×180** → 存 16bpp 原始位图（`cover\<avid>.raw`）。读的时候直接 `Bitmap` 构造，不用解码 PNG。
- 接口 JSON：按 `url + 参数` 做 hash 存 `api\`，带 `expire` 时间戳；列表页缓存 10 分钟，详情页 30 分钟。
- 上限：`data\cache` 超过 64MB 就按 LRU 删（文件名带访问时间，简单可靠）。

---

## 6. CAB 安装

### 6.1 定位：CAB 只是"搬运工"

真正的"即插即用"是**文件夹拷到卡上就能跑**。CAB 存在的意义是：让用户双击一个文件就完成"复制文件 + 建目录"。

所以 CAB 里**只做文件复制，不写注册表、不建快捷方式、不注册组件**。

### 6.2 `_setup.xml` 关键段

```xml
<wap-provisioningdoc>
  <characteristic type="Install">
    <parm name="InstallPhase" value="install"/>
    <parm name="OSVersionMin" value="5.0"/>
    <parm name="OSVersionMax" value="6.99"/>
    <parm name="AppName" value="OldBiliWM"/>
    <parm name="InstallDir" value="%CE1%\OldBiliWM" translation="install"/>
    <parm name="NumDirs" value="4"/>
    <parm name="NumFiles" value="6"/>
    <parm name="NumRegKeys" value="0"/>
    <parm name="NumRegVals" value="0"/>
    <parm name="NumShortcuts" value="0"/>
  </characteristic>
  <characteristic type="FileOperation">
    <characteristic type="%InstallDir%" translation="install">
      <characteristic type="MakeDir"/>
      <characteristic type="data" translation="install">
        <characteristic type="MakeDir"/>
      </characteristic>
    </characteristic>
  </characteristic>
</wap-provisioningdoc>
```

- `%CE1%` 在选"设备"时映射到 `\Program Files`，选"存储卡"时映射到 `\<卡名>\Program Files` → **安装器会弹"设备 / 存储卡"选择框，让用户自己选卡**，这是最稳的做法。
- 想跳过选择框强制装卡：把 `InstallDir` 写死成 `\Storage Card\OldBiliWM`。**不推荐**——中文 ROM 的卡名是"存储卡"，直接写死会装失败。
- 编译：`cabwiz.exe obr_wm.inf /dest output /err err.txt`（WM6 SDK 里的），生成 `OldBiliWM.cab`。
- 签名：不签也能装，只是弹"未签名，是否继续"。要签就用 WM6 SDK 的 `signtool` + 测试证书，别用真证书（过期麻烦）。

### 6.3 卸载残留

- 系统会在注册表写一条卸载记录（`HKLM\Software\Apps\OldBiliWM` 之类），这是 wceload 的行为。
- 卸载时**不会删 `data\`**（因为我们把它当用户数据）→ 这是好事：卸载重装不丢登录。README 里写清楚就行。

---

## 7. UI 规范（核心）

> ⚠️ **2026-12-07 修订**：本节原来的视觉语言（扁平、深色、圆角、大留白）是 2010 年 HTC Sense 之后的东西，
> 不符合"2006 年"的要求。**2006 风格版本见 `wm-ui/PROMPTS_2006.md` 与锚图 `wm-ui/08_anchor_2006_240x320.png`**。
> 本节的尺寸/交互结论仍有效（行高、命中区、无动画），但配色、控件样式、顶栏底栏结构需按 2006 版替换：
> 顶栏 26px（Start 旗 + OK X）、底栏 26px 两个软键、Win32 3D 斜面、灰米色 chrome、白色列表、1px 点线。

### 7.1 六条设计原则

1. **一行一件事，一行至少 88px。** 手指/笔尖的容错靠行高买，不靠图标画得大。
2. **一屏最多 3 种视觉层级**：背景 / 内容 / 强调。2010 年的屏幕对比度差，层级一多就糊。
3. **没有动画。** 只有"按下变暗"这一种即时反馈，和"进度条"这一种等待反馈。翻页、弹出、淡入全部砍掉。
4. **导航只用"顶栏返回 + 底栏 4 个 tab"，不用抽屉、不用横滑、不用长按。** 手势留给未来的触屏机。
5. **每个危险/不可逆操作都有 88px 高的确认框**，默认焦点在"取消"。
6. **所有可点区域都画出来。** 电阻屏用户不知道哪里能点，就别让他猜。

### 7.2 栅格与尺寸

**基准：480×800 @192dpi（1 逻辑像素 = 1 设备像素）。**

```
┌───────────────────────────┐ 0
│ 顶栏 64                    │
├───────────────────────────┤ 64
│ 二级 tab 54（可选）         │
├───────────────────────────┤ 118
│                           │
│ 内容区（左右边距 16）        │
│                           │
├───────────────────────────┤ 696
│ 底栏 104 / 4 等分           │
└───────────────────────────┘ 800
```

| 元素 | 480×800 | 240×320 | 备注 |
|---|---|---|---|
| 页边距 | 16 | 8 | 栅格 16px |
| 顶栏 | 64 | 40 | 返回键 88×64 热区 |
| 底栏 | 104 | 58 | 图标 40 + 文字 21 |
| 列表行 | **112** | 72 | 缩略图 160×90 / 96×54 |
| 主按钮 | 高 88 | 高 56 | 圆角 8 |
| 次按钮 | 高 88 / 宽 ≥108 | 高 56 | 底色 `surf2` |
| 开关 | 72×46 | 56×36 | 整行可点，不只是开关 |
| 最小命中区 | **88×88** | 64×64 | 硬指标，不可破 |
| 元素间距 | ≥12 | ≥8 | |

> 为什么是 88：电阻屏单点误差约 ±8px，人手指等效直径约 9mm ≈ 68px@192dpi。88px 留了 20px 余量，闭着眼也能点中。

### 7.3 配色（16bpp 安全）

```
底      #0E1520   (14,21,32)     页面背景
面板    #16202B   (22,32,43)     卡片、列表行
面板2   #1E2B3A   (30,43,58)     次按钮、图标底
描边    #22303F   (34,48,63)     1px 分隔线
正文    #EAF0F5   (234,240,245)
次要    #96A8B8   (150,168,184)
更次要  #5F7284   (95,114,132)
主色    #35A8E0   (53,168,224)   ← 2010 年前后 B 站主色
强调    #E8639A   (232,99,154)   ← 只用于"正在播放/新/热"这类徽标
警告    #E0A23F   (224,162,63)
成功    #4FBF8B
```

三条硬规则：

1. **不用渐变**（16bpp 上必出色带）。要层次就用"两个纯色块 + 1px 描边"。
2. **不用投影**。2010 年的 WM 应用没有投影，而且 GDI+ 画阴影很慢。
3. 半透明只用在"视频上的控件条"（`#080C14` 70%）——那上面是像素，bg 是黑的，看不出来。

可选第二套主题（写进 `theme.ini`）：**日光**——底 `#F2F0EA`、面板 `#FFFFFF`、正文 `#2A2F36`、主色不变。给白天户外用。

### 7.4 字号

| 用途 | 480×800 | 说明 |
|---|---|---|
| 页面标题 | 30 Bold | 顶栏 |
| 列表标题 | 25 Bold | 单行，超出省略 |
| 正文/按钮 | 23~26 | |
| 次要信息 | 21 | UP 主、播放量 |
| 更次要 | 19 | 时间、弹幕数 |
| tab 文字 | 21 | |
| 徽标 | 17 | "新/热/4K" |

**统一用 TextRenderer（GDI）**，中文在 20~30px 区间最清楚。小于 18px 的宋体会糊成一团，宁可行数少一点。

### 7.5 组件库

**列表行**（最核心的组件）

```
┌──────────────────────────────────────────────┐
│ ┌────────┐  【4K修复】孤独摇滚 第1话 那个乐队   │ 25 Bold
│ │ 160×90 │  波奇酱Official   [新]              │ 21
│ │  12:34 │  128.4万播放 · 3天前                │ 19
│ └────────┘                                   │
└──────────────────────────────────────────────┘
   ↑ 整个 112px 都是热区，点哪里都进详情
```

- 缩略图圆角 4，时长徽标压在右下角（黑 67% 底 + 白字 17）。
- 行与行之间 **1px 描边，只从左边距开始**（右边缘不通到头，视觉上更轻）。
- **不做斑马纹**，不做卡片阴影，不做"滑出菜单"。

**按钮**

- 主按钮：`#35A8E0` 实底、白字 26 Bold、高 88、圆角 8。一屏最多一个。
- 次按钮：`#1E2B3A` 实底、正文色、高 88、宽 ≥108。
- 文字按钮（如"全部 12P >"）：主色、20px，但**热区要撑到 88 高**。

**开关**：72×46，开=主色，关=`#1E2B3A`，白色圆钮 40。**整行都可点**。

**底栏 tab**：4 等分，图标 40 + 文字 21，选中 = 主色 + 顶部 52×5 指示条。**不做 5 个**（480/5=96，文字会挤）。

**对话框**：居中 400×auto，标题 26 Bold，正文 21，底部两个 88 高的按钮横排（取消在左，确认在右）。**不用 toast**，用页面内的状态条。

**加载态**：骨架屏太现代 → 用"居中的 24px 文字 + 一条 200px 的不确定进度条"。
**空态**：一个大图标（80）+ 一句 24px 的话 + 一个"重试"按钮。
**错误态**：同上，文案要具体，例如"网络不通（TLS 握手失败），检查系统时间是否正确"。

### 7.6 交互规则

| 场景 | 规则 |
|---|---|
| 点击 | 按下立刻反色（`#1E2B3A`），抬起执行。**不等 300ms 双击判定** |
| 长按 | **不用**。所有长按功能都要有可见入口（行尾 `⋯` 或详情页按钮） |
| 拖动 | 只允许"列表纵向滚动"。**禁止横向滑动翻页、禁止下拉刷新**（下拉刷新在电阻屏上和滚动冲突） |
| 滚动 | 惯性可以留，但衰减要快（2~3 行就停）；右侧留 4px 滚动条 |
| 缩放 | 无。图片想看大图就进"看图"页，用按钮放大 |
| 输入 | 用系统 SIP 软键盘。**输入框必须放在屏幕上半部分**，否则键盘弹起来会盖住 |
| 横竖屏 | 只在播放页允许横屏。列表页锁竖屏（横屏列表行太宽，浪费） |
| 硬件键 | 返回键 = 页面返回；挂断键 = 退出播放；Home = 回首页 |
| 二次确认 | 退出登录、删除下载、清空缓存 |

**一个反直觉但重要的点**：电阻屏上"滚动"和"点击"很容易混淆。所以列表滚动**不要**用"按住拖动"，而是：

- 手指按下后移动超过 12px 才判定为滚动；
- 滚动中不触发任何点击；
- 另外在列表底部放"上一页 / 下一页"两个 88 高的按钮（可选，设置里开）。

### 7.7 页面清单（第一版）

```
首页（推荐/排行/分区）
 ├ 搜索
 ├ 视频详情（封面 → 标题 → 动作区 → 分P → 简介）
 │   └ 播放器（横屏）
 │       ├ 选集
 │       ├ 弹幕开关/透明度
 │       └ 清晰度
 ├ 分区列表（动画/番剧/音乐/游戏/科技…）
 ├ 消息（未读列表）
 └ 我的
     ├ 登录（扫码 / 密码 / 导入 Cookie）
     ├ 收藏夹
     ├ 历史
     ├ 下载管理
     └ 设置（清晰度/硬解/续播/主题/PIN/数据目录）
```

信息架构上**故意比 Android 版浅一层**：Android 有"动态"tab，WM 版先砍掉，改成"消息"（只读）。因为动态页是图文混排 + 评论区，交互太多，第一版做不完。

### 7.8 和 Android 版的差异（明确不要照抄的东西）

| Android 版 | WM 版 | 原因 |
|---|---|---|
| 行高 48dp / 正文 15sp | 行高 112px / 正文 25px | 电阻屏精度 |
| ViewPager 横向滑动切 tab | 底栏点击 | 横滑在电阻屏上识别率低 |
| FAB / 悬浮按钮 | 底部固定大按钮 | 拇指够不着 480 宽的中下部 |
| 长按弹菜单 | 行尾 `⋯` 按钮 | 长按要 600ms，用户以为是没反应 |
| Material ripple | 按下反色 | 16bpp 上 ripple 是纯浪费 |
| 下拉刷新 | 顶部"刷新"按钮 | 和滚动冲突 |
| Toast | 页面内状态条 | WM 的 Toast 是系统 API，样式不可控 |
| 弹幕全屏覆盖 | 只覆盖上半屏 | 32bpp 分层窗口性能 |

---

## 8. 老软件参考清单

> 这些是 2006–2011 年 WM 上的真实产品。**不要看截图学配色**（当年的截图很多是 QVGA，糊），要看**布局比例和交互**。
> 标了 ⭐ 的是"只看这五个就够"。

### 8.1 视频播放器

**1. CorePlayer**（2008）⭐
- 学：主界面只有播放，设置全部塞进二级菜单；底部两个软键"视图/菜单"；播放时控件半透明浮在画面上。
- 别学：菜单项字号太小、要点两次才进得去。
- 参考：[Windows Central 评测](https://www.windowscentral.com/review-core-player)

**2. TCPMP / The Core Pocket Media Player**（2006）
- 学：工具栏图标大、一行放得下 6~7 个；播放时有一行可关的 OSD 显示码率/帧率/缓冲——老设备用户真的爱看这个。
- 别学：皮肤系统过于复杂，维护成本高。
- 参考：[Softpedia 截图页](https://www.softpedia.com/get/Multimedia/Video/Video-Players/TCPMP.shtml)

**3. Kinoma Play**（2008）⭐
- 学：**黑底 + 大字 + 一屏只做一件事**。它的列表行高和字号放到今天都不算小。一个圆形的 "Menu Pod" 承担所有次级操作。
- 别学：大量过场动画（当时的媒体评价是"漂亮但费电"）。
- 参考：[Windows Central 评测](https://www.windowscentral.com/review-kinoma-play)、[AllThingsD 报道](https://allthingsd.com/20080826/kinoma-touches-up-clunky-windows-mobile/)

**4. HTC YouTube / HTC Streaming Media**
- 学：列表用**大缩略图**，靠图认内容；顶部一个搜索框。
- 别学：加载时只有一个转圈。

**5. Windows Media Player Mobile 10**
- 学：媒体库分"艺术家/专辑/流派"三级，层级清楚。
- 别学：纯文字列表，密度过高。

**6. SPB TV**
- 学：直播用**频道格子**（2×3 大块），不是一个一个列表 —— 这种"扫一眼就要选"的场景，格子比列表快。

### 8.2 音乐播放器

**7. S2P / Slide2Play**（A_C，2010）
- 学：全屏专辑封面，封面本身就是按钮。
- 别学：上下滑动切歌（电阻屏灾难）。

**8. 氮气播放器 Nitrogen**
- 学：字号可以比你以为的更大胆，一屏就三个元素。

**9. MortPlayer**
- 学：文件树式浏览（目录→文件），老用户非常习惯；可换皮肤。
- 别学：皮肤文件格式复杂。

**10. Conduits Pocket Player**
- 学：播放队列可见、可拖动排序（用"上移/下移"按钮，不是拖）。

### 8.3 浏览器 / 信息

**11. Opera Mobile 9.7 / 10** ⭐
- 学：**底部图标条 5 个**是那个年代最稳定的范式；Speed Dial 用 3×3 大格子。
- 别学：地址栏自动隐藏。
- 参考：[PCMag 评测](https://www.pcmag.com/archive/opera-mobile-10-beta-2-247216)

**12. UCWEB 7.x**
- 学：左软键"菜单"+ 数字键快捷；功能入口用"网格"而不是"列表"（9 宫格比 12 行长列表好点 3 倍）。

**13. 掌上书院 / 百阅 / 熊猫看书** ⭐
- 学：**阅读器把行距、边距、翻页做到了极致**。左右两侧各 1/3 屏幕 = 上一页/下一页，中间 = 菜单。这套"三区翻页"对 WM 版的"专栏/动态长文"可以直接抄。
- 别学：翻页动画。

### 8.4 系统外壳 / 桌面

**14. Spb Mobile Shell 3.5**
- 学：主页用"卡片块"分区（天气一块、消息一块、快捷方式一块），信息密度靠"块"而不是"行"来控制。
- 别学：3D 翻转、小部件拖拽。
- 参考：[ZDNet 评测](https://www.zdnet.com/article/review-spb-mobile-shell-3-5-for-windows-mobile/)

**15. Pointui Home 2**
- 学：大色块 + 极少文字，功能分区靠颜色而不是靠线。

**16. HTC Sense / TouchFLO 3D** ⭐
- 学：**底部 tab 条 + 大图标**，这是 WM 时代最成熟的"触屏底栏"。
- 别学：翻页时钟、天气动画。

**17. Resco Explorer / Total Commander CE**
- 学：图标 + 文字 + 右对齐的元信息；长按出上下文菜单（这个我们改成 `⋯` 按钮）。

### 8.5 游戏 / 模拟器

**18. MorphGear / PocketGBA**
- 学：屏幕上的虚拟按键怎么做到"大、离边缘远、不误触"——这个经验直接用在播放器的控制条上。

**19. SPB Brain Evolution / Resco Sudoku**
- 学：按钮大 + 即时反馈（按下就变），没有一处需要"精确点击"。

### 8.6 IM

**20. Palringo / BeejiveIM / IM+**
- 学：气泡对话 + **底部固定输入条**，列表永远不被键盘顶飞。
- 别学：多协议账号树（复杂且没用）。

### 8.7 一句话总结这些软件的共性

> **2008–2010 年最好的 WM 应用，都在做同一件事：把"一屏能放下多少信息"换成"一次能不能点对"。**
> 它们宁可一屏只放 4 行，也要保证那 4 行每一行都点得中。这就是我们和 Android 版最大的区别。

---

## 9. 分期计划

| 阶段 | 内容 | 验收 |
|---|---|---|
| **M0 骨架**（3~5 天） | 空的 4 tab 壳、自绘顶栏/底栏、列表控件、`settings.ini`、`AppDir()`、日志 | 在 HD2 上能装、能启动、能翻 100 行假数据不卡 |
| **M1 联网**（1~2 周） | mbedTLS 移植 + 最小 HTTP 客户端 + WBI 签名 + 首页/搜索/详情（只显示文字） | 能在真机上拉到推荐列表和详情 JSON |
| **M2 登录**（3~5 天） | 二维码登录（轮询）、Cookie 导入、会话持久化 | 关掉程序再开还是登录态；把卡拔了插到另一台机器还是登录态 |
| **M3 播放**（2~3 周） | `obplayer.dll`（DirectShow）+ 单流播放 + 全屏/竖屏 + 续播 | 480P 能流畅播放、能拖进度、能记住进度 |
| **M4 弹幕 + 下载**（1~2 周） | 分层窗口弹幕、弹幕设置、Range 下载、下载管理 | 弹幕 24 条同屏不掉帧；下载断网能续 |
| **M5 双流**（1~2 周） | 双图时钟同步；不行就上 remux | DASH 源能音画同步播 10 分钟不飘 |

**M0~M2 是纯 C#，可以在 PC 上写完再上机**；M3 开始必须有真机（模拟器没有 DirectShow 硬解）。

---

## 10. 风险与未决

| 风险 | 概率 | 应对 |
|---|---|---|
| mbedTLS 在 WM 上编译不过 | 中 | 先编译 `mbedtls` 的 `programs/ssl/ssl_client1` 跑通再说；WM6 SDK 的 ARM 编译器对 C99 支持一般，必要时降 mbedTLS 2.16 |
| DirectShow 打不开 B 站的 MP4（moov 在文件尾） | 中 | 先下载完整文件再播；或用 `RenderFile` 前先 `SetWindowPosition`，让 splitter 走 seek |
| 双流不同步 | 中 | 先做 A 方案，不行就强行 remux |
| 32MB 地址槽不够 | 中 | 封面一律 320×180 16bpp；不加内存缓存，只加磁盘缓存 |
| B 站改 API / 改 WBI | 高（长期） | 和 Android 版共用一套解析层，改一处两边都受益 |
| 中文 ROM 才有宋体 | 高 | 启动探测 + 可选字体包 |
| 版权/商标 | 中 | 沿用 OldBiliRetro 的 GPL-3.0 与免责声明；图标不要用 B 站官方素材 |

**还没定的**（需要你拍板）：

1. 名字叫 **OldBiliWM** 还是继续叫 OldBiliRetro（加后缀）？
2. 第一版要不要评论？（我倾向不要）
3. 主题默认用深色还是浅色？（我倾向深色，OLED 无关但省电、且贴合视频场景）
4. 要不要做"紧凑模式"给喜欢高密度的老用户？（一个开关，成本很低）

---

## 附：效果图

| 文件 | 内容 |
|---|---|
| `01_home_480x800.png` | 首页/推荐（480×800） |
| `02_detail_480x800.png` | 视频详情 |
| `03_player_800x480.png` | 播放器（横屏） |
| `04_login_480x800.png` | 登录 |
| `05_mine_480x800.png` | 我的/设置 |
| `06_home_240x320.png` | 240×320 QVGA 适配 |
| `07_kit_480x980.png` | 组件与栅格规范（1:1 尺寸） |

重跑：`python gen_mockups.py`（需要 Pillow + 系统里的 `msyh.ttc`）。
