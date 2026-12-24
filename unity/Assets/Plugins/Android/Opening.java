package com.yuvaraj.roomwars;

import android.app.Activity;
import android.app.Application;
import android.content.res.AssetFileDescriptor;
import android.graphics.Color;
import android.graphics.Typeface;
import android.media.AudioAttributes;
import android.media.MediaCodecInfo;
import android.media.MediaCodecList;
import android.media.MediaFormat;
import android.media.MediaPlayer;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.PersistableBundle;
import android.os.SystemClock;
import android.util.Log;
import android.util.Range;
import android.view.Gravity;
import android.view.MotionEvent;
import android.view.SurfaceHolder;
import android.view.SurfaceView;
import android.view.View;
import android.view.ViewGroup;
import android.widget.FrameLayout;
import android.widget.TextView;

/**
 * The opening film. It lies over the game while the game loads underneath: Android plays it by itself, so it stays smooth however busy the
 * game is. When the game is not ready yet, the film stands still at the name; when it is ready, one tap ends the film. Opening.cs talks to it.
 * There are two copies of the film: 60 pictures a second, and a light one (30, smaller) for phones whose film player cannot keep up.
 */
public final class Opening {
    /** 0 nothing, 1 plays, 2 waits at the name, 3 flies through the door, 4 nothing but light: the game may show itself, 5 over */
    private static volatile int state;
    private static volatile boolean ready;
    private static volatile String tell = "";
    private static volatile boolean slow;
    private static final Handler main = new Handler(Looper.getMainLooper());
    private static final int LIGHT = Color.rgb(255, 244, 220);
    private static Activity act;
    private static FrameLayout box;
    private static SurfaceView view;
    private static View dark, glow, bar;
    private static TextView hint;
    private static MediaPlayer player;
    private static boolean prepared, surface, away, running, done;
    private static int hold, white;
    private static float volume, now = -1, part;
    private static long asked, first;
    private static Application.ActivityLifecycleCallbacks eyes;

    private Opening() { }

    public static int state() { return state; }
    public static String tell() { return tell; }
    public static void ready() { ready = true; }
    /** the phone left out too many pictures of the big film: next time the light one */
    public static boolean slow() { return slow; }
    public static void part(float p) { part = p; }

    /** Starts the film (a file in the app's assets; small: its light copy, taken when light is set or the phone cannot show the big one). hold: here it waits when the game is not ready; white: from here on there is only light. */
    public static void play(final Activity a, final String asset, final String small, final boolean light, final int holdAt, final int whiteAt, final float loud) {
        state = 1; ready = false; asked = SystemClock.uptimeMillis();
        main.post(new Runnable() { @Override public void run() { try { big = !light && can(1920, 864, 60); if (light) with = "what was learnt last time"; begin(a, big ? asset : small, holdAt, whiteAt, loud); } catch (Throwable t) { fail(String.valueOf(t)); } } });
    }

    private static boolean big; private static String with = "";
    // what the phone itself says about its film player
    private static boolean can(int w, int h, int fps) {
        try {
            MediaCodecList l = new MediaCodecList(MediaCodecList.REGULAR_CODECS); String name = l.findDecoderForFormat(MediaFormat.createVideoFormat("video/avc", w, h)); with = String.valueOf(name); if (name == null) return false;
            for (MediaCodecInfo i : l.getCodecInfos()) if (name.equals(i.getName())) {
                if (Build.VERSION.SDK_INT >= 29 ? i.isSoftwareOnly() : name.startsWith("OMX.google.") || name.startsWith("c2.android.")) return false;
                MediaCodecInfo.VideoCapabilities v = i.getCapabilitiesForType("video/avc").getVideoCapabilities(); Range<Double> r = Build.VERSION.SDK_INT >= 23 ? v.getAchievableFrameRatesFor(w, h) : null; if (r != null) with += " " + Math.round(r.getUpper()) + "/s";
                return v.areSizeAndRateSupported(w, h, fps) && (r == null || r.getUpper() >= fps);
            }
        } catch (Throwable t) { Log.i("Unity", "Room Wars: opening: " + t); }
        return false;
    }

    private static void begin(Activity a, String asset, int holdAt, int whiteAt, float loud) throws Exception {
        act = a; hold = holdAt; white = whiteAt; volume = loud;
        box = new FrameLayout(a); box.setBackgroundColor(Color.BLACK); box.setClickable(true);
        box.setOnTouchListener(new View.OnTouchListener() { @Override public boolean onTouch(View v, MotionEvent e) { if (e.getActionMasked() == MotionEvent.ACTION_DOWN) skip(); return true; } });
        view = new SurfaceView(a); view.setZOrderMediaOverlay(true); box.addView(view, new FrameLayout.LayoutParams(-1, -1, Gravity.CENTER));
        float d = a.getResources().getDisplayMetrics().density;
        FrameLayout.LayoutParams bp = new FrameLayout.LayoutParams((int) (210 * d), Math.max(2, (int) (2 * d)), Gravity.BOTTOM | Gravity.CENTER_HORIZONTAL); bp.bottomMargin = (int) (26 * d);
        bar = new View(a); bar.setBackgroundColor(Color.rgb(255, 176, 60)); bar.setPivotX(0); bar.setScaleX(0); bar.setAlpha(0); box.addView(bar, bp);
        hint = new TextView(a); hint.setText("TAP TO SKIP"); hint.setTextColor(Color.argb(200, 255, 236, 205)); hint.setTextSize(12); hint.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL)); hint.setLetterSpacing(.12f); hint.setAlpha(0);
        FrameLayout.LayoutParams hp = new FrameLayout.LayoutParams(-2, -2, Gravity.BOTTOM | Gravity.END); hp.rightMargin = (int) (34 * d); hp.bottomMargin = (int) (20 * d); box.addView(hint, hp);
        dark = new View(a); dark.setBackgroundColor(Color.BLACK); box.addView(dark, new FrameLayout.LayoutParams(-1, -1));
        glow = new View(a); glow.setBackgroundColor(LIGHT); glow.setAlpha(0); box.addView(glow, new FrameLayout.LayoutParams(-1, -1));

        player = new MediaPlayer();
        player.setAudioAttributes(new AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_GAME).setContentType(AudioAttributes.CONTENT_TYPE_MOVIE).build());
        AssetFileDescriptor f = a.getAssets().openFd(asset); try { player.setDataSource(f.getFileDescriptor(), f.getStartOffset(), f.getLength()); } finally { f.close(); }
        player.setVolume(loud, loud); now = loud;
        player.setOnPreparedListener(new MediaPlayer.OnPreparedListener() { @Override public void onPrepared(MediaPlayer p) { prepared = true; fit(); go(); } });
        player.setOnErrorListener(new MediaPlayer.OnErrorListener() { @Override public boolean onError(MediaPlayer p, int what, int extra) { fail("player " + what + " " + extra); return true; } });
        player.setOnInfoListener(new MediaPlayer.OnInfoListener() { @Override public boolean onInfo(MediaPlayer p, int what, int extra) { if (what == MediaPlayer.MEDIA_INFO_VIDEO_RENDERING_START) lit(); if (what == MediaPlayer.MEDIA_INFO_VIDEO_TRACK_LAGGING) slow = big; return false; } });
        player.setOnCompletionListener(new MediaPlayer.OnCompletionListener() { @Override public void onCompletion(MediaPlayer p) { done = true; if (state > 0 && state < 4) state = 4; if (box == null) free(); } });
        view.getHolder().addCallback(new SurfaceHolder.Callback() {
            @Override public void surfaceCreated(SurfaceHolder h) { surface = true; try { if (player != null) player.setDisplay(h); } catch (Throwable t) { fail(String.valueOf(t)); return; } go(); }
            @Override public void surfaceChanged(SurfaceHolder h, int format, int w, int hh) { }
            @Override public void surfaceDestroyed(SurfaceHolder h) { surface = false; try { if (player != null) player.setDisplay(null); } catch (Throwable t) { Log.i("Unity", "Room Wars: opening: " + t); } }
        });
        eyes = new Application.ActivityLifecycleCallbacks() {
            @Override public void onActivityPaused(Activity x) { if (x != act) return; away = true; try { if (player != null && player.isPlaying()) player.pause(); } catch (Throwable t) { Log.i("Unity", "Room Wars: opening: " + t); } }
            @Override public void onActivityResumed(Activity x) { if (x != act) return; away = false; go(); }
            @Override public void onActivityCreated(Activity x, Bundle b) { }
            @Override public void onActivityStarted(Activity x) { }
            @Override public void onActivityStopped(Activity x) { }
            @Override public void onActivitySaveInstanceState(Activity x, Bundle b) { }
            @Override public void onActivityDestroyed(Activity x) { if (x == act) { state = 5; free(); } }
        };
        a.getApplication().registerActivityLifecycleCallbacks(eyes);
        a.addContentView(box, new ViewGroup.LayoutParams(-1, -1));
        box.addOnLayoutChangeListener(new View.OnLayoutChangeListener() { @Override public void onLayoutChange(View v, int l, int t, int r, int b, int ol, int ot, int or, int ob) { if (r - l != or - ol || b - t != ob - ot) main.post(new Runnable() { @Override public void run() { fit(); } }); } });
        player.prepareAsync();
        // a phone that cannot show it does not keep anybody waiting
        main.postDelayed(new Runnable() { @Override public void run() { if (state == 1 && first == 0 && !away) { tell = "no picture after 6 s"; quit(); } } }, 6000);
    }

    // the film fills the screen, whatever its shape is; what does not fit is cut off at the edges
    private static void fit() {
        if (player == null || view == null || box == null || !prepared) return; int w = player.getVideoWidth(), h = player.getVideoHeight(), W = box.getWidth(), H = box.getHeight(); if (w <= 0 || h <= 0 || W <= 0 || H <= 0) return;
        float s = Math.max(W / (float) w, H / (float) h); FrameLayout.LayoutParams p = (FrameLayout.LayoutParams) view.getLayoutParams(); int nw = Math.round(w * s), nh = Math.round(h * s); if (p.width == nw && p.height == nh) return; p.width = nw; p.height = nh; view.setLayoutParams(p);
    }

    private static void go() {
        if (!prepared || !surface || away || player == null || done || state == 2) return;
        try { player.start(); } catch (Throwable t) { fail(String.valueOf(t)); return; }
        if (!running) { running = true; main.post(beat); }
    }
    private static void lit() { if (first != 0) return; first = SystemClock.uptimeMillis(); tell = (big ? "60 a second" : "light copy") + " with " + with + ", first picture after " + (first - asked) + " ms"; if (dark != null) dark.setVisibility(View.GONE); }
    private static void loud(float v) { if (player != null && Math.abs(v - now) > .004f) { now = v; player.setVolume(v, v); } }

    private static final Runnable beat = new Runnable() {
        @Override public void run() {
            if (state <= 0 || state > 3 || player == null) return;
            try {
                int at = player.getCurrentPosition(); if (first == 0 && at > 400) lit();
                if (state == 1) {
                    if (!ready && at > hold - 260) { loud(volume * Math.max(0, (hold - at) / 260f)); if (at >= hold - 12) { state = 2; player.pause(); tell += ", waits at the name"; } }
                    else { loud(volume); if (at >= hold) state = 3; }
                }
                if (state == 2 && ready) { state = 3; loud(volume); if (!away) player.start(); }
                if (state == 3 && at >= white) { count(); tell += ", over after " + (SystemClock.uptimeMillis() - asked) + " ms"; state = 4; }
                if (state == 2) { bar.setAlpha(Math.min(1, bar.getAlpha() + .06f)); bar.setScaleX(Math.max(bar.getScaleX(), Math.min(1, part))); } else if (bar.getAlpha() > 0) bar.setAlpha(Math.max(0, bar.getAlpha() - .1f));
                float want = ready && state < 3 && first != 0 ? .85f : 0; float a = hint.getAlpha(); if (a != want) hint.setAlpha(a < want ? Math.min(want, a + .03f) : Math.max(want, a - .08f));
            } catch (Throwable t) { fail(String.valueOf(t)); return; }
            main.postDelayed(this, 16);
        }
    };

    // how many pictures were shown, how many came too late
    private static void count() {
        if (Build.VERSION.SDK_INT < 26 || player == null) return;
        try { PersistableBundle m = player.getMetrics(); if (m == null) return; long n = m.getLong(MediaPlayer.MetricsConstants.FRAMES, 0), d = m.getLong(MediaPlayer.MetricsConstants.FRAMES_DROPPED, 0); tell += ", " + n + " pictures, " + d + " left out"; if (big && n > 60 && d * 4 > n) slow = true; } catch (Throwable t) { Log.i("Unity", "Room Wars: opening: " + t); }
    }

    private static void skip() {
        if (!ready || state < 1 || state > 2) return; count(); tell += ", skipped"; state = 3; main.removeCallbacks(beat); final long t0 = SystemClock.uptimeMillis();
        main.post(new Runnable() { @Override public void run() {
            float u = Math.min(1, (SystemClock.uptimeMillis() - t0) / 170f); if (glow != null) glow.setAlpha(u); if (u >= 1 && state < 4) state = 4; float v = Math.min(1, (SystemClock.uptimeMillis() - t0) / 420f); try { loud(volume * (1 - v)); if (v >= 1) { done = true; if (player != null) player.pause(); if (box == null) free(); return; } } catch (Throwable t) { done = true; return; } main.postDelayed(this, 16);
        } });
    }

    /** The game shows the same light now, so the film can go. Its last sound rings on. */
    public static void close() { main.post(new Runnable() { @Override public void run() { state = 5; if (box != null && box.getParent() != null) ((ViewGroup) box.getParent()).removeView(box); box = null; view = null; dark = glow = bar = null; hint = null; if (done) free(); else main.postDelayed(new Runnable() { @Override public void run() { free(); } }, 6000); } }); }

    private static void fail(String why) { tell = "NOT shown: " + why; quit(); }
    private static void quit() { Log.i("Unity", "Room Wars: opening: " + tell); state = 5; done = true; if (box != null && box.getParent() != null) ((ViewGroup) box.getParent()).removeView(box); box = null; view = null; dark = glow = bar = null; hint = null; free(); }
    private static void free() { MediaPlayer p = player; player = null; if (p != null) try { p.release(); } catch (Throwable t) { Log.i("Unity", "Room Wars: opening: " + t); } if (eyes != null && act != null) act.getApplication().unregisterActivityLifecycleCallbacks(eyes); eyes = null; act = null; }
}
