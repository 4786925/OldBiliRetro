package com.android.oldbili.retro;

import android.content.Context;
import android.media.AudioManager;

/**
 * 音频焦点兼容封装。
 * AudioManager.OnAudioFocusChangeListener、requestAudioFocus 都是 API 8 才有的，
 * Android 2.1/1.6 上直接引用会导致类加载失败，所以全部集中在这里，低版本整体跳过。
 */
public class AudioFocusCompat {

    public interface Callback {
        void onFocusChange(int change);
    }

    public static Object createListener(final Callback callback) {
        if (com.android.oldbili.retro.util.DeviceCompat.sdkInt() < 8) {
            return null;
        }
        return new AudioManager.OnAudioFocusChangeListener() {
            @Override
            public void onAudioFocusChange(int focusChange) {
                if (callback != null) {
                    callback.onFocusChange(focusChange);
                }
            }
        };
    }

    public static void request(Context context, Object listener) {
        if (listener == null || com.android.oldbili.retro.util.DeviceCompat.sdkInt() < 8) {
            return;
        }
        try {
            AudioManager am = (AudioManager) context.getSystemService(Context.AUDIO_SERVICE);
            if (am != null) {
                am.requestAudioFocus((AudioManager.OnAudioFocusChangeListener) listener,
                        AudioManager.STREAM_MUSIC, AudioManager.AUDIOFOCUS_GAIN);
            }
        } catch (Throwable ignored) {
        }
    }

    public static void abandon(Context context, Object listener) {
        if (listener == null || com.android.oldbili.retro.util.DeviceCompat.sdkInt() < 8) {
            return;
        }
        try {
            AudioManager am = (AudioManager) context.getSystemService(Context.AUDIO_SERVICE);
            if (am != null) {
                am.abandonAudioFocus((AudioManager.OnAudioFocusChangeListener) listener);
            }
        } catch (Throwable ignored) {
        }
    }
}
