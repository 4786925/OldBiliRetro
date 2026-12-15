<?php
require dirname(__FILE__) . '/inc/bootstrap.php';
require dirname(__FILE__) . '/inc/layout.php';
obr_bump_stat('pv');
obr_page_top('播放器说明（老设备）', 'player');
?>
<div class="box">
    <div class="box-title">还需要外部播放器吗？</div>
    <div class="box-body">
        <p>OldBiliRetro <b>1.0.8 rc1 起内置 IJK 播放器继续支持 Android 1.6 ~ Android 17</b>，
            Android 1.6 使用 V5 兼容库；一般不需要额外安装播放器。</p>
        <p>默认走 <b>MP4 单流</b>，Android 4.0 以下会自动禁用 DASH。如果内置播放器在个别设备上仍然黑屏、卡顿或没有声音，可以再安装外部播放器作为备用：</p>
        <p>• 首选配套的 <a href="retroplayer.php">Retro 视频播放器</a>（Android 1.6 ~ 17，全架构）；<br />
            • 或在“设置 → 播放设置 → 失败时使用第三方播放器”中选择设备上已安装的 VLC / MX Player 等。</p>
        <p class="small">“播放器核心”目前有内置 IJK 与 Retro 视频播放器两项；内置播放器失败时才会按设置调用第三方播放器。</p>
    </div>
</div>

<div class="box" id="coreplayer">
    <div class="box-title">Windows Mobile / WinCE 版 <span>需要 CorePlayer</span></div>
    <div class="box-body">
        <p>
            <b>老版哔哩 WM</b>（Windows Mobile / WinCE 分支）<b>没有内置播放器</b>，
            它通过本地的 HTTP 代理把视频流交给设备上已安装的 <b>CorePlayer</b> 播放。
        </p>
        <p>
            程序启动时和首次播放前会自动查找，顺序是：<br />
            1. <code>\Program Files\CorePlayer\CorePlayer.exe</code><br />
            2. 各存储卡的 <code>Program Files</code> 下两层目录里的 <code>coreplayer.exe</code><br />
            3. 同目录下的 <code>player.exe</code>（CorePlayer 的常见安装形态）<br />
            找到后会记住路径，之后点播放是秒开的。
        </p>
        <p>
            <b>找不到怎么办？</b>请先装好 CorePlayer，然后在 <b>设置 → 播放方式</b> 里确认是「在线播放」；
            如果仍然提示找不到，把 CorePlayer 的安装目录告我（或在 GitHub 提 Issue），
            我会把路径加进自动查找列表。
        </p>
        <p class="small">
            CorePlayer 是商业/闭源播放器，本站不打包、不分发安装包，请自行安装并确认来源与授权。
            下面都是外部网页；有的可能需要注册、登录或积分，链接也可能随时间失效。
        </p>
        <p class="small">
            <b>CorePlayer 外部下载页（国内优先）：</b><br />
            1. <a href="https://www.4d4y.com/forum/viewthread.php?tid=586855" target="_blank" rel="noopener">4d4y：CorePlayer For PPC WM5/WM6 汉化 CAB 安装版</a><br />
            2. <a href="https://www.cnblogs.com/we-hjb/archive/2008/09/22/1296204.html" target="_blank" rel="noopener">博客园：Windows Mobile 文章，内含 CorePlayer 1.2.5 绿色汉化版</a><br />
            3. <a href="https://www.dssz.net/2819458.html" target="_blank" rel="noopener">DSSZ：CorePlayer_1.3.6 视频播放 CAB</a><br />
            4. <a href="https://web.treo8.com:1568/bbs/thread-136866-1-1.html" target="_blank" rel="noopener">Treo8：CorePlayer v1.3.6 Build 7427 简繁体中文卡版优化版</a><br />
            5. <a href="https://bbs.csdn.net/topics/392597248" target="_blank" rel="noopener">CSDN：CorePlayer-v1.3.6 汉化版资源帖</a><br />
            6. <a href="https://xdaforums.com/t/coreplayer-v1-3-6-most-current-version.803144/" target="_blank" rel="noopener">XDA：CorePlayer v1.3.6 Most Current Version</a>（海外备用，可能需要代理）
        </p>
        <p class="small">
            WM 版下载：<a href="download.php">下载页「Windows Mobile / WinCE 版」</a>。
        </p>
    </div>
</div>

<div class="box">
    <div class="box-title">第三方备用播放器（可选）</div>
    <div class="box-body">
        <div class="version-item">
            <span class="v-name">Retro 视频播放器 1.0</span>
            <div class="v-body">
                OldBiliRetro 配套的独立播放器，内置 IJK/FFmpeg 软解，支持 Android 1.6 ~ 17。
                <a class="btn btn-gray" href="retroplayer.php">查看下载</a>
            </div>
        </div>
        <div class="version-item">
            <span class="v-name">VLC for Android（旧版）</span>
            <div class="v-body">
                开源（GPL），老版本支持 Android 2.1+，MP4/H.264 兼容性好。<br />
                <a class="btn btn-gray" href="https://download.videolan.org/pub/videolan/vlc-android/" target="_blank" rel="noopener">官方旧版下载页</a>
            </div>
        </div>
        <div class="version-item">
            <span class="v-name">MX Player（旧版）</span>
            <div class="v-body">
                闭源免费，1.7.x 支持 Android 2.1+。官网只提供新版，旧版可在 APKMirror 等存档站搜索。<br />
                <a class="btn btn-gray" href="https://www.mxplayer.in/" target="_blank" rel="noopener">官方网站</a>
            </div>
        </div>
        <div class="version-item">
            <span class="v-name">RockPlayer</span>
            <div class="v-body">
                老牌播放器，ARMv5/ARMv6 设备兼容性好；闭源，需自行寻找安装包。<br />
                <span class="small">（本站不托管闭源安装包）</span>
            </div>
        </div>
        <div class="version-item">
            <span class="v-name">SeeJoPlayer</span>
            <div class="v-body">
                基于 ffmpeg 的老开源播放器，源码在 GitHub，可自行编译。
                <a href="https://github.com/srclib/SeeJoPlayer" target="_blank" rel="noopener">项目地址</a>
            </div>
        </div>
    </div>
</div>

<div class="box">
    <div class="box-title">常见问题</div>
    <div class="box-body">
        <p><b>内置播放器能用，还需要装外部播放器吗？</b><br />
            不需要。只有在内置播放器失败、黑屏或性能不足时，才需要配置 Retro 视频播放器或第三方播放器回退。</p>
        <p><b>装了第三方播放器还是提示没有可用播放器？</b><br />
            确认在“设置 → 播放设置”里开启了“失败时使用第三方播放器”，并选择了已安装的那个；
            有些老播放器没有注册 MP4 类型，建议改用 Retro 视频播放器。</p>
        <p><b>播放器打不开视频？</b><br />
            1.0.8 rc1 默认 MP4 单流，Android 4.0 以下不会走 DASH。如果仍失败，可以换一个视频或降低清晰度再试。</p>
        <p><b>为什么官网不直接提供 CorePlayer / 第三方播放器 APK？</b><br />
            闭源播放器的再分发涉及版权，我们只托管开源软件或自己的安装包；闭源播放器只提供官方或第三方外部页面链接。</p>
    </div>
</div>
<?php
obr_page_bottom();
