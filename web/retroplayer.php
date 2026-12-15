<?php
require dirname(__FILE__) . '/inc/bootstrap.php';
require dirname(__FILE__) . '/inc/layout.php';
obr_bump_stat('pv');
obr_page_top('独立播放器下载', 'retroplayer');
?>
<div class="box">
    <div class="box-title">Retro 视频播放器</div>
    <div class="box-body">
        <p><b>Retro 视频播放器</b> 是 OldBiliRetro 配套的独立播放器，专门给系统播放器不好用、
            或者根本没有可用播放器的老设备准备。</p>
        <p>包名：<code>com.android.oldbili.retro.externalplayer</code><br />
            支持：Android 1.6 ~ 17，全架构（armeabi / armeabi-v7a / arm64-v8a / x86 / x86_64）</p>
        <p class="small">可以单独当手机视频播放器用，也可以和 OldBiliRetro 协同工作。</p>
    </div>
</div>

<div class="box">
    <div class="box-title">注意 <span>这是 Android 应用</span></div>
    <div class="box-body">
        <p>
            本页的「Retro 视频播放器」是 <b>Android APK</b>，只能装在 Android 设备上。
            <b>Windows Mobile / WinCE 设备装不了 APK</b>。
        </p>
        <p>
            WM 版的播放由设备上的 <b>CorePlayer</b> 负责：
            OldBiliRetro WM 会通过本地代理把视频流交给它播放。<br />
            WM 版下载：<a href="download.php">下载页「Windows Mobile / WinCE 版」</a>　
            播放器说明：<a href="player.php">外部播放器说明</a>　
            CorePlayer 外部下载链接：<a href="player.php#coreplayer">老设备播放器页</a>
        </p>
    </div>
</div>

<div class="box">
    <div class="box-title">下载</div>
    <div class="box-body">
        <div class="version-item">
            <span class="v-name">Retro 视频播放器 1.0</span>
            <div class="v-body">
                首个版本，内置 IJK/FFmpeg 软解核心（支持 H.264 High profile），失败回退系统播放器。<br />
                <a class="btn" href="player_wait.php?id=full">下载全架构版（14.6 MB）</a>
                <a class="btn btn-gray" href="player_wait.php?id=lite">下载 V7 精简版（2.6 MB）</a>
                <p class="small">点击后需要等待 15 秒，和主程序下载一致；精简版只含 armeabi-v7a，适合老设备省空间。</p>
            </div>
        </div>
    </div>
</div>

<div class="box">
    <div class="box-title">怎么和 OldBiliRetro 协同</div>
    <div class="box-body">
        <p>1. 先安装本播放器；<br />
            2. 打开 OldBiliRetro → 设置 → 播放设置 → 播放器核心；<br />
            3. 选择“Retro 视频播放器”。</p>
        <p>之后在 OldBiliRetro 里点播放，会优先交给 Retro 视频播放器；
            播放界面沿用 OldBiliRetro 的样式。</p>
        <p><b>没有安装会怎样？</b><br />
            OldBiliRetro 会直接打开浏览器跳转到本页，方便你下载。</p>
    </div>
</div>

<div class="box">
    <div class="box-title">独立使用</div>
    <div class="box-body">
        <p>安装后可以直接在文件管理器里点开 MP4 视频，或者在 OldBiliRetro 的下载目录里打开。</p>
        <p>支持本地文件播放；在线链接会在后续版本完善。</p>
    </div>
</div>

<div class="box">
    <div class="box-title">常见问题</div>
    <div class="box-body">
        <p><b>为什么不用系统播放器？</b><br />
            部分老设备的系统播放器缺少解码器，或者不认 MP4 的编码参数；Retro 视频播放器自带备选核心，
            实在不行还能回退软件解码。</p>
        <p><b>装不上 / 解析错误？</b><br />
            确认下载完整，Android 1.6 设备请确认允许“未知来源”安装。</p>
        <p><b>和 OldBiliRetro 版本不匹配？</b><br />
            两个应用可以独立升级；协同功能以 OldBiliRetro 的设置项为准。</p>
    </div>
</div>
<?php
obr_page_bottom();
