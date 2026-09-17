namespace Roadrunner; //organizational name for code prevents naming conflicts

public partial class MainPage : ContentPage //partial means part is coming from somewehre else (XAML in this case) contents page means MainPage inherits from MAUI's ContentPage, which gives it all the normal abilities of an app screen.
{
	

	public MainPage() //constructor
	{
		InitializeComponent();//load everything defined in mainpage.xaml
	}

			private void OnCurrentLocationClicked(object? sender, EventArgs e)
{
    //placeholder so we can run the app
}

private void OnEnterAddressClicked(object? sender, EventArgs e)
{
    //placeholder so we can run the app
}
	
}
//our button will be a create route button 