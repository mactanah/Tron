using Tron.Services;

namespace Tron.Pages;

public partial class OnboardingPage : ContentPage
{
    private readonly SettingsService _settings;
    private int _step;

    private readonly string[] _steps =
    {
        "Turn Wi-Fi on. Tron uses Wi-Fi Direct for fast nearby sharing.",
        "Open Tron on both phones, then tap Scan Nearby Trons.",
        "Choose files, preview audio or video, then send.",
        "Transfers can continue in the background with resume support."
    };

    public OnboardingPage(SettingsService settings)
    {
        InitializeComponent();
        _settings = settings;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AnimationHelper.AnimateInAsync(RootLayout);
    }

    private async void OnNextClicked(object sender, EventArgs e)
    {
        await AnimationHelper.PulseAsync(NextButton);
        _step++;

        if (_step >= _steps.Length)
        {
            await FinishAsync();
            return;
        }

        StepLabel.Text = _steps[_step];

        if (_step == _steps.Length - 1)
            NextButton.Text = "Start Tron";
    }

    private async void OnSkipClicked(object sender, EventArgs e)
    {
        await FinishAsync();
    }

    private async Task FinishAsync()
    {
        _settings.HasSeenOnboarding = true;
        await Shell.Current.GoToAsync("//HomePage");
    }
}
