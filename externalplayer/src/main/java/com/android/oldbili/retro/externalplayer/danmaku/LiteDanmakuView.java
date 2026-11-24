package com.android.oldbili.retro.externalplayer.danmaku;

import android.content.Context;
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.os.SystemClock;
import android.util.AttributeSet;
import java.util.HashMap;
import android.view.View;

import java.util.ArrayList;
import java.util.List;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

/**
 * 简易弹幕引擎（与 DanmakuFlameMaster 无关，三端共用）：
 * 普通 View 自绘、文字预渲染 Bitmap、固定 20fps、按 hash 分轨。
 * 供普通版、legacy 版、外置播放器使用。
 */
public class LiteDanmakuView extends View {

    public static final int MODE_SCROLL = 1;
    public static final int MODE_TOP = 4;
    public static final int MODE_BOTTOM = 5;

    public static class Item {
        public String text;
        public long timeMs;
        public int color = Color.WHITE;
        public float size = 20f;
        public int mode = MODE_SCROLL;
        public String hash;
    }

    private final List<Item> mItems = new ArrayList<Item>();
    private final Paint mTextPaint = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Paint mBitmapPaint = new Paint();
    private final HashMap<String, Bitmap> mCache = new HashMap<String, Bitmap>();

    private boolean mPlaying;
    private long mBasePosition;
    private long mBaseRealtime;
    private long mCurrentPosition;
    private boolean mEnabled = true;
    private float mAlpha = 1f;
    private float mSpeed = 1f;
    private float mTextSize = 20f;

    public LiteDanmakuView(Context context) {
        this(context, null);
    }

    public LiteDanmakuView(Context context, AttributeSet attrs) {
        super(context, attrs);
        setBackgroundColor(Color.TRANSPARENT);
        setWillNotDraw(false);
        mTextPaint.setColor(Color.WHITE);
        mTextPaint.setTextSize(20f);
        mTextPaint.setShadowLayer(3f, 1f, 1f, Color.BLACK);
        mTextPaint.setFakeBoldText(false);
    }

    public void setItems(List<Item> list) {
        mItems.clear();
        if (list != null) {
            mItems.addAll(list);
        }
        mCache.clear();
        invalidate();
    }

    public void setEnabled(boolean enabled) {
        mEnabled = enabled;
        invalidate();
    }

    public boolean isEnabled() {
        return mEnabled;
    }

    public void setPlaying(boolean playing) {
        long now = SystemClock.uptimeMillis();
        if (playing && !mPlaying) {
            mBaseRealtime = now;
        } else if (!playing && mPlaying) {
            mCurrentPosition = currentPosition();
        }
        mPlaying = playing;
        invalidate();
    }

    public void seekTo(long positionMs) {
        mCurrentPosition = Math.max(0, positionMs);
        mBasePosition = mCurrentPosition;
        mBaseRealtime = SystemClock.uptimeMillis();
        invalidate();
    }

    public void setPosition(long positionMs) {
        if (!mPlaying) {
            mCurrentPosition = Math.max(0, positionMs);
        }
    }

    public void setTextSize(float size) {
        mTextSize = size <= 0 ? 20f : size;
        invalidate();
    }

    public void setAlpha(float alpha) {
        mAlpha = Math.max(0f, Math.min(1f, alpha));
        invalidate();
    }

    public void setSpeed(float speed) {
        mSpeed = speed <= 0 ? 1f : speed;
    }

    private long currentPosition() {
        if (mPlaying) {
            return mBasePosition + (long) ((SystemClock.uptimeMillis() - mBaseRealtime) * mSpeed);
        }
        return mCurrentPosition;
    }

    @Override
    protected void onDraw(Canvas canvas) {
        super.onDraw(canvas);
        if (!mEnabled || mItems.isEmpty() || getWidth() <= 0 || getHeight() <= 0) {
            return;
        }
        long pos = currentPosition();
        int lines = Math.max(1, getHeight() / 30);
        float lineHeight = (float) getHeight() / lines;
        long windowMs = 8000L;
        int drawn = 0;
        for (int i = 0; i < mItems.size() && drawn < 120; i++) {
            Item item = mItems.get(i);
            if (item == null || item.text == null || item.text.length() == 0) {
                continue;
            }
            if (item.timeMs > pos || pos - item.timeMs > windowMs) {
                continue;
            }
            float size = item.size > 0 ? item.size : mTextSize;
            if (size > 30f) {
                size = 30f;
            }
            Bitmap bmp = getBitmap(item, size);
            if (bmp == null) {
                continue;
            }
            float y;
            float x;
            float tw = bmp.getWidth();
            if (item.mode == MODE_TOP) {
                x = (getWidth() - tw) / 2f;
                y = lineHeight;
            } else if (item.mode == MODE_BOTTOM) {
                x = (getWidth() - tw) / 2f;
                y = getHeight() - lineHeight * 0.4f;
            } else {
                float progress = (float) (pos - item.timeMs) / windowMs;
                x = getWidth() - progress * (getWidth() + tw);
                int line = Math.abs((item.hash != null ? item.hash.hashCode()
                        : item.text.hashCode())) % lines;
                y = lineHeight * (line + 1);
            }
            mBitmapPaint.setAlpha((int) (255 * mAlpha));
            canvas.drawBitmap(bmp, x, y - bmp.getHeight(), mBitmapPaint);
            drawn++;
        }
        if (mPlaying) {
            postInvalidateDelayed(50);
        }
    }

    private Bitmap getBitmap(Item item, float size) {
        String key = item.text + "|" + item.color + "|" + (int) size;
        if (mCache.size() > 128) {
            mCache.clear();
        }
        Bitmap cached = mCache.get(key);
        if (cached != null) {
            return cached;
        }
        mTextPaint.setTextSize(size);
        mTextPaint.setColor(item.color == 0 ? Color.WHITE : item.color);
        int w = (int) Math.ceil(mTextPaint.measureText(item.text)) + 4;
        Paint.FontMetrics fm = mTextPaint.getFontMetrics();
        int h = (int) Math.ceil(fm.descent - fm.ascent) + 4;
        if (w <= 0 || h <= 0 || w > 2048 || h > 256) {
            return null;
        }
        try {
            Bitmap bmp = Bitmap.createBitmap(w, h, Bitmap.Config.ARGB_8888);
            Canvas c = new Canvas(bmp);
            c.drawText(item.text, 2, 2 - fm.ascent, mTextPaint);
            mCache.put(key, bmp);
            return bmp;
        } catch (Throwable t) {
            return null;
        }
    }

    /** 解析 B 站 XML 弹幕，三端共用。 */
    public static List<Item> parseXml(String xml) {
        List<Item> list = new ArrayList<Item>();
        if (xml == null || xml.length() == 0) {
            return list;
        }
        Pattern p = Pattern.compile("<d p=\"([^\"]+)\">([^<]*)</d>");
        Matcher m = p.matcher(xml);
        while (m.find()) {
            try {
                String[] f = m.group(1).split(",");
                if (f.length < 4) {
                    continue;
                }
                Item item = new Item();
                item.timeMs = (long) (Float.parseFloat(f[0]) * 1000);
                item.mode = Integer.parseInt(f[1]);
                item.size = Float.parseFloat(f[2]);
                item.color = 0xFF000000 | Integer.parseInt(f[3]);
                item.text = android.text.Html.fromHtml(m.group(2)).toString();
                item.hash = f.length > 6 ? f[6] : String.valueOf(item.text.hashCode());
                if (item.text != null && item.text.length() > 0) {
                    list.add(item);
                }
            } catch (Throwable ignored) {
            }
        }
        return list;
    }
}
