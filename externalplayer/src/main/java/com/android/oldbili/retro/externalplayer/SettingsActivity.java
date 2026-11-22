package com.android.oldbili.retro.externalplayer;

import android.os.Bundle;
import android.preference.PreferenceActivity;

/** Retro 播放器设置：画质/流畅度、GPU 渲染开关。 */
public class SettingsActivity extends PreferenceActivity {

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        addPreferencesFromResource(R.xml.prefs);
        setTitle("Retro 播放器设置");
    }
}
