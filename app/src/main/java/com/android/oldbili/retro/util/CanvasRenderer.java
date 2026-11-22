package com.android.oldbili.retro.util;

import android.graphics.Canvas;
import android.graphics.Paint;
import android.view.Surface;

/**
 * 2.x 视频输出：把 native 解码好的 ARGB 帧画到 Surface 上。
 * 由 ijksdl 的 ANativeWindow shim 通过 JNI 调用。
 */
public class CanvasRenderer {

    private static final Paint PAINT = new Paint();

    public static void draw(Surface surface, int[] pixels, int width, int height) {
        if (surface == null || pixels == null || width <= 0 || height <= 0) {
            return;
        }
        Canvas canvas = null;
        try {
            canvas = surface.lockCanvas(null);
            if (canvas == null) {
                return;
            }
            canvas.drawBitmap(pixels, 0, width, 0, 0, width, height, true, PAINT);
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
}
