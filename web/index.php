<?php
require dirname(__FILE__) . '/inc/bootstrap.php';
require dirname(__FILE__) . '/inc/layout.php';

obr_bump_stat('pv');

/* 最新更新日志 */
$latest_log = null;
if (!empty($CHANGELOG)) {
    $latest_log = $CHANGELOG[0];
}

obr_page_top('', 'index');
?>

<div class="notice">
    <b>公告：</b>
    <?php
    if (is_array($ANNOUNCE) && !empty($ANNOUNCE['text'])) {
        echo nl2br(h($ANNOUNCE['text']));
    } else {
        echo nl2br(h($SITE['announce']));
    }
    ?>
</div>

<?php if (!empty($ACTIVE_ANNOUNCEMENTS)): ?>
<div class="box">
    <div class="box-title">最新公告</div>
    <div class="box-body">
        <?php foreach ($ACTIVE_ANNOUNCEMENTS as $an): ?>
            <div class="version-item">
                <div class="v-name" style="font-size:13px;color:#22608a;">
                    <?php echo h($an['title']); ?>
                    <span class="v-date"><?php echo h(isset($an['publish_at']) ? $an['publish_at'] : ''); ?></span>
                </div>
                <div class="v-body"><?php echo nl2br(h($an['text'])); ?></div>
            </div>
        <?php endforeach; ?>
    </div>
</div>
<?php endif; ?>

<div class="box">
    <div class="box-title">关于 OldBiliRetro <span>一个给古董手机用的哔哩哔哩客户端</span></div>
    <div class="box-body">
        <p><?php echo nl2br(h($SITE['intro'])); ?></p>
        <p>
            兼容 <b>Android 1.6 ~ Android 17</b>；
            1.0.8 起统一提供单个 <b>全架构包</b>，Android 1.6 到新系统共用。
            旧的 1.0.7 fix 精简包仅作 HD2 / 历史旧版存档保留。
        </p>
        <p class="small">
            界面还原 2013-2014 年 Holo Dark 风格：深色列表、蓝色高亮、小字号，没有现代设计。
        </p>
        <p><a class="btn" href="download.php">立即下载最新版 &gt;&gt;</a>
           <a class="btn btn-gray" href="about.php">查看声明</a></p>
    </div>
</div>

<div class="box">
    <div class="box-title">主要特性</div>
    <div class="box-body">
        <table width="100%" cellpadding="0" cellspacing="0" border="0"><tr>
            <td width="50%" valign="top">
                <ul>
                    <li>登录：扫码 / Cookie 导入 / 导出</li>
                    <li>首页：推荐 / 热门 / 番剧 / 影视 / 直播</li>
                    <li>搜索：视频 / 番剧 / 影视 / 直播 / 用户</li>
                    <li>播放器：IJKPlayer 自编译，横屏播放</li>
                    <li>倍速：0.75x ~ 2.0x，长按 2 倍速</li>
                </ul>
            </td>
            <td width="50%" valign="top">
                <ul>
                    <li>弹幕：DanmakuFlameMaster 完整版</li>
                    <li>评论：楼中楼 / 点赞 / 图文评论 / 等级显示</li>
                    <li>下载：分 P / 断点续传 / 按 UP 主建文件夹</li>
                    <li>消息：私信 / 回复 / @我，支持通知提醒</li>
                    <li>设置：无图模式、缓存清理、深色界面</li>
                </ul>
            </td>
        </tr></table>
    </div>
</div>

<?php if (is_array($latest_log)): ?>
<div class="box">
    <div class="box-title">最新更新 <span><?php echo h($latest_log['version']); ?> · <?php echo h($latest_log['date']); ?></span></div>
    <div class="box-body">
        <ul>
            <?php
            $items = isset($latest_log['items']) ? $latest_log['items'] : array();
            $n = 0;
            foreach ($items as $it) {
                if ($n >= 10) {
                    break;
                }
                echo '<li>' . h($it) . '</li>';
                $n++;
            }
            ?>
        </ul>
        <p><a href="changelog.php">查看完整更新日志 &gt;&gt;</a></p>
    </div>
</div>
<?php endif; ?>

<div class="box">
    <div class="box-title">下载</div>
    <div class="box-body">
        <table class="list">
            <tr>
                <th width="30%">安装包</th>
                <th width="15%">适用设备</th>
                <th width="20%">大小</th>
                <th width="20%">版本</th>
                <th width="15%">下载</th>
            </tr>
            <?php if (is_array($LATEST_FULL)): ?>
            <tr>
                <td>全架构版</td>
                <td>现代手机 / 模拟器</td>
                <td><?php echo obr_fmt_size(intval($LATEST_FULL['size'])); ?></td>
                <td><?php echo h($LATEST_FULL['version']); ?></td>
                <td><a href="download.php?go=1&amp;id=<?php echo intval($LATEST_FULL['id']); ?>">下载</a></td>
            </tr>
            <?php endif; ?>
            <?php if (!is_array($LATEST_FULL)): ?>
            <tr><td colspan="5">暂无安装包，请到 GitHub Release 下载。</td></tr>
            <?php endif; ?>
        </table>
        <p class="small">下载页有 15 秒等待提示，用于抵御恶意刷流量；历史版本可在下载页查看。</p>
    </div>

    <div class="box">
        <div class="box-title">Windows Mobile / WinCE 版 <span>预览</span></div>
        <div class="box-body">
            <p class="small">老版哔哩 WM：让 HTC HD2 等老设备也能看 B 站。纯 .NET Compact Framework，需要设备装有 CorePlayer 才能播放。CorePlayer 是商业/闭源软件，本站不分发；外部下载链接见 <a href="player.php#coreplayer">老设备播放器页</a>。</p>
            <table class="list">
                <tr><th width="22%">版本</th><th width="34%">说明</th><th width="16%">大小</th><th width="16%">日期</th><th>下载</th></tr>
                <tr><td>CAB 安装包</td><td>装进设备内，开始菜单出现图标</td><td>105 KB</td><td>2026-12-13</td><td><a href="download.php?go=1&amp;id=101">下载</a></td></tr>
                <tr class="odd"><td>便携版 ZIP</td><td>解压放存储卡，运行 OldBiliRetro.exe</td><td>110 KB</td><td>2026-12-13</td><td><a href="download.php?go=1&amp;id=102">下载</a></td></tr>
            </table>
            <p class="small">后续计划：iOS、Windows 桌面、Symbian S60、Windows Phone。</p>
    </div>
    </div>
</div>

<?php obr_page_bottom(); ?>
