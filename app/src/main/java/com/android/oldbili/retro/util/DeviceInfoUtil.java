package com.android.oldbili.retro.util;

import android.content.Context;
import android.os.Build;
import android.util.DisplayMetrics;
import android.view.WindowManager;

/**
 * 设备信息检测，设置页里展示用。
 */
public class DeviceInfoUtil {

    public static String getAndroidVersion() {
        return Build.VERSION.RELEASE + " (API " + com.android.oldbili.retro.util.DeviceCompat.sdkInt() + ")";
    }

    public static String getDeviceModel() {
        return com.android.oldbili.retro.util.DeviceCompat.manufacturer() + " " + Build.MODEL;
    }

    public static String getCpuAbi() {
        // 全部用反射：SUPPORTED_ABIS(API21) / CPU_ABI2(API8) / CPU_ABI 在旧系统上都可能不存在
        try {
            if (com.android.oldbili.retro.util.DeviceCompat.sdkInt() >= 21) {
                String[] abis = (String[]) Build.class.getField("SUPPORTED_ABIS").get(null);
                if (abis != null && abis.length > 0) {
                    StringBuilder sb = new StringBuilder();
                    for (int i = 0; i < abis.length; i++) {
                        if (i > 0) {
                            sb.append(", ");
                        }
                        sb.append(abis[i]);
                    }
                    return sb.toString();
                }
            }
        } catch (Throwable ignored) {
        }
        StringBuilder sb = new StringBuilder();
        try {
            String a1 = (String) Build.class.getField("CPU_ABI").get(null);
            if (a1 != null) {
                sb.append(a1);
            }
        } catch (Throwable ignored) {
        }
        try {
            String a2 = (String) Build.class.getField("CPU_ABI2").get(null);
            if (a2 != null && a2.length() > 0) {
                if (sb.length() > 0) {
                    sb.append(", ");
                }
                sb.append(a2);
            }
        } catch (Throwable ignored) {
        }
        return sb.toString();
    }

    public static String getAppVersion(Context context) {
        try {
            return context.getPackageManager()
                    .getPackageInfo(context.getPackageName(), 0).versionName;
        } catch (Exception e) {
            return "?";
        }
    }

    public static String getScreenSize(Context context) {
        DisplayMetrics dm = new DisplayMetrics();
        WindowManager wm = (WindowManager) context.getSystemService(Context.WINDOW_SERVICE);
        wm.getDefaultDisplay().getMetrics(dm);
        int dpi = 160;
        try {
            dpi = (Integer) DisplayMetrics.class.getField("densityDpi").get(dm);
        } catch (Throwable ignored) {
        }
        return dm.widthPixels + " x " + dm.heightPixels + " (" + dpi + "dpi)";
    }

    public static String getRamInfo() {
        // 注意：MemoryInfo 必须先由 ActivityManager.getMemoryInfo() 填充，
        // 否则 totalMem 恒为 0（之前"安卓17显示内存 0MB"就是这个 bug）。
        try {
            java.io.BufferedReader reader = new java.io.BufferedReader(
                    new java.io.FileReader("/proc/meminfo"));
            String line;
            while ((line = reader.readLine()) != null) {
                if (line.startsWith("MemTotal:")) {
                    String[] parts = line.trim().split("\\s+");
                    long kb = Long.parseLong(parts[1]);
                    reader.close();
                    return (kb / 1024) + " MB";
                }
            }
            reader.close();
        } catch (Exception ignored) {
        }
        return "未知";
    }

    /** 应用启动时注入 context（用于取系统服务） */
    private static android.content.Context sAppContext;

    public static void init(android.content.Context context) {
        if (context != null) {
            sAppContext = context.getApplicationContext();
        }
    }
}
