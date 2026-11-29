package com.android.oldbili.retro;

import android.app.Activity;

/**
 * requestPermissions 是 API 23 才有的，不能直接写在 MainActivity 里（旧系统验证器会拒绝整个类）。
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
            return activity.checkSelfPermission(permission)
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
            activity.requestPermissions(permissions, requestCode);
        } catch (Throwable ignored) {
        }
    }
}
