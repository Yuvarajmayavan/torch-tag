package com.yuvaraj.roomwars;

import android.app.Activity;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.util.Base64;
import android.util.Log;
import android.view.View;
import android.view.Window;
import android.view.WindowManager;
import android.webkit.JavascriptInterface;
import android.webkit.RenderProcessGoneDetail;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.Toast;
import java.io.BufferedReader;
import java.io.ByteArrayInputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.InputStreamReader;
import java.util.HashMap;
import java.util.Map;
import org.json.JSONObject;

/**
 * Gun Studio inside Room Wars. The page (github.com/Yuvarajmayavan/gun-studio) is packed in the app, or a newer copy that
 * arrived with a live update is used; it works without internet and can open nothing else. EQUIP hands the finished gun
 * over as a GLB model plus a small card (name, hand position, parts); both are written to the game's "myguns" folder and
 * this screen closes. MyGuns.cs picks them up. A separate screen, because Unity's own one can't show a 3D web page.
 */
public class StudioActivity extends Activity {
    private static final String HOST = "appassets.androidplatform.net", ROOT = "/studio/", TAG = "RoomWarsStudio";
    private static final int MAX = 48 * 1024 * 1024;
    private WebView web;
    private File out, live;
    private String start = "";

    @Override protected void onCreate(Bundle saved) {
        super.onCreate(saved);
        requestWindowFeature(Window.FEATURE_NO_TITLE);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_FULLSCREEN | WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        if (Build.VERSION.SDK_INT >= 28) {
            WindowManager.LayoutParams lp = getWindow().getAttributes();
            lp.layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES;
            getWindow().setAttributes(lp);
        }
        String o = getIntent().getStringExtra("out"), l = getIntent().getStringExtra("live"), s = getIntent().getStringExtra("start");
        if (o == null) { finish(); return; }
        out = new File(o); out.mkdirs();
        if (s != null) start = s;
        // the copy that came with a live update wins only if it is newer than the one packed in this app
        if (l != null && l.length() > 0) {
            File d = new File(l);
            if (new File(d, "index.html").isFile() && version(d) > version(null)) live = d;
        }
        try {
            web = new WebView(this);
            web.setBackgroundColor(0xff33183c);
            web.setOverScrollMode(View.OVER_SCROLL_NEVER);
            WebSettings ws = web.getSettings();
            ws.setJavaScriptEnabled(true);
            ws.setDomStorageEnabled(true);          // builds saved in Gun Studio stay on the phone
            ws.setAllowFileAccess(false);
            ws.setAllowContentAccess(false);
            ws.setTextZoom(100);
            web.addJavascriptInterface(new Bridge(), "RoomWars");
            web.setWebViewClient(new Pages());
            setContentView(web);
            web.loadUrl("https://" + HOST + ROOT + "index.html");
        } catch (Throwable e) {
            Log.e(TAG, "no web view", e);
            Toast.makeText(this, "Gun Studio needs Android System WebView. Update it in the Play Store.", Toast.LENGTH_LONG).show();
            finish();
        }
    }

    private long version(File dir) {
        try {
            InputStream in = dir != null ? new FileInputStream(new File(dir, "version.txt")) : getAssets().open("gunstudio/version.txt");
            BufferedReader r = new BufferedReader(new InputStreamReader(in, "UTF-8"));
            try { return Long.parseLong(r.readLine().trim()); } finally { r.close(); }
        } catch (Exception e) { return 0; }
    }

    private void hideBars() {
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY | View.SYSTEM_UI_FLAG_FULLSCREEN | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION
            | View.SYSTEM_UI_FLAG_LAYOUT_STABLE | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION);
    }
    @Override public void onWindowFocusChanged(boolean has) { super.onWindowFocusChanged(has); if (has) hideBars(); }
    @Override protected void onPause() { super.onPause(); if (web != null) web.onPause(); }
    @Override protected void onResume() { super.onResume(); if (web != null) web.onResume(); }
    @Override protected void onDestroy() {
        if (web != null) { web.removeJavascriptInterface("RoomWars"); web.destroy(); web = null; }
        super.onDestroy();
    }

    /** Serves the page's own files and nothing else. */
    private class Pages extends WebViewClient {
        private WebResourceResponse none() { return new WebResourceResponse("text/plain", "utf-8", 404, "Not found", new HashMap<String, String>(), new ByteArrayInputStream(new byte[0])); }

        @Override public WebResourceResponse shouldInterceptRequest(WebView v, WebResourceRequest rq) {
            Uri u = rq.getUrl(); String scheme = u.getScheme(), path = u.getPath();
            if ("data".equals(scheme) || "blob".equals(scheme)) return null;
            if (!"https".equals(scheme) || !HOST.equals(u.getHost()) || path == null || !path.startsWith(ROOT) || path.contains("..")) return none();
            String name = path.substring(ROOT.length()); if (name.length() == 0) name = "index.html";
            try {
                InputStream in = live != null ? new FileInputStream(new File(live, name)) : getAssets().open("gunstudio/" + name);
                Map<String, String> h = new HashMap<String, String>(); h.put("Cache-Control", "no-store");
                String type = type(name);
                return new WebResourceResponse(type, type.startsWith("text") ? "utf-8" : null, 200, "OK", h, in);
            } catch (Exception e) { return none(); }
        }
        private String type(String n) {
            if (n.endsWith(".html")) return "text/html";
            if (n.endsWith(".js")) return "text/javascript";
            if (n.endsWith(".css")) return "text/css";
            if (n.endsWith(".json")) return "application/json";
            if (n.endsWith(".woff2")) return "font/woff2";
            if (n.endsWith(".svg")) return "image/svg+xml";
            if (n.endsWith(".png")) return "image/png";
            if (n.endsWith(".jpg")) return "image/jpeg";
            if (n.endsWith(".glb")) return "model/gltf-binary";
            return "application/octet-stream";
        }
        @Override public boolean shouldOverrideUrlLoading(WebView v, WebResourceRequest rq) { return !HOST.equals(rq.getUrl().getHost()); }
        @Override public boolean onRenderProcessGone(WebView v, RenderProcessGoneDetail d) {
            Toast.makeText(StudioActivity.this, "Gun Studio ran out of memory. Your last build is kept.", Toast.LENGTH_LONG).show();
            web = null; v.destroy(); finish(); return true;
        }
    }

    /** What the page can call as window.RoomWars. */
    private class Bridge {
        private JSONObject card; private FileOutputStream f; private File tmp; private int want, got;

        @JavascriptInterface public String start() { return start; }
        @JavascriptInterface public void close() { runOnUiThread(new Runnable() { public void run() { StudioActivity.this.finish(); } }); }

        @JavascriptInterface public synchronized boolean begin(String json, int length) {
            try {
                stop();
                if (length <= 0 || length > MAX) return false;
                card = new JSONObject(json); want = length; got = 0;
                tmp = new File(out, "incoming.part"); f = new FileOutputStream(tmp);
                return true;
            } catch (Exception e) { Log.e(TAG, "begin", e); stop(); return false; }
        }
        // pieces of base64, each a multiple of 4 characters long (except the last)
        @JavascriptInterface public synchronized boolean chunk(String s) {
            try {
                if (f == null || got + s.length() > want) return false;
                f.write(Base64.decode(s, Base64.DEFAULT)); got += s.length(); return true;
            } catch (Exception e) { Log.e(TAG, "chunk", e); stop(); return false; }
        }
        @JavascriptInterface public synchronized boolean finish() {
            try {
                if (f == null || got != want) return false;
                f.getFD().sync(); f.close(); f = null;
                String id = card.optString("id");
                if (!id.matches("[a-z0-9]{3,20}")) id = "g" + Long.toString(System.currentTimeMillis(), 36);
                card.put("id", id);
                File glb = new File(out, id + ".glb"); glb.delete();
                if (!tmp.renameTo(glb)) return false;
                write(new File(out, id + ".json"), card.toString());
                write(new File(out, "equip.txt"), id);
                close(); return true;
            } catch (Exception e) { Log.e(TAG, "finish", e); stop(); return false; }
        }
        private void write(File to, String text) throws Exception {
            File t = new File(to.getPath() + ".part"); FileOutputStream o = new FileOutputStream(t);
            try { o.write(text.getBytes("UTF-8")); o.getFD().sync(); } finally { o.close(); }
            to.delete(); if (!t.renameTo(to)) throw new Exception("rename " + to);
        }
        private void stop() { try { if (f != null) f.close(); } catch (Exception e) { } f = null; }
    }
}
