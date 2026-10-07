namespace Roadrunner;

public partial class LoginPage : ContentPage
{
    public LoginPage()
    {
        InitializeComponent();
    }

    private async void OnLogin(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new HomeScreen());
    }

    private void OnCreateAccount(object? sender, EventArgs e)
    {

    }
}