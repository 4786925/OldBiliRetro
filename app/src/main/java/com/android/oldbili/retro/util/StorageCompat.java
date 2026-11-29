package com.android.oldbili.retro.util;

import android.content.ContentResolver;
import android.net.Uri;

/** API19 的 takePersistableUriPermission，反射调用以兼容 1.6/2.x。 */
public final class StorageCompat {
    private StorageCompat() {
    }

    public static void takePersistable(ContentResolver cr, Uri uri, int flags) {
        if (cr == null || uri == null) {
            return;
        }
        try {
            ContentResolver.class.getMethod("takePersistableUriPermission",
                    Uri.class, int.class).invoke(cr, uri, flags);
        } catch (Throwable ignored) {
        }
    }
}
