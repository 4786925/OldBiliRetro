package com.android.oldbili.retro.download;

import android.content.ContentResolver;
import android.content.Context;
import android.content.Intent;
import android.net.Uri;
import android.provider.DocumentsContract;

import java.io.FileNotFoundException;
import java.io.OutputStream;

/**
 * SAF tree folder (API 19/21+). Kept in a separate class so Android 1.6
 * never verifies the DocumentsContract references.
 */
public class SafDownloadFolder implements DownloadPathUtil.Folder {

    private final ContentResolver mResolver;
    private final Uri mTreeUri;

    private SafDownloadFolder(ContentResolver resolver, Uri treeUri) {
        mResolver = resolver;
        mTreeUri = treeUri;
    }

    public static SafDownloadFolder open(Context context, String saved) {
        Uri tree = Uri.parse(saved.substring(4));
        context.getContentResolver().takePersistableUriPermission(tree,
                Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_GRANT_WRITE_URI_PERMISSION);
        return new SafDownloadFolder(context.getContentResolver(), tree);
    }

    @Override
    public DownloadPathUtil.Folder subFolder(String name) {
        // SAF directories do not support automatic sub-directories.
        return null;
    }

    @Override
    public String pathOf(String name) {
        return null;
    }

    private Uri buildChildUri(String name) {
        String docId = DocumentsContract.getTreeDocumentId(mTreeUri);
        return DocumentsContract.buildDocumentUriUsingTree(mTreeUri, docId + "/" + name);
    }

    private Uri findOrCreate(String name) {
        String docId = DocumentsContract.getTreeDocumentId(mTreeUri);
        Uri dirUri = DocumentsContract.buildDocumentUriUsingTree(mTreeUri, docId);
        try {
            Uri childrenUri = DocumentsContract.buildChildDocumentsUriUsingTree(mTreeUri, docId);
            android.database.Cursor cursor = mResolver.query(childrenUri,
                    new String[]{DocumentsContract.Document.COLUMN_DOCUMENT_ID,
                            DocumentsContract.Document.COLUMN_DISPLAY_NAME},
                    null, null, null);
            if (cursor != null) {
                try {
                    while (cursor.moveToNext()) {
                        String displayName = cursor.getString(1);
                        if (name.equals(displayName)) {
                            String childId = cursor.getString(0);
                            cursor.close();
                            return DocumentsContract.buildDocumentUriUsingTree(mTreeUri, childId);
                        }
                    }
                } finally {
                    cursor.close();
                }
            }
        } catch (Exception ignored) {
        }
        try {
            return DocumentsContract.createDocument(mResolver, dirUri,
                    "application/octet-stream", name);
        } catch (Exception e) {
            return null;
        }
    }

    @Override
    public OutputStream openOutputStream(String name) throws FileNotFoundException {
        Uri uri = findOrCreate(name);
        if (uri == null) {
            throw new FileNotFoundException("SAF 创建文件失败: " + name);
        }
        try {
            return mResolver.openOutputStream(uri, "rwt");
        } catch (Exception e) {
            throw new FileNotFoundException(e.getMessage());
        }
    }

    @Override
    public OutputStream openOutputStream(String name, boolean append) throws FileNotFoundException {
        Uri uri = findOrCreate(name);
        if (uri == null) {
            throw new FileNotFoundException("SAF 创建文件失败: " + name);
        }
        try {
            return mResolver.openOutputStream(uri, append ? "wa" : "rwt");
        } catch (Exception e) {
            try {
                return mResolver.openOutputStream(uri, "rwt");
            } catch (Exception e2) {
                throw new FileNotFoundException(e.getMessage());
            }
        }
    }

    @Override
    public long length(String name) {
        return 0;
    }

    @Override
    public boolean rename(String from, String to) {
        return false;
    }

    @Override
    public String describe() {
        return "系统文件夹(SAF)";
    }

    @Override
    public boolean delete(String name) {
        try {
            return DocumentsContract.deleteDocument(mResolver, buildChildUri(name));
        } catch (Exception e) {
            return false;
        }
    }
}
