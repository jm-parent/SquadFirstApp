namespace SquadFirstApp.Views;

public partial class SettingsPage : ContentPage
{
    public SettingsPage()
    {
        InitializeComponent();

        AppNameLabel.Text = AppInfo.Current.Name;
        VersionLabel.Text = AppInfo.Current.VersionString;
        BuildLabel.Text = AppInfo.Current.BuildString;
        PackageLabel.Text = AppInfo.Current.PackageName;
        PlatformLabel.Text = DeviceInfo.Current.Platform.ToString();
        ModelLabel.Text = DeviceInfo.Current.Model;
    }
}
