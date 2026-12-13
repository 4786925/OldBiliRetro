OldBiliRetro 0.1.0（M0 外壳）—— 老版哔哩 Windows Mobile 版

一、怎么装（两种，任选）

  A. 便携（推荐先用这个测）
     把整个 OldBiliRetro 文件夹拷到 SD 卡根目录，路径是 \Storage Card\OldBiliRetro\
     用资源管理器进去，双击 OldBiliRetro.exe。
     拔卡插到别的 WM 手机，照样能开 —— 设置和登录都在卡上，不写注册表。

  B. CAB
     把 OldBiliRetro.cab 拷到卡上，在手机上点它。
     安装器会问 "设备 / 存储卡"，选存储卡，装到 \Storage Card\Program Files\OldBiliRetro\
     装完会在 开始菜单\程序 里出现「老版哔哩」，带图标。
     如果开始菜单里一时看不到，软重启一次，或者退出开始菜单再进一次。

二、第一次运行

  1. 程序会隐藏任务栏和系统软键区，自己画标题栏和底栏。
  2. 底栏会短暂显示 "已就绪 宽x高 k=?"，三秒后恢复成 菜单 / 退出。
  3. 同目录会生成 data\boot.log，记录屏幕尺寸、客户区尺寸、k 值、exe 路径。
     这个文件是排查问题的第一手资料，出问题请把它原样发回来。

三、这版能做什么

  首页：6 行假数据，选中行是蓝底 + 黄色点线框。
  点任意一行 → 进视频详情；详情里分P 可以用方向键上下选。
  "返回" 软键回首页；首页 "退出" 软键或右上角 X 关闭程序。
  工具栏 5 个键都能点，点了会弹 "已切换到 xxx"。
  方向键上下移动选择，回车进详情，Esc 退出。

四、这一版没做什么

  · 没有网络，数据是写死的
  · 没有播放器
  · 设置页只画了样子，勾选框点了没反应

五、出问题怎么报

  data\boot.log 全文 + 一张屏幕照片 + 你的机型 / ROM 版本。
  如果程序根本没启动，说明 .NET CF 3.5 不在 ROM 里，需要先装 NETCFv35。

六、让绿色版也有开始菜单图标

  绿色版故意不写开始菜单（换卡换机不残留）。想手动加：
  用资源管理器进 \Storage Card\OldBiliRetro\，长按 OldBiliRetro.exe → 复制，
  再进 \Windows\Start Menu\Programs\，长按空白处 → 粘贴快捷方式，改名「老版哔哩」。

七、换图标（用真的老贴图）

  把 16×16 的 BMP 丢进 data\icons\ ，文件名用下面这些，程序启动时优先用它，
  找不到才用内置画的：

    star.bmp    收藏（五角星）
    chart.bmp   排行（柱状图）
    folder.bmp  分区（文件夹）
    mag.bmp     搜索（放大镜）
    refresh.bmp 刷新（循环箭头）
    back.bmp    返回
    play.bmp    播放
    down.bmp    下载
    menu.bmp    菜单
    close.bmp   关闭
    gear.bmp    设置
    flag.bmp    开始旗
    video.bmp   列表里的视频类型图标

  必须是 16×16，改完重启程序才生效。

八、登录态存在哪（重要）

  登录态（SESSDATA 等）**只存设备，不存 SD 卡**：
      \Application Data\OldBiliRetro\session.bin
  失败时退到 \My Documents\OldBiliRetro\session.bin

  用 DPAPI（CryptProtectData）做了设备绑定加密，文件拿不到别的机器上用。
  换卡 / 把卡插到读卡器，都拿不到你的登录态。
  代价：换一张卡就要重新登录；硬重置会丢。

  设置（清晰度、主题等）仍然写在卡上的 data\settings.ini，
  所以换卡之后是"设置还在、登录没了"。

九、装根证书（让系统自己认 HTTPS）

  进 certs\，分别点两个 .cer，选"根"存储，确认安装。
  装完运行，底栏如果显示"网络 OK（证书校验通过）"就说明生效了；
  如果显示"证书校验失败，已降级"，说明 ROM 不认 SHA-2，请把 boot.log 发回来。
