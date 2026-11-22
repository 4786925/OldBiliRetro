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
import android.widget.TextView;

/**
 * Retro 视频播放器：独立可用的极简播放器。
 * 也接受 OldBiliRetro 的协同调用（action=...PLAY，附带 path/url/seek_ms）。
 */
public class MainActivity extends Activity {

    private SurfaceView mSurface;
    private TextView mStatus;
    private TextView mBtnPlay;
    private TextView mTime;
    private MediaPlayer mPlayer;
    private String mSource;
    private boolean mPrepared;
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
        setContentView(R.layout.activity_player);
        mSurface = (SurfaceView) findViewById(R.id.surface);
        mStatus = (TextView) findViewById(R.id.status);
        mBtnPlay = (TextView) findViewById(R.id.btn_play);
        mTime = (TextView) findViewById(R.id.time);

        mSurface.getHolder().addCallback(new SurfaceHolder.Callback() {
            @Override
            public void surfaceCreated(SurfaceHolder holder) {
                if (mPlayer != null) {
                    mPlayer.setDisplay(holder);
                }
            }

            @Override
            public void surfaceChanged(SurfaceHolder holder, int format, int width, int height) {
                if (mPlayer != null) {
                    mPlayer.setDisplay(holder);
                }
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
        findViewById(R.id.btn_close).setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                finish();
            }
        });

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

    private void startPlay() {
        mStatus.setText("正在打开…");
        try {
            releasePlayer();
            mPlayer = new MediaPlayer();
            if (mSource.startsWith("content://")) {
                mPlayer.setDataSource(this, Uri.parse(mSource));
            } else {
                mPlayer.setDataSource(mSource);
            }
            if (mSurface.getHolder().getSurface() != null && mSurface.getHolder().getSurface().isValid()) {
                mPlayer.setDisplay(mSurface.getHolder());
            }
            mPlayer.setOnPreparedListener(new MediaPlayer.OnPreparedListener() {
                @Override
                public void onPrepared(MediaPlayer mp) {
                    mPrepared = true;
                    mStatus.setText("");
                    if (mStartSeekMs > 0) {
                        mp.seekTo((int) mStartSeekMs);
                    }
                    mp.start();
                    updateTime();
                    mHandler.removeCallbacks(mTick);
                    mHandler.post(mTick);
                }
            });
            mPlayer.setOnCompletionListener(new MediaPlayer.OnCompletionListener() {
                @Override
                public void onCompletion(MediaPlayer mp) {
                    mStatus.setText("播放结束");
                    mBtnPlay.setText("播放");
                }
            });
            mPlayer.setOnErrorListener(new MediaPlayer.OnErrorListener() {
                @Override
                public boolean onError(MediaPlayer mp, int what, int extra) {
                    mStatus.setText("播放失败：系统解码器不支持这个视频\n\n"
                            + "可以回到 OldBiliRetro 换清晰度或重试");
                    mPrepared = false;
                    return true;
                }
            });
            mStartSeekMs = getIntent() == null ? -1 : getIntent().getLongExtra("seek_ms", -1);
            mPlayer.prepareAsync();
        } catch (Throwable e) {
            mStatus.setText("打开失败：" + e);
        }
    }

    private void togglePlay() {
        if (mPlayer == null || !mPrepared) {
            return;
        }
        try {
            if (mPlayer.isPlaying()) {
                mPlayer.pause();
                mBtnPlay.setText("播放");
            } else {
                mPlayer.start();
                mBtnPlay.setText("暂停");
            }
        } catch (Throwable ignored) {
        }
    }

    private void updateTime() {
        if (mPlayer == null || !mPrepared) {
            return;
        }
        try {
            int pos = mPlayer.getCurrentPosition() / 1000;
            int dur = mPlayer.getDuration() / 1000;
            mTime.setText(fmt(pos) + " / " + fmt(dur));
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

    private void releasePlayer() {
        mPrepared = false;
        if (mPlayer != null) {
            try {
                mPlayer.release();
            } catch (Throwable ignored) {
            }
            mPlayer = null;
        }
    }

    @Override
    protected void onDestroy() {
        mHandler.removeCallbacks(mTick);
        releasePlayer();
        super.onDestroy();
    }
}
