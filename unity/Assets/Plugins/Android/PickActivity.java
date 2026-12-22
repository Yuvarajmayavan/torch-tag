package com.yuvaraj.roomwars;

import android.app.Activity;
import android.content.Intent;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Matrix;
import android.media.ExifInterface;
import android.net.Uri;
import android.os.Bundle;
import android.util.Log;
import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;

/**
 * Lets the player choose one photo for a character's face. Android's own picker is used, so Room Wars sees only the photo
 * that was picked. It is turned upright, made smaller and written into the game's private folder; FaceScan.cs reads it.
 */
public class PickActivity extends Activity {
    private String out;

    @Override protected void onCreate(Bundle saved) {
        super.onCreate(saved);
        out = getIntent().getStringExtra("out");
        if (out == null) { finish(); return; }
        if (saved != null) return;
        Intent i = new Intent(Intent.ACTION_GET_CONTENT);
        i.setType("image/*");
        i.addCategory(Intent.CATEGORY_OPENABLE);
        try { startActivityForResult(Intent.createChooser(i, "Choose a face photo"), 7); }
        catch (Exception e) { Log.e("RoomWarsPick", "no picker", e); done(false); }
    }

    @Override protected void onActivityResult(int code, int result, Intent data) {
        super.onActivityResult(code, result, data);
        final Uri u = result == RESULT_OK && data != null ? data.getData() : null;
        if (u == null) { done(false); return; }
        new Thread(new Runnable() { @Override public void run() { boolean ok = false; try { ok = copy(u); } catch (Throwable e) { Log.e("RoomWarsPick", "photo", e); } done(ok); } }).start();
    }

    private boolean copy(Uri u) throws Exception {
        BitmapFactory.Options o = new BitmapFactory.Options();
        o.inJustDecodeBounds = true;
        try (InputStream s = getContentResolver().openInputStream(u)) { BitmapFactory.decodeStream(s, null, o); }
        int big = Math.max(o.outWidth, o.outHeight), k = 1;
        if (big <= 0) return false;
        while (big / (k * 2) >= 1400) k *= 2;
        o = new BitmapFactory.Options();
        o.inSampleSize = k;
        Bitmap b;
        try (InputStream s = getContentResolver().openInputStream(u)) { b = BitmapFactory.decodeStream(s, null, o); }
        if (b == null) return false;
        int turn = 0;
        try (InputStream s = getContentResolver().openInputStream(u)) {
            int e = new ExifInterface(s).getAttributeInt(ExifInterface.TAG_ORIENTATION, 1);
            turn = e == ExifInterface.ORIENTATION_ROTATE_90 ? 90 : e == ExifInterface.ORIENTATION_ROTATE_180 ? 180 : e == ExifInterface.ORIENTATION_ROTATE_270 ? 270 : 0;
        } catch (Exception e) { Log.w("RoomWarsPick", "no turn"); }
        float f = Math.min(1f, 1600f / Math.max(b.getWidth(), b.getHeight()));
        Matrix m = new Matrix();
        m.postScale(f, f);
        m.postRotate(turn);
        b = Bitmap.createBitmap(b, 0, 0, b.getWidth(), b.getHeight(), m, true);
        File t = new File(out + ".part");
        try (FileOutputStream w = new FileOutputStream(t)) { b.compress(Bitmap.CompressFormat.JPEG, 93, w); }
        return t.renameTo(new File(out));
    }

    // an empty ".none" file tells the game that nothing was picked
    private void done(final boolean ok) {
        try { if (!ok) new File(out + ".none").createNewFile(); } catch (Exception e) { Log.w("RoomWarsPick", "flag"); }
        runOnUiThread(new Runnable() { @Override public void run() { finish(); } });
    }
}
