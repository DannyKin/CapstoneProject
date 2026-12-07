namespace Roadrunner;

public partial class LoginPage : ContentPage
{
    private readonly RoadrunnerDatabase database = new();
    private bool isBusy;

    public LoginPage()
    {
        InitializeComponent();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        try
        {
            SignUpBtn.IsVisible = !await database.AdminExists();
            SignUpBtn.Text = "Create Administrator Account";
        }
        catch
        {
            SignUpBtn.IsVisible = false;
            await DisplayAlert("Error",
                "Unable to access the account database.", "OK");
        }
    }

    private async void OnLogin(object? sender, EventArgs e)
    {
        if (isBusy) return;
        isBusy = true;

        try
        {
            string email = EmailEntry.Text?.Trim() ?? "";
            string password = PasswordEntry.Text ?? "";

            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            {
                await DisplayAlert("Login Required",
                    "Enter your email and password.", "OK");
                return;
            }

            if (await database.AuthenticateAdmin(email, password))
            {
                PasswordEntry.Text = string.Empty;

                if (Window != null)
                    Window.Page = new NavigationPage(new HomeScreen());
            }
            else
            {
                await DisplayAlert("Login Failed",
                    "Incorrect email or password.", "OK");
            }
        }
        catch
        {
            await DisplayAlert("Error",
                "Unable to log in. Please try again.", "OK");
        }
        finally
        {
            isBusy = false;
        }
    }

    private async void OnCreateAccount(object? sender, EventArgs e)
    {
        if (isBusy) return;
        isBusy = true;

        try
        {
            if (await database.AdminExists())
            {
                SignUpBtn.IsVisible = false;
                return;
            }

            string email = EmailEntry.Text?.Trim() ?? "";
            string password = PasswordEntry.Text ?? "";

            if (!System.Net.Mail.MailAddress.TryCreate(email, out _)
                || password.Length < 12)
            {
                await DisplayAlert("Invalid Information",
                    "Enter a valid email and a password of at least 12 characters.",
                    "OK");
                return;
            }

            bool created = await database.CreateAdminAccount(
                email, password);

            if (created)
            {
                SignUpBtn.IsVisible = false;
                PasswordEntry.Text = string.Empty;

                await DisplayAlert("Account Created",
                    "Your administrator account is ready. Please log in.",
                    "OK");
            }
            else
            {
                await DisplayAlert("Error",
                    "Unable to create administrator account.", "OK");
            }
        }
        catch
        {
            await DisplayAlert("Error",
                "Account creation failed. Please try again.", "OK");
        }
        finally
        {
            isBusy = false;
        }
    }
}
