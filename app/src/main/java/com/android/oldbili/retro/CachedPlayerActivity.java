package com.android.oldbili.retro;

import android.media.MediaPlayer;
import android.os.Bundle;
import android.os.Handler;
import android.view.SurfaceHolder;
import android.view.SurfaceView;
import android.view.View;
import android.widget.ImageButton;
import android.widget.SeekBar;
import android.widget.TextView;

import com.android.oldbili.retro.util.TimeUtil;

/**
 * 2.3 以下缓存播放：缓存完成后用系统 MediaPlayer 播本地文件（硬件解码），
 * 避免 IJK 软件解码在低端 CPU 上只有 1~3 fps。
 */
public class CachedPlayerActivity extends BaseActivity {

    private SurfaceView mSurface;
    private MediaPlayer mPlayer;
    private SeekBar mProgress;
    private TextView mTimeText;
    private TextView mLoadingText;
    private ImageButton mBtnPlay;
    private boolean mPrepared;
    private boolean mDragging;
    private boolean mWasPlayingBeforePause;
    private long mStartSeekMs;
    private final Handler mHandler = new Handler();
    private final Runnable mTick = new Runnable() {
        @Override
        public void run() {
            updateProgress();
            mHandler.postDelayed(this, 500);
        }
    };

    @Override
    protected void applyScreenOrientation() {
        try {
            setRequestedOrientation(
                    android.content.pm.ActivityInfo.SCREEN_ORIENTATION_LANDSCAPE);
        } catch (Throwable ignored) {
        }
    }

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        setShowBack(false);
        setContentView(R.layout.activity_cached_player);

        mSurface = (SurfaceView) findViewById(R.id.surface_view);
        mProgress = (SeekBar) findViewById(R.id.progress);
        mTimeText = (TextView) findViewById(R.id.time_text);
        mLoadingText = (TextView) findViewById(R.id.loading_text);
        mBtnPlay = (ImageButton) findViewById(R.id.btn_play);

        final String path = getIntent() == null ? null : getIntent().getStringExtra("path");
        mStartSeekMs = getIntent() == null ? -1 : getIntent().getLongExtra("seek_ms", -1);

        // 1.x/2.x 播放视频必须使用 push buffers，否则只有声音、画面全黑
        try {
            mSurface.getHolder().setType(SurfaceHolder.SURFACE_TYPE_PUSH_BUFFERS);
        } catch (Throwable ignored) {
        }
        mSurface.getHolder().addCallback(new SurfaceHolder.Callback() {
            @Override
            public void surfaceCreated(SurfaceHolder holder) {
                android.util.Log.i("OBRSys", "surfaceCreated player=" + (mPlayer != null));
                attachSurface();
            }

            @Override
            public void surfaceChanged(SurfaceHolder holder, int format, int width, int height) {
                android.util.Log.i("OBRSys", "surfaceChanged " + width + "x" + height);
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

        mProgress.setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener() {
            @Override
            public void onProgressChanged(SeekBar seekBar, int progress, boolean fromUser) {
                if (fromUser && mPrepared) {
                    int dur = mPlayer.getDuration();
                    mTimeText.setText(TimeUtil.toTimeMs(dur * progress / 1000)
                            + " / " + TimeUtil.toTimeMs(dur));
                }
            }

            @Override
            public void onStartTrackingTouch(SeekBar seekBar) {
                mDragging = true;
            }

            @Override
            public void onStopTrackingTouch(SeekBar seekBar) {
                mDragging = false;
                if (mPrepared) {
                    mPlayer.seekTo(mPlayer.getDuration() * seekBar.getProgress() / 1000);
                }
            }
        });

        if (path == null || path.length() == 0) {
            mLoadingText.setText("没有可播放的文件");
            return;
        }
        startPlay(path);
    }

    private void startPlay(String path) {
        try {
            mPlayer = new MediaPlayer();
            mPlayer.setDataSource(path);
            if (mSurface.getHolder().getSurface() != null
                    && mSurface.getHolder().getSurface().isValid()) {
                mPlayer.setDisplay(mSurface.getHolder());
            }
            mPlayer.setOnPreparedListener(new MediaPlayer.OnPreparedListener() {
                @Override
                public void onPrepared(final MediaPlayer mp) {
                    mPrepared = true;
                    mLoadingText.setVisibility(View.GONE);
                    android.util.Log.i("OBRSys", "prepared " + mp.getVideoWidth() + "x"
                            + mp.getVideoHeight() + " dur=" + mp.getDuration());
                    if (mp.getVideoWidth() <= 0) {
                        // 系统硬解不支持这个编码（B 站 360P 常见 High profile）
                        mHandler.postDelayed(new Runnable() {
                            @Override
                            public void run() {
                                if (mPlayer != null && mPlayer.getVideoWidth() <= 0) {
                                    fallbackToIjk();
                                }
                            }
                        }, 1500);
                    }
                    attachSurface();
                    mHandler.postDelayed(new Runnable() {
                        @Override
                        public void run() {
                            attachSurface();
                        }
                    }, 500);
                    if (mStartSeekMs > 0) {
                        mp.seekTo((int) mStartSeekMs);
                    }
                    mp.start();
                    mProgress.setMax(1000);
                    updateProgress();
                    mHandler.removeCallbacks(mTick);
                    mHandler.post(mTick);
                }
            });
            mPlayer.setOnVideoSizeChangedListener(new MediaPlayer.OnVideoSizeChangedListener() {
                @Override
                public void onVideoSizeChanged(MediaPlayer mp, int width, int height) {
                    android.util.Log.i("OBRSys", "videoSize " + width + "x" + height);
                    try {
                        if (width > 0 && height > 0) {
                            mSurface.getHolder().setFixedSize(width, height);
                        }
                    } catch (Throwable ignored) {
                    }
                    attachSurface();
                }
            });
            mPlayer.setOnCompletionListener(new MediaPlayer.OnCompletionListener() {
                @Override
                public void onCompletion(MediaPlayer mp) {
                    mBtnPlay.setImageResource(R.drawable.ic_play);
                }
            });
            mPlayer.setOnErrorListener(new MediaPlayer.OnErrorListener() {
                @Override
                public boolean onError(MediaPlayer mp, int what, int extra) {
                    mPrepared = false;
                    mLoadingText.setVisibility(View.VISIBLE);
                    mLoadingText.setText("系统解码器不支持这个视频\n请回到 OldBiliRetro 重试");
                    return true;
                }
            });
            mPlayer.prepareAsync();
        } catch (Throwable e) {
            mLoadingText.setText("打开失败：" + e);
        }
    }

    private void fallbackToIjk() {
        android.util.Log.w("OBRSys", "no video track support, fallback to IJK");
        try {
            android.widget.Toast.makeText(this,
                    "系统解码器不支持该视频编码，已切换到内置播放器",
                    android.widget.Toast.LENGTH_LONG).show();
        } catch (Throwable ignored) {
        }
        try {
            android.content.Intent it = new android.content.Intent(this, PlayerActivity.class);
            it.putExtra("local_path", getIntent().getStringExtra("path"));
            startActivity(it);
        } catch (Throwable ignored) {
        }
        finish();
    }

    private void attachSurface() {
        if (mPlayer == null) {
            return;
        }
        try {
            SurfaceHolder h = mSurface.getHolder();
            if (h.getSurface() != null && h.getSurface().isValid()) {
                mPlayer.setDisplay(h);
                android.util.Log.i("OBRSys", "setDisplay ok " + h.getSurfaceFrame().width()
                        + "x" + h.getSurfaceFrame().height());
            } else {
                android.util.Log.i("OBRSys", "surface not valid yet");
            }
        } catch (Throwable e) {
            android.util.Log.e("OBRSys", "setDisplay failed", e);
        }
    }

    private void togglePlay() {
        if (mPlayer == null || !mPrepared) {
            return;
        }
        try {
            if (mPlayer.isPlaying()) {
                mPlayer.pause();
                mBtnPlay.setImageResource(R.drawable.ic_play);
            } else {
                mPlayer.start();
                mBtnPlay.setImageResource(R.drawable.ic_pause);
            }
        } catch (Throwable ignored) {
        }
    }

    private void updateProgress() {
        if (mPlayer == null || !mPrepared || mDragging) {
            return;
        }
        try {
            int pos = mPlayer.getCurrentPosition();
            int dur = mPlayer.getDuration();
            if (dur > 0) {
                mProgress.setProgress(pos * 1000 / dur);
            }
            mTimeText.setText(TimeUtil.toTimeMs(pos) + " / " + TimeUtil.toTimeMs(dur));
        } catch (Throwable ignored) {
        }
    }

    @Override
    protected void onPause() {
        super.onPause();
        if (mPlayer != null && mPrepared) {
            try {
                mWasPlayingBeforePause = mPlayer.isPlaying();
                if (mWasPlayingBeforePause) {
                    mPlayer.pause();
                }
            } catch (Throwable ignored) {
            }
        }
    }

    @Override
    protected void onResume() {
        super.onResume();
        if (mPlayer != null && mPrepared && mWasPlayingBeforePause) {
            try {
                mPlayer.start();
            } catch (Throwable ignored) {
            }
        }
    }

    @Override
    protected void onDestroy() {
        mHandler.removeCallbacks(mTick);
        if (mPlayer != null) {
            try {
                mPlayer.release();
            } catch (Throwable ignored) {
            }
            mPlayer = null;
        }
        super.onDestroy();
    }
}
