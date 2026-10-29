namespace Roadrunner; //organizational name for code prevents naming conflicts

public partial class MainPage : ContentPage //partial means part is coming from somewhere else (XAML in this case)
{
	private string StartLocationType = "CurrentLocation";
    public MainPage() //constructor
    {
        InitializeComponent(); //load everything defined in MainPage.xaml
    }

	private async void OnBackToHome(object? sender, EventArgs e)
	{
    	await Navigation.PopAsync();
	}


    //CURRENT LOCATION BUTTON
    private void OnCurrentLocationClicked(object? sender, EventArgs e)
    {
		StartLocationType = "CurrentLocation"; 
        CurrentLocationBox.IsVisible = true;
        AddressInputBox.IsVisible = false;

        CurrentLocationBtn.BackgroundColor = Color.FromArgb("#256B6B");
        CurrentLocationBtn.TextColor = Colors.White;
        CurrentLocationBtn.BorderColor = Color.FromArgb("#256B6B");

        EnterAddressBtn.BackgroundColor = Colors.White;
        EnterAddressBtn.TextColor = Color.FromArgb("#256B6B");
        EnterAddressBtn.BorderColor = Color.FromArgb("#256B6B");
    }


    //ENTER STARTING ADDRESS BUTTON
    private void OnEnterAddressClicked(object? sender, EventArgs e)
    {
        StartLocationType = "EnteredAddress";
	    AddressInputBox.IsVisible = true;
        CurrentLocationBox.IsVisible = false;

        CurrentLocationBtn.BackgroundColor = Colors.White;
        CurrentLocationBtn.TextColor = Color.FromArgb("#256B6B");
        CurrentLocationBtn.BorderColor = Color.FromArgb("#256B6B");

        EnterAddressBtn.BackgroundColor = Color.FromArgb("#256B6B");
        EnterAddressBtn.TextColor = Colors.White;
        EnterAddressBtn.BorderColor = Color.FromArgb("#256B6B");
    }


    //SAME AS START BUTTON
    private void OnSameStartClicked(object? sender, EventArgs e)
    {
        SameStartBox.IsVisible = true;
        EnterAddress2Box.IsVisible = false;

        EnterAddress2Btn.BackgroundColor = Colors.White;
        EnterAddress2Btn.TextColor = Color.FromArgb("#256B6B");
        EnterAddress2Btn.BorderColor = Color.FromArgb("#256B6B");

        SameStartBtn.BackgroundColor = Color.FromArgb("#256B6B");
        SameStartBtn.TextColor = Colors.White;
        SameStartBtn.BorderColor = Color.FromArgb("#256B6B");
    }


    //ENTER DIFFERENT DROP-OFF ADDRESS BUTTON
    private void OnEnterAddress2Clicked(object? sender, EventArgs e)
    {
        EnterAddress2Box.IsVisible = true;
        SameStartBox.IsVisible = false;

        SameStartBtn.BackgroundColor = Colors.White;
        SameStartBtn.TextColor = Color.FromArgb("#256B6B");
        SameStartBtn.BorderColor = Color.FromArgb("#256B6B");

        EnterAddress2Btn.BackgroundColor = Color.FromArgb("#256B6B");
        EnterAddress2Btn.TextColor = Colors.White;
        EnterAddress2Btn.BorderColor = Color.FromArgb("#256B6B");
    }


    //LESSON DURATION BUTTON
    private void OnLessonDuration(object? sender, EventArgs e)
    {
        LessonDurationMenu.IsVisible = true;
        TimePicker.IsVisible = false;

        LessonDurationBtn.BackgroundColor = Color.FromArgb("#256B6B");
        LessonDurationBtn.TextColor = Colors.White;

        DropOffTimeBtn.BackgroundColor = Colors.White;
        DropOffTimeBtn.TextColor = Color.FromArgb("#256B6B");
    }


    //DROP-OFF TIME BUTTON
    private void OnDropOffTime(object? sender, EventArgs e)
    {
        LessonDurationMenu.IsVisible = false;
        TimePicker.IsVisible = true;

        DropOffTimeBtn.BackgroundColor = Color.FromArgb("#256B6B");
        DropOffTimeBtn.TextColor = Colors.White;

        LessonDurationBtn.BackgroundColor = Colors.White;
        LessonDurationBtn.TextColor = Color.FromArgb("#256B6B");
    }


    //OPENS AND CLOSES SKILLS MENU
    private void OnSkills(object? sender, EventArgs e)
    {
        SkillsBox.IsVisible = !SkillsBox.IsVisible;

        if (SkillsBox.IsVisible)
        {
            SkillsBtn.Text = "Select Skills ▲";
        }
        else
        {
            SkillsBtn.Text = "Select Skills ▼";
        }
    }


    //SELECTS AND DESELECTS ANY SKILL BUTTON
	private void OnSkillClicked(object? sender, EventArgs e)
	{
		if (sender is Button skillButton)
		{
			if (skillButton.BackgroundColor == Colors.White)
			{
				//selected skill
				skillButton.BackgroundColor = Color.FromArgb("#89AEAA");
				skillButton.TextColor = Color.FromArgb("#253333");

				//if Parking was selected, show parking options
				if (skillButton == ParkingBtn)
				{
					ParkingLocationBox.IsVisible = true;
				}
				}
				else
				{
					//deselected skill
					skillButton.BackgroundColor = Colors.White;
					skillButton.TextColor = Color.FromArgb("#256B6B");

					//if Parking was deselected, hide parking options
					if (skillButton == ParkingBtn)
					{
						ParkingLocationBox.IsVisible = false;
					}
				}
		}
	}
	//OPENS AND CLOSES SAVED PARKING LOCATIONS
	private void OnSavedLocations(object? sender, EventArgs e)
	{
		SavedLocationsBtn.BackgroundColor = Color.FromArgb("#256B6B");
		SavedLocationsBtn.TextColor = Colors.White;

		FindParkingBtn.BackgroundColor = Colors.White;
		FindParkingBtn.TextColor = Color.FromArgb("#256B6B");

		SavedLocationsBox.IsVisible = true;
	}
	//SELECTS FIND PARKING ALONG ROUTE
	private void OnFindParking(object? sender, EventArgs e)
	{
		FindParkingBtn.BackgroundColor = Color.FromArgb("#256B6B");
		FindParkingBtn.TextColor = Colors.White;

		SavedLocationsBtn.BackgroundColor = Colors.White;
		SavedLocationsBtn.TextColor = Color.FromArgb("#256B6B");

		SavedLocationsBox.IsVisible = false;
	}
	//on plan route button navigates to map page
	private async void OnPlanRoute(object sender, EventArgs e)
	{
		await Navigation.PushAsync(new MapPage(StartLocationType, AddressInput.Text));
	}
}