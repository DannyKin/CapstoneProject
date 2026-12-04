namespace Roadrunner;

public partial class HomeScreen : ContentPage
{
    public HomeScreen()
    {
        InitializeComponent();
    }

    private async void OnStartLesson(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new MainPage());
    }

    private async void OnSavedLocations(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new SavedLocationsPage());
    }

    private void OnHelp(object? sender, EventArgs e)
    {

    }

    private async void OnLogout(object? sender, EventArgs e)
    {
        bool confirm = await DisplayAlertAsync(
            "Logout",
            "Are you sure you want to log out?",
            "Yes",
            "Cancel");

        if (confirm && Window != null)
        {
            Window.Page = new NavigationPage(new LoginPage());
        }
    }

}