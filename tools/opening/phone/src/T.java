package com.yuvaraj.filmcheck;

import android.app.Activity;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.os.Bundle;
import android.os.SystemClock;
import android.util.Log;
import android.view.MotionEvent;
import android.view.SurfaceHolder;
import android.view.SurfaceView;
import android.view.View;
import android.view.WindowManager;
import com.yuvaraj.roomwars.Opening;
import com.yuvaraj.roomwars.SoundGuard;

/** Stands in for the game: a picture that moves on its own surface, "loading" for a while, then the same light as the film's end, then the home screen. */
public final class T extends Activity implements SurfaceHolder.Callback {
    volatile boolean surface; volatile float light = 0; volatile boolean home; SurfaceView v; static volatile int shown;
    static void say(String s) { Log.i("Unity", "film check: " + s); }

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        if (android.os.Build.VERSION.SDK_INT >= 28) getWindow().getAttributes().layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES;
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_FULLSCREEN | View.SYSTEM_UI_FLAG_LAYOUT_STABLE | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN);
        v = new SurfaceView(this); v.getHolder().addCallback(this); setContentView(v); v.setOnTouchListener(new View.OnTouchListener() { @Override public boolean onTouch(View x, MotionEvent e) { if (e.getActionMasked() == MotionEvent.ACTION_DOWN) say("the game was touched"); return true; } });
        SoundGuard.watch(this); final int load = getIntent().getIntExtra("load", 9000); final boolean sound = getIntent().getBooleanExtra("sound", false);
        new Thread(new Runnable() { @Override public void run() { game(load); } }, "game").start();
        if (sound) new Thread(new Runnable() { @Override public void run() { engine(); } }, "UnityMain").start();
    }

    // the engine's side of the film (Opening.cs and Game.Boot)
    void game(int load) {
        try {
            Thread.sleep(700); long t0 = SystemClock.uptimeMillis(); Opening.play(this, "opening.mp4", "opening_light.mp4", getIntent().getBooleanExtra("light", false), 6500, 7420, .8f); int was = -1; boolean told = false;
            while (true) {
                long t = SystemClock.uptimeMillis() - t0; int s = Opening.state(); if (s != was) { say("state " + s + " at " + t + " ms; " + Opening.tell()); was = s; } Opening.part(Math.min(1, t / (float) load));
                if (!told && t > load) { told = true; Opening.ready(); say("loaded at " + t + " ms"); }
                if (told && s >= 4) break; if (t > 60000) { say("NOT over after a minute"); break; } Thread.sleep(8);
            }
            light = 1; home = true; say("slow " + Opening.slow()); Thread.sleep(180); Opening.close(); say("closed; " + Opening.tell()); long c = SystemClock.uptimeMillis(); while (light > 0) { light = Math.max(0, 1 - (SystemClock.uptimeMillis() - c) / 1100f); Thread.sleep(8); } say("home");
        } catch (Throwable e) { say("NOT working: " + e); }
    }

    // the engine's sound: stops when another app comes, and waits for its thread
    static volatile boolean front = true; org.fmod.FMODAudioDevice device;
    @Override protected void onPause() { super.onPause(); front = false; }
    @Override protected void onResume() { super.onResume(); front = true; }
    void engine() {
        try { while (true) { device = new org.fmod.FMODAudioDevice(); device.start(); while (front) Thread.sleep(20); say("sound: stop"); long t = SystemClock.uptimeMillis(); device.stop(); long d = SystemClock.uptimeMillis() - t; say("sound: " + (d > 7000 ? "NOT free" : "free") + " after " + d + " ms, helped " + SoundGuard.helped()); while (!front) Thread.sleep(20); } } catch (Throwable e) { say("sound NOT working: " + e); }
    }

    @Override public void surfaceCreated(SurfaceHolder h) {
        surface = true; new Thread(new Runnable() { @Override public void run() {
            Paint p = new Paint(Paint.ANTI_ALIAS_FLAG); p.setTextSize(60);
            while (surface) {
                Canvas c; try { c = v.getHolder().lockCanvas(); } catch (Throwable e) { c = null; } if (c == null) { SystemClock.sleep(30); continue; } float t = SystemClock.uptimeMillis() * .001f, w = c.getWidth(), h2 = c.getHeight();
                c.drawColor(home ? Color.rgb(30, 60, 110) : Color.rgb(160, 0, 160)); p.setColor(Color.WHITE); p.setAlpha(255); c.drawCircle(w * (.5f + .3f * (float) Math.cos(t * 2)), h2 * (.5f + .3f * (float) Math.sin(t * 2)), 40, p); c.drawText(home ? "HOME" : "GAME UNDER THE FILM", 60, 120, p);
                if (light > 0) { p.setColor(Color.rgb(255, 244, 220)); p.setAlpha((int) (light * 255)); c.drawRect(0, 0, w, h2, p); }
                try { v.getHolder().unlockCanvasAndPost(c); } catch (Throwable e) { say("draw: " + e); } shown++; SystemClock.sleep(12);
            }
        } }, "draw").start();
    }
    @Override public void surfaceChanged(SurfaceHolder h, int f, int w, int hh) { }
    @Override public void surfaceDestroyed(SurfaceHolder h) { surface = false; }
}
