package com.android.oldbili.retro.util;

import android.content.Context;
import android.os.Environment;
import android.os.StatFs;

import java.io.File;
import java.util.ArrayList;
import java.util.Collections;
import java.util.Comparator;
import java.util.List;

/**
 * 2.3 以下设备的“缓存播放”存储管理。
 *
 * - 缓存放在 App 自己的目录里（外置卡优先，卸载时系统会一起清理）
 * - 全局上限 300MB，单次播放临时文件上限 96MB
 * - 剩余空间不足 200MB 时拒绝继续缓存
 */
public final class PlaybackCacheUtil {

    public static final int DEFAULT_MAX_MB = 300;
    public static final long MAX_CACHE_BYTES = 300L * 1024L * 1024L;
    public static final long SESSION_MAX_BYTES = 96L * 1024L * 1024L;
    private static final long RESERVE_BYTES = 200L * 1024L * 1024L;

    private PlaybackCacheUtil() {
    }

    /** 该功能只对安卓 2.3 以下有意义 */
    public static boolean isAncientDevice() {
        return com.android.oldbili.retro.util.DeviceCompat.sdkInt() < 9;
    }

    /** 是否打开了缓存播放 */
    public static boolean isCacheEnabled() {
        return Sp.getBoolean(Sp.SET_PLAYBACK_CACHE, false);
    }

    public static void setCacheEnabled(boolean enabled) {
        Sp.putBoolean(Sp.SET_PLAYBACK_CACHE, enabled);
    }

    /** SD 卡是否可用 */
    public static boolean hasSdCard() {
        return Environment.MEDIA_MOUNTED.equals(Environment.getExternalStorageState());
    }

    /**
     * 缓存目录：外置卡 App 目录优先，没有 SD 卡时退回应用私有目录。
     */
    public static File getCacheDir(Context context) {
        File dir = null;
        if (hasSdCard()) {
            try {
                File ext = new File(Environment.getExternalStorageDirectory(),
                        "Android/data/" + context.getPackageName() + "/cache/playback");
                dir = ext;
            } catch (Throwable ignored) {
            }
        }
        if (dir == null) {
            dir = new File(context.getFilesDir(), "playback");
        }
        if (!dir.exists()) {
            //noinspection ResultOfMethodCallIgnored
            dir.mkdirs();
        }
        return dir;
    }

    /** 当前缓存总大小 */
    public static long totalBytes(File dir) {
        long total = 0;
        File[] files = dir == null ? null : dir.listFiles();
        if (files != null) {
            for (File f : files) {
                if (f.isFile()) {
                    total += f.length();
                }
            }
        }
        return total;
    }

    /** 是否还有足够空间（预留给系统和其他应用） */
    public static boolean hasFreeSpace(Context context, long needBytes) {
        try {
            File dir = getCacheDir(context);
            StatFs stat = new StatFs(dir.getAbsolutePath());
            long free = (long) stat.getAvailableBlocks() * (long) stat.getBlockSize();
            return free - needBytes > RESERVE_BYTES;
        } catch (Throwable e) {
            return false;
        }
    }

    /**
     * 启动/播放前清理：
     * 1. 删除上次崩溃残留的 .part
     * 2. 超过全局上限时按最久未访问删除
     */
    public static void cleanup(Context context) {
        try {
            if (context.getPackageName().endsWith(".legacy")
                    || com.android.oldbili.retro.util.DeviceCompat.sdkInt() < 9) {
                deleteFiles(imageCacheDir(context));
            }
        } catch (Throwable ignored) {
        }
        File dir = getCacheDir(context);
        File[] files = dir.listFiles();
        if (files == null || files.length == 0) {
            return;
        }
        long now = System.currentTimeMillis();
        List<File> keep = new ArrayList<File>();
        long total = 0;
        for (File f : files) {
            if (!f.isFile()) {
                continue;
            }
            if (f.getName().endsWith(".part") && now - f.lastModified() > 24L * 3600L * 1000L) {
                //noinspection ResultOfMethodCallIgnored
                f.delete();
                continue;
            }
            keep.add(f);
            total += f.length();
        }
        long maxBytes = maxCacheBytes();
        if (total <= maxBytes) {
            return;
        }
        Collections.sort(keep, new Comparator<File>() {
            @Override
            public int compare(File a, File b) {
                return a.lastModified() < b.lastModified() ? -1 : (a.lastModified() == b.lastModified() ? 0 : 1);
            }
        });
        for (File f : keep) {
            if (total <= maxBytes) {
                break;
            }
            long len = f.length();
            if (f.delete()) {
                total -= len;
            }
        }
    }
    /** 当前设置的最大缓存（MB） */
    public static int maxCacheMb() {
        int mb = Sp.getIntCompat("cache_max_mb", DEFAULT_MAX_MB);
        if (mb != 100 && mb != 200 && mb != 300 && mb != 500) {
            mb = DEFAULT_MAX_MB;
        }
        return mb;
    }

    public static long maxCacheBytes() {
        return (long) maxCacheMb() * 1024L * 1024L;
    }

    /** 图片缓存目录（ImageLoader 使用） */
    public static File imageCacheDir(Context context) {
        return new File(context.getCacheDir(), "img");
    }

    /** 当前缓存占用（播放缓存 + 图片缓存） */
    public static long currentBytes(Context context) {
        return totalBytes(getCacheDir(context)) + totalBytes(imageCacheDir(context));
    }

    public static String currentMbText(Context context) {
        long bytes = currentBytes(context);
        return String.format(java.util.Locale.US, "%.1f MB", bytes / 1024.0 / 1024.0);
    }

    /** 手动清空缓存（播放缓存 + 图片缓存） */
    public static void clear(Context context) {
        deleteFiles(getCacheDir(context));
        deleteFiles(imageCacheDir(context));
    }

    private static void deleteFiles(File dir) {
        File[] files = dir == null ? null : dir.listFiles();
        if (files != null) {
            for (File f : files) {
                try {
                    f.delete();
                } catch (Throwable ignored) {
                }
            }
        }
    }

}
