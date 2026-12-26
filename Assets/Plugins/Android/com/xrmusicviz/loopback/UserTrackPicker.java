package com.xrmusicviz.loopback;

import android.app.Activity;
import android.content.Intent;
import android.database.Cursor;
import android.net.Uri;
import android.os.Bundle;
import android.provider.OpenableColumns;

import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;

/** Lets the user pick an mp3, wav or ogg and copies it into the app cache for Unity to load. */
public final class UserTrackPicker extends Activity {
    private static final int REQUEST = 7742;
    private static volatile String sPath;
    private static volatile String sError;
    private static volatile boolean sDone;

    private static Intent documentIntent() {
        return new Intent(Intent.ACTION_OPEN_DOCUMENT)
                .addCategory(Intent.CATEGORY_OPENABLE)
                .setType("audio/*");
    }

    public static boolean canOpen(Activity host) {
        return documentIntent().resolveActivity(host.getPackageManager()) != null;
    }

    public static void begin(Activity host) {
        sPath = null;
        sError = null;
        sDone = false;
        host.startActivity(new Intent(host, UserTrackPicker.class));
    }

    public static boolean isDone() {
        return sDone;
    }

    public static String getPath() {
        return sPath;
    }

    public static String getError() {
        return sError;
    }

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        if (savedInstanceState != null) return;
        try {
            startActivityForResult(documentIntent(), REQUEST);
        } catch (android.content.ActivityNotFoundException | SecurityException ex) {
            sError = ex.getMessage();
            sDone = true;
            finish();
        }
    }

    @Override
    protected void onActivityResult(int requestCode, int resultCode, Intent data) {
        super.onActivityResult(requestCode, resultCode, data);
        if (requestCode != REQUEST || resultCode != RESULT_OK || data == null || data.getData() == null) {
            sError = "No file chosen.";
            sDone = true;
            finish();
            return;
        }

        Uri uri = data.getData();
        try {
            String name = displayName(uri);
            File dir = new File(getCacheDir(), "user-tracks");
            if (!dir.exists() && !dir.mkdirs()) throw new IllegalStateException("Could not create the track folder.");
            File out = new File(dir, name);
            try (InputStream in = getContentResolver().openInputStream(uri);
                 FileOutputStream fos = new FileOutputStream(out)) {
                if (in == null) throw new IllegalStateException("Could not read the chosen file.");
                byte[] buf = new byte[8192];
                int n;
                while ((n = in.read(buf)) > 0) fos.write(buf, 0, n);
            }
            sPath = out.getAbsolutePath();
        } catch (Exception ex) {
            sError = ex.getMessage();
        }
        sDone = true;
        finish();
    }

    private String displayName(Uri uri) {
        String name = "track.mp3";
        try (Cursor cursor = getContentResolver().query(uri, null, null, null, null)) {
            if (cursor != null && cursor.moveToFirst()) {
                int at = cursor.getColumnIndex(OpenableColumns.DISPLAY_NAME);
                if (at >= 0) {
                    String found = cursor.getString(at);
                    if (found != null && found.length() > 0) name = found.replace('/', '_');
                }
            }
        } catch (Exception ignored) {
        }
        return name;
    }
}
