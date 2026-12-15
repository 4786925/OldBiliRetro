# OldBiliRetro 项目记忆（给新会话的说明）

> 每次开始新会话，先读这个文件，再读 `docs/PROJECT_STATE.md` 了解当前状态。
> 这个文件是"项目规则"，改了要同步更新。

## 项目是什么

OldBiliRetro（老版哔哩）—— 面向古董设备的第三方哔哩哔哩 Android 客户端。

- 包名：`com.android.oldbili.retro`
- 技术栈：Java 7 + AGP 2.3.2 + Gradle 3.3，minSdk 4，compileSdk 23
- 界面：严格还原 2013–2014 年 Holo Dark 风格，不要加现代设计
- 开源协议：GPL-3.0；官网：http://136.suzushikaze274.com/

## 硬性规则（不要违反）

1. **不要擅自改版本号/发布 GitHub**：版本号变更、Release、推送，必须先得到用户明确同意。
2. **1.0.8 起只发布一个全架构 APK**：`OldBiliRetro-*-full.apk`，放在 `app/build/outputs/apk/`；不再构建/发布 `armv7-lite` 精简版（历史 1.0.7fix 精简包仅作 HD2 旧版存档）。构建后要删除 `app-release.apk`。
3. **只发布 Release 包**，debug 包不要留。
4. **不要把密码、私钥、Cookie 写进仓库**。FTP/面板/后台密码只在用户本地或聊天里，不落盘到 git。
5. 用户写中文，回复用中文；改功能前先想"老设备（2.3/4.0）会不会崩"，禁止使用高于 minSdk 的 API 而不做版本判断或反射。
6. 截图/日志优先用 `adb` 真机验证：`adb shell screencap -p /sdcard/x.png` + `pull`；2.3 没有 `uiautomator`，也没有 `input tap`。

## 测试设备规则（重要）

- **HD2 是 Windows Mobile 设备**：只用于测试 WM 版 OldBiliRetro，不再作为 Android 版测试机。
- 禁止用 HARET 模式下运行 Android 的 HD2 安装/测试 Android 版 OldBiliRetro；该模式下音频输出约 **1.1 倍速**，属于 HARET 平台问题，未来再单独处理。
- Android 版测试用 Pixel 9、里程碑（Android 2.1）和 x86 模拟器；HD2 的 HARET 结果不要作为 Android 版兼容性依据。
- 如用户仍需要在 HARET Android 上使用旧版，只保留 1.0.7 fix legacy 旧包作过渡，不作为新版本支持目标。
- Android 1.6 模拟器：运行 `build-tools/start_android16_emulator.bat`；使用 `tmp` 下的旧 SDK 配置、AVD `obr16` 和 `E:\AndroidEmulator\tools-r25.2.5`（r24.4.1 不挂载虚拟 SD 卡），启动后自动挂载 `E:\AndroidEmulator\sd\obr16-128m-sd.img` 并设置 DNS；当前 SDK 的 emulator 36 不支持 ARM 经典引擎。
- x86_64 测试机：Android 11 / API30 default 镜像，系统镜像和解压文件放 `E:\AndroidEmulator\system-images\android-30\default\x86_64`，AVD 放 `E:\AndroidEmulator\avd\obr_api30_x86_64`；不要把这些大文件放到 C/D 盘。C 盘 SDK 下只保留指向 E 盘镜像的 junction。手动启动用 `build-tools/start_android11_x86_64_emulator.bat`。
- Android 1.6 的 V5 `libijksdl.so` 必须保持无 GLES 版本（当前 main 的 `armeabi` 使用 1.0.7fix 旧库）；当前源码重编的 V5 SDL 会依赖 `libGLESv2.so`，在 1.6 上直接闪退。
- Android 1.6 的旧 Dalvik 会校验类的每个方法：即使包了 SDK 判断，类里直接出现高于 API 4 的方法引用也可能整类 `VerifyError`。权限相关统一走 `PermissionCompat` 反射；Android 1.6 会加载的类不要用 `SharedPreferences.Editor.apply()`（API 9），用 `commit()`；`Notification.Builder`（API 11）和 `getExternalFilesDir`（API 8）也分别走 `ModernNotification` 助手和反射，不要直接写进服务/设置类；前台服务 API 5 的 `startForeground/stopForeground` 也需反射；SAF 的 `DocumentsContract`/`takePersistableUriPermission` 放在独立的 `SafDownloadFolder`，不要放回 `DownloadPathUtil`；保存图片用 `Environment.getExternalStorageDirectory()/Pictures`，MediaScanner 用反射，不要直接调用 API 8 的 `getExternalStoragePublicDirectory`/`MediaScannerConnection.scanFile`。

## 当前构建结构（2026-12-15 合并后）

- Android 版已合并到 `OldBiliRetro`（main）单一 base 包：`com.android.oldbili.retro`、`minSdkVersion 4`、无现代/legacy flavor。
- 全 ABI 原生库在 `app/src/main/jniLibs`；`armeabi` 必须保留无 GLES 的旧 V5 `libijksdl.so`，否则 Android 1.6 播放器会闪退。
- 用户已确认 `.legacy` 安装量极低，可放弃 `.legacy` 包的数据迁移；Android 1.6 继续支持。
- `OldBiliRetro-106`（modern-1.0.7 分支）仅保留历史参考，不再作为发布源。
- 缓存播放是纯手动备选：默认关闭，只允许用户在设置页手动开启；不要在启动时弹窗询问或自动开启。
- 1.0.8 起不再构建主程序精简版，只发布全架构 APK；旧的 1.0.7fix 精简包仅作为 HD2 旧版存档保留。

## 构建命令（Windows）

```powershell
$env:JAVA_HOME = "C:\Program Files (x86)\Java\jre1.8.0_491"
$env:GRADLE_USER_HOME = "C:\Users\Administrator\Documents\deepseek-harness\default-workspace\gradle-home"
$g = "C:\Users\Administrator\Documents\deepseek-harness\default-workspace\gradle\gradle-3.3\bin\gradle.bat"

# 全架构（1.0.8+ 唯一发布包）
cmd /c "`"$g`" -p `"C:\Users\Administrator\Documents\deepseek-harness\default-workspace\OldBiliRetro`" assembleRelease"
```

产物：`app/build/outputs/apk/app-release.apk`（构建后改名/复制成全架构包，删除原文件）。

## 发布流程

1. 改 `app/build.gradle` 的 versionCode / versionName
2. 写 `docs/RELEASE_NOTES_v<版本>.md`（`### 更新内容` + `## 已知问题`）
3. `build-tools/make_changelog.py` 的白名单 META 里加新版本，再运行它生成 `app/src/main/assets/changelog.json`
4. 构建一个全架构包 → 只保留一个 APK
5. 联网检查：`build-tools/check_net.ps1`（GitHub 必须全通；不通说明 VPN 没开 TUN）
6. GitHub：
   - 推源码：`git push origin main`
   - 建 Release：**不要用 `gh release create --notes-file`**（Windows 下会按 ANSI 读文件导致中文乱码），用 `build-tools/release_*.py` 里那种"Python + api.github.com + UTF-8 JSON"的方式
   - 上传 APK：`gh release upload <tag> <files> --repo 4786925/OldBiliRetro`
7. 官网（见下）同步：APK 传到 `/obr_files/`，更新 `/obr_data/versions.json` 和 `changelog.json`

## 官网/服务器

- 域名：`136.suzushikaze274.com`，主机是 kangle + easypanel（面板 `http://5.180.98.32:3312/`）
- 网站根目录（FTP 视角）：`OldbiliRetro_website/`
- **注意 easypanel 的目录绑定不能写前导斜杠**：要填 `OldbiliRetro_website`，写 `/OldbiliRetro_website` 会被当绝对路径 → 全站 404
- 数据目录在网站根之外：`/obr_data`（JSON 数据、admin.json、changelog、versions）
- 安装包目录也在网站根之外：`/obr_files`（防止绕过 15 秒等待直链下载）
- kangle **不认 .htaccess**，安全靠"把敏感目录移出 docroot"+ PHP 校验
- HTTPS 证书：Let's Encrypt，`build-tools/acme_issue.py` 可重新签发（HTTP-01 经 FTP webroot）；2027-01-30 到期，已有续期提醒

## 发版技能

已准备技能 `oldbiliretro-release`（文件在 `.dsh/skills/oldbiliretro-release/SKILL.md`，
同时复制到了 `~/.dsh/skills`、`~/.agents/skills`）。
新会话里如果技能列表里能看到，直接 `skill oldbiliretro-release` 加载完整发版流程；
看不到时，按本文件上面的「发布流程」手动执行即可。

## 最近状态

见 `docs/PROJECT_STATE.md`（版本、已修问题、待办）。
