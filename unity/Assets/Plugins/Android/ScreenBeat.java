package com.yuvaraj.roomwars;

import android.app.Activity;
import android.view.Display;
import android.view.Window;
import android.view.WindowManager;

/**
 * How many pictures a second the phone's screen can show, and the wish for one of these beats (Pace.cs decides which).
 */
public final class ScreenBeat {
    private ScreenBeat() { }

    /** "number:pictures a second" of every beat the screen has at its present size, the running one first. */
    public static String list(Activity a) {
        Display d = a.getWindowManager().getDefaultDisplay();
        Display.Mode now = d.getMode();
        StringBuilder s = new StringBuilder();
        s.append(now.getModeId()).append(':').append(now.getRefreshRate());
        for (Display.Mode m : d.getSupportedModes())
            if (m.getModeId() != now.getModeId() && m.getPhysicalWidth() == now.getPhysicalWidth() && m.getPhysicalHeight() == now.getPhysicalHeight())
                s.append(' ').append(m.getModeId()).append(':').append(m.getRefreshRate());
        return s.toString();
    }

    /** What the screen runs at right now. */
    public static float now(Activity a) {
        return a.getWindowManager().getDefaultDisplay().getMode().getRefreshRate();
    }

    /** Asks for a beat by its number; 0 takes the wish back. The player's own limit in Android's settings still counts. */
    public static void ask(final Activity a, final int mode) {
        a.runOnUiThread(new Runnable() {
            @Override public void run() {
                Window w = a.getWindow();
                if (w == null) return;
                WindowManager.LayoutParams p = w.getAttributes();
                if (p.preferredDisplayModeId == mode) return;
                p.preferredDisplayModeId = mode;
                w.setAttributes(p);
            }
        });
    }
}
