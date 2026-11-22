package com.android.oldbili.retro.util;

import android.content.Context;

import com.android.oldbili.retro.net.HttpUtil;

import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.net.URL;

/**
 * 2.3 以下“缓存播放”的下载器：把 360P MP4 拉到 App 缓存目录，完成后交给系统播放器。
 * 单文件超过上限、空间不足、网络错误都会回调失败，由调用方回退 IJK。
 */
public final class PlaybackCache {

    public interface Listener {
        void onProgress(int percent, long downloaded, long total);

        void onFinished(File file);

        void onFailed(Throwable error);
    }

    private PlaybackCache() {
    }

    public static Thread start(final Context context, final String url, final long maxBytes,
                               final Listener listener) {
        Thread thread = new Thread(new Runnable() {
            @Override
            public void run() {
                File part = null;
                try {
                    File dir = PlaybackCacheUtil.getCacheDir(context);
                    if (!PlaybackCacheUtil.hasFreeSpace(context, 16L * 1024L * 1024L)) {
                        throw new java.io.IOException("no free space");
                    }
                    part = new File(dir, "play_" + System.currentTimeMillis() + ".part");
                    HttpURLConnection conn = (HttpURLConnection) new URL(url).openConnection();
                    conn.setConnectTimeout(15000);
                    conn.setReadTimeout(30000);
                    conn.setInstanceFollowRedirects(true);
                    conn.setRequestProperty("User-Agent", HttpUtil.USER_AGENT);
                    conn.setRequestProperty("Referer", "https://www.bilibili.com/");
                    String cookie = HttpUtil.cdnCookie();
                    if (cookie != null && cookie.length() > 0) {
                        conn.setRequestProperty("Cookie", cookie);
                    }
                    conn.connect();
                    int code = conn.getResponseCode();
                    if (code < 200 || code >= 300) {
                        throw new java.io.IOException("http " + code);
                    }
                    long total = conn.getContentLength();
                    if (total > 0 && total > maxBytes) {
                        throw new java.io.IOException("file too large: " + total);
                    }
                    InputStream in = conn.getInputStream();
                    FileOutputStream out = new FileOutputStream(part);
                    byte[] buf = new byte[16 * 1024];
                    long done = 0;
                    int lastPercent = -1;
                    long lastNotify = 0;
                    int n;
                    while ((n = in.read(buf)) > 0) {
                        done += n;
                        if (done > maxBytes) {
                            throw new java.io.IOException("exceed session limit");
                        }
                        out.write(buf, 0, n);
                        if (total > 0) {
                            int percent = (int) (done * 100 / total);
                            long now = System.currentTimeMillis();
                            if (percent != lastPercent && now - lastNotify > 300) {
                                lastPercent = percent;
                                lastNotify = now;
                                listener.onProgress(percent, done, total);
                            }
                        }
                    }
                    out.flush();
                    out.close();
                    in.close();
                    conn.disconnect();
                    if (done <= 0) {
                        throw new java.io.IOException("empty file");
                    }
                    File target = new File(dir, part.getName().replace(".part", ".mp4"));
                    if (!part.renameTo(target)) {
                        target = part;
                    }
                    listener.onProgress(100, done, done);
                    listener.onFinished(target);
                } catch (Throwable e) {
                    if (part != null && part.exists()) {
                        //noinspection ResultOfMethodCallIgnored
                        part.delete();
                    }
                    listener.onFailed(e);
                }
            }
        }, "PlaybackCache");
        thread.setDaemon(true);
        thread.start();
        return thread;
    }
}
