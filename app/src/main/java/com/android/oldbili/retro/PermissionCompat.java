package com.android.oldbili.retro;

import android.app.Activity;

import java.lang.reflect.Method;

/**
 * requestPermissions/checkSelfPermission 是 API 23 才有的。这里必须用反射调用：
 * 旧 Dalvik 会校验方法里的直接 invokevirtual，即使外面包了 SDK>=23 判断，
 * 也可能整类拒绝（Android 1.6 的 SettingsActivity VerifyError 即由此而来）。
 */
public final class PermissionCompat {

    private PermissionCompat() {
    }

    public static boolean has(Activity activity, String permission) {
        if (activity == null || permission == null
                || com.android.oldbili.retro.util.DeviceCompat.sdkInt() < 23) {
            return true;
        }
        try {
            Method m = Activity.class.getMethod("checkSelfPermission", String.class);
            Object result = m.invoke(activity, permission);
            return ((Integer) result).intValue()
                    == android.content.pm.PackageManager.PERMISSION_GRANTED;
        } catch (Throwable e) {
            return true;
        }
    }

    public static void request(Activity activity, String[] permissions, int requestCode) {
        if (activity == null || permissions == null
                || com.android.oldbili.retro.util.DeviceCompat.sdkInt() < 23) {
            return;
        }
        try {
            Method m = Activity.class.getMethod("requestPermissions",
                    String[].class, int.class);
            m.invoke(activity, permissions, Integer.valueOf(requestCode));
        } catch (Throwable ignored) {
        }
    }
}
