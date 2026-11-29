package com.android.oldbili.retro.externalplayer;

import android.app.Activity;
import android.content.Intent;
import android.media.MediaPlayer;
import android.net.Uri;
import android.os.Bundle;
import android.os.Handler;
import android.view.SurfaceHolder;
import android.view.SurfaceView;
import android.view.View;
import android.widget.ImageButton;
import android.widget.TextView;

import tv.danmaku.ijk.media.player.IjkMediaPlayer;

/**
 * Retro 视频播放器：优先使用 IJK/FFmpeg 软件解码（支持 H.264 High profile），
 * 失败再回退系统 MediaPlayer。
 * 也接受 OldBiliRetro 的协同调用（action=...PLAY，附带 path/url/seek_ms）。
 */
import com.android.oldbili.retro.externalplayer.danmaku.LiteDanmakuView;

public class MainActivity extends Activity {

    private SurfaceView mSurface;
    private android.view.View mController;
    private TextView mTitle;
    private android.widget.SeekBar mProgress;
    private boolean mDragging;
    private boolean mControlsVisible = true;
    private long mLastTapMs;
    private final Runnable mHideControls = new Runnable() {
        @Override
        public void run() {
            showControls(false);
        }
    };
    private TextView mStatus;
    private ImageButton mBtnPlay;
    private LiteDanmakuView mDanmaku;
    private android.view.GestureDetector mGesture;
    private android.view.View mBufferLayout;
    private boolean mPrebuffer;
    private String mSyncPolicy = "audio";
    private boolean mStarted;
    private long mSeekTargetMs;
    private long mSeekTargetUntil;
    private TextView mTime;
    private IjkMediaPlayer mIjk;
    private MediaPlayer mSystem;
    private String mSource;
    private boolean mPrepared;
    private boolean mUsingIjk;
    private int mVideoW;
    private int mVideoH;
    private boolean mWasPlaying;
    private long mStartSeekMs = -1;
    private final Handler mHandler = new Handler();
    private final Runnable mTick = new Runnable() {
        @Override
        public void run() {
            updateTime();
            mHandler.postDelayed(this, 500);
        }
    };

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        try {
            setRequestedOrientation(
                    android.content.pm.ActivityInfo.SCREEN_ORIENTATION_LANDSCAPE);
        } catch (Throwable ignored) {
        }
        setContentView(R.layout.activity_player);
        mSurface = (SurfaceView) findViewById(R.id.surface);
        mStatus = (TextView) findViewById(R.id.status);
        mBtnPlay = (ImageButton) findViewById(R.id.btn_play);
        mTime = (TextView) findViewById(R.id.time);
        mController = findViewById(R.id.controller);
        mTitle = (TextView) findViewById(R.id.title);
        mProgress = (android.widget.SeekBar) findViewById(R.id.progress);
        mDanmaku = (LiteDanmakuView) findViewById(R.id.danmaku);
        try {
            String xml = getIntent() == null ? null : getIntent().getStringExtra("danmaku_xml");
            if (xml != null && xml.length() > 0) {
                mDanmaku.setItems(LiteDanmakuView.parseXml(xml));
            }
            android.content.SharedPreferences sp = getSharedPreferences(
                    getPackageName() + "_preferences", 0);
            mDanmaku.setTextSize(sp.getInt("ext_dm_size", 20));
            mDanmaku.setAlpha(sp.getInt("ext_dm_alpha", 100) / 100f);
            mDanmaku.setSpeed(sp.getInt("ext_dm_speed", 100) / 100f);
            mDanmaku.setEnabled(sp.getBoolean("ext_dm_show", true));
        } catch (Throwable ignored) {
        }
        mBufferLayout = findViewById(R.id.buffer_layout);
        try {
            android.content.SharedPreferences sp = getSharedPreferences(
                    getPackageName() + "_preferences", 0);
            mPrebuffer = sp.getBoolean("ext_prebuffer", true);
            mSyncPolicy = sp.getString("ext_sync", "audio");
        } catch (Throwable ignored) {
        }

        mSurface.getHolder().addCallback(new SurfaceHolder.Callback() {
            @Override
            public void surfaceCreated(SurfaceHolder holder) {
                fixSurfaceSize(mVideoW, mVideoH);
                attachSurface();
            }

            @Override
            public void surfaceChanged(SurfaceHolder holder, int format, int width, int height) {
                fixSurfaceSize(mVideoW, mVideoH);
                attachSurface();
            }

            @Override
            public void surfaceDestroyed(SurfaceHolder holder) {
            }
        });

        mBtnPlay.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                togglePlay();
            }
        });
        findViewById(R.id.btn_settings).setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                try {
                    startActivity(new android.content.Intent(
                            MainActivity.this, SettingsActivity.class));
                } catch (Throwable ignored) {
                }
            }
        });
        findViewById(R.id.btn_back).setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                finish();
            }
        });
        android.view.View.OnClickListener loginTip = new android.view.View.OnClickListener() {
            @Override
            public void onClick(View v) {
                toast("未登录，请先在主程序登录");
            }
        };
        findViewById(R.id.btn_like).setOnClickListener(loginTip);
        findViewById(R.id.btn_coin).setOnClickListener(loginTip);
        findViewById(R.id.btn_share).setOnClickListener(loginTip);
        findViewById(R.id.btn_follow).setOnClickListener(loginTip);
        findViewById(R.id.btn_parts).setOnClickListener(loginTip);
        findViewById(R.id.btn_send_danmaku).setOnClickListener(loginTip);
        findViewById(R.id.btn_danmaku).setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                if (mDanmaku != null) {
                    boolean en = !mDanmaku.isEnabled();
                    mDanmaku.setEnabled(en);
                    toast(en ? "弹幕开" : "弹幕关");
                }
            }
        });
        findViewById(R.id.btn_dm_settings).setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                showDanmakuSettings();
            }
        });
        findViewById(R.id.btn_quality).setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                toast("清晰度由主程序选择");
            }
        });

        mTitle.setText(resolveTitle());
        mProgress.setOnSeekBarChangeListener(new android.widget.SeekBar.OnSeekBarChangeListener() {
            @Override
            public void onProgressChanged(android.widget.SeekBar seekBar, int progress, boolean fromUser) {
            }

            @Override
            public void onStartTrackingTouch(android.widget.SeekBar seekBar) {
                mDragging = true;
            }

            @Override
            public void onStopTrackingTouch(android.widget.SeekBar seekBar) {
                mDragging = false;
                try {
                    long target;
                    if (mUsingIjk && mIjk != null && mPrepared) {
                        target = mIjk.getDuration() * seekBar.getProgress() / 1000;
                        mSeekTargetMs = target;
                        mSeekTargetUntil = System.currentTimeMillis() + 15000;
                        showBuffer("缓冲中…");
                        mIjk.seekTo((int) target);
                    } else if (mSystem != null && mPrepared) {
                        target = (long) mSystem.getDuration() * seekBar.getProgress() / 1000;
                        mSeekTargetMs = target;
                        mSeekTargetUntil = System.currentTimeMillis() + 15000;
                        showBuffer("缓冲中…");
                        mSystem.seekTo((int) target);
                    } else {
                        target = 0;
                    }
                    if (mDanmaku != null && target > 0) {
                        mDanmaku.seekTo(target);
                    }
                } catch (Throwable ignored) {
                }
            }
        });
        mGesture = new android.view.GestureDetector(this,
                new android.view.GestureDetector.SimpleOnGestureListener() {
                    @Override
                    public boolean onDown(android.view.MotionEvent e) {
                        return true;
                    }

                    @Override
                    public boolean onSingleTapConfirmed(android.view.MotionEvent e) {
                        showControls(!mControlsVisible);
                        return true;
                    }

                    @Override
                    public boolean onDoubleTap(android.view.MotionEvent e) {
                        togglePlay();
                        return true;
                    }
                });
        View.OnTouchListener gestureTouch = new View.OnTouchListener() {
            @Override
            public boolean onTouch(View v, android.view.MotionEvent event) {
                return mGesture.onTouchEvent(event);
            }
        };
        // 控制栏隐藏后 controller 不可见，事件落到根布局上，保证再点一次能恢复两栏
        mController.setOnTouchListener(gestureTouch);
        findViewById(R.id.player_root).setOnTouchListener(gestureTouch);
        mSource = resolveSource();
        if (mSource == null || mSource.length() == 0) {
            mStatus.setText("没有要播放的视频\n\n可以在文件管理器里选择视频，或用 OldBiliRetro 打开");
            mBtnPlay.setVisibility(View.GONE);
            return;
        }
        startPlay();
    }

    private String resolveSource() {
        Intent it = getIntent();
        if (it == null) {
            return null;
        }
        String p = it.getStringExtra("path");
        if (p != null && p.length() > 0) {
            return p;
        }
        String u = it.getStringExtra("url");
        if (u != null && u.length() > 0) {
            return u;
        }
        if (it.getData() != null) {
            Uri uri = it.getData();
            if ("file".equals(uri.getScheme())) {
                return uri.getPath();
            }
            return uri.toString();
        }
        return null;
    }

    private void attachSurface() {
        try {
            SurfaceHolder h = mSurface.getHolder();
            if (h.getSurface() == null || !h.getSurface().isValid()) {
                return;
            }
            if (mUsingIjk && mIjk != null) {
                mIjk.setDisplay(h);
            } else if (mSystem != null) {
                mSystem.setDisplay(h);
            }
        } catch (Throwable ignored) {
        }
    }

    private void startPlay() {
        mStatus.setText("正在打开…");
        mStartSeekMs = getIntent() == null ? -1 : getIntent().getLongExtra("seek_ms", -1);
        try {
            mUsingIjk = true;
            mIjk = new IjkMediaPlayer();
            mIjk.setOption(IjkMediaPlayer.OPT_CATEGORY_PLAYER, "opensles", 0);
            int drop = 4;
            if ("sync".equals(mSyncPolicy)) {
                drop = 1;
            } else if ("video".equals(mSyncPolicy)) {
                drop = 0;
            }
            mIjk.setOption(IjkMediaPlayer.OPT_CATEGORY_PLAYER, "framedrop", drop);
            mIjk.setOption(IjkMediaPlayer.OPT_CATEGORY_FORMAT, "timeout", 15 * 1000 * 1000);
            mIjk.setOption(IjkMediaPlayer.OPT_CATEGORY_FORMAT, "reconnect", 1);
            if (mSource.startsWith("http")) {
                String headers = getIntent() == null ? null : getIntent().getStringExtra("headers");
                if (headers != null && headers.length() > 0) {
                    // headers 必须在 setDataSource 之前设置
                    mIjk.setOption(IjkMediaPlayer.OPT_CATEGORY_FORMAT, "headers", headers);
                }
            }
            mIjk.setDataSource(mSource);
            mIjk.setOnPreparedListener(new tv.danmaku.ijk.media.player.IMediaPlayer.OnPreparedListener() {
                @Override
                public void onPrepared(tv.danmaku.ijk.media.player.IMediaPlayer mp) {
                    mPrepared = true;
                    mStatus.setText("");
                    applyRenderWidth();
                    attachSurface();
                    if (mStartSeekMs > 0) {
                        mp.seekTo((int) mStartSeekMs);
                    }
                    mp.start();
                    mHandler.removeCallbacks(mTick);
                    mHandler.post(mTick);
                }
            });
            mIjk.setOnVideoSizeChangedListener(
                    new tv.danmaku.ijk.media.player.IMediaPlayer.OnVideoSizeChangedListener() {
                        @Override
                        public void onVideoSizeChanged(
                                tv.danmaku.ijk.media.player.IMediaPlayer mp,
                                int width, int height, int sarNum, int sarDen) {
                            fixSurfaceSize(width, height);
                        }
                    });
            mIjk.setOnSeekCompleteListener(new tv.danmaku.ijk.media.player.IMediaPlayer.OnSeekCompleteListener() {
                @Override
                public void onSeekComplete(tv.danmaku.ijk.media.player.IMediaPlayer mp) {
                    mSeekTargetMs = 0;
                    hideBuffer();
                }
            });
            mIjk.setOnInfoListener(new tv.danmaku.ijk.media.player.IMediaPlayer.OnInfoListener() {
                @Override
                public boolean onInfo(tv.danmaku.ijk.media.player.IMediaPlayer mp, int what, int extra) {
                    if (what == 701) {
                        showBuffer("缓冲中…");
                    } else if (what == 702) {
                        hideBuffer();
                    }
                    return false;
                }
            });
            mIjk.setOnCompletionListener(new tv.danmaku.ijk.media.player.IMediaPlayer.OnCompletionListener() {
                @Override
                public void onCompletion(tv.danmaku.ijk.media.player.IMediaPlayer mp) {
                    mStatus.setText("播放结束");
                    mBtnPlay.setImageResource(R.drawable.ic_play);
                }
            });
            mIjk.setOnErrorListener(new tv.danmaku.ijk.media.player.IMediaPlayer.OnErrorListener() {
                @Override
                public boolean onError(tv.danmaku.ijk.media.player.IMediaPlayer mp, int what, int extra) {
                    fallbackToSystem("IJK 解码失败");
                    return true;
                }
            });
            mIjk.prepareAsync();
        } catch (Throwable e) {
            fallbackToSystem("IJK 不可用：" + e);
        }
    }

    private int qualityWidth() {
        try {
            String v = getSharedPreferences(getPackageName() + "_preferences", 0)
                    .getString("ext_quality", "480");
            int q = Integer.parseInt(v);
            if (q >= 240 && q <= 1280) {
                return q;
            }
        } catch (Throwable ignored) {
        }
        return 480;
    }

    private void applyRenderWidth() {
        try {
            com.android.oldbili.retro.util.CanvasRenderer.setRenderWidth(qualityWidth());
        } catch (Throwable ignored) {
        }
    }

    private void fixSurfaceSize(int w, int h) {
        if (w <= 0 || h <= 0) {
            return;
        }
        mVideoW = w;
        mVideoH = h;
        try {
            int fixedW = w;
            int fixedH = h;
            // 2.x 渲染走 Canvas，缩小 Surface 缓冲后可 1:1 绘制，避免每帧缩放
            int maxW = qualityWidth();
            if (android.os.Build.VERSION.SDK_INT < 11 && fixedW > maxW) {
                fixedW = maxW;
                fixedH = Math.max(1, h * maxW / w);
            }
            mSurface.getHolder().setFixedSize(fixedW, fixedH);
        } catch (Throwable ignored) {
        }
    }

    private void fallbackToSystem(String reason) {
        android.util.Log.w("RetroPlayer", reason);
        try {
            if (mIjk != null) {
                mIjk.release();
                mIjk = null;
            }
        } catch (Throwable ignored) {
        }
        mUsingIjk = false;
        try {
            mSystem = new MediaPlayer();
            if (mSource.startsWith("content://")) {
                mSystem.setDataSource(this, Uri.parse(mSource));
            } else {
                mSystem.setDataSource(mSource);
            }
            mSystem.setOnPreparedListener(new MediaPlayer.OnPreparedListener() {
                @Override
                public void onPrepared(MediaPlayer mp) {
                    mPrepared = true;
                    mStatus.setText("");
                    attachSurface();
                    if (mStartSeekMs > 0) {
                        mp.seekTo((int) mStartSeekMs);
                    }
                    mp.start();
                    mHandler.removeCallbacks(mTick);
                    mHandler.post(mTick);
                }
            });
            mSystem.setOnErrorListener(new MediaPlayer.OnErrorListener() {
                @Override
                public boolean onError(MediaPlayer mp, int what, int extra) {
                    mStatus.setText("播放失败：IJK 与系统解码器都无法播放这个视频");
                    mPrepared = false;
                    return true;
                }
            });
            mSystem.prepareAsync();
            mPrepared = false;
        } catch (Throwable e) {
            mStatus.setText("播放失败：" + e);
        }
    }

    private void togglePlay() {
        if (!mPrepared) {
            return;
        }
        try {
            if (mUsingIjk && mIjk != null) {
                if (mIjk.isPlaying()) {
                    mIjk.pause();
                    mBtnPlay.setImageResource(R.drawable.ic_play);
                    if (mDanmaku != null) mDanmaku.setPlaying(false);
                } else {
                    mIjk.start();
                    mBtnPlay.setImageResource(R.drawable.ic_pause);
                    if (mDanmaku != null) mDanmaku.setPlaying(true);
                }
            } else if (mSystem != null) {
                if (mSystem.isPlaying()) {
                    mSystem.pause();
                    mBtnPlay.setImageResource(R.drawable.ic_play);
                    if (mDanmaku != null) mDanmaku.setPlaying(false);
                } else {
                    mSystem.start();
                    mBtnPlay.setImageResource(R.drawable.ic_pause);
                    if (mDanmaku != null) mDanmaku.setPlaying(true);
                }
            }
        } catch (Throwable ignored) {
        }
    }

    private void updateTime() {
        if (!mPrepared) {
            return;
        }
        try {
            int pos;
            int dur;
            if (mUsingIjk && mIjk != null) {
                pos = (int) mIjk.getCurrentPosition() / 1000;
                dur = (int) mIjk.getDuration() / 1000;
            } else if (mSystem != null) {
                pos = mSystem.getCurrentPosition() / 1000;
                dur = mSystem.getDuration() / 1000;
            } else {
                return;
            }
            if (mSeekTargetMs > 0) {
                if (System.currentTimeMillis() < mSeekTargetUntil
                        && (long) pos * 1000L < mSeekTargetMs - 1000) {
                    return;
                }
                mSeekTargetMs = 0;
                hideBuffer();
            }
            mTime.setText(fmt(pos) + " / " + fmt(dur));
            if (mDanmaku != null && !mDragging) {
                mDanmaku.setPosition((long) pos * 1000L);
            }
            if (!mDragging && dur > 0) {
                mProgress.setProgress(pos * 1000 / dur);
            }
        } catch (Throwable ignored) {
        }
    }

    private static String fmt(int sec) {
        if (sec < 0) {
            sec = 0;
        }
        int m = sec / 60;
        int s = sec % 60;
        return m + ":" + (s < 10 ? "0" + s : String.valueOf(s));
    }

    private void showBuffer(String text) {
        try {
            if (mBufferLayout != null) {
                mBufferLayout.setVisibility(View.VISIBLE);
            }
            TextView t = (TextView) findViewById(R.id.buffer_text);
            if (t != null) {
                t.setText(text);
            }
        } catch (Throwable ignored) {
        }
    }

    private void hideBuffer() {
        if (mBufferLayout != null) {
            mBufferLayout.setVisibility(View.GONE);
        }
    }

    private void releaseAll() {
        mPrepared = false;
        if (mIjk != null) {
            try {
                mIjk.release();
            } catch (Throwable ignored) {
            }
            mIjk = null;
        }
        if (mSystem != null) {
            try {
                mSystem.release();
            } catch (Throwable ignored) {
            }
            mSystem = null;
        }
    }

    @Override
    protected void onPause() {
        super.onPause();
        mWasPlaying = false;
        try {
            if (mUsingIjk && mIjk != null && mIjk.isPlaying()) {
                mWasPlaying = true;
                mIjk.pause();
            } else if (mSystem != null && mSystem.isPlaying()) {
                mWasPlaying = true;
                mSystem.pause();
            }
        } catch (Throwable ignored) {
        }
    }

    @Override
    protected void onNewIntent(android.content.Intent intent) {
        super.onNewIntent(intent);
        setIntent(intent);
        try {
            if (mTitle != null) {
                mTitle.setText(resolveTitle());
            }
            String xml = intent == null ? null : intent.getStringExtra("danmaku_xml");
            if (xml != null && xml.length() > 0 && mDanmaku != null) {
                mDanmaku.setItems(com.android.oldbili.retro.externalplayer.danmaku.LiteDanmakuView.parseXml(xml));
            }
        } catch (Throwable ignored) {
        }
    }

    @Override
    protected void onResume() {
        super.onResume();
        fixSurfaceSize(mVideoW, mVideoH);
        attachSurface();
        if (mWasPlaying && mPrepared) {
            try {
                if (mUsingIjk && mIjk != null) {
                    mIjk.start();
                } else if (mSystem != null) {
                    mSystem.start();
                }
            } catch (Throwable ignored) {
            }
        }
        mWasPlaying = false;
    }

    @Override
    protected void onDestroy() {
        mHandler.removeCallbacks(mTick);
        releaseAll();
        super.onDestroy();
    }
    private String resolveTitle() {
        try {
            if (getIntent() != null) {
                String t = getIntent().getStringExtra("title");
                if (t != null && t.length() > 0) {
                    return t;
                }
            }
            if (mSource != null) {
                int slash = mSource.lastIndexOf('/');
                return slash >= 0 ? mSource.substring(slash + 1) : mSource;
            }
        } catch (Throwable ignored) {
        }
        return "视频";
    }

    private void showControls(boolean show) {
        mControlsVisible = show;
        if (mController != null) {
            mController.setVisibility(show ? View.VISIBLE : View.GONE);
        }
        mHandler.removeCallbacks(mHideControls);
        if (show) {
            mHandler.postDelayed(mHideControls, 4000);
        }
    }

    private void toast(String text) {
        try {
            android.widget.Toast.makeText(this, text, android.widget.Toast.LENGTH_SHORT).show();
        } catch (Throwable ignored) {
        }
    }

    private void showDanmakuSettings() {
        if (mDanmaku == null) {
            return;
        }
        android.content.SharedPreferences sp = getSharedPreferences(
                getPackageName() + "_preferences", 0);
        final android.widget.LinearLayout box = new android.widget.LinearLayout(this);
        box.setOrientation(android.widget.LinearLayout.VERTICAL);
        int pad = (int) (12 * getResources().getDisplayMetrics().density);
        box.setPadding(pad, pad, pad, pad);

        final android.widget.CheckBox show = new android.widget.CheckBox(this);
        show.setText("显示弹幕");
        show.setTextColor(0xFFFFFFFF);
        show.setChecked(sp.getBoolean("ext_dm_show", true));
        box.addView(show);

        final android.widget.TextView sizeLabel = new android.widget.TextView(this);
        sizeLabel.setTextColor(0xFFFFFFFF);
        final android.widget.SeekBar sizeBar = new android.widget.SeekBar(this);
        sizeBar.setMax(20);
        sizeBar.setProgress(sp.getInt("ext_dm_size", 20) - 10);
        sizeLabel.setText("字号：" + (sizeBar.getProgress() + 10));
        sizeBar.setOnSeekBarChangeListener(new android.widget.SeekBar.OnSeekBarChangeListener() {
            public void onProgressChanged(android.widget.SeekBar bar, int value, boolean fromUser) {
                sizeLabel.setText("字号：" + (value + 10));
                mDanmaku.setTextSize(value + 10);
            }
            public void onStartTrackingTouch(android.widget.SeekBar bar) {}
            public void onStopTrackingTouch(android.widget.SeekBar bar) {}
        });
        box.addView(sizeLabel);
        box.addView(sizeBar);

        final android.widget.TextView alphaLabel = new android.widget.TextView(this);
        alphaLabel.setTextColor(0xFFFFFFFF);
        final android.widget.SeekBar alphaBar = new android.widget.SeekBar(this);
        alphaBar.setMax(100);
        alphaBar.setProgress(sp.getInt("ext_dm_alpha", 100));
        alphaLabel.setText("透明度：" + alphaBar.getProgress() + "%");
        alphaBar.setOnSeekBarChangeListener(new android.widget.SeekBar.OnSeekBarChangeListener() {
            public void onProgressChanged(android.widget.SeekBar bar, int value, boolean fromUser) {
                alphaLabel.setText("透明度：" + value + "%");
                mDanmaku.setAlpha(value / 100f);
            }
            public void onStartTrackingTouch(android.widget.SeekBar bar) {}
            public void onStopTrackingTouch(android.widget.SeekBar bar) {}
        });
        box.addView(alphaLabel);
        box.addView(alphaBar);

        final android.widget.TextView speedLabel = new android.widget.TextView(this);
        speedLabel.setTextColor(0xFFFFFFFF);
        final android.widget.SeekBar speedBar = new android.widget.SeekBar(this);
        speedBar.setMax(150);
        speedBar.setProgress(sp.getInt("ext_dm_speed", 100) - 50);
        speedLabel.setText("速度：" + (speedBar.getProgress() + 50) + "%");
        speedBar.setOnSeekBarChangeListener(new android.widget.SeekBar.OnSeekBarChangeListener() {
            public void onProgressChanged(android.widget.SeekBar bar, int value, boolean fromUser) {
                speedLabel.setText("速度：" + (value + 50) + "%");
                mDanmaku.setSpeed((value + 50) / 100f);
            }
            public void onStartTrackingTouch(android.widget.SeekBar bar) {}
            public void onStopTrackingTouch(android.widget.SeekBar bar) {}
        });
        box.addView(speedLabel);
        box.addView(speedBar);

        android.widget.ScrollView scroll = new android.widget.ScrollView(this);
        scroll.addView(box);
        new android.app.AlertDialog.Builder(this)
                .setTitle("弹幕设置")
                .setView(scroll)
                .setPositiveButton("确定", new android.content.DialogInterface.OnClickListener() {
                    @Override
                    public void onClick(android.content.DialogInterface d, int w) {
                        android.content.SharedPreferences.Editor e = getSharedPreferences(
                                getPackageName() + "_preferences", 0).edit();
                        e.putBoolean("ext_dm_show", show.isChecked());
                        e.putInt("ext_dm_size", sizeBar.getProgress() + 10);
                        e.putInt("ext_dm_alpha", alphaBar.getProgress());
                        e.putInt("ext_dm_speed", speedBar.getProgress() + 50);
                        e.commit();
                        mDanmaku.setEnabled(show.isChecked());
                    }
                })
                .setNegativeButton("取消", null)
                .show();
    }

}
