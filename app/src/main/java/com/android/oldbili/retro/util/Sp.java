package com.android.oldbili.retro.util;

import android.content.Context;
import android.content.SharedPreferences;

import java.util.HashMap;
import java.util.Map;

/** Settings store with an in-memory cache to avoid SharedPreferences lock/IO on every read. */
public class Sp {

    public static final String COOKIES = "cookies";
    public static final String CSRF = "csrf";
    public static final String MID = "mid";
    public static final String UI_SCALE = "ui_scale";
    public static final String EULA_OK = "eula_ok";
    public static final String SET_HOME_DEFAULT = "set_home_default";
    public static final String SET_RECOMMEND_SOURCE = "set_recommend_source";
    public static final String SET_HOME_LIVE = "set_home_live";
    public static final String SET_HOME_LAYOUT = "set_home_layout";
    public static final String SET_SCREEN_ORIENTATION = "set_screen_orientation";
    public static final String SET_NOTIFY_ENABLE = "notify_enable";
    public static final String SET_NOTIFY_INTERACT = "notify_interact";
    public static final String SET_NOTIFY_FOLLOW = "notify_follow";
    public static final String SET_NOTIFY_RECOMMEND = "notify_recommend";
    public static final String SET_NOTIFY_SUBSCRIBE = "notify_subscribe";
    public static final String SET_NOTIFY_OTHER = "notify_other";
    public static final String SET_DOWNLOAD_SPEED = "set_download_speed";
    public static final String SET_DOWNLOAD_BY_UP = "set_download_by_up";
    public static final String SET_DANMAKU_ENGINE = "set_danmaku_engine";
    public static final String SET_IMAGE_QUALITY = "set_image_quality";
    public static final String SET_COMMENT_SORT = "set_comment_sort";
    public static final String SET_INCOGNITO = "set_incognito";
    public static final String SET_DECODER_MODE = "set_decoder_mode";
    public static final String SET_DECODER_AUDIO = "set_decoder_audio";
    public static final String SET_DECODER_DISPLAY = "set_decoder_display";
    public static final String SET_EMULATOR_RENDER = "set_emulator_render";
    public static final String SET_DECODER_FRAMEDROP = "set_decoder_framedrop";
    public static final String SET_PLAYER_LONGCLICK = "set_player_longclick";
    public static final String SET_PLAYER_LOOP = "set_player_loop";
    public static final String SET_PLAYER_BACKGROUND = "set_player_background";
    public static final String SET_PLAYER_FROM_LAST = "set_player_from_last";
    public static final String SET_PLAYER_SHOW_ONLINE = "set_player_show_online";
    public static final String SET_PLAYER_SCALE = "set_player_scale";
    public static final String SET_DANMAKU_OVERLAP = "set_danmaku_overlap";
    public static final String SET_DANMAKU_MERGE = "set_danmaku_merge";
    public static final String SET_DANMAKU_FORCE_SCROLL = "set_danmaku_force_scroll";
    public static final String SET_DANMAKU_MAXLINE = "set_danmaku_maxline";
    public static final String LOW_IMAGE_MODE = "low_image_mode";
    public static final String LOW_END_MODE = "low_end_mode";
    public static final String SET_DANMAKU_SIZE = "set_danmaku_size";
    public static final String SET_DANMAKU_ALPHA = "set_danmaku_alpha";
    public static final String SET_DANMAKU_SPEED = "set_danmaku_speed";
    public static final String SET_AV_DIFF = "set_av_diff";
    public static final String SET_PLAYER_CORE = "set_player_core";
    public static final String SET_PLAYBACK_CACHE = "set_playback_cache";
    public static final String CACHE_PROMPT_DONE = "cache_prompt_done";
    public static final String SET_DEFAULT_QUALITY = "set_default_quality";
    public static final String SET_STREAM_FORMAT = "set_stream_format";
    public static final String SET_FONT = "set_font";
    public static final String SET_AUTO_ROTATE = "set_auto_rotate";
    public static final String SET_DANMAKU_DEFAULT = "set_danmaku_default";
    public static final String SET_DANMAKU_DEBUG = "set_danmaku_debug";
    public static final String SET_EXTERNAL_PLAYER = "set_external_player";
    public static final String SET_EXTERNAL_PLAYER_CHOICE = "set_external_player_choice";
    public static final String SET_DOWNLOAD_DIR = "set_download_dir";
    public static final String SET_DOWNLOAD_COVER = "set_download_cover";
    public static final String SET_DOWNLOAD_QUALITY = "set_download_quality";
    public static final String SEARCH_HISTORY = "search_history";

    private static SharedPreferences sSp;
    private static final Map<String, Object> CACHE = new HashMap<String, Object>();

    public static synchronized void init(Context context) {
        if (sSp == null) {
            sSp = context.getApplicationContext().getSharedPreferences("oldbili", Context.MODE_PRIVATE);
            CACHE.clear();
            CACHE.putAll(sSp.getAll());
        }
    }

    public static synchronized String getString(String key, String def) {
        Object v = CACHE.get(key);
        if (v instanceof String) {
            return (String) v;
        }
        if (v != null) {
            return def;
        }
        return def;
    }

    public static synchronized int getInt(String key, int def) {
        Object v = CACHE.get(key);
        if (v instanceof Integer) {
            return (Integer) v;
        }
        return def;
    }

    public static synchronized int getIntCompat(String key, int def) {
        Object v = CACHE.get(key);
        if (v instanceof Integer) {
            return (Integer) v;
        }
        if (v instanceof Long) {
            return ((Long) v).intValue();
        }
        if (v instanceof String) {
            try {
                return Integer.parseInt(((String) v).trim());
            } catch (Throwable ignored) {
            }
        }
        return def;
    }

    public static synchronized long getLong(String key, long def) {
        Object v = CACHE.get(key);
        if (v instanceof Long) {
            return (Long) v;
        }
        if (v instanceof Integer) {
            return ((Integer) v).longValue();
        }
        return def;
    }

    public static synchronized boolean getBoolean(String key, boolean def) {
        Object v = CACHE.get(key);
        if (v instanceof Boolean) {
            return (Boolean) v;
        }
        return def;
    }

    public static synchronized float getFloat(String key, float def) {
        Object v = CACHE.get(key);
        if (v instanceof Float) {
            return (Float) v;
        }
        return def;
    }

    public static synchronized void putString(String key, String value) {
        CACHE.put(key, value);
        sSp.edit().putString(key, value).commit();
    }

    public static synchronized void putInt(String key, int value) {
        CACHE.put(key, Integer.valueOf(value));
        sSp.edit().putInt(key, value).commit();
    }

    public static synchronized void putLong(String key, long value) {
        CACHE.put(key, Long.valueOf(value));
        sSp.edit().putLong(key, value).commit();
    }

    public static synchronized void putBoolean(String key, boolean value) {
        CACHE.put(key, Boolean.valueOf(value));
        sSp.edit().putBoolean(key, value).commit();
    }

    public static synchronized void putFloat(String key, float value) {
        CACHE.put(key, Float.valueOf(value));
        sSp.edit().putFloat(key, value).commit();
    }
}
