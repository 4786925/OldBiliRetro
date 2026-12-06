# 1.0.7 fix 更新内容

### 更新内容

- 清晰度全档改造
  - fnval=4048，DASH 优先、单流兜底
  - 清晰度列表由 accept_quality 驱动，240P 仅在真实存在时出现
  - 默认清晰度：SDK<21 为 360P，SDK≥21 为 720P
  - 480P 静默回退，旧设备不再误报“服务端降级”
- 弹幕
  - 精简弹幕层重写为轨道排版：行数/字号/透明度/速度/重叠全部生效
  - 顶部/底部弹幕分轨，滚动按轨道碰撞登记
  - 高级/代码弹幕跳过，不再显示坐标原文
- Android 1.6
  - SDK_INT/densityDpi/Intent.setPackage/MANUFACTURER 兼容
  - ClipboardCompat、StorageCompat、overridePendingTransition 反射
  - 启动页可滚动
- 外置播放器
  - UI 照搬主程序，支持弹幕 XML 交接、缓冲提示
  - 设置文字化、弹幕设置可滚动
- 性能与暗病
  - ImageLoader 同 URL 去重
  - 详情/评论页有界线程池
  - Sp 全量内存缓存
  - HttpUtil 退避封顶 2 秒
  - IJK 缓冲/probe 参数
  - CanvasRenderer 位图释放
  - 设备时间偏差提示
- 风控
  - HTML 风控页识别
  - 60 秒全局冷却
  - 私信 end_ts/min_seqno 游标兜底

## 已知问题

- 老设备网关仍受 B 站 TLS 1.2 限制（WolfSSL 计划 1.0.8）
- 外置播放器完整版弹幕引擎尚未接入
- 主题包/字体包计划 1.0.8
- 部分老设备硬件解码不可用