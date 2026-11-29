package com.android.oldbili.retro;

import android.app.ActionBar;
import android.app.Activity;

/**
 * ActionBar 是 API 11 才有的。单独放这里，低版本系统不会加载，
 * 避免 BaseActivity 在 1.6/2.1 上被 Dalvik 验证器整体拒绝。
 */
public final class ActionBarCompat {

    private ActionBarCompat() {
    }

    public static void setup(Activity activity, boolean showBack) {
        if (activity == null || com.android.oldbili.retro.util.DeviceCompat.sdkInt() < 11) {
            return;
        }
        try {
            ActionBar bar = activity.getActionBar();
            if (bar != null && showBack && !activity.isTaskRoot()) {
                bar.setDisplayHomeAsUpEnabled(true);
            }
        } catch (Throwable ignored) {
        }
    }
}
