using Android.App;
using Android.Content;
using Android.OS;
using AndroidX.Core.App;

namespace Tron.Platforms.Android;

[Service(Name = "com.tron.app.TronForegroundService", Exported = false)]
public class TronForegroundService : Service
{
    public const string ActionStart = "com.tron.app.START_FOREGROUND";
    public const string ActionStop = "com.tron.app.STOP_FOREGROUND";
    public const string ExtraMessage = "message";

    private const string ChannelId = "tron_transfer_channel";
    private const int NotificationId = 1001;

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        if (intent?.Action == ActionStop)
        {
            StopForeground(StopForegroundFlags.Remove);
            StopSelf();
            return StartCommandResult.NotSticky;
        }

        var message = intent?.GetStringExtra(ExtraMessage) ?? "Tron transfer is running.";

        CreateNotificationChannel();

        var notification = BuildNotification(message);

        if (Build.VERSION.SdkInt >= BuildVersionCodes.UpsideDownCake)
        {
            StartForeground(NotificationId, notification, global::Android.Content.PM.ForegroundServiceType.DataSync);
        }
        else
        {
            StartForeground(NotificationId, notification);
        }

        return StartCommandResult.Sticky;
    }

    private void CreateNotificationChannel()
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.O)
            return;

        var manager = (NotificationManager)GetSystemService(NotificationService)!;

        var channel = new NotificationChannel(
            ChannelId,
            "Tron Transfers",
            NotificationImportance.Low)
        {
            Description = "Shows when Tron is transferring files in the background."
        };

        manager.CreateNotificationChannel(channel);
    }

    private Notification BuildNotification(string message)
    {
        var launchIntent = PackageManager?.GetLaunchIntentForPackage(PackageName!);
        var pendingIntent = PendingIntent.GetActivity(
            this,
            0,
            launchIntent,
            PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);

        return new NotificationCompat.Builder(this, ChannelId)
            .SetContentTitle("Tron")
            .SetContentText(message)
            .SetSmallIcon(global::Android.Resource.Drawable.StatSysDownload)
            .SetContentIntent(pendingIntent)
            .SetOngoing(true)
            .SetPriority(NotificationCompat.PriorityLow)
            .Build();
    }
}
