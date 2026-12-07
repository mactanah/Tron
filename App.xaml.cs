namespace Tron;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();

        var theme = Preferences.Get("Theme", "System");
        UserAppTheme = theme switch
        {
            "Light" => AppTheme.Light,
            "Dark" => AppTheme.Dark,
            _ => AppTheme.Unspecified
        };

        MainPage = new AppShell();
    }
}
