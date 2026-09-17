namespace Roadrunner; //organizational name for code prevents naming conflicts

public partial class MainPage : ContentPage //partial means part is coming from somewehre else (XAML in this case) contents page means MainPage inherits from MAUI's ContentPage, which gives it all the normal abilities of an app screen.
{
	

	public MainPage() //constructor
	{
		InitializeComponent();//load everything defined in mainpage.xaml
	}

			private void OnCurrentLocationClicked(object? sender, EventArgs e)
			{
				CurrentLocationBox.IsVisible = true;
				AddressInputBox.IsVisible= false;
				
				CurrentLocationBtn.BackgroundColor = Color.FromArgb("#2E5E3A");
				CurrentLocationBtn.TextColor= Colors.White; 
				CurrentLocationBtn.BorderColor = Color.FromArgb("#2E5E3A");
			
				
				EnterAddressBtn.BackgroundColor = Colors.White;
				EnterAddressBtn.TextColor = Color.FromArgb("#2E5E3A");
				EnterAddressBtn.BorderColor = Color.FromArgb("#2E5E3A");
			
			}

			private void OnEnterAddressClicked(object? sender, EventArgs e)
			{
    			AddressInputBox.IsVisible = true;
				CurrentLocationBox.IsVisible = false; 

				CurrentLocationBtn.BackgroundColor = Colors.White;
				CurrentLocationBtn.TextColor= Color.FromArgb("#2E5E3A"); 
				CurrentLocationBtn.BorderColor = Color.FromArgb("#2E5E3A");
		
				
				EnterAddressBtn.BackgroundColor = Color.FromArgb("#2E5E3A");
				EnterAddressBtn.TextColor = Colors.White;
				EnterAddressBtn.BorderColor = Color.FromArgb("#2E5E3A");
				
			}
	
}
//our button will be a create route button 