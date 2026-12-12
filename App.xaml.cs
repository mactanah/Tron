namespace Tron;

public partial class App : Application
{
    public App()
    {
        //InitializeComponent();

        var theme = Preferences.Get("Theme", "System");
        UserAppTheme = theme switch
        {
            "Light" => AppTheme.Light,
            "Dark" => AppTheme.Dark,
            _ => AppTheme.Unspecified
        };

        MainPage = new ContentPage { BackgroundColor = Colors.Black, Content = new Label { Text = "Tron test", TextColor = Colors.White, FontSize = 32, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center } };
    }
}
