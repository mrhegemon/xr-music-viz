package com.xrmusicviz.loopback;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.Service;
import android.content.Context;
import android.content.Intent;
import android.content.pm.ServiceInfo;
import android.os.Build;
import android.os.IBinder;

/**
 * Foreground service required before MediaProjection.getMediaProjection on Android 14+.
 * Loopback starts this service after consent, then builds AudioRecord.
 */
public final class LoopbackCaptureService extends Service {
    public static final String ACTION_START = "com.xrmusicviz.loopback.START";
    public static final String ACTION_STOP = "com.xrmusicviz.loopback.STOP";
    private static final String CHANNEL = "xrmusicviz-loopback";
    private static final int NOTICE_ID = 42;

    @Override
    public int onStartCommand(Intent intent, int flags, int startId) {
        String action = intent != null ? intent.getAction() : ACTION_START;
        if (ACTION_STOP.equals(action)) {
            stopForeground(true);
            stopSelf();
            return START_NOT_STICKY;
        }

        ensureChannel();
        Notification notice = buildNotice();
        if (Build.VERSION.SDK_INT >= 29) {
            startForeground(NOTICE_ID, notice, ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROJECTION);
        } else {
            startForeground(NOTICE_ID, notice);
        }

        LoopbackCapture capture = LoopbackCapture.getInstance();
        if (capture != null) capture.onForegroundReady();
        return START_STICKY;
    }

    @Override
    public IBinder onBind(Intent intent) {
        return null;
    }

    private void ensureChannel() {
        if (Build.VERSION.SDK_INT < 26) return;
        NotificationManager manager = (NotificationManager) getSystemService(Context.NOTIFICATION_SERVICE);
        if (manager == null || manager.getNotificationChannel(CHANNEL) != null) return;
        NotificationChannel channel = new NotificationChannel(
                CHANNEL, "System audio", NotificationManager.IMPORTANCE_LOW);
        channel.setDescription("Shown while Vibe Vision listens to other apps.");
        manager.createNotificationChannel(channel);
    }

    private Notification buildNotice() {
        Notification.Builder builder = Build.VERSION.SDK_INT >= 26
                ? new Notification.Builder(this, CHANNEL)
                : new Notification.Builder(this);
        return builder
                .setContentTitle("Vibe Vision")
                .setContentText("Listening to system audio")
                .setSmallIcon(android.R.drawable.ic_media_play)
                .setOngoing(true)
                .build();
    }
}
