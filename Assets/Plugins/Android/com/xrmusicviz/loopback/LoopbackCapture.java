package com.xrmusicviz.loopback;

import android.app.Activity;
import android.content.Context;
import android.content.Intent;
import android.media.AudioAttributes;
import android.media.AudioFormat;
import android.media.AudioPlaybackCaptureConfiguration;
import android.media.AudioRecord;
import android.media.projection.MediaProjection;
import android.media.projection.MediaProjectionManager;
import android.os.Build;
import android.os.Handler;
import android.os.Looper;
import android.util.Log;

/**
 * Best-effort Android 10+ system-audio capture for XR Music Viz.
 * Uses MediaProjection consent + AudioPlaybackCapture. Apps may opt out of capture.
 *
 * Permission flow: requestPermission() launches a transparent helper activity registered in the
 * merged manifest. On success, startCapture() builds AudioRecord and a reader thread pushes PCM
 * into a short ring that Unity drains via readFloats().
 */
public final class LoopbackCapture {
    public static final int STATE_UNSUPPORTED = 0;
    public static final int STATE_IDLE = 1;
    public static final int STATE_NEEDS_PERMISSION = 2;
    public static final int STATE_AWAITING_PERMISSION = 3;
    public static final int STATE_PERMISSION_DENIED = 4;
    public static final int STATE_STARTING = 5;
    public static final int STATE_CAPTURING = 6;
    public static final int STATE_ERROR = 7;
    public static final int STATE_DEVICE_MISSING = 8;

    private static final String TAG = "XrMusicVizLoopback";
    private static final int SAMPLE_RATE = 48000;
    private static final int CHANNELS = 1;
    private static final int REQUEST_CODE = 7731;

    private static LoopbackCapture sInstance;

    private final Activity activity;
    private final Object gate = new Object();
    private final float[] ring;
    private int ringWrite;
    private int ringCount;

    private volatile int state = STATE_IDLE;
    private volatile String statusMessage = "Android loopback idle.";
    private volatile int sampleRate = SAMPLE_RATE;

    private MediaProjection mediaProjection;
    private AudioRecord audioRecord;
    private Thread readerThread;
    private volatile boolean running;
    private int pendingResult = Activity.RESULT_CANCELED;
    private Intent pendingData;
    private volatile boolean waitingForForeground;

    public LoopbackCapture(Activity activity) {
        this.activity = activity;
        this.ring = new float[SAMPLE_RATE * 4];
        sInstance = this;
        if (Build.VERSION.SDK_INT < 29) {
            state = STATE_UNSUPPORTED;
            statusMessage = "AudioPlaybackCapture requires Android 10 (API 29)+.";
        }
    }

    public static LoopbackCapture getInstance() {
        return sInstance;
    }

    public int getState() {
        return state;
    }

    public String getStatusMessage() {
        return statusMessage;
    }

    public int getSampleRate() {
        return sampleRate;
    }

    public void requestPermission() {
        if (Build.VERSION.SDK_INT < 29) {
            state = STATE_UNSUPPORTED;
            statusMessage = "AudioPlaybackCapture requires Android 10 (API 29)+.";
            return;
        }
        state = STATE_AWAITING_PERMISSION;
        statusMessage = "Waiting for MediaProjection consent…";
        try {
            Intent intent = new Intent(activity, LoopbackPermissionActivity.class);
            activity.startActivity(intent);
        } catch (Exception ex) {
            state = STATE_ERROR;
            statusMessage = "Could not open capture consent: " + ex.getMessage();
            Log.e(TAG, "requestPermission failed", ex);
        }
    }

    /** Called from {@link LoopbackPermissionActivity}. */
    public void onPermissionResult(int resultCode, Intent data) {
        if (resultCode != Activity.RESULT_OK || data == null) {
            state = STATE_PERMISSION_DENIED;
            statusMessage = "MediaProjection permission denied. You can choose Arcane Synth or Silent.";
            return;
        }
        state = STATE_STARTING;
        statusMessage = "Starting AudioPlaybackCapture…";
        pendingResult = resultCode;
        pendingData = data;
        startForegroundThenCapture();
    }

    /** Called by {@link LoopbackCaptureService} after startForeground. */
    public void onForegroundReady() {
        if (!waitingForForeground) return;
        waitingForForeground = false;
        final int resultCode = pendingResult;
        final Intent data = pendingData;
        new Handler(Looper.getMainLooper()).post(() -> startCapture(resultCode, data));
    }

    private void startForegroundThenCapture() {
        waitingForForeground = true;
        try {
            Intent service = new Intent(activity, LoopbackCaptureService.class);
            service.setAction(LoopbackCaptureService.ACTION_START);
            if (Build.VERSION.SDK_INT >= 26) activity.startForegroundService(service);
            else activity.startService(service);
        } catch (Exception ex) {
            waitingForForeground = false;
            state = STATE_ERROR;
            statusMessage = "Could not start the capture service: " + ex.getMessage();
            Log.e(TAG, "foreground service failed", ex);
        }
    }

    private void startCapture(int resultCode, Intent data) {
        stopInternal(false, false);
        try {
            MediaProjectionManager manager =
                    (MediaProjectionManager) activity.getSystemService(Context.MEDIA_PROJECTION_SERVICE);
            mediaProjection = manager.getMediaProjection(resultCode, data);
            if (mediaProjection == null) {
                state = STATE_ERROR;
                statusMessage = "MediaProjection was null after consent.";
                return;
            }
            mediaProjection.registerCallback(new MediaProjection.Callback() {
                @Override
                public void onStop() {
                    stop();
                }
            }, new Handler(Looper.getMainLooper()));

            AudioPlaybackCaptureConfiguration config =
                    new AudioPlaybackCaptureConfiguration.Builder(mediaProjection)
                            .addMatchingUsage(AudioAttributes.USAGE_MEDIA)
                            .addMatchingUsage(AudioAttributes.USAGE_GAME)
                            .addMatchingUsage(AudioAttributes.USAGE_UNKNOWN)
                            .build();

            int minBuf = AudioRecord.getMinBufferSize(
                    SAMPLE_RATE,
                    AudioFormat.CHANNEL_IN_MONO,
                    AudioFormat.ENCODING_PCM_16BIT);
            if (minBuf <= 0) {
                state = STATE_DEVICE_MISSING;
                statusMessage = "AudioRecord reported an invalid buffer size.";
                return;
            }

            audioRecord = new AudioRecord.Builder()
                    .setAudioFormat(new AudioFormat.Builder()
                            .setEncoding(AudioFormat.ENCODING_PCM_16BIT)
                            .setSampleRate(SAMPLE_RATE)
                            .setChannelMask(AudioFormat.CHANNEL_IN_MONO)
                            .build())
                    .setBufferSizeInBytes(minBuf * 2)
                    .setAudioPlaybackCaptureConfig(config)
                    .build();

            if (audioRecord.getState() != AudioRecord.STATE_INITIALIZED) {
                state = STATE_ERROR;
                statusMessage = "AudioRecord failed to initialize for playback capture.";
                return;
            }

            sampleRate = SAMPLE_RATE;
            running = true;
            audioRecord.startRecording();
            readerThread = new Thread(this::readLoop, "XrMusicViz-Loopback");
            readerThread.start();
            state = STATE_CAPTURING;
            statusMessage = "Capturing system audio (apps may opt out).";
        } catch (SecurityException se) {
            state = STATE_PERMISSION_DENIED;
            statusMessage = "Capture blocked: " + se.getMessage();
            Log.e(TAG, "startCapture security", se);
        } catch (Exception ex) {
            state = STATE_ERROR;
            statusMessage = "Capture failed: " + ex.getMessage();
            Log.e(TAG, "startCapture failed", ex);
        }
    }

    private void readLoop() {
        short[] shortBuf = new short[2048];
        float[] floatBuf = new float[2048];
        while (running) {
            AudioRecord record = audioRecord;
            if (record == null) break;
            int n = record.read(shortBuf, 0, shortBuf.length);
            if (n <= 0) {
                try {
                    Thread.sleep(5);
                } catch (InterruptedException ignored) {
                    break;
                }
                continue;
            }
            for (int i = 0; i < n; i++) {
                floatBuf[i] = shortBuf[i] / 32768.0f;
            }
            writeRing(floatBuf, n);
        }
    }

    private void writeRing(float[] samples, int length) {
        synchronized (gate) {
            for (int i = 0; i < length; i++) {
                ring[ringWrite] = samples[i];
                ringWrite++;
                if (ringWrite >= ring.length) ringWrite = 0;
                if (ringCount < ring.length) ringCount++;
            }
        }
    }

    /** Unity pulls mono floats. Returns frames copied into destination (up to destination.length). */
    public int readFloats(float[] destination) {
        if (destination == null || destination.length == 0) return 0;
        synchronized (gate) {
            int n = Math.min(destination.length, ringCount);
            if (n <= 0) return 0;
            int start = ringWrite - n;
            while (start < 0) start += ring.length;
            for (int i = 0; i < n; i++) {
                int index = start + i;
                if (index >= ring.length) index -= ring.length;
                destination[i] = ring[index];
            }
            // Keep the ring as a rolling history; do not consume on read (analyzer wants latest window).
            return n;
        }
    }

    public void stop() {
        stopInternal(true, true);
    }

    private void stopInternal(boolean updateIdleStatus, boolean stopService) {
        running = false;
        Thread thread = readerThread;
        readerThread = null;
        if (thread != null) {
            try {
                thread.join(250);
            } catch (InterruptedException ignored) {
            }
        }
        if (audioRecord != null) {
            try {
                audioRecord.stop();
            } catch (Exception ignored) {
            }
            try {
                audioRecord.release();
            } catch (Exception ignored) {
            }
            audioRecord = null;
        }
        if (mediaProjection != null) {
            try {
                mediaProjection.stop();
            } catch (Exception ignored) {
            }
            mediaProjection = null;
        }
        if (stopService) {
            try {
                Intent stop = new Intent(activity, LoopbackCaptureService.class);
                stop.setAction(LoopbackCaptureService.ACTION_STOP);
                activity.startService(stop);
            } catch (Exception ignored) {
            }
        }
        synchronized (gate) {
            ringWrite = 0;
            ringCount = 0;
        }
        if (updateIdleStatus && state != STATE_UNSUPPORTED) {
            state = STATE_IDLE;
            statusMessage = "Android loopback idle.";
        }
    }

    /** Transparent activity that hosts the system MediaProjection consent dialog. */
    public static final class LoopbackPermissionActivity extends Activity {
        @Override
        protected void onCreate(android.os.Bundle savedInstanceState) {
            super.onCreate(savedInstanceState);
            if (Build.VERSION.SDK_INT < 29) {
                finish();
                return;
            }
            MediaProjectionManager manager =
                    (MediaProjectionManager) getSystemService(Context.MEDIA_PROJECTION_SERVICE);
            startActivityForResult(manager.createScreenCaptureIntent(), REQUEST_CODE);
        }

        @Override
        protected void onActivityResult(int requestCode, int resultCode, Intent data) {
            super.onActivityResult(requestCode, resultCode, data);
            LoopbackCapture capture = LoopbackCapture.getInstance();
            if (capture != null && requestCode == REQUEST_CODE) {
                // Bounce to main thread so AudioRecord starts against a live Activity context.
                new Handler(Looper.getMainLooper()).post(() -> capture.onPermissionResult(resultCode, data));
            }
            finish();
        }
    }
}
