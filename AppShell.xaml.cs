using Tron.Pages;

namespace Tron;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        Routing.RegisterRoute("OnboardingPage", typeof(OnboardingPage));
        Routing.RegisterRoute("QrBackupPage", typeof(QrBackupPage));
    }
}
