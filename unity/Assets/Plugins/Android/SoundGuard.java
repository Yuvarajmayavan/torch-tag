package com.yuvaraj.roomwars;

import android.app.Activity;
import android.app.Application;
import android.media.AudioTrack;
import android.os.Bundle;
import android.util.Log;
import java.lang.reflect.Field;

/**
 * When another app comes over the game, the engine ("UnityMain") waits until its sound thread has ended. On a very busy phone Android's sound
 * output can get stuck, and then the game waited for ever and stood still (found on a pretended phone after SEND THE FILE). This helper sees that
 * wait and tells the sound output to pause, which ends it; the engine starts the sound again when the game comes back.
 */
public final class SoundGuard {
    private static boolean on;
    private static volatile int turn;
    /** how often it had to help */
    private static volatile int helped;
    private SoundGuard() { }

    public static int helped() { return helped; }

    public static synchronized void watch(final Activity a) {
        if (on) return; on = true;
        a.getApplication().registerActivityLifecycleCallbacks(new Application.ActivityLifecycleCallbacks() {
            @Override public void onActivityPaused(Activity x) { if (x == a) look(); }
            @Override public void onActivityResumed(Activity x) { if (x == a) look(); }
            @Override public void onActivityCreated(Activity x, Bundle b) { }
            @Override public void onActivityStarted(Activity x) { }
            @Override public void onActivityStopped(Activity x) { }
            @Override public void onActivitySaveInstanceState(Activity x, Bundle b) { }
            @Override public void onActivityDestroyed(Activity x) { }
        });
    }

    // half a minute after every change: is the engine waiting for its sound? (looks at one thread twice a second, costs nothing)
    private static void look() {
        final int mine = ++turn;
        Thread t = new Thread(new Runnable() { @Override public void run() {
            try {
                Thread engine = find("UnityMain"); if (engine == null) return; int stuck = 0;
                for (int i = 0; i < 60 && mine == turn; i++) {
                    Thread.sleep(500); if (!waits(engine)) { stuck = 0; continue; } if (++stuck < 3) continue;
                    stuck = 0; Thread sound = find("FMODAudioDevice"); if (sound != null) free(sound);
                }
            } catch (Throwable e) { Log.i("Unity", "Room Wars: sound guard: " + e); }
        } }, "wd-soundguard"); t.setDaemon(true); t.start();
    }

    private static Thread find(String name) { for (Thread t : Thread.getAllStackTraces().keySet()) if (name.equals(t.getName())) return t; return null; }
    private static boolean waits(Thread t) { boolean join = false; for (StackTraceElement s : t.getStackTrace()) { if ("java.lang.Thread".equals(s.getClassName()) && "join".equals(s.getMethodName())) join = true; else if (join) return s.getClassName().startsWith("org.fmod."); } return false; }

    private static void free(Thread sound) throws Exception {
        Object device = null; for (Field f : Thread.class.getDeclaredFields()) if (f.getType() == Runnable.class) { f.setAccessible(true); device = f.get(sound); if (device != null) break; }
        if (device == null) { Log.i("Unity", "Room Wars: the sound is stuck, and its device was not found"); return; }
        for (Field f : device.getClass().getDeclaredFields()) if (f.getType() == AudioTrack.class) {
            f.setAccessible(true); AudioTrack k = (AudioTrack) f.get(device); if (k == null) continue;
            try { k.pause(); k.flush(); } catch (Throwable e) { Log.i("Unity", "Room Wars: sound: " + e); }
            helped++; Log.i("Unity", "Room Wars: the sound was stuck and is free again");
        }
    }
}
