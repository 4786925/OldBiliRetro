package com.android.oldbili.retro.util;

import android.content.ContentValues;
import android.content.Context;
import android.net.Uri;
import android.os.Build;
import android.os.Environment;
import android.provider.MediaStore;

import com.android.oldbili.retro.net.HttpUtil;

import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.OutputStream;

/**
 * 保存图片到相册的 OldBiliRetro 文件夹。
 * 安卓10+ 走 MediaStore（分区存储合规），老安卓直接写公共 Pictures 目录再广播扫描。
 */
public class SaveImageUtil {

    /** 下载并保存，返回是否成功 */
    public static boolean save(Context context, String url) {
        try {
            byte[] data = HttpUtil.getBytes(url);
            if (data == null || data.length == 0) {
                return false;
            }
            String name = "OldBiliRetro_" + System.currentTimeMillis() + ".jpg";
            if (com.android.oldbili.retro.util.DeviceCompat.sdkInt() >= 29) {
                ContentValues values = new ContentValues();
                values.put(MediaStore.Images.Media.DISPLAY_NAME, name);
                values.put(MediaStore.Images.Media.MIME_TYPE, "image/jpeg");
                // RELATIVE_PATH 是 API 29 常量，compileSdk 停在 23 直接写字符串
                values.put("relative_path", "Pictures/OldBiliRetro");
                Uri uri = context.getContentResolver().insert(
                        MediaStore.Images.Media.EXTERNAL_CONTENT_URI, values);
                if (uri == null) {
                    return false;
                }
                OutputStream out = context.getContentResolver().openOutputStream(uri);
                if (out == null) {
                    return false;
                }
                out.write(data);
                out.flush();
                out.close();
                return true;
            }
            // Do not call Environment.getExternalStoragePublicDirectory (API 8) or
            // MediaScannerConnection.scanFile (API 8) directly here: Android 1.6's
            // Dalvik rejects the whole class even when the branch is SDK-guarded.
            File dir = new File(new File(Environment.getExternalStorageDirectory(), "Pictures"),
                    "OldBiliRetro");
            if (!dir.exists()) {
                dir.mkdirs();
            }
            File file = new File(dir, name);
            FileOutputStream fos = new FileOutputStream(file);
            fos.write(data);
            fos.flush();
            fos.close();
            // Media scanner is optional; call it reflectively on API 8+ only.
            boolean scanned = false;
            if (com.android.oldbili.retro.util.DeviceCompat.sdkInt() >= 8) {
                try {
                    Class<?> scanner = Class.forName("android.media.MediaScannerConnection");
                    Class<?> listener = Class.forName(
                            "android.media.MediaScannerConnection$OnScanCompletedListener");
                    java.lang.reflect.Method method = scanner.getMethod("scanFile",
                            Context.class, String[].class, String[].class, listener);
                    method.invoke(null, context,
                            new String[]{file.getAbsolutePath()}, null, null);
                    scanned = true;
                } catch (Throwable ignored) {
                }
            }
            if (!scanned) {
                try {
                    // API 1 broadcast fallback (Android 1.6 has no MediaScannerConnection).
                    context.sendBroadcast(new android.content.Intent(
                            android.content.Intent.ACTION_MEDIA_SCANNER_SCAN_FILE,
                            android.net.Uri.fromFile(file)));
                } catch (Throwable ignored) {
                }
            }
            return true;
        } catch (Exception e) {
            return false;
        }
    }
}
