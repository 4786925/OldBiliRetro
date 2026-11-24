package com.android.oldbili.retro.player;

import android.content.Context;
import android.util.Log;

import java.io.File;

/** Android 1.x/2.x 兼容：从应用 nativeLibraryDir 按依赖顺序加载 IJK 库。 */
public final class LegacyIjkLoader {
    private static final String TAG = "LegacyIjk";
    private static boolean sLoaded;

    private LegacyIjkLoader() {
    }

    public static synchronized boolean load(Context context) {
        if (sLoaded) return true;
        if (context == null) return false;
        try {
            // Android 1.x 没有 ApplicationInfo.nativeLibraryDir，用固定路径
            String dir = "/data/data/" + context.getPackageName() + "/lib";
            String[] libs = {
                    "libobrcompat.so",
                    "libcxxshim.so",
                    "libijkffmpeg.so",
                    "libijksdl.so",
                    "libijkplayer.so"
            };
            for (String name : libs) {
                File f = new File(dir, name);
                if (!f.isFile()) {
                    if ("libcxxshim.so".equals(name)
                            || "libobrcompat.so".equals(name)) continue;
                    Log.w(TAG, "missing " + f);
                    return false;
                }
                System.load(f.getAbsolutePath());
                Log.i(TAG, "loaded " + f);
            }
            sLoaded = true;
            return true;
        } catch (Throwable t) {
            Log.e(TAG, "load failed", t);
            return false;
        }
    }
}