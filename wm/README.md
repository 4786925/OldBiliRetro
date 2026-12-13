# OldBiliRetro · M0 外壳

2006 风格（Windows Mobile 5 / Win32 GDI）的壳，用来在真机上验像素网格。
**没有网络、不写注册表、不读系统设置**，纯界面。

## 目录

```
wm/
├─ src/
│  ├─ Ui.cs           调色板/尺寸/字体/3D 边框/标题栏/工具栏/软键栏/滚动条/图标
│  ├─ App.cs          三个页面的状态与绘制（首页/详情/设置）
│  ├─ Program.cs      CF 专属：全屏、输入、双缓冲、启动日志
│  └─ AssemblyInfo.cs
├─ tools/Preview.cs   桌面预览器：用同一份 Ui.cs/App.cs 渲染 PNG
├─ pack/              README.txt、_setup.xml
├─ build.ps1          编 exe + 渲染预览图
├─ pack.ps1           打包便携目录 / CAB / ZIP
└─ dist/              产物
```

## 编译

```powershell
cd OldBiliRetro\wm
.\build.ps1        # 出 dist\OldBiliRetro.exe（.NET CF 3.5）+ dist\shots\*.png
.\pack.ps1         # 出 dist\OldBiliRetro\（便携目录）、OldBiliRetro.cab、zip
```

依赖：本机已装的 `Microsoft.NET\SDK\CompactFramework\v3.5\WindowsCE`（参考程序集）。
编译用的是 `csc.exe`（.NET 3.5），参数 `/noconfig /nostdlib+`，只引用 CF 的四个程序集 —— 
所以产物引用的是 `mscorlib 3.5.0.0`（CF），不是桌面 .NET。

## 关键设计

| 项 | 做法 |
|---|---|
| 缩放 | 全部坐标按 240×320 写，`k=1/2` 乘一次；`k` 由屏幕尺寸决定（≥480×720 取 2） |
| 字体 | CF 没有 `GraphicsUnit.Pixel`，所以量「一个汉字多宽」反推字号，见 `UI.Mk()` |
| 文字 | 用 `Graphics.DrawString`（CF 没有 `TextRenderer`），默认不做抗锯齿，接近点阵 |
| 绘制 | 先画进 `Bitmap` 缓冲，`OnPaint` 里一次 `DrawImage`，避免闪烁 |
| 全屏 | `SHFullScreen` 隐藏任务栏/Start/SIP + `SetWindowPos` 铺满 |
| 日志 | 启动时往 `<EXE目录>\data\boot.log` 写屏幕尺寸、客户区、k、路径 |

## 真机测试清单（HD2）

1. **能启动吗** —— 弹「找不到 .NET CF」说明 ROM 里没有 CF 3.5，要先装 NETCFv35。
2. **铺满了吗** —— 底栏贴着屏幕最底部、上面没有系统软键条残留。
   若没铺满，`boot.log` 里的 `client=` 会小于 `screen=`。
3. **6 行正好填满** —— 第 6 行下面不该有大片空白，也不该把软键栏顶掉。
4. **字大小** —— 12px 宋体，一行标题大约能放 18 个汉字；觉得太大或太小都要说。
5. **点得中吗** —— 工具栏 5 个键（每键 47×18）、列表行（226×37）、软键（120×26）。
6. **跳转** —— 点行进详情、软键返回、方向键上下、回车进详情、Esc 退出。
7. **有没有卡顿** —— 切行时应该立刻变，不该有闪烁。

回报：`data\boot.log` 全文 + 一张屏幕照片 + 机型/ROM。
