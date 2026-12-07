using Android.Content;
using Tron.Services;

namespace Tron.Platforms.Android;

public class BackgroundTransferService : IBackgroundTransferService
{
    public Task StartAsync(string message)
    {
        var context = Platform.CurrentActivity ?? global::Android.App.Application.Context;

        var intent = new Intent(context, typeof(TronForegroundService));
        intent.SetAction(TronForegroundService.ActionStart);
        intent.PutExtra(TronForegroundService.ExtraMessage, message);

        if (global::Android.OS.Build.VERSION.SdkInt >= global::Android.OS.BuildVersionCodes.O)
        {
            context.StartForegroundService(intent);
        }
        else
        {
            context.StartService(intent);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        var context = Platform.CurrentActivity ?? global::Android.App.Application.Context;

        var intent = new Intent(context, typeof(TronForegroundService));
        intent.SetAction(TronForegroundService.ActionStop);

        context.StartService(intent);

        return Task.CompletedTask;
    }
}
