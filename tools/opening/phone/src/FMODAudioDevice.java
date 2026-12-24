package org.fmod;

import android.media.AudioFormat;
import android.media.AudioManager;
import android.media.AudioTrack;

/** The engine's sound thread, built the same way, with an output that takes far too long: it writes 25 seconds of silence in one go. */
public class FMODAudioDevice implements Runnable {
    private volatile Thread a; private volatile boolean b; private AudioTrack c;
    public synchronized void start() { if (a != null) stop(); a = new Thread(this, "FMODAudioDevice"); b = true; a.start(); }
    public synchronized void stop() { while (a != null) { b = false; try { a.join(); a = null; } catch (InterruptedException e) { /* again */ } } }
    @Override public void run() {
        int n = AudioTrack.getMinBufferSize(24000, AudioFormat.CHANNEL_OUT_STEREO, AudioFormat.ENCODING_PCM_16BIT); c = new AudioTrack(AudioManager.STREAM_MUSIC, 24000, AudioFormat.CHANNEL_OUT_STEREO, AudioFormat.ENCODING_PCM_16BIT, n, AudioTrack.MODE_STREAM);
        byte[] x = new byte[24000 * 4 * 25]; c.play(); while (b) { int w = c.write(x, 0, x.length); if (w <= 0) android.os.SystemClock.sleep(5); } try { c.stop(); } catch (Throwable e) { android.util.Log.i("Unity", "film check: stop: " + e); } c.release(); c = null;
    }
}
