package com.android.oldbili.retro.danmaku;

import android.content.Context;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.os.SystemClock;
import android.util.AttributeSet;
import android.view.View;

import com.android.oldbili.retro.util.Sp;

import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;

import master.flame.danmaku.controller.DrawHandler;
import master.flame.danmaku.controller.IDanmakuView;
import master.flame.danmaku.danmaku.model.BaseDanmaku;
import master.flame.danmaku.danmaku.model.IDanmakus;
import master.flame.danmaku.danmaku.parser.BaseDanmakuParser;

/**
 * 精简弹幕层：普通 View 自绘，按轨道分配位置，支持设置里的行数/字号/透明度/速度。
 */
public class SimpleDanmakuView extends View implements IDanmakuView {

    public static class Item {
        public String text;
        public long time;
        public int color = Color.WHITE;
        public float size = 20f;
        public int type = BaseDanmaku.TYPE_SCROLL_RL;
        public String userHash;

        /* 排版缓存：避免每帧重新分配轨道 */
        public int track = -1;
        public boolean dropped;
    }

    private static final long FIX_DURATION_MS = 4500L;
    private static final float GAP_PX = 8f;

    private final List<Item> mItems = new ArrayList<Item>();
    private final Paint mPaint = new Paint(Paint.ANTI_ALIAS_FLAG);
    private boolean mPlaying;
    private long mBasePosition;
    private long mBaseRealtime;
    private long mCurrentPosition;
    private boolean mPrepared;

    private int mMaxLinesCfg;
    private float mUserSize = 1.0f;
    private float mUserAlpha = 0.6f;
    private float mUserSpeed = 1.0f;
    private boolean mAllowOverlap;
    private float mDensity = 1f;

    private int mLines;
    private int mLastLayoutH;
    private float mLineHeight;
    private float mScrollWindowMs = 8000f;

    private long[] mScrollFreeAt;
    private long[] mTopBusyUntil;
    private long[] mBottomBusyUntil;

    public SimpleDanmakuView(Context context) {
        super(context);
        init();
    }

    public SimpleDanmakuView(Context context, AttributeSet attrs) {
        super(context, attrs);
        init();
    }

    private void init() {
        setBackgroundColor(Color.TRANSPARENT);
        setWillNotDraw(false);
        mPaint.setColor(Color.WHITE);
        mPaint.setTextSize(20f);
        mPaint.setShadowLayer(2f, 1f, 1f, Color.BLACK);
        mDensity = getResources().getDisplayMetrics().density;
        applyConfig();
    }

    /** 读取弹幕设置并重建轨道；播放器构造后和从设置返回时调用。 */
    public void applyConfig() {
        try {
            mMaxLinesCfg = Sp.getInt(Sp.SET_DANMAKU_MAXLINE, 0);
            mUserSize = Sp.getFloat(Sp.SET_DANMAKU_SIZE, 1.0f);
            mUserAlpha = Sp.getFloat(Sp.SET_DANMAKU_ALPHA, 0.6f);
            mUserSpeed = Sp.getFloat(Sp.SET_DANMAKU_SPEED, 1.0f);
            mAllowOverlap = Sp.getBoolean(Sp.SET_DANMAKU_OVERLAP, false);
        } catch (Throwable ignored) {
        }
        mDensity = getResources().getDisplayMetrics().density;
        if (mUserAlpha <= 0f) {
            mUserAlpha = 0.6f;
        }
        if (mUserSpeed <= 0f) {
            mUserSpeed = 1.0f;
        }
        mScrollWindowMs = 8000f / mUserSpeed;
        layoutTracks();
        resetAssignments();
        invalidate();
    }

    private void layoutTracks() {
        int h = getHeight();
        if (h <= 0) {
            return;
        }
        mLastLayoutH = h;
        mPaint.setTextSize(Math.max(8f, 25f * (mDensity - 0.6f) * mUserSize));
        Paint.FontMetrics fm = mPaint.getFontMetrics();
        float baseH = fm.bottom - fm.top;
        float lineH = baseH + Math.max(2f, baseH * 0.15f);
        int byScreen = Math.max(1, (int) (h / lineH));
        mLines = (mMaxLinesCfg > 0) ? Math.min(mMaxLinesCfg, byScreen) : byScreen;
        mLineHeight = h / (float) mLines;
        mScrollFreeAt = new long[mLines];
        mTopBusyUntil = new long[mLines];
        mBottomBusyUntil = new long[mLines];
    }

    private void resetAssignments() {
        for (int i = 0; i < mItems.size(); i++) {
            Item item = mItems.get(i);
            item.track = -1;
            item.dropped = false;
        }
        if (mScrollFreeAt != null) {
            Arrays.fill(mScrollFreeAt, 0L);
        }
        if (mTopBusyUntil != null) {
            Arrays.fill(mTopBusyUntil, 0L);
        }
        if (mBottomBusyUntil != null) {
            Arrays.fill(mBottomBusyUntil, 0L);
        }
    }

    public void setItems(List<Item> list) {
        mItems.clear();
        if (list != null) {
            mItems.addAll(list);
        }
        resetAssignments();
        mPrepared = true;
        invalidate();
    }

    @Override
    protected void onSizeChanged(int w, int h, int oldw, int oldh) {
        super.onSizeChanged(w, h, oldw, oldh);
        mLastLayoutH = h;
        layoutTracks();
        resetAssignments();
    }

    private int pickScrollTrack(long t) {
        if (mScrollFreeAt == null) {
            return -1;
        }
        for (int i = 0; i < mLines; i++) {
            if (t >= mScrollFreeAt[i]) {
                return i;
            }
        }
        return mAllowOverlap ? (int) (Math.abs(t / 97) % mLines) : -1;
    }

    private int pickTopTrack(long t) {
        if (mTopBusyUntil == null) {
            return -1;
        }
        for (int i = 0; i < mLines; i++) {
            if (t >= mTopBusyUntil[i]) {
                return i;
            }
        }
        return -1;
    }

    private int pickBottomTrack(long t) {
        if (mBottomBusyUntil == null) {
            return -1;
        }
        for (int i = mLines - 1; i >= 0; i--) {
            if (t >= mBottomBusyUntil[i]) {
                return i;
            }
        }
        return -1;
    }

    @Override
    protected void onDraw(Canvas canvas) {
        if (getHeight() > 0 && getHeight() != mLastLayoutH) {
            layoutTracks();
            resetAssignments();
        }
        super.onDraw(canvas);
        if (mItems.isEmpty() || getWidth() <= 0 || getHeight() <= 0) {
            return;
        }
        if (mScrollFreeAt == null || mScrollFreeAt.length != mLines) {
            layoutTracks();
            resetAssignments();
        }
        long pos = currentPosition();
        for (int i = 0; i < mItems.size(); i++) {
            Item item = mItems.get(i);
            if (item == null || item.text == null || item.text.length() == 0 || item.dropped) {
                continue;
            }
            long t = item.time;
            if (t > pos || pos - t > mScrollWindowMs) {
                continue;
            }
            float size = (item.size > 0 ? item.size : 25f) * (mDensity - 0.6f) * mUserSize;
            if (size < 8f) {
                size = 8f;
            }
            mPaint.setTextSize(size);
            mPaint.setColor(item.color == 0 ? Color.WHITE : item.color);
            mPaint.setAlpha((int) (255 * mUserAlpha));

            String text = item.text;
            float tw = mPaint.measureText(text);

            if (item.track < 0) {
                if (item.type == BaseDanmaku.TYPE_FIX_TOP) {
                    int tr = pickTopTrack(t);
                    if (tr < 0) {
                        item.dropped = true;
                        continue;
                    }
                    mTopBusyUntil[tr] = t + FIX_DURATION_MS;
                    item.track = tr;
                } else if (item.type == BaseDanmaku.TYPE_FIX_BOTTOM) {
                    int tr = pickBottomTrack(t);
                    if (tr < 0) {
                        item.dropped = true;
                        continue;
                    }
                    mBottomBusyUntil[tr] = t + FIX_DURATION_MS;
                    item.track = tr;
                } else {
                    int tr = pickScrollTrack(t);
                    if (tr < 0) {
                        item.dropped = true;
                        continue;
                    }
                    item.track = tr;
                    float v = (getWidth() + tw) / mScrollWindowMs;
                    mScrollFreeAt[tr] = t + (long) ((tw + GAP_PX) / v);
                }
            }

            float x;
            float y;
            if (item.type == BaseDanmaku.TYPE_FIX_TOP) {
                x = (getWidth() - tw) / 2f;
                y = mLineHeight * (item.track + 1);
            } else if (item.type == BaseDanmaku.TYPE_FIX_BOTTOM) {
                x = (getWidth() - tw) / 2f;
                y = getHeight() - mLineHeight * item.track - mLineHeight * 0.25f;
            } else {
                float progress = (float) (pos - t) / mScrollWindowMs;
                x = getWidth() - progress * (getWidth() + tw);
                y = mLineHeight * (item.track + 1);
            }
            canvas.drawText(text, x, y, mPaint);
        }
        if (mPlaying) {
            postInvalidateDelayed(50);
        }
    }

    private long currentPosition() {
        if (mPlaying) {
            return mBasePosition + (SystemClock.uptimeMillis() - mBaseRealtime);
        }
        return mCurrentPosition;
    }

    private void freezePosition() {
        mCurrentPosition = currentPosition();
        mBasePosition = mCurrentPosition;
        mBaseRealtime = SystemClock.uptimeMillis();
    }

    @Override
    public void start() {
        mBaseRealtime = SystemClock.uptimeMillis();
        mBasePosition = mCurrentPosition;
        mPlaying = true;
        invalidate();
    }

    @Override
    public void start(long position) {
        mCurrentPosition = position;
        start();
    }

    @Override
    public void pause() {
        freezePosition();
        mPlaying = false;
        invalidate();
    }

    @Override
    public void resume() {
        start();
    }

    @Override
    public void stop() {
        pause();
        seekTo(0L);
    }

    @Override
    public void seekTo(Long ms) {
        mCurrentPosition = ms == null ? 0 : ms;
        mBasePosition = mCurrentPosition;
        mBaseRealtime = SystemClock.uptimeMillis();
        resetAssignments();
        invalidate();
    }

    @Override
    public void release() {
        mItems.clear();
        mPlaying = false;
    }

    @Override
    public void show() {
        setVisibility(VISIBLE);
    }

    @Override
    public void hide() {
        setVisibility(GONE);
    }

    @Override
    public void toggle() {
        if (getVisibility() == VISIBLE) {
            hide();
        } else {
            show();
        }
    }

    @Override
    public long hideAndPauseDrawTask() {
        pause();
        hide();
        return mCurrentPosition;
    }

    @Override
    public void showAndResumeDrawTask(Long position) {
        seekTo(position);
        show();
        start();
    }

    @Override
    public void clearDanmakusOnScreen() {
        invalidate();
    }

    @Override
    public void clearCache() {
    }

    @Override
    public void prepare(BaseDanmakuParser parser) {
        mPrepared = true;
    }

    @Override
    public boolean isPrepared() {
        return mPrepared;
    }

    @Override
    public boolean isPaused() {
        return !mPlaying;
    }

    @Override
    public boolean isHardwareAccelerated() {
        return false;
    }

    @Override
    public void setDrawingThreadType(int type) {
    }

    @Override
    public void enableDanmakuDrawingCache(boolean enable) {
    }

    @Override
    public boolean isDanmakuDrawingCacheEnabled() {
        return false;
    }

    @Override
    public void showFPS(boolean show) {
    }

    @Override
    public void addDanmaku(BaseDanmaku item) {
    }

    @Override
    public void removeAllDanmakus() {
        mItems.clear();
        invalidate();
    }

    @Override
    public void removeAllLiveDanmakus() {
    }

    @Override
    public IDanmakus getCurrentVisibleDanmakus() {
        return null;
    }

    @Override
    public void setCallback(DrawHandler.Callback callback) {
    }

    @Override
    public void setClock(DrawHandler.Clock clock) {
    }

    @Override
    public long getCurrentTime() {
        return currentPosition();
    }

    @Override
    public View getView() {
        return this;
    }

    @Override
    public void setOnDanmakuClickListener(OnDanmakuClickListener listener) {
    }

    @Override
    public OnDanmakuClickListener getOnDanmakuClickListener() {
        return null;
    }
}
