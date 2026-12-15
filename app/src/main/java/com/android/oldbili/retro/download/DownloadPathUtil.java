package com.android.oldbili.retro.download;

import android.content.Context;
import android.net.Uri;
import android.os.Build;
import android.os.Environment;

import com.android.oldbili.retro.util.Sp;

import java.io.File;
import java.io.FileNotFoundException;
import java.io.OutputStream;

/**
 * 下载目录适配。
 *
 * 老规矩：默认直接写系统公共"下载"文件夹（老设备 + 授权后的新设备都能写）。
 * 安卓13+ 若系统把直接写入收紧了，就退到用户手动选的系统文件夹（SAF），
 * 再不行就用应用私有目录，保证安卓16甚至更高也能下载。
 */
public class DownloadPathUtil {

    /** 目录抽象：File 或 SAF 文档目录，对外统一 openOutputStream */
    public interface Folder {
        /** 子目录（不支持时返回 null） */
        Folder subFolder(String name) throws Exception;

        /** 文件的绝对路径（SAF 下返回 null） */
        String pathOf(String name);

        OutputStream openOutputStream(String name) throws FileNotFoundException;

        /** 追加写（断点续传）；FileFolder 支持续传，SafFolder 退回覆盖写 */
        OutputStream openOutputStream(String name, boolean append) throws FileNotFoundException;

        /** 文件大小（FileFolder 有效；SafFolder 恒 0） */
        long length(String name);

        /** 重命名（FileFolder 有效） */
        boolean rename(String from, String to);

        String describe();

        boolean delete(String name);
    }

    /** 普通 File 目录 */
    public static class FileFolder implements Folder {
        private final File mDir;

        @Override
        public Folder subFolder(String name) throws Exception {
            File dir = new File(mDir, name);
            if (!dir.exists() && !dir.mkdirs()) {
                throw new java.io.IOException("无法创建目录: " + dir.getAbsolutePath());
            }
            return new FileFolder(dir);
        }

        @Override
        public String pathOf(String name) {
            return new File(mDir, name).getAbsolutePath();
        }

        public FileFolder(File dir) {
            mDir = dir;
        }

        @Override
        public OutputStream openOutputStream(String name) throws FileNotFoundException {
            return openOutputStream(name, false);
        }

        @Override
        public OutputStream openOutputStream(String name, boolean append) throws FileNotFoundException {
            File f = new File(mDir, name);
            File parent = f.getParentFile();
            if (parent != null && !parent.exists()) {
                parent.mkdirs();
            }
            return new java.io.FileOutputStream(f, append);
        }

        @Override
        public long length(String name) {
            File f = new File(mDir, name);
            return f.exists() ? f.length() : 0;
        }

        @Override
        public boolean rename(String from, String to) {
            File f = new File(mDir, from);
            File t = new File(mDir, to);
            if (!f.exists()) {
                return false;
            }
            if (t.exists()) {
                t.delete();
            }
            return f.renameTo(t);
        }

        @Override
        public String describe() {
            return mDir.getAbsolutePath();
        }

        @Override
        public boolean delete(String name) {
            File f = new File(mDir, name);
            return !f.exists() || f.delete();
        }
    }

    /** 应用私有目录（最后兜底） */
    public static class AppFolder extends FileFolder {
        public AppFolder(File dir) {
            super(dir);
        }

        @Override
        public String describe() {
            return super.describe() + " (应用私有)";
        }
    }

    /** 用户通过系统文件选择器选过目录（安卓13+） */
    public static boolean hasSafDir() {
        String saved = Sp.getString(Sp.SET_DOWNLOAD_DIR, "");
        return saved != null && saved.startsWith("saf:");
    }

    public static void saveSafDir(Uri treeUri) {
        Sp.putString(Sp.SET_DOWNLOAD_DIR, "saf:" + treeUri.toString());
    }

    /** 解析当前下载目录 */
    public static Folder resolve(Context context) {
        String saved = Sp.getString(Sp.SET_DOWNLOAD_DIR, "");
        if (saved != null && saved.startsWith("saf:") && com.android.oldbili.retro.util.DeviceCompat.sdkInt() >= 21) {
            try {
                return SafDownloadFolder.open(context, saved);
            } catch (Exception e) {
                // URI 失效就退回普通目录
                Sp.putString(Sp.SET_DOWNLOAD_DIR, "");
            }
        }
        // 公共目录必须真的可写（2.x 插着 USB 大容量存储时 /sdcard 会不可写，
        // 安卓 13+ 也会拒绝直接写），不可写就退回应用自己的目录。
        if (isDirectDirWritable()) {
            return new FileFolder(getPublicDownloadsDir());
        }
        return getAppFallbackFolder(context);
    }

    /** 下载前必须有可用的外部存储（SD 卡） */
    public static boolean hasSdCard() {
        return Environment.MEDIA_MOUNTED.equals(Environment.getExternalStorageState());
    }

    /** 公共下载文件夹里的子目录：Download/OldBiliRetro */
    public static File getPublicDownloadsDir() {
        // getExternalStoragePublicDirectory 是安卓2.2+的接口；这里一直用 API 1 就有的
        // getExternalStorageDirectory，避免 Android 1.6 的 /sdcard 与硬编码 /mnt/sdcard 不一致。
        File sd = Environment.getExternalStorageDirectory();
        if (sd == null) {
            sd = new File("/sdcard");
        }
        return new File(new File(sd, "Download"), "OldBiliRetro");
    }

    /** 应用私有下载目录（兜底） */
    public static AppFolder getAppFallbackFolder(Context context) {
        File base = null;
        if (com.android.oldbili.retro.util.DeviceCompat.sdkInt() >= 8) {
            try {
                // getExternalFilesDir is API 8+; use reflection so API 4 Dalvik
                // does not reject this class while verifying the method.
                java.lang.reflect.Method method = Context.class.getMethod(
                        "getExternalFilesDir", String.class);
                base = (File) method.invoke(context, new Object[]{null});
            } catch (Throwable ignored) {
                base = null;
            }
        }
        if (base == null || (!base.exists() && !base.mkdirs()) || !base.canWrite()) {
            base = context.getFilesDir();
        }
        return new AppFolder(new File(base, "download"));
    }

    /** 测试目标目录是否真的可写（安卓13+ 需要 SAF 的场合会失败） */
    public static boolean isDirectDirWritable() {
        File dir = getPublicDownloadsDir();
        if (!dir.exists() && !dir.mkdirs()) {
            return false;
        }
        File test = new File(dir, ".write_test");
        try {
            java.io.FileOutputStream fos = new java.io.FileOutputStream(test);
            fos.write(1);
            fos.close();
            return test.delete();
        } catch (Exception e) {
            return false;
        }
    }

    /** 导出崩溃日志等小文件到下载文件夹（尽力而为） */
    public static File exportToDownloads(Context context, File srcFile, String outName) {
        try {
            Folder folder = resolve(context);
            FileFolder direct = folder instanceof FileFolder ? (FileFolder) folder : null;
            File out = null;
            if (direct != null) {
                File dir = getPublicDownloadsDir();
                if (!dir.exists()) {
                    dir.mkdirs();
                }
                out = new File(dir, outName);
                copyFile(srcFile, out);
            } else {
                // SAF：复制后无 File 可给，直接写流
                OutputStream os = folder.openOutputStream(outName);
                java.io.FileInputStream fis = new java.io.FileInputStream(srcFile);
                byte[] buf = new byte[8192];
                int n;
                while ((n = fis.read(buf)) != -1) {
                    os.write(buf, 0, n);
                }
                fis.close();
                os.close();
            }
            return out;
        } catch (Exception e) {
            return null;
        }
    }

    private static void copyFile(File src, File dst) throws Exception {
        java.io.FileInputStream fis = new java.io.FileInputStream(src);
        java.io.FileOutputStream fos = new java.io.FileOutputStream(dst);
        byte[] buf = new byte[8192];
        int n;
        while ((n = fis.read(buf)) != -1) {
            fos.write(buf, 0, n);
        }
        fis.close();
        fos.close();
    }
}
