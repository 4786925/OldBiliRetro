package com.android.oldbili.retro;

import android.app.Application;
import android.content.Context;
import android.content.res.Configuration;
import android.content.res.Resources;
import android.util.DisplayMetrics;

import com.android.oldbili.retro.net.HttpUtil;
import com.android.oldbili.retro.net.ImageLoader;
import com.android.oldbili.retro.util.CrashHandler;
import com.android.oldbili.retro.util.Sp;

/**
 * 应用入口。
 * 开屏设置的"界面大小"通过全局密度缩放实现：手机、平板、手表一套布局通吃。
 */
public class OldBiliApp extends Application {

    private static OldBiliApp sInstance;

    public static android.content.Context getContext() {
        return sInstance;
    }

    public static OldBiliApp get() {
        return sInstance;
    }

    @Override
    protected void attachBaseContext(Context base) {
        super.attachBaseContext(new ScaleContext(base));
    }

    @Override
    public void onCreate() {
        super.onCreate();
        // 老设备经常没有 IPv6 路由，强制 IPv4
        if (com.android.oldbili.retro.util.DeviceCompat.sdkInt() < 9) {
            try {
                System.setProperty("java.net.preferIPv4Stack", "true");
                System.setProperty("java.net.preferIPv6Addresses", "false");
            } catch (Throwable ignored) {
            }
        }
        sInstance = this;
        Sp.init(this);
        try {
            if (getPackageName().endsWith(".legacy")
                    || com.android.oldbili.retro.util.DeviceCompat.sdkInt() < 9) {
                com.android.oldbili.retro.util.PlaybackCacheUtil.cleanup(this);
            }
        } catch (Throwable ignored) {
        }
        CrashHandler.init(this);
        ImageLoader.init(this);
        // 二维码库（SwetakeQRCode）的数据文件在 assets 里，先喂给它 Context
        com.swetake.util.Qrcode.init(this);
        // 预热 UA 与 Cookie 静态块
        HttpUtil.TAG.length();
        notifyLastCrash();
        new Thread(new Runnable() {
            @Override
            public void run() {
                try {
                    long server = com.android.oldbili.retro.net.HttpUtil.fetchServerTimeMs();
                    if (server > 0) {
                        long offset = server - System.currentTimeMillis();
                        Sp.putLong("server_time_offset", offset);
                    }
                } catch (Throwable ignored) {
                }
            }
        }).start();
        if (com.android.oldbili.retro.util.DeviceCompat.sdkInt() >= 14) {
            registerFontCallbacks();
        }
    }

    /** 上次崩溃提示：每个崩溃只提示一次，告诉用户日志位置 */
    private void notifyLastCrash() {
        try {
            java.io.File last = com.android.oldbili.retro.util.CrashHandler.lastCrashFile();
            if (last == null) {
                return;
            }
            String key = "crash_notified_" + last.getName();
            if (Sp.getBoolean(key, false)) {
                return;
            }
            Sp.putBoolean(key, true);
            com.android.oldbili.retro.util.ToastUtil.show(this,
                    "上次运行崩溃过，日志已保存：Download/OldBiliRetro/crash/，可发给开发者");
        } catch (Throwable ignored) {
        }
    }

    /**
     * 密度缩放包装器：按开屏滑块存的倍数缩放 density 与 scaledDensity，
     * 所有 dp/sp 尺寸随之整体变大变小。每次取资源时现读设置，改完立刻生效。
     */
    private static class ScaleContext extends android.content.ContextWrapper {

        private float mBaseDensity = -1;
        private float mBaseScaled = -1;

        public ScaleContext(Context base) {
            super(base);
        }

        @Override
        public Resources getResources() {
            Resources res = super.getResources();
            if (res == null || com.android.oldbili.retro.util.DeviceCompat.sdkInt() < 4) {
                return res;
            }
            DisplayMetrics dm = res.getDisplayMetrics();
            if (mBaseDensity < 0) {
                mBaseDensity = dm.density;
                mBaseScaled = dm.scaledDensity;
            }
            float scale = Sp.getFloat(Sp.UI_SCALE, 1.0f);
            if (scale <= 0.1f) {
                scale = 1.0f;
            }
            if (Math.abs(scale - 1.0f) < 0.001f) {
                return res;
            }
            Resources scaled = ScaleHelper.create(res, mBaseDensity * scale,
                    mBaseScaled * scale);
            return scaled != null ? scaled : res;
        }
    }

    /** densityDpi 是 API4 才有的字段，单独放在这里，API3 不会加载本类。 */
    private static class ScaleHelper {
        static Resources create(Resources base, float density, float scaledDensity) {
            try {
                DisplayMetrics nd = new DisplayMetrics();
                nd.setTo(base.getDisplayMetrics());
                nd.density = density;
                nd.scaledDensity = scaledDensity;
                nd.densityDpi = base.getDisplayMetrics().densityDpi;
                Configuration cfg = new Configuration(base.getConfiguration());
                java.lang.reflect.Constructor<Resources> c = Resources.class.getConstructor(
                        android.content.res.AssetManager.class, DisplayMetrics.class,
                        Configuration.class);
                return c.newInstance(base.getAssets(), nd, cfg);
            } catch (Throwable ignored) {
                return null;
            }
        }
    }

    /** 给所有 Activity 装上字体（含 PreferenceActivity / 播放器） */
    private void registerFontCallbacks() {
        AppLifecycleCompat.register(this);
    }
    /** API3 没有 Resources(AssetManager, DisplayMetrics, Configuration) 公开构造，反射创建。 */
    private static Resources createScaledResources(Resources base, DisplayMetrics dm,
                                                   Configuration cfg) {
        try {
            java.lang.reflect.Constructor<Resources> c = Resources.class.getConstructor(
                    android.content.res.AssetManager.class, DisplayMetrics.class, Configuration.class);
            return c.newInstance(base.getAssets(), dm, cfg);
        } catch (Throwable ignored) {
            return null;
        }
    }

}
