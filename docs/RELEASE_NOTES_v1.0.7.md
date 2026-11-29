# 1.0.7 更新内容

### 更新内容

- **新增 Android 1.6 支持（legacy 版，API 4）**
  - 运行时 ELF 加载链路：libobrcompat → libijkffmpeg → libijksdl → libijkplayer
  - 编译 no-VFP 版 armv5 FFmpeg，适配 1.6 模拟器与老 ARM 设备
  - 补齐 pthread_cond_timedwait_monotonic_np / pthread_setname_np 等缺失符号
- **放弃 Android 1.5（API 3）支持**：1.5 的资源和打包工具链不兼容，legacy 最低改为 1.6
- **弹幕引擎双版本**
  - 新增精简弹幕引擎 LiteDanmakuView（普通 View、预渲染 Bitmap、低帧率）
  - 普通版默认完整版 DanmakuFlameMaster，2.2 以下自动精简
  - 外置播放器默认精简引擎
- **外置播放器（Retro 视频播放器）**
  - UI 照搬主程序播放器：顶栏返回/标题/点赞投币分享关注，底栏进度条/弹幕/清晰度/设置
  - 去掉倍速与长按倍速
  - 单击隐藏上下两栏，再单击恢复；双击播放/暂停
  - 弹幕设置对话框（显示、字号、透明度、速度），支持小屏滚动
  - 弹幕 XML 通过 Intent 交接（限制 60KB，避免 2.1 Binder 失败）
  - 设置文字替换图标，适配小屏
- **1.6 兼容修复**
  - SDK_INT、densityDpi、Intent.setPackage/getPackage、Build.MANUFACTURER
  - ClipboardCompat、StorageCompat（API19）隔离
  - overridePendingTransition（API5）改为反射
  - 启动页改为 ScrollView，小屏可下滑看到按钮
- **播放器修复**
  - 内置播放器拖动进度条不再跳回起点
  - 外置播放器拖动后显示“缓冲中…”，并忽略旧位置
- **缓存管理**
  - 显示已用缓存（播放缓存 + 图片缓存）
  - 手动清除、100/200/300/500MB 上限、启动自动清理

## 已知问题

- 1.6 上的播放帧率仍受软解性能限制
- 1.6 模拟器需要手动设置 DNS 才能联网
- 外置播放器完整版弹幕引擎尚未接入（当前为精简版）
- 部分老设备上的硬件解码仍不可用