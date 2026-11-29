package com.android.oldbili.retro;

import android.app.Activity;
import android.app.Application;
import android.os.Build;
import android.os.Bundle;

/**
 * ActivityLifecycleCallbacks 是 API 14 才有的接口。
 * 单独放在这个类里，低版本系统根本不会加载它，避免 OldBiliApp 被 Dalvik 验证器拒绝。
 */
public final class AppLifecycleCompat {

    private AppLifecycleCompat() {
    }

    public static void register(Application app) {
        if (com.android.oldbili.retro.util.DeviceCompat.sdkInt() < 14) {
            return;
        }
        try {
            app.registerActivityLifecycleCallbacks(new Application.ActivityLifecycleCallbacks() {
                @Override
                public void onActivityCreated(Activity activity, Bundle savedInstanceState) {
                    com.android.oldbili.retro.util.FontManager.installFactory(activity);
                }

                @Override
                public void onActivityStarted(Activity activity) {
                }

                @Override
                public void onActivityResumed(final Activity activity) {
                    try {
                        final android.view.View decor = activity.getWindow().getDecorView();
                        com.android.oldbili.retro.util.FontManager.applyTo(decor, activity);
                        decor.postDelayed(new Runnable() {
                            @Override
                            public void run() {
                                com.android.oldbili.retro.util.FontManager.applyTo(decor, activity);
                            }
                        }, 300);
                    } catch (Throwable ignored) {
                    }
                }

                @Override
                public void onActivityPaused(Activity activity) {
                }

                @Override
                public void onActivityStopped(Activity activity) {
                }

                @Override
                public void onActivitySaveInstanceState(Activity activity, Bundle outState) {
                }

                @Override
                public void onActivityDestroyed(Activity activity) {
                }
            });
        } catch (Throwable ignored) {
        }
    }
}
