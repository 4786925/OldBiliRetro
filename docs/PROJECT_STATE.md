# OldBiliRetro 当前状态快照

> 最后更新：2026-12-16
> 每次大改动（发版、修重大 bug、服务器变更）后，更新这个文件。

## 2026-12-16 1.0.8 rc1 发布

- 版本：`1.0.8 rc1`，versionCode **12**；Git 提交 `3751322`，标签 `v1.0.8-rc1`。
- GitHub Release（预发布）：https://github.com/4786925/OldBiliRetro/releases/tag/v1.0.8-rc1
- 官网已同步：APK、versions.json、changelog.json、下载页/首页/FAQ/配置页面；官网下载令牌校验 APK 大小与 MD5 一致。
- 唯一全架构 APK：`OldBiliRetro-1.0.8-rc1-full.apk`，14,570,988 字节，MD5 `E37FFA714D18EA6FC5E389B902BE3B90`，SHA256 `1624E8D53D12493CF6A252105C6EE05A5ED4792D194AC48F61292334AA65DCAF`。
- 本版只发布全架构包，不再构建主程序 armv7 精简版；旧的 1.0.7fix 现代版/旧设备精简包及 WM 0.1.0 条目保留在官网/GitHub 历史中，HD2 旧入口继续保留。
- 由于老设备 TLS 1.2 网关兼容尚未完成，GitHub 标记为 Pre-release，官网也标明 1.0.8 rc1。
- 已清掉 Java 侧高频临时日志（PlayerPos/播放器初始化/缓存下载临时 info 日志）；Android 1.6 手动验证播放、设置、下载、SD 卡和保存图片。

## 2026-12-16 官网公告与播放器页更新

- 首页公告更新为 1.0.8 rc1：只发全架构包、Android 1.6~17 统一、TLS 1.2 未完成故 RC，并提示 WM 版需自行安装 CorePlayer。
- 「老设备播放器」页改写：说明 1.0.8 rc1 内置 IJK 已支持 Android 1.6~17，外部播放器仅为备用；补充 Retro 视频播放器、第三方回退设置和旧设备注意事项。
- WM / WinCE 部分加入 CorePlayer 外部下载链接（本站不分发，国内优先）：4d4y、博客园、DSSZ、Treo8、CSDN，另有 XDA 海外备用链接；下载页、FAQ、独立播放器页、首页均有入口。
- `site.json` 与 `inc/config.php` 中过时的 Android 2.3 / 安卓2.3 文案改为 Android 1.6；`announce.json` 已更新并部署。
- 官网页面已部署并验证 HTTP 200，CorePlayer 链接和“老设备播放器”入口均在线上。

## 2026-12-16 Legacy/Modern 合并（1.0.8 rc1 发版）

- 用户确认 Legacy 安装量极低，可放弃 `.legacy` 包的数据；同时确认继续支持 Android 1.6。
- 已把 Android 版合并到 `OldBiliRetro`（main）单一 base 包：`com.android.oldbili.retro`、`minSdkVersion 4`、无 flavor；原生库合并到 `app/src/main/jniLibs`，包含全部 ABI。
- `armeabi` 继续使用无 GLES 的旧 V5 `libijksdl.so`；其他 ABI 使用当前修复版库。
- `OldBiliRetro-106`（modern-1.0.7）不再是发布源，仅保留作历史参考。
- 统一测试包：`OldBiliRetro/app/build/outputs/apk/app-release.apk`（约 14.6 MB，全 ABI）。Android 1.6（armeabi）MP4、Pixel 9 Android 17（arm64）MP4/DASH、x86 API10 MP4 验证通过；Lenovo A369（Android 2.3.6 / API10 / armeabi-v7a）已连机验证，MP4 360P 连续播放稳定、音画同步正常；x86_64 使用 E 盘 Android 11 / API30 镜像验证，MP4 与真 DASH 均通过。
- x86_64 模拟器资源放在 `E:\AndroidEmulator`：系统镜像在 `E:\AndroidEmulator\system-images\android-30\default\x86_64`，AVD 在 `E:\AndroidEmulator\avd\obr_api30_x86_64`；C 盘 SDK 下只建了一个指向 E 盘镜像的 directory junction。
- x86_64 手动测试启动脚本：`build-tools/start_android11_x86_64_emulator.bat`；启动有窗口的 API30 模拟器、等待开机并启用 Wi-Fi/数据网络，已在当前环境验证。
- Android 1.6 设置页闪退已修复：`SettingsActivity` 直接调用 API 23 的 `requestPermissions`，旧 Dalvik 验证器因此拒绝整个类（`VerifyError`）；`PermissionCompat` 改为反射调用，并移除直接 `super.onRequestPermissionsResult`。同时 `SafeListPreference` 中 API 9 的 `SharedPreferences.Editor.apply()` 改为 API 1 的 `commit()`。已在 1.6 模拟器验证 `SettingsActivity`、`DecoderSettingsActivity`、`DanmakuSettingsActivity` 均可打开。
- 缓存播放改为纯手动备选：移除 `MainActivity` 首次启动的缓存播放询问弹窗；设置里的开关保留，默认关闭，只有用户在设置里手动开启后才走缓存播放。主界面启动和设置页均已复测，无缓存弹窗、无崩溃。
- 发布前旧系统审计：删除清单中不存在的 `DynamicActivity` 声明；Android 1.6 上 `NotifyService`/`DownloadService`/`DownloadNotifier` 原先直接引用 API 11 的 `Notification.Builder`，`DownloadPathUtil` 直接引用 API 8 的 `getExternalFilesDir`，会被旧 Dalvik 拒绝。已新增 `ModernNotification` 兼容助手承载 `Notification.Builder`，并为上述服务/下载通知加版本分支；`getExternalFilesDir` 改为反射。1.6 上已验证服务类可加载，不再出现 `Verifier rejected`。通知/下载的完整功能仍需 1.6 手动点测。
- Android 1.6 下载黑屏修复：`DownloadService` 直接调用 API 5 的 `startForeground`/`stopForeground`，以及 `DownloadPathUtil` 直接引用 API 19 的 SAF `DocumentsContract`/`takePersistableUriPermission`，都会被旧 Dalvik 拒绝；已改为反射/独立 `SafDownloadFolder` 助手。无 SD 卡时，视频详情点击下载会直接提示“请插入SD卡”且不创建任务、不启动服务。1.6 上已验证服务类可加载、无 SD 时不会进入下载。
- 收藏夹跳顶修复：`FavoriteFolderActivity.fetchCovers()` 每拿到一个封面就重新 `setAdapter`，ListView 因此反复回到顶部；改为保存适配器并 `notifyDataSetChanged()`，滚动位置不再被刷新。1.6 收藏夹页面已检查可正常打开；实际滚动体验需用户手动确认。
- Android 1.6 虚拟 SD 卡：128MB 镜像 `E:\AndroidEmulator\sd\obr16-128m-sd.img`；r24.4.1 不挂载 SD，改用 `E:\AndroidEmulator\tools-r25.2.5` 后成功挂载（`mmcblk0`，128MB）。启动脚本已改为 r25.2.5 + 该 SD 镜像。带 SD 卡下载测试：360P 视频下载完成到 `/sdcard/Download/OldBiliRetro/av810872_360P.mp4`，SD 剩余约 112MB。另修正 Android 1.6 公共下载目录原硬编码 `/mnt/sdcard`（实际为 `/sdcard`）的问题，改用 `Environment.getExternalStorageDirectory()`。
- 高 API 静态审计：对 release 前 class 文件按 API 4 桩类比较，app 自有类中曾发现 `SaveImageUtil` 直接引用 API 8 的 `getExternalStoragePublicDirectory`/`MediaScannerConnection.scanFile`（保存头像/图片调用处无 SDK 判断），现改为 `Environment.getExternalStorageDirectory()/Pictures` 路径，并以反射调用 MediaScanner；修复后该类在 API4 字节码比对中已无缺失引用，用户已在 Android 1.6 手动验证保存图片正常、无错误。当前 app 自有类中仅剩：`HttpProxyServer`（API 8 的 `android.util.Base64`，当前源码无调用方，疑似死代码）、`ActionBarCompat`（API 11，>=11 判断）、`AppLifecycleCompat`（API 14，>=14 判断）、`AudioFocusCompat`（API 8，>=8 判断）、`ClipboardCompat$Api11`（API 11 内部类）、`ModernNotification`（API 11 助手）、`SafDownloadFolder`（API 19 助手）。vendored support v4/v7、Danmaku、IJK 库内部还有较多 API-specific 辅助类引用（support v4 65 个、v7 2 个、Danmaku 4 个、IJK 5 个），属于第三方库设计，未改动。`android.support.v4.util.LruCache` 是随包附带的 support 类，不是系统 API。Lint NewApi 当前为 0（但做不到检测“有版本判断也直接引用”的旧 Dalvik 风险，因此以字节码 API 4 对比结果为准）。
- `.legacy` 用户需改安装新 base 包并重新登录；不做数据迁移。
- 版本已设为 **1.0.8 rc1**（versionCode 12）；`app/src/legacy`、`app/src/modern` 旧 flavor 原生库目录已删除，构建只保留一个全架构 APK；旧的 1.0.7fix 精简包仅在官网/GitHub 作为 HD2 历史存档保留。

## 2026-12-15 HD2 支持决策（重要）

- **HD2 是 Windows Mobile 设备**：只用于测试 WM 版 OldBiliRetro，不再作为 Android 版测试机。
- 禁止用 HARET 模式下运行 Android 的 HD2 安装/测试 Android 版；该模式下音频输出约 **1.1 倍速**，是 HARET 平台问题，未来再单独修。
- 新版 Android 版不再以 HTC HD2（HARET 安卓 2.2）为目标。
- 如用户仍需要在 HARET Android 上使用旧版，只保留 **1.0.7 fix legacy** 旧包作过渡；官网保留旧版入口，不随新版删除。
- 本地备份：`backup/server-apks/2026-12-15/`（含 full、armv7-lite 和校验值）。
- 官网数据已给 1.0.7 fix 的两个 legacy 条目加 `hd2=1`，`web/download.php` 会显示 HD2 旧版入口；改的是本地网站文件，需上线部署后才生效。
- 高版本 Android 的 SDL 根因已定位：`android_shim_window.c` 在 Android 4.0+ 仍用 `ANativeWindow` 包装结构，现代系统上存在窗口生命周期/引用释放问题，导致 `ANativeWindow_unlockAndPost` / `ANativeWindow_getWidth` 崩溃。已改为 **SDK>=14 直接转发真实 ANativeWindow，不走 shim 包装**；当前源码重建的 SDL 在 Pixel 9（Android 17）上 MP4 和真 DASH 均稳定（DASH 连续运行超过 190 秒，a/v 约 1.000x），不再需要旧 SDL 规避。
- HD2（HARET）当前构建的音频时钟仍约 1.1x，不再为它降低原生 Android 的兼容性。
- legacy 不能改成 V5-only：里程碑 2.1 的 V5 软解视频太慢，V7A 正常。

## 2026-12-15 DASH 与里程碑

- 真 DASH 已跑通：`native dash source set`、`ijkdash wrapper enabled`、`ijkdash: streams video=0 audio=1`，音频/视频分离流可正常播放。
- 修复 DASH 清晰度选流：原来取 `dash.video[0]`（实际选中 852x480），现在按请求 qn 选中 `id == actualQn` 的视频流；里程碑 360P 请求已显示 `dash picked video qn=16 w=640 h=360`。
- 里程碑 2.1 已按 Android<4 规则禁用 DASH、走 MP4；用户实测正常、较为完美。之前 DASH 360P 软解视频落后音频是 CPU 性能限制，DASH 不再用于该系统。
- legacy 的 `framedrop` 之前因换行匹配问题实际没有落盘；现在源码已改为 `framedrop=1`（不再对 SDK<9 强制 -1），需重连里程碑后继续验证。
- **Android 4.0 以下禁用 DASH**：main 与 106 的 `VideoApi` 已在 SDK<14 强制 MP4 单流，`force_dash` extra 也只在 SDK>=14 生效；Acer S300（Android 2.3.3，API10）即使传入 `force_dash` 也走 MP4。
- Acer S300（API10）测试：OpenSL ES 创建失败后自动回退 AudioTrack；音频 1.000x，视频跟随音频正常，未发现 HD2 的倍速问题。
- 高版本验证：Pixel 9（Android 17）arm64 当前修复版 MP4/DASH 稳定；小米 3（Android 4.4.4，API19，armeabi-v7a）MP4 与真 DASH 均稳定，AudioTrack 44100 正常、视频跟随音频。
- Acer S300（API10）之前的旧 SDL 验证通过；当前 shim 修复不影响 SDK<14 的 Canvas 模拟路径。
- Android 1.6 模拟器脚本：`build-tools/start_android16_emulator.bat`。使用 `tmp` 下的旧版 emulator 24.4.1 和独立 AVD `obr16`，等待开机后自动启用数据连接并设置 DNS（10.0.2.3 / 8.8.8.8）；当前 SDK 的 emulator 36 不支持 ARM 经典引擎。
- Android 1.6 播放器闪退根因：当前源码编译的 V5 `libijksdl.so` 链接了 `libGLESv2.so`，Android 1.6 没有该库，导致 `UnsatisfiedLinkError: Library /data/data/.../libijksdl.so not found`。已把 main legacy 的 `armeabi/libijksdl.so` 换回 1.0.7fix 的无 GLES V5 版；当前 `libijkplayer`/`libijkffmpeg` + 旧 V5 SDL 在 1.6 模拟器 MP4 播放正常。后续可考虑从源码重编无 GLES 的 V5 SDL。
- main 与 106 的 DASH 选流/音轨逻辑已同步：qn 选择、30280/30232 音轨优先、排除杜比 30250/30251 已在两边一致；但两边请求 API 的细节（main 分步 durl→dash，106 单请求）仍不完全相同，后续可继续合并。
- 106 的 arm64/armv7 已用当前源码重新编译放入（含 shim 修复）；x86/x86_64 高版本尚未重新编译验证。
- 2026-12-15 全 ABI 重编：modern 106 已包含 armeabi、armeabi-v7a、arm64-v8a、x86、x86_64；legacy 已重编 armeabi/armeabi-v7a（legacy 仍保留无 GLES 的旧 V5 libijksdl）。Pixel 9（arm64）MP4/DASH、Android 1.6（armeabi）MP4、x86 API10（Android 2.3）MP4 已通过；armeabi-v7a 后续已由 Lenovo A369 补齐，x86_64 后续已用 E 盘 API30 镜像补齐 MP4/DASH 验证。上述 APK 仍带诊断日志，不能直接当正式版。


## 版本与产物

| 项目 | 值 |
|---|---|
| 当前版本 | **1.0.8 rc1**（versionCode **12**，2026-12-16） |
| Git 提交 | `3751322`（v1.0.8-rc1 标签） |
| GitHub Release | https://github.com/4786925/OldBiliRetro/releases/tag/v1.0.8-rc1 |
| 官网 | http://136.suzushikaze274.com/ |
| 全架构包 | `OldBiliRetro-1.0.8-rc1-full.apk`（14,570,988 字节，MD5 `E37FFA714D18EA6FC5E389B902BE3B90`） |
| 精简包 | 1.0.8 起不再发布；历史 1.0.7fix 精简包仅作 HD2 旧版存档 |

## 2026-11-21 1.0.6 fix

- 动态页：超过 5 分钟自动刷新，刷新替换旧缓存并按 ID 去重
- 退出登录：清空头像/昵称/名片缓存；未登录点头像不进个人主页
- 下载：公共目录不可写自动回退应用私有目录并自动建目录；2.x 走 HTTP 直链；下载连接复用 TLS 兼容层
- 弹幕：低端机不再强制 8 行（不再全挤顶部）；关闭/重开即时恢复并跟随进度；暂停恢复用 resume；弹幕设置横竖屏固定
- 2.1/2.2：Swetake 二维码可登录、强制 IPv4、Sp.commit、ActivityLifecycle 保护
- 已知问题：2.3 以下内置 IJK 缺 libOpenSLES / libandroid(ANativeWindow)，播放器仍在移植

## 2026-11-08 追加修复

- 动态（图文动态）评论区打不开、报 `-400 invalid oid`：评论类型原来写死 `type=1`（视频），
  现在 `CommentListActivity` 支持 `type` 参数（动态先用 17，失败自动换 11 重试）
- 首次登录消息列表要几分钟：`getSessions` 原来对每个会话**逐条**请求名片，
  现在改成 `account/v1/user/cards` **批量补**（每次 50 个，最多 2 批），并优先读本地名片缓存

## 官网 2026-11-08 更新

- 更新日志：最新在上，分页 10 条/页（可切 20/40）
- 公告系统：后台新增「公告」页，支持**定时发布**（发布时间未到不显示）、过期时间、隐藏、编辑/删除
- 首页显示当前生效的公告，按发布时间倒序

## 1.0.6 修了什么

- 老安卓（2.3 / 4.0 / 4.1）点「查看回复」闪退：`Builder.setOnDismissListener` 是 API 17，改成 `AlertDialog.setOnDismissListener`
- 私信 JSON 分享卡片 → 显示 `[视频] 标题 + UP 主`，点击打开视频
- 私信里的 URL 可点：弹「应用内浏览器 / 系统浏览器 / 复制链接」
- 私信与消息支持长按复制
- 会话列表预览改为 `[视频] 标题`，不再显示 JSON
- 消息页翻页无限「加载中」：先 finishRefresh 再判 tab；去重后 0 新增即到底
- 下载链接改签名令牌，不再依赖 Cookie（老浏览器不再拿到 555B 错误页）
- GitHub Release 中文乱码修复（改用 UTF-8 API 写 body）

## 已知问题（1.0.6 遗留）

- 消息部分仍不够稳：点进评论偶尔失败 / 慢
- 通知是 15 分钟轮询，实时性差，点击跳转偶尔不准
- 2.3 设备上暂未完整复测（无 `input tap`，只能拍屏/日志）

## 服务器现状

- kangle + easypanel 共享主机；网站根 = FTP 的 `OldbiliRetro_website/`
- 数据：`/obr_data`（site/versions/changelog/announce/stats/admin，全部 JSON）
- 安装包：`/obr_files`（不在网站根，直链 404，只能走 `dl.php` 的 15 秒流程）
- 后台：`/oldbiliretro_admin_2026.php`，账号 `admin`（密码只放在用户本地记录，不写这里）
- HTTPS：Let's Encrypt 有效至 **2027-01-30**，`build-tools/acme_issue.py` 可重签
- 续期提醒：已用 schedule 记在 2027-01-23
- HTTP 未强制跳 HTTPS（老安卓 1.6/2.3 只支持 TLS 1.0，强跳会让它们打不开）

## 2026-12-07 Windows Mobile 分支（只有设计，没写代码）

- 新文档 `docs/WM_PORT_PROPOSAL.md`：OldBiliWM 可行性 + UI 规范 + 参考软件清单
- 效果图在 `docs/wm-ui/`（`gen_mockups.py` 可重跑），480×800 / 800×480 / 240×320
- 给其他 AI 生图用的提示词包：`docs/wm-ui/PROMPTS_2006.md`；2006 风格锚图：`08_anchor_2006_240x320.png`
- 关键结论：TLS 用 mbedTLS 2.28（wolfSSL 是 GPLv2，和 GPL-3.0 冲突）；播放走 DirectShow；
  数据全部放 `<EXE目录>\data\`，不用 DPAPI（设备绑定会锁卡）
- 尚未开工，等用户确认命名/首版范围
- 2026-12-07 第二轮：收到 ChatGPT/Gemini 生成的 4 张图（`docs/wm-ui/refs/界面示意/`），
  已评审（`docs/wm-ui/REVIEW_2006_ROUND1.md`）：方向对，通病是字号被放大 1.6 倍。
  合并后重画 4 张：`09_qvga_240x320` / `10_vga_480x640` / `11_hd2_480x800` / `12_player_800x480`（`gen_wm5.py`）
- **2026-12-07 定稿**：基准 240×320；480×800 固定元素严格 2×、多出的 160px 全给列表；**列表不放封面**
  - 实现契约：`docs/wm-ui/UI_SPEC_2006.md`（坐标表/色板/字号/状态/CF 实现要点）
  - 成套效果图：`docs/wm-ui/final/`（01~07 + 00_all 总览），脚本 `gen_wm5.py`
  - 下一步：按 spec 起 M0 骨架（空壳 + 自绘列表 + 2× 切换）

## 2026-12-08 M0 外壳已完成，等真机验证

- 代码在 `OldBiliRetro/wm/`（`src/Ui.cs` `App.cs` `Program.cs`），说明见 `wm/README.md`
- 本机可编译：用 `Microsoft.NET\SDK\CompactFramework\v3.5\WindowsCE` 的参考程序集 + `csc.exe`
  （`/noconfig /nostdlib+`，产物引 mscorlib 3.5.0.0 CF，MSIL）
- 产物：`wm/dist/OldBiliWM.exe`（40KB）、`OldBiliWM.cab`、`OldBiliWM-0.1.0-portable.zip`
- 桌面预览器验证布局：`wm/tools/Preview.cs` 用同一份绘制代码渲 PNG，图在 `docs/wm-ui/cf/`
- 启动会写 `<EXE目录>\data\boot.log`（屏幕/客户区/k/路径），是排查第一手资料
- **尚未上真机**：本机没连 WM 设备（无 WMDC），需要用户把 zip 拷到 SD 卡手动测
- CF 3.5 踩到的坑：没有 `TextRenderer`、没有 `DrawArc`、`Font` 无 `GraphicsUnit.Pixel` 构造、
  没有 `AssemblyFileVersionAttribute`、没有 `Color.FromArgb` 4 参重载、没有 `Graphics.SmoothingMode`

## 2026-12-08 真机反馈第一轮（M0.1）

真机结果：能跑，`已就绪 480x800 k=2`，没有报错。三个问题都改了：

1. **分P 点不动** —— 之前只给首页列表做了命中测试。现在 `App.HitPart(y)`，
   详情页 P1~P3 和"全部 12 个分P"都能点（`PartY/PartH/LinkY` 在绘制时记录）。
2. **UI 太扁平** —— 图标从"几何矢量"改成 **16×16 像素贴图**：
   先在 16×16 画布画形状 → alpha 二值化去抗锯齿 → 1px 黑描边 → 顶行提亮/底行压暗，
   再逐像素放大到 2×（不插值）。按钮改成 Win32 双斜面：深灰外框 + 内层上白下灰 + 竖向渐变。
   代码在 `wm/src/Icons.cs`。
3. **标题栏的信号格/电池已删除**（2006 年的应用不画这两个，那是系统任务栏的东西）。
4. 顺带：支持把真的老图标丢进 `data\icons\<名字>.bmp`（16×16）覆盖内置图标。

### CAB 装不上（已修，待测）

真机点 CAB 报"未成功"。拿微软自己的 `NETCFv35.wm.armv4i.cab` 解出 `_setup.xml` 对比，发现两处硬伤：

1. 文件操作用错：我写的是 `<characteristic type="Copy">`（从设备上复制一个不存在的源文件），
   WM 要的是 **`<characteristic type="Extract">`**（从 cab 里解出来）。
2. `BuildNumberMax` 填了 `"-"`，这个参数是**有符号整数**，官方值是 `-536870912`。

改法：cab 内部名改成 8.3 的 `OBR~1.001`，`_setup.xml` 用 `Extract` + `Source="OBR~1.001"`，
补 `ProcessorType=2577`、`OSVersionMax=6.999`。已验证：`expand -D` 能看到两个文件，
解出来的 exe 与原件 MD5 一致。

### 仍然装不上 → 拿用户的现成 CAB 当样本（第二轮）

`E:\HTC HD2\WM软件` 里有 16 个真能用 2006–2010 年 CAB。解剖 `校内手机客户端.cab`、`QQ斗地主.CAB`、`掌阅书城.cab`：

| 项 | 样本 | 我原来的 |
|---|---|---|
| 签名 | **都没有签名**（尾部无 PKCS#7） | 无 → 排除"证书"这条 |
| reserve | 0（flag 0x4 但 cbCFHeader=0） | **6144** ← 异常 |
| 文件夹 | 2~4 个，`_setup.xml` 在**未压缩** folder | 1 个，全压缩 |
| 参数 | 只有 InstallPhase/AppName/InstallDir/Num* | 多塞了 ProcessorType/OSVersion/BuildNumber |

最终版：flags 0x0、reserve 0、2 个 folder（comp `[0,1]`）、`_setup.xml` 未压缩、
参数精简到和样本一致、末尾保留空的 `<characteristic type="Registry" />`。
校验：包内外 `_setup.xml` 与 exe 的 MD5 完全一致。**真机已确认能装。**

### 装完没图标 / 开始菜单不显示（已修）

原因：`_setup.xml` 里 `NumShortcuts=0` 且没有 Shortcut 段，exe 也没有图标资源。

- 加 `<characteristic type="%CE11%">`（`\Windows\Start Menu\Programs`）+ `老版哔哩.lnk`，
  `Source="%InstallDir%\OldBiliWM.exe"`，`NumDirs=2`、`NumShortcuts=1`
- 生成 16/32/48 三尺寸的 `assets/app.ico`（`tools/make_icon.py` 手写 32bpp BMP 条目，
  老 WM 的 shell 不认 PNG 图标），用 `csc /win32icon:` 嵌进 exe
- 绿色版仍故意不写开始菜单，README 里给了手动建快捷方式的步骤

## 2026-12-08 M1 起步：网络路线推翻重定**关键发现**：MySSL 报告 `api.bilibili.com` 仍支持 **TLS 1.0 / TLS 1.1**（评级 B 的原因就是"未关闭旧协议"）。
这意味着 **不需要 mbedTLS**，用 .NET CF 自带的 `HttpWebRequest`（系统 Schannel，TLS 1.0）就可能直连。

另外本机 **VS2008 没装设备版 C++（无 `VC\ce`）**，本来也编不了 mbedTLS for ARM —— 两条路都指向同一个结论：
先验系统的 TLS 栈。

已做 `v0.1.1 网络自检版`：
- `wm/src/Net.cs`：最小 HTTP 客户端（UA/Referer/超时/错误正文）
- 启动起后台线程依次测 `http://api.bilibili.com/...`、`https://api.bilibili.com/...`、`https://i0.hdslb.com/...`
- 结果写进 `data/boot.log`，底栏显示一行结论（网络 OK / HTTPS 失败 / 网络不通）

三种结果对应三条后续路线：
1. HTTPS 通 → 直接进 M1，写 API 层（nav / 推荐 / 详情 / playurl + WBI 签名）
2. HTTP 通 HTTPS 不通 → 系统 Schannel 被证书（SHA-2）或套件挡住，转纯 C# TLS 1.2 客户端
3. 全不通 → 先查代理/DNS，或改用 IP 直连测试

## 2026-12-08 网络已打通 + 登录态改存设备

### 网络（关键结论）

- `.NET CF` 没有 `ServicePointManager.ServerCertificateValidationCallback`，接管不了 HttpWebRequest 的校验
- 改为直接调 **WinInet**（`wininet.dll`），用 `INTERNET_OPTION_SECURITY_FLAGS` 控制证书校验
- 实测：严格模式 `err=12045`（ERROR_INTERNET_INVALID_CA）→ **设备根证书库不认 GlobalSign 链**
- 忽略校验后 API 正常返回：`{"code":-101,"message":"账号未登录",...,"wbi_img":...}`
- 结论：**不需要手写 TLS**，问题只是根证书，不是协议

踩到的坑（都已修）：
1. `req.Headers.Add("Referer", …)` 抛 ArgumentException —— Referer 是受限头，要用 `req.Referer`
2. `HttpOpenRequest` 的 `string[] acceptTypes` 在 CF 上编组出野指针 → native AV → **进程直接闪退**
3. `HttpSendRequest` 传字符串头返回 `err=87` —— 改用 `HttpAddRequestHeaders`，发送时不带头
4. `HttpQueryInfo` 返回宽字符，按字节读会把 `200` 读成 `2`
5. CF 没有 `int.TryParse`
6. 后台线程未捕获异常 = 进程退出；必须整段 try/catch + 面包屑日志

### 登录态（用户改主意）

原方案「放卡上、换卡不丢登录」→ 改为 **只存设备**，用 DPAPI 设备绑定加密：
- `\Application Data\OldBiliWM\session.bin`（退路 `\My Documents\OldBiliWM\`）
- 文件头 `OBW1` + 标志位（1=DPAPI 加密 / 0=明文兜底）
- 换卡掉登录；卡被读也拿不到 SESSDATA；硬重置会丢
- 设置仍在卡上 `data\settings.ini`

代码：`wm/src/Session.cs`（CryptProtectData P/Invoke，CF 没有 ProtectedData 类）
启动自检会往 boot.log 写一行 `session OK mode=dpapi dir=...`

## 2026-12-08 证书存储走不通 → 改为程序内自校验（进行中）

- 手动点 `.cer`：装不进 ROOT（`certs ROOT[rootCA=N r3=N ca2018=N]` 实测）
- 用 CAB 的 `CertificateStore` 段：**wceload 不解析该段**，报"安装未成功"
  → 设备证书库这条路封死
- 结论：只能在程序里自己做校验。v0.2.4 起从 WinInet 取服务器证书
  （`InternetQueryOption` + `INTERNET_OPTION_SECURITY_CERTIFICATE`），
  base64→DER→SHA-1，写进日志；期望值 `E3824A7D027DF35E79062E7B8CD6F92B1D283CD1`（MySSL 独立来源）
- 待确认：日志里 `cert sha1=` 能不能拿到（决定走"指纹固定"还是"自建 TLS + 验链"）
- 注意：B 站当前证书 **2026-12-13 到期**，叶子指纹 pin 只有 5 天寿命；
  耐用方案是自己验链（ASN.1 + RSA 验签 + SHA-256）

## 2026-12-08 v0.3.0 首页接真实数据

- 自检线程里拉 `/x/web-interface/popular?ps=20&pn=1`，解析成 `string[][]`，
  通过 `itemsReady` 标志交给 UI 线程 `App.SetItems()`
- 详情页标题/元信息改为取当前选中项，不再写死
- 播放量格式化（万）、时长 mm:ss
- 仍有一处妥协：`client=480x764`（系统软键栏占 36px），`SetMenu(hwnd,NULL)` 无效，待处理

## 2026-12-08 TLS 1.2 自研（进行中，KAT 11/11 通过）

CF 加密库实测：有 SHA1 / Rijndael(AES) / RNG，**没有 SHA-256、没有 HMAC**。

已落地（`wm/src/crypto/`）：
- `Crypto.cs`：Sha256 / Hmac(SHA256,SHA1) / TlsPrf（P_SHA256、master secret、key expansion）
- `BigNum.cs`：小端 uint[]，add/sub/mul/mod（二进制长除法）/modExp
- `Rsa.cs`：PKCS#1 v1.5 + SHA-256 DigestInfo 验签
- `wm/tools/KatTest.cs`：NIST/RFC 向量 + 真 2048 位密钥签名验证，**11/11 通过**

KAT 抓到的两个真 bug（都只在真机上表现为"握手失败"）：
1. `Mod` 内 `r = Sub(r, mm)` 会 Trim 高位零 → 下次左移丢进位
2. `ModExp` 平方步写成了乘底数 → 2^10 算成 64

性能：RSA-2048 验签桌面 8.2ms/次，估算 HD2 50~80ms，握手可接受。

P-256 也过了（`src/crypto/EcP256.cs`）：
- Jacobian 坐标、dbl-2001-b 倍点、cmo 点加
- 测试 9 项全过：G/2G/3G/4..9G 在曲线上、2G double==add、(a+b)G==aG+bG、**(n-1)G == -G**、
  **与 Windows CNG 的 ECDH 共享密钥完全一致**
- 性能：标量乘桌面 44ms/次，估算 HD2 200~450ms，一次握手可接受

踩坑记录（都是"忘了取模"）：
- `Sub(Mul(alpha,alpha), BigNum.Add(beta4,beta4))` 里 `BigNum.Add` 不归约 → 2β 超过 p 后减法绕回，
  结果比 p 还大（9 个 limb）。同样的错误在点加里也出现过一次。

累计 KAT：20 项全过（`wm/tools/KatTest.cs` + `EcTests.cs`）。

ASN.1 + 证书链也过了（`src/crypto/Asn1.cs`）：
- DER 解析器（definite length）、X509 最小字段提取（tbs/签名/issuer/subject/有效期/RSA 公钥）
- 用**真实 B 站三级证书链**做端到端验证（`tools/CertTests.cs`）：
  - leaf 签名用中间证书公钥验通 ✅
  - 中间证书签名用 R3 根验通 ✅
  - issuer 名称匹配 ✅
  - 负例：用根的公钥验 leaf 必须失败 ✅
- 意义：**设备证书库装不进去的问题，被"自己验链"彻底绕过**，不再依赖 ROM

累计 KAT：26 项全过。

### TLS 1.2 客户端写完，本机回环握手 PASS

`src/crypto/TlsClient.cs`：记录层（CBC + HMAC-SHA1 + 显式 IV）+ 全握手 +
应用数据收发。套件 `ECDHE_RSA_AES_128_CBC_SHA (0xC013)`。

验证方式：**桌面起 Windows SslStream 当服务器**，客户端连 127.0.0.1 —— 全通：

```
PASS 握手完成
PASS 服务器主动数据: GREETING
PASS 应用数据: HTTP/1.1 200 OK ... hello oldbil
  服务器侧: Tls12 / Aes128 128
```

抓到的两个 bug：
1. `Dns.GetHostEntry("127.0.0.1")` 返回的是本机 LAN 地址，不是回环 → 先 `IPAddress.Parse`
2. **C# 的 int 右移 ≥32 会被 masking**：`(int)1 >> 56` 等于 `>> 24`，
   把 64 位序号拼成了 `00 00 00 01 00 00 00 01`。seq=0 时全零看不出来，
   seq=1 才暴露。改用 `ulong` 拼接。

**真机验证通过**（v0.4.1）：`server hello cs=c013`、`SKE signature ok`、`server finished ok`、
`HTTP 响应 706 字节: HTTP/1.1 200 OK`。

关键发现：真机拿到的叶证书指纹是 `11D02494...`，和我之前从 MySSL 拿的 `E3824A7D...` **不同**
——CDN 不同节点发不同证书，**指纹固定（pinning）根本不可行**，必须验链。

v0.5.0：接入 `Chain.Validate`（`src/crypto/Chain.cs` + 内置根 `Roots.cs`）
- 逐级验签直到内置根（GlobalSign Root CA / R3），并用 SAN 校域名（支持 *.bilibili.com 一级通配）
- 桌面用例 10/10：真链通过；错误域名被拒；缺中间证书被拒
- 握手时若不通过直接中止

### 验链失败的真因：SHA-384

真机 dump 三张证书后查明：第三张是 **GlobalSign Root R46（4096 位，SHA-384 签名，
被 R3 交叉签名）**，我们的验签固定按 SHA-256 算 → 必挂。

补的东西：
- `Sha512.cs` + `Sha512Const.cs`：SHA-512/384（80 个轮常量用素数立方根算出来，
  不是手抄；已核对 K[0]/K[79]）
- `Rsa.Verify(mod, exp, sig, hash, prefix)`：按 OID 选 DigestInfo 前缀
  （sha256/384/512 = ...11 / ...12 / ...13）
- `X509.VerifyBy` 按证书自己的 SigAlgOid 选哈希

顺带把模幂换成 **Montgomery**：RSA-2048 8.2ms→0.33ms，4096 ~60ms→2.33ms（桌面）。
真机 10 秒的主因就是这个。

回归：把真机 dump 的 `cert0..2` 存进 `tools/testdata/device_chain/`，
桌面 `Chain.Validate` 现在能原样复现并验证通过（KAT 15 项）。

### 性能：EC 也搬进 Montgomery 域（v0.7.1）

真机"几秒停顿"的主因不是 RSA，是 **P-256 标量乘**：每次域乘都要二进制长除
（512 次迭代 × 8 limb ≈ 4000 次运算），一次标量乘要 ~6000 次。

改法：`EcP256` 里所有点坐标都保存成 Montgomery 域（aR mod p），域乘 = 一次 MontMul。
只在 `FromXY/ToX/ToY` 和 `ToAffine` 进出时转换。

- P-256 标量乘：44ms → **1.5ms**（桌面，29×）
- 坑：`MontMul` 假设操作数正好 n 个 limb，而内部到处用 Trim 过的数组 → IndexOutOfRange；
  改成越界取 0

KAT 15 项（含 Windows ECDH 互通、真机证书链）全过。

API 已整体切到自研 TLS（v0.8.x）：`TlsHttp.Get` + `Chain.Validate`，系统栈彻底不用了。

抓到的截断 bug（v0.8.2）：`ReadRecord` 把记录体读进固定 8192 字节缓冲，
B 站的 JSON 单条记录 >8KB，`Receive` 可用空间变 0 → 返回 0 → 被当成 EOF → 静默截断。
现象很迷惑：`code=0`（头部解析正常）但 `data.list` 永远是 null。
修法：记录体按需分配数组，先吐缓冲再继续读 socket；并用 Content-Length 校验，
截断时报 `响应被截断 X/Y` 而不是静默返回。
回归：回环测试加 40KB 大响应用例，`bodylen=40000` 通过。

UI：去掉假数据，改成 加载中转圈 / 加载失败（带原因）/ 暂无内容 三态；
转圈是 GDI 画的 12 点环形指示器（不用 GIF，CF 上逐帧解码不划算）。

详情页已接真实数据（v0.10.0）：`/x/web-interface/view?bvid=` 拿
title / desc / pages[]（真实分P和时长）/ stat，点行进详情页时异步加载，加载中显示转圈。

playurl 返回 -412（风控）→ 加上 **WBI 签名**（`src/Wbi.cs`）：
- 从 `/x/web-interface/nav` 取 `wbi_img.img_url/sub_url`，取文件名拼成 64 字符
- 按固定 64 项表重排取前 32 位 = mixin_key
- 参数按 key 排序、值去掉 `!'()*` 后 urlencode，`w_rid = md5(query + mixin_key)`
- 调 `/x/player/wbi/playurl`，并把 Referer 换成 `https://www.bilibili.com/video/<bvid>`

踩坑：`wts` 不能用 `DateTime.Ticks/1e7`（那是公元 1 年起的），要减 621355968000000000。
回归：C# 与 Python 参考实现对拍，`wbi sign` PASS（已进 KAT，共 16 项）。

playurl 仍 -412，翻安卓源码（`HttpUtil.browserCookie()`）找到真因：
**风控校验的是一整套指纹 Cookie，只有 buvid3 不够**。

安卓端每次请求带：
```
buvid3=<spi 拿的>; buvid4=<spi 拿的>;
b_nut=<unix秒>;
b_lsid=<8位hex>_<毫秒hex大写>;
_uuid=<8-4-4-4-12大写>+<5位毫秒>infoc;
buvid_fp=<32位小写hex>;
PVID=1; browser_resolution=1280-720
```
另外 playurl 参数要带 `fnver=0&fourk=1&voice_balance=1&gaia_source=pre-load&isGaiaAvoided=true`，
UA 用桌面 Chrome（`Windows NT 10.0 ... Chrome/122`），并加 `Origin` / `Accept-Language`。

WM 端已按此实现（v0.12.0）：`_uuid`/`buvid_fp` 存设备会话（每机固定），
`b_nut`/`b_lsid` 每次请求现算。

### v0.12.1 两个真机 bug

1. **playurl 报 -404「视频不存在」**：`Json` 把数字一律解析成 `double`，
   `Json.I` 强转 `int`；B 站 cid 常超过 2³¹（21 亿），强转溢出成垃圾值。
   加 `Json.L`（long），cid 用它取。
2. **简介文字叠在一起**：`desc` 里含 `\n`，被解析成真实换行，
   而 `DrawString` 会把多行画在**一个行高**里 → 两行重叠。
   改成按 `\n` 拆段，逐段折行。

### v0.13.0 播放地址打通 + 下载播放

真机实测（`BV15ekQzFEhn`）：`cid=44254956014`、`qn=16`（360P）、`size=75089566`，
CDN 直链 `https://41f675c.edge.mountaintoys.cn:4483/upgcxcode/...-1-16.mp4?e=...`。

播放思路：CDN 是 HTTPS 非标端口，WM6.5 的 WMP 走系统 TLS 1.0 连不上，所以**自己拉流**：
- `TlsClient.GetToFile`：边收边写文件（不吃内存），支持 chunked
- 媒体流用 `MediaMode`：**验 SKE 签名但不验到内置根**（CDN 可能不是 GlobalSign 签的），
  日志会记 leaf sha1
- 下到 `data\cache\<cid>.mp4`，完成后 `Process.Start` 交给系统播放器

待确认：CDN 证书链是哪家 CA；360P 画质是否够看；边下边播要不要做。

## 待办 / 下次可做

- [ ] 老设备实测 1.0.6（2.3 评论回复、私信卡片、长按复制）
- [ ] 通知实时性（后续考虑长连接或更短轮询）
- [ ] 官网 HTTPS 强制跳转按 UA 分流（需要 kangle 支持，暂时不做）
- [ ] 证书到期前重签（2027-01-23 提醒）

## 开发环境路径

- 项目根：`C:\Users\Administrator\Documents\deepseek-harness\default-workspace\OldBiliRetro`
- Gradle：`...\default-workspace\gradle\gradle-3.3\bin\gradle.bat`
- GRADLE_USER_HOME：`...\default-workspace\gradle-home`
- JDK：`C:\Program Files (x86)\Java\jre1.8.0_491`（JAVA_HOME），javac 用 `jdk1.7.0_80`
- 本机 PHP（测试网站用）：winget 装的 PHP 8.3，路径在 `%LOCALAPPDATA%\Microsoft\WinGet\Packages\PHP.PHP.8.3_*`
- 测试设备：Pixel 9 `47250DLAQ0GSGJ`、安卓 2.3 `0123456789ABCDEF`、4.1.2 `MSM8625Y321C`

## 发版检查清单（复制用）

1. `app/build.gradle` 改 versionCode/versionName
2. 写 `docs/RELEASE_NOTES_vX.md`
3. `make_changelog.py` 加 META → 运行
4. 构建 full + lite，只留两个 APK
5. `check_net.ps1` 全绿（否则提醒开 VPN TUN）
6. `git push`；Python 脚本建 Release（UTF-8 body）；`gh release upload`
7. FTP 传 APK 到 `/obr_files/`；更新 `/obr_data/versions.json`、`changelog.json`
8. 线上验证：下载字节数 + MD5、后台能登录、更新日志显示新版本

## 2026-12-08 自研 TLS 的 HTTP 层补了 chunked

真机一直"code=0 但列表为空"。用系统 TLS 的旧版同一接口能拿到 20 条，
说明设备 IP 没问题，是我们的 HTTP 层漏了东西。

怀疑并实现：**Transfer-Encoding: chunked**。服务器若用分块编码，body 是
`1a2b\r\n{...}\r\n0\r\n\r\n`，JSON 解析器看到第一个字符是十六进制数字就崩，
表现正好是 code=0 + list=null。

- `TlsHttp` 改成按字节找头、按 chunked 解块
- 回环测试加 40KB chunked 用例（1000 字节一块），`bodylen=40000` 通过
- 同时把响应体 dump 到 `data\last.json`，方便离线看原文
- 请求带 `buvid3/buvid4`（先请求 `/x/frontend/finger/spi` 拿）

## 2026-12-08 v0.9.0 触屏滚动

真机上三个问题：滑动时误触进视频、只有几条能看、连接偶发失败。

- **按下不再立即开视频**：记下按下点，移动超过 10 像素算"滑动"，
  抬起时只有"没滑动且位移 ≤10 像素"才算"点"。老设备电阻屏抖动大，阈值不能太小。
- **列表改成按像素滚动**：`App.ScrollPx` + `ClampScroll`，可以上下拖动。
- **滚动条加宽 14→18（+30%）**，滑块高度按内容比例算，并且可以直接拖滑块定位。
- **末页追加**：列表末尾加"▼ 加载更多"行（BiliClassic 那种显式翻页，
  不做无限滚动 —— 老设备上无限滚动容易误触也费流量）。
- **连接重试**：`Bili.Get` 最多试 3 次，间隔 600ms。

### v0.9.1 滚动"卡一秒"的根因是 GDI 调用数

真机滑动时每帧要画近 4000 次 `FillRectangle`：

- 滚动条点阵轨道：`ListH/2 × 18/2` ≈ 3150 次
- 每行虚线分隔：`w/2` ≈ 107 次 × 9 行 ≈ 960 次

改法：
1. 轨道和虚线都**缓存成 Bitmap**，每帧只 `DrawImage` 一次
2. 滚动时只重画列表区（`App.DrawList` + `Invalidate(rect)`），不重绘标题栏/工具栏
3. 移动事件**节流 40ms**，事件再多也不排队

桌面实测：`DrawList 3.05ms/帧`，`Draw 全屏 4.70ms/帧`（改前光是点阵就远超这个数）。

### v0.9.2 行位图缓存 + 自动续页

v0.9.1 之后还是不够快，瓶颈从"GDI 调用数"变成了"每帧重新排版文字"（DrawString 最贵）。

- **行位图缓存**：每行渲染进 16bpp Bitmap（含选中态），滚动时只 `DrawImage`。
  缓存按可视范围裁剪（保留 ±2 行），内存有上限。
- **只搬脏区**：`OnPaint` 用 `DrawImage(buf, 脏矩形, 脏矩形, Pixel)`，不再每帧搬整张 480×800。
- **自动续页**：滚到距底部 3 行内自动请求下一页，去掉手动"加载更多"。
  加载时列表末尾显示"正在加载…"。
- 节流从 40ms 降到 28ms（约 35fps 上限）。

桌面实测：`DrawList 1.35ms/帧`（原 3.05ms），`Draw 全屏 3.20ms`。

### v0.9.3 消除滚动撕裂

真机照片显示行内容错位、上一行文字残留在下一行——典型撕裂。两个原因：

1. `Invalidate` + 异步 `OnPaint`：一边往 `buf` 画、系统一边搬 `buf` 到屏幕，
   搬到一半内容已经变了。
2. 列表没有裁剪区：滚到边界时整行画出去，压到底部软键栏。

改法：
- **同步搬运**：画完立刻 `CreateGraphics().DrawImage(buf,0,0)` 整帧一次 blit，
  不再经过消息队列；`OnPaint` 只留给系统要求重绘时用。
- **列表裁剪**：`g.Clip = new Region(列表矩形)`，行只画在列表区内
  （注意 CF 没有 `Graphics.SetClip`，只能用 `Clip` 属性）。

## 2026-12-08 CBC 套件要被淘汰 → 补 AES-GCM

真机日志：`edge.mountaintoys.cn:4483` 在 ClientHello 之后直接回
`alert level=2 desc=40 handshake_failure` —— 有些边缘节点已经不接受 0xC013（CBC）。

补齐 `TLS_ECDHE_RSA_WITH_AES_128_GCM_SHA256 (0xC02F)`：

- `src/crypto/Gcm.cs`：AES-ECB 做 CTR + GHASH（逐位实现，正确优先）。
  KAT 过 NIST 向量：空明文 tag `58e2fcce...`、16 字节密文 `0388dace...`、
  tag `ab6e47d4...`、往返、篡改 tag 必须拒绝。
- `TlsClient`：ClientHello 同时给 CBC 和 GCM（CBC 在前，服务器支持就用它，快）；
  密钥派生按套件分支（GCM：无 MAC key，enc 16，fixed iv 4）；
  记录层按套件分支（GCM 显式 nonce 8 字节 + tag 16，AAD = seq||type||ver||len）。
- 回环互操作：强制只给 0xC02F，Windows SslStream 选中并完成握手 + 收发数据。

备用线路：playurl 的 `backup_url` 现在会一起尝试，并支持 http:// 直连（`HttpDownload.cs`）。

待优化：GHASH 逐位实现对大文件偏慢（37MB ≈ 230 万块），后续可换 4 位查表。

### 2026-12-08 GCM 太慢 + 下载走 HTTP

真机：API 和 CDN 都协商成 GCM（`cs=c02f`），7.5MB 视频下载要几分钟。

两个原因、两个对策：

1. **GHASH 逐位实现太慢** → 改成 256 项查表（每次处理 8 位）。
   桌面实测 **12.3 MB/s**（原来约 1.5 MB/s，约 8 倍）。
   踩的坑：GCM 的位序约定是「字节最高位 = x⁰」，表里要 `basis[7-k]`，
   写成 `basis[k]` 会得到"自洽但错误"的结果（往返测试能过、NIST 向量挂）。
2. **媒体流根本不需要 TLS** → playurl 候选线路里优先尝试 `http://`（80 端口），
   纯 TCP 直连，速度不受 TLS 影响；https 作为后备。

验证：NIST 向量全过；强制 0xC02F 与 Windows 互操作握手 + 收发数据全过。

### 2026-12-08 连接复用 + 读取超时 + 日志时间戳

真机反馈：首页加载慢、偶发失败要重启。原因是**每个接口都重新握手**：
首页 1 次、详情 1 次、playurl 2 次（先 nav 取 WBI key 再 playurl）。
HD2 上一次握手（3 张证书验签 + P-256 标量乘 + Finished）约 1~2 秒。

- `TlsHttp` 增加**连接复用**：同 host 复用一条 TLS 连接，`Connection: keep-alive`，
  按 Content-Length / chunked 结束符判断响应边界；出错才重连（重试一次）。
- `TlsClient.ReadHttpResponse`：读到响应完即返回，不再读到对端关闭，这样才能复用。
- **读取超时**：CF 的 Socket 没有 ReceiveTimeout，改用 `Socket.Poll(ms, SelectRead)`，
  默认 12 秒，防止任何路径无限等待。
- **日志加时间戳**：每行前缀 `[   12345ms]`，以后性能问题可以直接看耗时。

回环验证（三趟）：原始客户端 CBC ✓、keep-alive 两次请求复用同连接 ✓、强制 GCM 握手+收发 ✓。

### 2026-12-08 在线播放（本地代理）

`StreamProxy`：本机 8899 端口起一个 HTTP 代理，把播放器的请求（含 Range）
转发给 CDN，边收边转。播放器只需要普通 HTTP，不必自己支持 TLS 1.2。

- 支持 Range（拖进度条）→ CDN 返回 206，代理原样透传
- 把 chunked 解成普通流（播放器不认分块）
- 生成干净的响应头（Content-Length / Content-Range / Accept-Ranges）

坑：`Socket.Send(buffer, n, flags)` 的 n 是**长度**不是偏移，
按偏移写会每次发 0 字节 → 死循环。CF 和桌面都没有 (buf,off,len,flags) 重载，
发尾巴必须切数组。

真机第一次失败：`Process.Start("http://...")` 被 shell 关联给了 IE，地址栏显示 URL。
改成直接调 `\Windows\wmplayer.exe <url>`。

另外流地址必须能走 http（代理只做明文上行）：加 `StreamProxy.Probe`
用 `Range: bytes=0-0` 逐条探活，挑第一条可用的。

### 2026-12-08 WMP 不吃 HTTP 流 → 改"预分配 + 边下边播"

代理方案真机失败：WMP 连上了代理、也拿到了响应，但提示"无法播放该文件"
（WM6.5 的 WMP 对 HTTP 渐进式 MP4 支持很差）。而**本地文件播放是好的**。

于是改成：
1. 用 `playurl` 的 size 把文件**预分配**到全尺寸（`fs.SetLength`），播放器认为文件完整；
2. 打开文件时用 `FileShare.Read`，允许播放器同时读；
3. 下载到 `min(size/5, 6MB)`（且不少于 2MB）就拉起播放器，下载继续；
4. 只要下载速率 > 播放码率（360P 约 40~75KB/s），就能一直播下去。

设置项「播放方式」：边下边播（默认）/ 先下载完整再播。

### 2026-12-09 播放不了的真因：302 没跟随

真机 WMP 报"无法播放此文件"。查卡上的缓存文件，开头是：

```
<html><head><title>302 Found</title></head>
```

B 站 CDN 先回 302 再给真实文件，`HttpDownload` 没跟随，把**跳转页当成 .mp4** 存了下来。

修法：`HttpDownload` 支持 301/302/303/307，最多 5 跳；解析 `Location`
（https 目标也走 80，因为代理/下载只做明文）。离线测试：302 → /real.mp4 →
30000 字节，内容逐字节一致。

之前代理方案失败也是同一个原因：把 302 转给 WMP，WMP 自己去追那个 https 地址，
追不动 → "无法播放此文件"。

### 2026-12-09 播放方式改成三档 + moov 守卫

真机现象：点播放后进度条动了一下就进了播放器，然后播放失败。
原因：边下边播在文件还不完整时就开播，而 MP4 的索引（moov）常在文件尾部，
播放器读不到索引必然失败。

- 设置 →「播放方式」三档：**在线播放**（本地代理）/ **边下边播** / **先下载**（默认）
- 默认改成"先下载"：这是目前唯一稳定可用的路径
- 新增 `Moov.cs`：提前开播前按 MP4 盒子顺序扫前 4MB，
  只有真的读到 moov 才开播；读到 mdat 就先等（说明索引在尾部）
- 边下边播模式下若判断索引在尾部，会提示"改为下载完再播"，不再盲目拉起播放器

### 2026-12-09 退出二次确认 + 播放结论

- 设置 →「界面」→「退出软件需要确认」（默认开）。软键"退出"、标题栏 X、Esc 都走
  `RequestExit()`，确认框为经典双按钮模态。
- 播放：WMP 连本地代理也拒收 —— 日志 `代理异常@发播放器`，说明是我们往播放器写时
  被对方关闭。代理本身已验证正常（`上游 hop0 200`、`type=video/mp4`、`Range` 206 正确）。
  结论：**WMP 不吃这个流**，下一步改 DirectShow 内部播放器（quartz.dll，系统自带）。

### 2026-12-09 设置"存了读不回"的 bug

现象：选了"在线播放"，重启后变回"先下载"。
但卡上的 `settings.ini` 里明明写着 `play_mode=0` —— 是**读**的问题。

`StreamWriter.WriteLine` 写的是 `\r\n`，`Load` 只按 `\n` 切，每行末尾留 `\r`；
`GetInt` 遇到非数字**整体作废返回默认值**，于是永远读成默认档。

修法：`Load` 里 `Trim()`，`GetInt` 只取前导数字（后面有杂质不影响）。
回归：`settest` 用例覆盖写入→重载→读回→再改→再读回（7 项全过）。

教训：配置读写一定要有"写入后重新加载"的往返测试，只测写入不测读回会漏掉这类 bug。

### 2026-12-09 内置播放器（DirectShow）

系统 WMP 不吃本地代理的流，改自建播放器。`src/Player/`：
- `DsInterop.cs`：DirectShow 最小接口集（IGraphBuilder / IMediaControl / IMediaEvent /
  IMediaSeeking / IVideoWindow / IBasicAudio），方法顺序严格对齐头文件；
  用 `CoCreateInstance(CLSID_FilterGraph)` + `Marshal.GetObjectForIUnknown` 拿接口，
  已验证 **CF 3.5 支持 ComImport + COM 互操作**（对 CF 目标单独编译通过）。
- `Player.cs`：Open(url, 播放窗口句柄, 矩形) → RenderFile → 把视频窗口挂到我们 Form 的
  Handle 上（WS_CHILD），提供 Play/Pause/Stop/Position/Duration/SetRate/音量/完成事件轮询。
- `App.DrawPlayer`：播放页（顶栏 + 视频区 + 控制条：暂停/播放、进度条、时间、倍速、返回）。
- `Program`：playurl → 探活选线路 → 本地代理 → 内置播放器；定时器更新进度/轮询结束。

选择 DirectShow 的原因：quartz.dll 是系统组件，**不依赖 OEM 装了什么播放器**，
正好解决"有的设备没有播放器"；而且视频渲染进我们自己的窗口，后续弹幕/倍速/清晰度
都有地方放。

### 2026-12-09 结论：CF 上无法驱动 DirectShow

三条创建路线全试过，日志显示 `Create` 能返回对象，但**把对象转成 ComImport 接口时
抛 NotImplementedException(0x80004001)**：

| 路线 | 结果 |
|---|---|
| `Type.GetTypeFromCLSID` + `Activator.CreateInstance` | E_NOTIMPL |
| `CoCreateInstance` + `Marshal.GetObjectForIUnknown` | E_NOTIMPL |
| `[ComImport]` coclass 直接 `new` | 能创建，但接口转换 E_NOTIMPL |
| `Marshal.GetDelegateForFunctionPointer`（虚表调用的替代方案）| CF 里不存在 |

这是 CLR 的平台限制，不是代码能绕过的。**DirectShow 方案放弃**（除非将来能编译原生
C++ 中间 DLL，当前没有 WM SDK 的 ARM 编译器）。

播放策略定为：**下载完整后交给系统播放器**。为了让等待可接受：
- 点播放立刻开始下载，进度框显示百分比 + **剩余时间（ETA）** + **取消**按钮
- 下载前先用探活挑一条能走 http 的线路（并跟随 302），避免把跳转页存成 mp4
- 缓存命中直接秒开

---

## 在线播放已跑通（2026-12-10）

**结论：交给 CorePlayer，代理提供本地 HTTP 流。** 这条路验证成功，HD2 上加载很快。

### 最终架构

```
C# 主程序（.NET CF 3.5）
  ├─ 自研 TLS 1.2 + WBI 签名 → 解析 playurl（360P，qn=16）
  ├─ 探测能走 http 的线路（跟随 302）
  ├─ StreamProxy 监听 0.0.0.0:8899，透传 Range（206），边收边转发
  └─ Process.Start(CorePlayer.exe, "http://127.0.0.1:8899/v.mp4")
```

### 走过的弯路（都放弃，别再试）

| 方案 | 结果 |
|---|---|
| DirectShow 播 URL | 源滤镜读完整个流也建不出图；碰 IVideoWindow 会让整机卡死（需拆电池）|
| DirectShow 播本地文件 | `RenderFile hr=0x0` 成功，但挂窗口必然崩（四种不同错误）|
| WMP 播代理流 | 传输完全正常（206 + 完整 5.1MB），仍报 `0x8000FFFF`；换局域网 IP 也一样 |
| TCPMP 0.71b / 0.72RC1 recomp-03 | 便携版和安装版都黑屏无音；标准 H.264 测试片也黑屏。它与 WM6.5 不兼容 |
| clang + lld 生成 ARM DLL | PE 能生成（machine 0x1C0 / subsystem 9），但 CE 加载器拒绝，进程直接被带崩 |

### 关键经验

- **播放器必须用设备上已装的 CorePlayer**，不要去下载/打包播放器
- `FindPlayer()` 优先查 `\Program Files\CorePlayer\CorePlayer.exe`，再扫各存储卡的
  `Program Files` 两层，找 `coreplayer.exe`（CorePlayer 目录下的 `player.exe` 也认）
- 启动时把工作目录设成播放器目录
- 代理**必须透传 Range 并回 206**；客户端要整段（`bytes=0-`）时改回 200，否则部分播放器
  会按"分片"处理而报 E_UNEXPECTED
- 已移除：TCPMP/系统播放器分支、安装/导出按钮、`tcpmp\` 与 `player\` 打包、`obarm.dll`

### 设置页（2006 风格重写）

分组横条 + 16×16 图标 + 凹陷下拉框 + 自绘对勾 + 点线分隔：
播放（播放方式/清晰度）、缓存（上限/自动清理/占用/清空）、界面（退出需确认）、
关于（版本 + "在线播放调用 CorePlayer" + 数据目录）。

### 弹幕：已放弃（2026-12-10）

花了 8 轮实测，结论是 **WM6.5 + CF 上做不了真正透明的覆盖层**，不做弹幕。

试过的方案与结果：

| 方案 | 结果 |
|---|---|
| Form.TopMost 覆盖窗口 | 能显示、文字能滚，但**底色实心不透明**，整屏被盖住 |
| `WS_EX_LAYERED` + `SetLayeredWindowAttributes` | 样式能设上（exstyle 8->8000028），但色键不生效，`err=6`（句柄无效）|
| `SetWindowRgn` 裁剪成文字矩形 | `SetWindowRgn` 返回 1，但**画面仍全黑**；CF 每帧重绘整个窗口，区域裁剪被绕过 |
| 点击穿透 `WS_EX_TRANSPARENT` | **成功**（能操作底层播放器），但不是主要问题 |

另外两个踩过的坑：

- `System.Windows.Forms.Timer` 在**网络线程**创建不会 tick（缺消息循环）→ 用"标记 + UI tick 检查"
- `SetWindowLong` 返回的是**修改前的旧值**，日志里 `8->8` 不代表失败（改成设置后再 `GetWindowLong` 一次）
- **实验性 UI 代码绝不能放在启动路径上**：有一次覆盖层在启动时铺满全屏，应用等于打不开

---

# Windows Mobile 版（OldBiliRetro WM / 老版哔哩 WM）

> **本目录的 `wm/` 是 OldBiliRetro 项目的 Windows Mobile / Windows CE 分支**，
> 不是独立项目。目标是给 HTC HD2（WM6.5）这类老设备提供"看哔哩哔哩视频"的能力。
> 纯 .NET Compact Framework 3.5（ARMv4I）逻辑，CAB 安装包发布。
> 与 Android 版共享协议理解、接口参数与风控经验；界面不追求与安卓一致，
> 而是还原 2006 年 Windows Mobile 的视觉风格（240×320 基准，2× 缩放）。

## 当前状态（2026-12-13）

### 已完成

| 模块 | 说明 |
|---|---|
| 自研 TLS 1.2 | SHA-256/384/512、HMAC、Montgomery BigNum、RSA PKCS#1、P-256 ECDHE、AES-GCM/CBC；证书链自验证（内置 GlobalSign 根）|
| WBI 签名 | `w_rid` 计算、指纹 Cookie、Gaia 参数、桌面 Chrome UA |
| 首页 | 五个分类：**推荐 / 热门 / 番剧 / 影视 / 直播**（推荐流参数完全照 Android `HomeApi`）|
| 分页 | 首页推荐用 `fresh_idx/brush/fetch_row`；热门 `pn`；番剧影视 `page`；直播 `page` |
| 搜索 | 5 种类型 + AV/BV 直跳 + 搜索历史（本地文件）|
| 视频详情 | 标题/UP/播放量/发布日期/分P/简介全文；页面可滚动 |
| 播放 | 自研本地 HTTP 代理（透传 Range）→ 设备上的 CorePlayer（`player.exe`）|
| 评论 | 列表（等级/UP 标记/时间/IP/点赞数/楼中楼条数）、排序（热度/时间）、翻页、加载更多 |
| 评论操作 | 回复 / 点赞 / 查看回复（楼中楼）/ 复制 / 查看详细评论 / 查看Ta的主页 |
| 发评论 | 顶层评论、楼中楼回复；**B 站规则**：回复根评论 `root=parent=rpid`，回复子评论 `root=根, parent=子`；`plat=1` 必填 |
| 三连 | 点赞 / 投币（1 或 2 枚，带余额显示）/ 收藏（收藏夹多选：点选→完成才提交）|
| 收藏夹 | 收藏夹列表 → 夹子内容 → 点视频进详情；**失效视频照常显示**，点开提示"已失效" |
| 观看历史 | 本地历史 + **在线历史**（cursor 分页，两个按钮切换，默认在线，切换不重新请求）|
| 登录 | 扫码登录（自研二维码编码器，ISO/IEC 18004 EC-M），Cookie 存 DPAPI 加密文件 |
| 个人主页 | 昵称/UID/等级/硬币；视频、点赞页签；跳转到收藏夹 |
| 设置 | 播放方式/清晰度/缓存上限/自动清理/省内存/退出确认/屏幕诊断（默认关）|

### 关键技术坑（都踩过并修好）

| 现象 | 根因 |
|---|---|
| 点评论/收藏夹**直接退出** | 定长数组越界，后台线程未捕获异常 → 进程静默结束。**改成 Hashtable 按页号存 + IntBag 自动扩容** |
| 底部按钮、软键栏**整体消失** | `g.Clip = oldClip` 在 .NET CF 上**不能恢复裁剪区**，必须显式 `g.Clip = new Region(全屏)` |
| 新页面**无限转圈** | 认领加载结果的循环只写了 `for (pg=7; pg<=11; pg++)`，新页面不在范围。**改成显式页面清单** |
| 附加页**点不动** | `ExtraRowY` 从来没被赋值过（永远 -1）。**改成按行高算术定位** |
| 评论发出后**看不见** | 热度排序下新评论没赞排最后。**本机自己刚发的置顶** |
| 首页**翻页无新内容** | 推荐流参数写错（`brush` 与 `fetch_row` 用途搞反）；照 Android 抄正 |
| 长期不动后 **DNS fail** | 休眠唤醒网络栈变了。**唤醒检测（闲置 30s）+ DNS 重试 3 次 + 连接真实探测** |
| 尺寸不对（底部被裁） | 缓冲区按屏幕尺寸建，但客户区小 36px。**按 `ClientSize` 建缓冲，600ms 后再校准** |
| 回复后**跑到最新评论** | 回复根评论时传了 `root=null`，B 站当成新根评论。照 Android 注释改 |

### 待办（优先级从高到低）

1. **头像**：TLS 层加二进制下载 → 图片解码缓存 → 评论/个人主页显示 → 点击全屏、长按保存
2. **番剧详情与播放**：`/pgc/view/web/season` 取剧集 + pgc 播放地址 → CorePlayer
3. **动态页签**：照 Android `DynamicApi`
4. **直播播放**：`getRoomPlayInfo` 取流
5. **稍后再看 / 关注 / 粉丝**列表
6. 清晰度设置对实际播放是否生效（需验证 `qn`）
7. 评论点赞状态的视觉反馈

### 构建与部署

```powershell
# 设备包（.NET CF 3.5 ARMv4I）
powershell -File wm/build.ps1
# 便携版 + CAB
powershell -File wm/pack.ps1
```

产物：`wm/dist/OldBiliRetro.exe`、`OldBiliRetro.cab`、`OldBiliRetro-0.1.0-portable.zip`。
设备上数据目录为 EXE 同级的 `data\`；会话文件在设备内部存储
`\Application Data\OldBiliRetro\session.bin`（DPAPI 加密，改名前会自动从 `OldBiliWM` 迁移）。

### 项目纪律（本项目总结出的规则）

- **数量可能增长的 UI/数据一律不用定长数组**（Hashtable / ArrayList / IntBag）
- **集中处理处必须显式登记**（新页面要加进认领清单）
- **改大段代码用锚点插入，不要切片替换**（曾因此误删 445 行）
- 界面改动先跑桌面预览工具渲染 PNG 自查，再推到设备
- 诊断信息优先靠日志与照片，不靠猜
