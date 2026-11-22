<?php
/**
 * Retro 视频播放器下载：15 秒等待页（复刻主程序 download.php 的等待逻辑与 UI）。
 */
require dirname(__FILE__) . '/inc/bootstrap.php';
require dirname(__FILE__) . '/inc/layout.php';

obr_bump_stat('pv');

/** 为独立播放器生成一次性下载令牌（15 秒后有效） */
function obr_make_ext_token($f)
{
    $t = md5(uniqid(mt_rand(), true));
    if (!isset($_SESSION['extdl']) || !is_array($_SESSION['extdl'])) {
        $_SESSION['extdl'] = array();
    }
    $_SESSION['extdl'][$t] = array(
        'f'  => $f,
        't'  => time(),
        'u'  => 0,
        'ip' => obr_client_ip(),
    );
    return $t;
}

$id = isset($_GET['id']) ? $_GET['id'] : '';
$files = array(
    'full' => array('name' => 'OldBiliRetroExternalPlayer-1.0.0-full.apk', 'label' => '全架构版'),
    'lite' => array('name' => 'OldBiliRetroExternalPlayer-1.0.0-armv7-lite.apk', 'label' => 'V7 精简版'),
);
if (!isset($files[$id])) {
    header('Location: retroplayer.php');
    exit;
}
$name = $files[$id]['name'];
$path = OBR_FILES . '/' . $name;

if (!is_file($path)) {
    obr_page_top('下载', 'retroplayer');
    echo '<div class="box"><div class="box-title">下载</div><div class="box-body">';
    echo '<p>安装包正在构建中，请稍后再来。</p>';
    echo '<p><a href="retroplayer.php">&lt;&lt; 返回独立播放器页面</a></p>';
    echo '</div></div>';
    obr_page_bottom();
    exit;
}

if (!obr_rate_limit('ext_dl_page', 30, 3600)) {
    obr_page_top('下载', 'retroplayer');
    echo '<div class="box"><div class="box-title">下载</div><div class="box-body">';
    echo '<p>请求过于频繁，请稍后再试。</p>';
    echo '</div></div>';
    obr_page_bottom();
    exit;
}

$token = obr_make_ext_token($id);
$dlUrl = 'player_dl.php?t=' . $token;
$wait = 15;
$size = filesize($path);

obr_page_top('下载 Retro 视频播放器', 'retroplayer',
        '<meta http-equiv="refresh" content="17;url=' . h($dlUrl) . '" />');
?>
<div class="box">
    <div class="box-title">正在准备下载</div>
    <div class="box-body">
        <div class="wait-box">
            <h2 id="wait_state">下载将在 <span id="wait_num">15</span> 秒后自动开始</h2>
            <div class="wait-num" id="wait_num_big">15</div>
            <div class="wait-tip">
                文件：<b>Retro 视频播放器 1.0 · <?php echo h($files[$id]['label']); ?></b><br />
                大小：<?php echo obr_fmt_size($size); ?><br />
                等待是为了防止恶意刷流量，给你 15 秒确认。
            </div>
            <div class="wait-bar"><div id="wait_bar_inner"></div></div>
            <p style="margin-top:14px;">
                <a class="btn" id="wait_go" style="display:none"
                   href="<?php echo h($dlUrl); ?>">立即下载</a>
            </p>
            <p class="small">
                若浏览器不支持自动跳转，请点击
                <a href="<?php echo h($dlUrl); ?>">这里下载</a>（15 秒后有效）。
            </p>
        </div>
        <p><a href="retroplayer.php">&lt;&lt; 返回独立播放器页面</a></p>
    </div>
</div>
<noscript>
    <meta http-equiv="refresh" content="16;url=<?php echo h($dlUrl); ?>" />
    <div class="box"><div class="box-body">
        你的浏览器没有启用脚本，请 16 秒后点击
        <a href="<?php echo h($dlUrl); ?>">此处下载</a>。
    </div></div>
</noscript>
<script type="text/javascript">
obrStartCountdown(<?php echo intval($wait); ?>, '<?php echo h($dlUrl); ?>');
</script>
<?php
obr_page_bottom();
