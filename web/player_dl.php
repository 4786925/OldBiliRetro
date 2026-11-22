<?php
/**
 * Retro 视频播放器安装包下载（令牌校验 + 限流 + 断点续传），
 * 复刻主程序 dl.php 的等待/校验逻辑。
 */
require dirname(__FILE__) . '/inc/bootstrap.php';

obr_bump_stat('pv');

$token = isset($_GET['t']) ? preg_replace('/[^a-f0-9]/', '', $_GET['t']) : '';
if ($token === '' || !isset($_SESSION['extdl'][$token])) {
    /* 直接带 f 参数访问时，跳到等待页 */
    $f = isset($_GET['f']) ? $_GET['f'] : '';
    if ($f === 'full' || $f === 'lite') {
        header('Location: player_wait.php?id=' . $f);
        exit;
    }
    obr_dl_error('下载链接无效或已过期，请回到独立播放器页面重新获取。');
}

$tk = $_SESSION['extdl'][$token];

$age = time() - intval($tk['t']);
if ($age < 15) {
    obr_dl_error('请等待 ' . (15 - $age) . ' 秒后再下载。');
    exit;
}
if ($age > 1800) {
    unset($_SESSION['extdl'][$token]);
    obr_dl_error('下载链接已过期，请重新获取。');
}
if (intval($tk['u']) === 1) {
    obr_dl_error('该下载链接已使用过，请重新获取。');
}
if ($tk['ip'] !== obr_client_ip()) {
    obr_dl_error('下载链接与访问 IP 不一致，请重新获取。');
}
if (!obr_rate_limit('ext_dl_file', 20, 3600)) {
    obr_dl_error('下载过于频繁，请稍后再试。');
}

$files = array(
    'full' => 'OldBiliRetroExternalPlayer-1.0.0-full.apk',
    'lite' => 'OldBiliRetroExternalPlayer-1.0.0-armv7-lite.apk',
);
$id = isset($tk['f']) ? $tk['f'] : '';
if (!isset($files[$id])) {
    obr_dl_error('安装包不存在。');
}
$name = $files[$id];
$path = OBR_FILES . '/' . $name;
if (!is_file($path)) {
    obr_dl_error('文件已被移除，请联系站长。');
}

$_SESSION['extdl'][$token]['u'] = 1;

obr_bump_stat('downloads');
obr_log('download', 'externalplayer ' . $name);

header('Content-Type: application/vnd.android.package-archive');
header('Content-Disposition: attachment; filename="' . $name . '"');
header('Content-Length: ' . filesize($path));
header('X-Content-Type-Options: nosniff');
readfile($path);
