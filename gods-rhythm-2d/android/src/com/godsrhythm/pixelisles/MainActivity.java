package com.godsrhythm.pixelisles;

import android.app.Activity;
import android.content.Context;
import android.content.res.AssetManager;
import android.media.AudioManager;
import android.os.Build;
import android.os.Bundle;
import android.os.SystemClock;
import android.os.VibrationEffect;
import android.os.Vibrator;
import android.view.InputDevice;
import android.view.KeyEvent;
import android.view.MotionEvent;
import android.view.View;
import android.view.WindowInsets;
import android.view.WindowInsetsController;
import android.view.WindowManager;
import android.webkit.JavascriptInterface;
import android.webkit.RenderProcessGoneDetail;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import java.io.IOException;
import java.io.InputStream;
import java.util.HashMap;
import java.util.Locale;
import java.util.Map;

/** The whole game lives in the app's own files; nothing is fetched from the internet. */
public class MainActivity extends Activity {
  static final String HOST = "game.pixelisles.invalid";
  static final Pad PAD = new Pad();
  private WebView web;
  private long backAt;

  @Override protected void onCreate(Bundle b) {
    super.onCreate(b);
    getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
    setVolumeControlStream(AudioManager.STREAM_MUSIC);
    start();
  }

  void start() {
    web = new WebView(this);
    web.setBackgroundColor(0xFF05070F);
    web.setOverScrollMode(View.OVER_SCROLL_NEVER);
    web.setVerticalScrollBarEnabled(false);
    web.setHorizontalScrollBarEnabled(false);
    web.setHapticFeedbackEnabled(false);
    web.setLongClickable(false);
    WebSettings s = web.getSettings();
    s.setJavaScriptEnabled(true);
    s.setDomStorageEnabled(true);
    s.setMediaPlaybackRequiresUserGesture(false);
    s.setTextZoom(100);
    s.setSupportZoom(false);
    s.setAllowFileAccess(false);
    s.setAllowContentAccess(false);
    s.setGeolocationEnabled(false);
    web.addJavascriptInterface(new Bridge(this), "Droid");
    web.setWebViewClient(new Files(this));
    setContentView(web);
    web.requestFocus();
    web.loadUrl("https://" + HOST + "/index.html");
    hideBars();
  }

  void hideBars() {
    if (Build.VERSION.SDK_INT >= 30) {
      getWindow().setDecorFitsSystemWindows(false);
      WindowInsetsController c = getWindow().getInsetsController();
      if (c != null) { c.hide(WindowInsets.Type.systemBars()); c.setSystemBarsBehavior(WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE); }
    } else {
      getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY | View.SYSTEM_UI_FLAG_FULLSCREEN | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_LAYOUT_STABLE);
    }
  }

  @Override public void onWindowFocusChanged(boolean f) { super.onWindowFocusChanged(f); if (f) hideBars(); }
  @Override protected void onPause() { super.onPause(); PAD.rest(); web.onPause(); }
  @Override protected void onResume() { super.onResume(); web.onResume(); hideBars(); }
  @Override protected void onDestroy() { web.destroy(); super.onDestroy(); }

  // ---- controller: read here, so that B never counts as the phone's Back
  @Override public boolean dispatchKeyEvent(KeyEvent e) {
    int src = e.getSource();
    boolean pad = (src & InputDevice.SOURCE_GAMEPAD) == InputDevice.SOURCE_GAMEPAD || (src & InputDevice.SOURCE_JOYSTICK) == InputDevice.SOURCE_JOYSTICK || KeyEvent.isGamepadButton(e.getKeyCode());
    if (pad && PAD.key(e)) return true;
    if (e.getKeyCode() == KeyEvent.KEYCODE_BACK) {
      if (e.getAction() == KeyEvent.ACTION_UP) back();
      return true;
    }
    return super.dispatchKeyEvent(e);
  }

  @Override public boolean dispatchGenericMotionEvent(MotionEvent e) {
    if ((e.getSource() & InputDevice.SOURCE_JOYSTICK) == InputDevice.SOURCE_JOYSTICK && e.getActionMasked() == MotionEvent.ACTION_MOVE) { PAD.move(e); return true; }
    return super.dispatchGenericMotionEvent(e);
  }

  void back() {
    long now = SystemClock.uptimeMillis();
    if (now - backAt < 700) { finish(); return; }
    backAt = now;
    web.evaluateJavascript("window.onAndroidBack&&onAndroidBack()", null);
  }

  /** Buttons and sticks in the order the game expects. */
  static class Pad {
    final float[] b = new float[17];
    final float[] a = new float[4];
    String name = "";
    int dev = -1;

    Pad() { }

    static int slot(int k) {
      switch (k) {
        case KeyEvent.KEYCODE_BUTTON_A: case KeyEvent.KEYCODE_BUTTON_1: return 0;
        case KeyEvent.KEYCODE_BUTTON_B: case KeyEvent.KEYCODE_BUTTON_2: case KeyEvent.KEYCODE_BACK: return 1;
        case KeyEvent.KEYCODE_BUTTON_X: case KeyEvent.KEYCODE_BUTTON_3: return 2;
        case KeyEvent.KEYCODE_BUTTON_Y: case KeyEvent.KEYCODE_BUTTON_4: return 3;
        case KeyEvent.KEYCODE_BUTTON_L1: case KeyEvent.KEYCODE_BUTTON_5: return 4;
        case KeyEvent.KEYCODE_BUTTON_R1: case KeyEvent.KEYCODE_BUTTON_6: return 5;
        case KeyEvent.KEYCODE_BUTTON_L2: case KeyEvent.KEYCODE_BUTTON_7: return 6;
        case KeyEvent.KEYCODE_BUTTON_R2: case KeyEvent.KEYCODE_BUTTON_8: return 7;
        case KeyEvent.KEYCODE_BUTTON_SELECT: case KeyEvent.KEYCODE_BUTTON_9: return 8;
        case KeyEvent.KEYCODE_BUTTON_START: case KeyEvent.KEYCODE_BUTTON_10: case KeyEvent.KEYCODE_MENU: return 9;
        case KeyEvent.KEYCODE_BUTTON_THUMBL: case KeyEvent.KEYCODE_BUTTON_11: return 10;
        case KeyEvent.KEYCODE_BUTTON_THUMBR: case KeyEvent.KEYCODE_BUTTON_12: return 11;
        case KeyEvent.KEYCODE_DPAD_UP: return 12;
        case KeyEvent.KEYCODE_DPAD_DOWN: return 13;
        case KeyEvent.KEYCODE_DPAD_LEFT: return 14;
        case KeyEvent.KEYCODE_DPAD_RIGHT: return 15;
        case KeyEvent.KEYCODE_BUTTON_MODE: return 16;
        default: return -1;
      }
    }

    synchronized void who(InputDevice d) { if (d != null && d.getId() != dev) { dev = d.getId(); String n = d.getName(); name = n == null ? "Controller" : n.replace('|', ' '); } }

    synchronized boolean key(KeyEvent e) {
      int i = slot(e.getKeyCode());
      if (i < 0) return false;
      who(e.getDevice());
      b[i] = e.getAction() == KeyEvent.ACTION_UP ? 0f : 1f;
      return true;
    }

    static float ax(MotionEvent e, int k) { InputDevice d = e.getDevice(); InputDevice.MotionRange r = d == null ? null : d.getMotionRange(k, e.getSource()); float v = e.getAxisValue(k); return r != null && Math.abs(v) <= r.getFlat() ? 0f : v; }
    static boolean has(MotionEvent e, int k) { InputDevice d = e.getDevice(); return d != null && d.getMotionRange(k, e.getSource()) != null; }

    synchronized void move(MotionEvent e) {
      who(e.getDevice());
      a[0] = ax(e, MotionEvent.AXIS_X);
      a[1] = ax(e, MotionEvent.AXIS_Y);
      boolean z = has(e, MotionEvent.AXIS_Z) && has(e, MotionEvent.AXIS_RZ);
      a[2] = ax(e, z ? MotionEvent.AXIS_Z : MotionEvent.AXIS_RX);
      a[3] = ax(e, z ? MotionEvent.AXIS_RZ : MotionEvent.AXIS_RY);
      float hx = e.getAxisValue(MotionEvent.AXIS_HAT_X), hy = e.getAxisValue(MotionEvent.AXIS_HAT_Y);
      if (has(e, MotionEvent.AXIS_HAT_X)) { b[14] = hx < -.5f ? 1f : 0f; b[15] = hx > .5f ? 1f : 0f; b[12] = hy < -.5f ? 1f : 0f; b[13] = hy > .5f ? 1f : 0f; }
      if (has(e, MotionEvent.AXIS_LTRIGGER) || has(e, MotionEvent.AXIS_BRAKE)) b[6] = Math.max(e.getAxisValue(MotionEvent.AXIS_LTRIGGER), e.getAxisValue(MotionEvent.AXIS_BRAKE));
      if (has(e, MotionEvent.AXIS_RTRIGGER) || has(e, MotionEvent.AXIS_GAS)) b[7] = Math.max(e.getAxisValue(MotionEvent.AXIS_RTRIGGER), e.getAxisValue(MotionEvent.AXIS_GAS));
    }

    synchronized void rest() { for (int i = 0; i < b.length; i++) b[i] = 0f; for (int i = 0; i < a.length; i++) a[i] = 0f; }

    synchronized String text() {
      if (dev >= 0 && InputDevice.getDevice(dev) == null) { dev = -1; name = ""; rest(); }
      if (dev < 0) return "";
      StringBuilder s = new StringBuilder(name).append('|');
      for (int i = 0; i < b.length; i++) { if (i > 0) s.append(','); s.append(Math.round(b[i] * 100) / 100f); }
      s.append('|');
      for (int i = 0; i < a.length; i++) { if (i > 0) s.append(','); s.append(Math.round(a[i] * 1000) / 1000f); }
      return s.toString();
    }
  }

  static class Bridge {
    final Vibrator v;

    Bridge(Context c) { v = (Vibrator) c.getSystemService(Context.VIBRATOR_SERVICE); }

    @JavascriptInterface public String pad() { return PAD.text(); }

    @JavascriptInterface public void buzz(int ms, float k) {
      if (v == null || !v.hasVibrator() || ms <= 0) return;
      int p = Math.max(1, Math.min(255, Math.round(k * 200)));
      v.vibrate(VibrationEffect.createOneShot(Math.min(ms, 600), p));
    }
  }

  /** Serves the game's files out of the app package. */
  static class Files extends WebViewClient {
    final MainActivity act;
    final AssetManager am;
    static final Map<String, String> TYPE = new HashMap<>();
    static { TYPE.put("html", "text/html"); TYPE.put("js", "text/javascript"); TYPE.put("css", "text/css"); TYPE.put("json", "application/json"); TYPE.put("png", "image/png"); TYPE.put("webp", "image/webp"); TYPE.put("mp3", "audio/mpeg"); TYPE.put("woff2", "font/woff2"); TYPE.put("ttf", "font/ttf"); TYPE.put("txt", "text/plain"); TYPE.put("bin", "application/octet-stream"); }

    Files(MainActivity a) { act = a; am = a.getAssets(); }

    static WebResourceResponse none() { return new WebResourceResponse("text/plain", "utf-8", 404, "Not Found", new HashMap<String, String>(), null); }

    @Override public WebResourceResponse shouldInterceptRequest(WebView w, WebResourceRequest r) {
      if (!HOST.equals(r.getUrl().getHost())) return none();
      String p = r.getUrl().getPath();
      if (p == null || p.contains("..")) return none();
      if (p.equals("/")) p = "/index.html";
      String t = TYPE.get(p.substring(p.lastIndexOf('.') + 1).toLowerCase(Locale.ROOT));
      try {
        InputStream in = am.open("game" + p, AssetManager.ACCESS_STREAMING);
        boolean text = t != null && (t.startsWith("text") || t.endsWith("json"));
        Map<String, String> h = new HashMap<>();
        h.put("Cache-Control", "no-cache");
        return new WebResourceResponse(t == null ? "application/octet-stream" : t, text ? "utf-8" : null, 200, "OK", h, in);
      } catch (IOException e) { return none(); }
    }

    @Override public boolean shouldOverrideUrlLoading(WebView w, WebResourceRequest r) { return !HOST.equals(r.getUrl().getHost()); }

    // if the phone runs short of memory the picture is lost: start it again rather than crash
    @Override public boolean onRenderProcessGone(WebView w, RenderProcessGoneDetail d) { w.destroy(); act.start(); return true; }
  }
}
