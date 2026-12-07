namespace Roadrunner; //organizational name for code prevents naming conflicts

public partial class MainPage : ContentPage //partial means part is coming from somewhere else (XAML in this case)
{
	private string StartLocationType = "CurrentLocation";


	private bool UseDropOffTime = false;


	private bool SameAsStart = true;

	private List<string> SelectedSkills = new();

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
        SameAsStart = true;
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
        SameAsStart = false;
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
		UseDropOffTime = false;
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
		UseDropOffTime = true;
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
			string skillName = skillButton.ClassId ?? skillButton.Text;

			if (!SelectedSkills.Contains(skillName))
			{
				SelectedSkills.Add(skillName);

				skillButton.BackgroundColor = Color.FromArgb("#89AEAA");
				skillButton.TextColor = Color.FromArgb("#253333");
			}
			else
			{
				SelectedSkills.Remove(skillName);

				skillButton.BackgroundColor = Colors.White;
				skillButton.TextColor = Color.FromArgb("#256B6B");
			}

			if (skillButton == ParkingBtn)
			{
				ParkingLocationBox.IsVisible =
					SelectedSkills.Contains("Parking");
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
	private async void OnFindParking(object? sender, EventArgs e)
	{
		FindParkingBtn.BackgroundColor = Color.FromArgb("#256B6B");
		FindParkingBtn.TextColor = Colors.White;

		SavedLocationsBtn.BackgroundColor = Colors.White;
		SavedLocationsBtn.TextColor = Color.FromArgb("#256B6B");

		SavedLocationsBox.IsVisible = false;
        await DisplayAlert("Parking", "Automatic parking discovery is not available. Enter an approved address when planning the route.", "OK");
	}
	//on plan route button navigates to map page
	
	private async void OnPlanRoute(object sender, EventArgs e)
	{
		if (StartLocationType == "EnteredAddress" &&
			string.IsNullOrWhiteSpace(AddressInput.Text))
		{
			await DisplayAlert("Missing Address",
				"Please enter a starting address.", "OK");
			return;
		}

		if (!SameAsStart &&
			string.IsNullOrWhiteSpace(EnterAddress2.Text))
		{
			await DisplayAlert("Missing Address",
				"Please enter a drop-off address.", "OK");
			return;
		}

		int? duration = UseDropOffTime
			? GetMinutesUntilDropOff()
			: GetLessonDuration();

		if (duration == null || duration <= 0)
		{
			await DisplayAlert("Invalid Lesson Time",
				"Please select a valid lesson duration or future drop-off time.",
				"OK");
			return;
		}

		LessonSettings settings = new LessonSettings
		{
			StartLocationType = StartLocationType,
			StartAddress = StartLocationType == "EnteredAddress"
				? AddressInput.Text?.Trim() ?? ""
				: "",
			SameAsStart = SameAsStart,
			DropOffAddress = SameAsStart
				? ""
				: EnterAddress2.Text?.Trim() ?? "",
			DurationMinutes = duration,
			DropOffTime = UseDropOffTime ? DropOffTimePicker.Time : null,
			FillTime = FillTimeControl.IsToggled,
            SelectedSkills = new List<string>(SelectedSkills)
		};

		if (settings.SelectedSkills.Contains("Parking"))
        {
            string? address = await DisplayPromptAsync("Parking practice", "Enter an instructor-approved parking address (automatic discovery is unavailable).", "Use address", "Cancel");
            if (string.IsNullOrWhiteSpace(address)) return;
            settings.ParkingAddress = address.Trim();
        }
        await Navigation.PushAsync(new MapPage(settings));
	}



	private int? GetLessonDuration()
	{
		switch (LessonDurationMenu.SelectedIndex)
		{
			case 0:
				return 30;
			case 1:
				return 60;
			case 2:
				return 90;
			case 3:
				return 120;
			case 4:
				return 150;
			case 5:
				return 180;
			default:
				return null;
		}
	}

	private int GetMinutesUntilDropOff()
	{
		TimeSpan selectedTime = DropOffTimePicker.Time;

		DateTime dropOffDateTime = DateTime.Today.Add(selectedTime);

		TimeSpan timeRemaining = dropOffDateTime - DateTime.Now;

		return (int)Math.Ceiling(timeRemaining.TotalMinutes);
	}
}
