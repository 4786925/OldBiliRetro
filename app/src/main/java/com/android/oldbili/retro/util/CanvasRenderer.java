package com.android.oldbili.retro.util;

import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Rect;
import android.view.Surface;

/**
 * 2.x 视频输出：把 native 解码好的 ARGB 帧画到 Surface 上。
 *
 * 注意：Canvas.drawBitmap(int[]...) 在 2.x 上会走很慢的临时 Bitmap 路径，
 * 实测只有 ~3fps；这里改成复用一张 ARGB_8888 Bitmap + setPixels，再整图缩放。
 */
public class CanvasRenderer {

    private static final Paint PAINT = new Paint();
    private static final Rect SRC = new Rect();
    private static final Rect DST = new Rect();

    private static long sFrames;
    private static long sDrawTotalMs;
    private static long sLastReportMs;

    private static Bitmap sBitmap;
    private static int sWidth;
    private static int sHeight;

    static {
        PAINT.setDither(false);
        PAINT.setFilterBitmap(false);
    }

    /** 设置 shim 的输出宽度（画质档位），由 native 实现 */
    public static native void setRenderWidth(int width);

    public static void draw(Surface surface, int[] pixels, int width, int height) {
        if (surface == null || pixels == null || width <= 0 || height <= 0) {
            return;
        }
        long startMs = android.os.SystemClock.elapsedRealtime();
        long lockMs = 0, drawMs = 0;
        Canvas canvas = null;
        try {
            canvas = surface.lockCanvas(null);
            lockMs = android.os.SystemClock.elapsedRealtime() - startMs;
            if (canvas == null) {
                return;
            }
            if (sBitmap == null || sWidth != width || sHeight != height) {
                sBitmap = Bitmap.createBitmap(width, height, Bitmap.Config.RGB_565);
                sWidth = width;
                sHeight = height;
            }
            long drawStart = android.os.SystemClock.elapsedRealtime();
            sBitmap.setPixels(pixels, 0, width, 0, 0, width, height);
            if (canvas.getWidth() == width && canvas.getHeight() == height) {
                canvas.drawBitmap(sBitmap, 0, 0, null);
            } else {
                SRC.set(0, 0, width, height);
                DST.set(0, 0, canvas.getWidth(), canvas.getHeight());
                canvas.drawBitmap(sBitmap, SRC, DST, PAINT);
            }
            drawMs = android.os.SystemClock.elapsedRealtime() - drawStart;
        } catch (Throwable ignored) {
        } finally {
            if (canvas != null) {
                try {
                    surface.unlockCanvasAndPost(canvas);
                } catch (Throwable ignored) {
                }
            }
            long cost = android.os.SystemClock.elapsedRealtime() - startMs;
            sFrames++;
            sDrawTotalMs += cost;
            long now = android.os.SystemClock.elapsedRealtime();
            if (sLastReportMs == 0) {
                sLastReportMs = now;
            }
            if (now - sLastReportMs >= 3000) {
                android.util.Log.i("OBRFPS", "frames=" + sFrames
                        + " avg=" + (sDrawTotalMs / Math.max(1, sFrames)) + "ms"
                        + " lastLock=" + lockMs + " lastDraw=" + drawMs);
                sFrames = 0;
                sDrawTotalMs = 0;
                sLastReportMs = now;
            }
        }
    }

    public static void clear(Surface surface) {
        if (surface == null) {
            return;
        }
        Canvas canvas = null;
        try {
            canvas = surface.lockCanvas(null);
            if (canvas != null) {
                canvas.drawColor(0xFF000000);
            }
        } catch (Throwable ignored) {
        } finally {
            if (canvas != null) {
                try {
                    surface.unlockCanvasAndPost(canvas);
                } catch (Throwable ignored) {
                }
            }
        }
    }

    /** 页面销毁时释放复用的整帧 Bitmap */
    public static synchronized void release() {
        if (sBitmap != null) {
            try {
                sBitmap.recycle();
            } catch (Throwable ignored) {
            }
            sBitmap = null;
        }
        sWidth = 0;
        sHeight = 0;
    }

}
