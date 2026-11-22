<?php
/**
 * Retro 视频播放器（独立播放器）安装包下载入口。
 * 安装包放在网站根目录之外的 /obr_files，避免被直接遍历。
 */
require dirname(__FILE__) . '/inc/bootstrap.php';

obr_bump_stat('pv');

$name = 'OldBiliRetroExternalPlayer-1.0.0.apk';
$path = OBR_FILES . '/' . $name;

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
