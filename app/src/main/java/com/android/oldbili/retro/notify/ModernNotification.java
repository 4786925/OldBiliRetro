package com.android.oldbili.retro.notify;

import android.app.Notification;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.Context;

/**
 * Notification.Builder is API 11+. Keep all direct references in this helper and
 * only call it from SDK-gated code, so Android 1.6 never verifies this class.
 */
public final class ModernNotification {

    private ModernNotification() {
    }

    public static Notification simple(Context context, int icon, String title, String text,
                                      PendingIntent contentIntent, String channelId,
                                      boolean autoCancel) {
        Notification.Builder builder = new Notification.Builder(context)
                .setSmallIcon(icon)
                .setContentTitle(title)
                .setContentText(text)
                .setContentIntent(contentIntent)
                .setAutoCancel(autoCancel);
        setChannel(builder, channelId);
        return builder.build();
    }

    public static Notification progress(Context context, int icon, String title, String text,
                                        PendingIntent contentIntent, int percent,
                                        String channelId) {
        Notification.Builder builder = new Notification.Builder(context)
                .setSmallIcon(icon)
                .setContentTitle(title)
                .setContentText(text)
                .setContentIntent(contentIntent)
                .setOngoing(true);
        if (percent >= 0) {
            builder.setProgress(100, percent, false);
        }
        setChannel(builder, channelId);
        return builder.build();
    }

    /** Create a NotificationChannel on API 26+ without referencing the class directly. */
    public static void createChannel(NotificationManager manager, String id, String name,
                                     int importance) {
        try {
            Class<?> cls = Class.forName("android.app.NotificationChannel");
            Object channel = cls.getConstructor(String.class, CharSequence.class, int.class)
                    .newInstance(id, name, importance);
            NotificationManager.class.getMethod("createNotificationChannel", cls)
                    .invoke(manager, channel);
        } catch (Throwable ignored) {
        }
    }

    private static void setChannel(Notification.Builder builder, String channelId) {
        if (channelId == null) {
            return;
        }
        try {
            builder.getClass().getMethod("setChannel", String.class)
                    .invoke(builder, channelId);
        } catch (Throwable ignored) {
        }
    }
}
