<?php
/**
 * Retro 视频播放器安装包下载入口（15 秒等待，与主程序下载一致）。
 * 支持 f=full（全架构） / f=lite（V7 精简）。
 */
require dirname(__FILE__) . '/inc/bootstrap.php';

obr_bump_stat('pv');

$files = array(
    'full' => 'OldBiliRetroExternalPlayer-1.0.0-full.apk',
    'lite' => 'OldBiliRetroExternalPlayer-1.0.0-armv7-lite.apk',
);
$f = isset($_GET['f']) ? $_GET['f'] : 'full';
if (!isset($files[$f])) {
    $f = 'full';
}
$name = $files[$f];
$path = OBR_FILES . '/' . $name;

/* 15 秒等待 */
$key = 'ext_dl_' . $f;
if (!isset($_SESSION[$key])) {
    $_SESSION[$key] = time();
}
$age = time() - intval($_SESSION[$key]);
if ($age < 15) {
    $left = 15 - $age;
    header('Content-Type: text/html; charset=utf-8');
    echo '<!DOCTYPE html><html><head><meta http-equiv="Content-Type" content="text/html; charset=utf-8" />';
    echo '<meta http-equiv="refresh" content="1" />';
    echo '<title>请等待 ' . $left . ' 秒</title>';
    echo '<link rel="stylesheet" type="text/css" href="assets/style.css" /></head><body>';
    echo '<div id="wrap"><div class="box"><div class="box-title">请等待</div>';
    echo '<div class="box-body"><p>下载链接准备中，请等待 <b>' . $left . '</b> 秒…</p>';
    echo '<p class="small">（和主程序下载一样，避免被恶意刷流量）</p>';
    echo '<p><a class="btn" href="retroplayer.php">返回独立播放器页面</a></p></div></div></div>';
    echo '</body></html>';
    exit;
}
unset($_SESSION[$key]);

if (!is_file($path)) {
    header('Content-Type: text/html; charset=utf-8');
    echo '<!DOCTYPE html><html><head><meta http-equiv="Content-Type" content="text/html; charset=utf-8" />';
    echo '<title>安装包正在构建中</title>';
    echo '<link rel="stylesheet" type="text/css" href="assets/style.css" /></head><body>';
    echo '<div id="wrap"><div class="box"><div class="box-title">安装包正在构建中</div>';
    echo '<div class="box-body"><p>Retro 视频播放器的安装包还没有上传，请稍后再来。</p>';
    echo '<p><a class="btn" href="retroplayer.php">返回独立播放器页面</a></p></div></div></div>';
    echo '</body></html>';
    exit;
}

obr_bump_stat('downloads');
obr_log('download', 'externalplayer ' . $name);

header('Content-Type: application/vnd.android.package-archive');
header('Content-Disposition: attachment; filename="' . $name . '"');
header('Content-Length: ' . filesize($path));
header('X-Content-Type-Options: nosniff');
readfile($path);
