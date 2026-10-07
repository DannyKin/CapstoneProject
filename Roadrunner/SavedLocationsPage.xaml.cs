namespace Roadrunner;

public partial class SavedLocationsPage : ContentPage
{
    private string? selectedLocationType;
    private RoadrunnerDatabase roadrunnerDatabase = new RoadrunnerDatabase();

    public SavedLocationsPage()
    {
        InitializeComponent();
    }


    //runs whenever the Saved Locations page appears
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        //clear the screen first so locations don't appear twice
        ParkingStack.Children.Clear();
        GasStack.Children.Clear();
        OtherStack.Children.Clear();

        //get all saved locations from SQLite
        List<SavedLocation> savedLocations =
            await roadrunnerDatabase.getSavedLocations();

        //display each saved location
        foreach (SavedLocation location in savedLocations)
        {
            SaveLocationDisplay(location);
        }

        //show the no-locations message only if everything is empty
        if (ParkingStack.Children.Count == 0 &&
            GasStack.Children.Count == 0 &&
            OtherStack.Children.Count == 0)
        {
            NoSavedLocationText.IsVisible = true;
        }
        else
        {
            NoSavedLocationText.IsVisible = false;
        }
    }


    private void OnAddLocation(object? sender, EventArgs e)
    {
        AddLocationForm.IsVisible = true;
    }


    private void OnLocationType(object? sender, EventArgs e)
    {
        LocationTypeOptions.IsVisible = !LocationTypeOptions.IsVisible;
    }


    private void OnSaveTypes(object? sender, EventArgs e)
    {
        if (sender is Button typeButton)
        {
            SavedParkingBtn.BackgroundColor = Colors.White;
            SavedParkingBtn.TextColor = Color.FromArgb("#256B6B");

            SavedGasBtn.BackgroundColor = Colors.White;
            SavedGasBtn.TextColor = Color.FromArgb("#256B6B");

            SavedOtherBtn.BackgroundColor = Colors.White;
            SavedOtherBtn.TextColor = Color.FromArgb("#256B6B");

            typeButton.BackgroundColor = Color.FromArgb("#89AEAA");
            typeButton.TextColor = Color.FromArgb("#253333");

            selectedLocationType = typeButton.Text;
        }
    }


    private async void OnSaveLocation(object? sender, EventArgs e)
    {
        //make sure everything was entered
        if (string.IsNullOrWhiteSpace(LocationNameBox.Text) ||
            string.IsNullOrWhiteSpace(AddressBox.Text) ||
            string.IsNullOrWhiteSpace(selectedLocationType))
        {
            await DisplayAlert(
                "Missing Information",
                "Please enter a location name, address, and type.",
                "OK");

            return;
        }


        //make the SavedLocation object
        SavedLocation newLocation = new SavedLocation
        {
            LocationName = LocationNameBox.Text,
            LocationAddress = AddressBox.Text,
            LocationType = selectedLocationType
        };


        //save it to SQLite
        await roadrunnerDatabase.SaveLocation(newLocation);


        //display it on the page
        SaveLocationDisplay(newLocation);


        //we now know there is at least one saved location
        NoSavedLocationText.IsVisible = false;


        //clear the form
        LocationNameBox.Text = "";
        AddressBox.Text = "";
        selectedLocationType = null;

        AddLocationForm.IsVisible = false;
        LocationTypeOptions.IsVisible = false;

        //reset type buttons
        SavedParkingBtn.BackgroundColor = Colors.White;
        SavedParkingBtn.TextColor = Color.FromArgb("#256B6B");

        SavedGasBtn.BackgroundColor = Colors.White;
        SavedGasBtn.TextColor = Color.FromArgb("#256B6B");

        SavedOtherBtn.BackgroundColor = Colors.White;
        SavedOtherBtn.TextColor = Color.FromArgb("#256B6B");
    }


    //builds and displays one saved location card
    private void SaveLocationDisplay(SavedLocation location)
    {
        //location name
        Label locationName = new Label
        {
            Text = location.LocationName,
            FontSize = 16,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#174F52")
        };


        //location address
        Label address = new Label
        {
            Text = location.LocationAddress,
            FontSize = 13,
            TextColor = Color.FromArgb("#253333")
        };


        //put name and address together
        VerticalStackLayout locationInfo = new VerticalStackLayout
        {
            Spacing = 3
        };

        locationInfo.Children.Add(locationName);
        locationInfo.Children.Add(address);


        //trash button
        Button removeButton = new Button
        {
            Text = "🗑️",
            FontSize = 18,
            BackgroundColor = Colors.Transparent,

            //remember which database record this button belongs to
            CommandParameter = location.LocationID
        };

        removeButton.Clicked += OnRemoveLocation;


        //make a row with location info on the left
        //and trash button on the right
        Grid locationRow = new Grid();

        locationRow.ColumnDefinitions.Add(
            new ColumnDefinition
            {
                Width = GridLength.Star
            });

        locationRow.ColumnDefinitions.Add(
            new ColumnDefinition
            {
                Width = GridLength.Auto
            });


        //column 0 = location information
        locationRow.Add(locationInfo, 0, 0);

        //column 1 = trash button
        locationRow.Add(removeButton, 1, 0);


        //put the whole row inside a border
        Border savedLocation = new Border
        {
            Stroke = Color.FromArgb("#B8C9C7"),
            StrokeThickness = 1,
            Padding = 12,
            Content = locationRow
        };


        //put the card into the correct category
        if (location.LocationType == "PARKING")
        {
            ParkingStack.Children.Add(savedLocation);
        }
        else if (location.LocationType == "GAS")
        {
            GasStack.Children.Add(savedLocation);
        }
        else if (location.LocationType == "OTHER")
        {
            OtherStack.Children.Add(savedLocation);
        }
    }


    private async void OnRemoveLocation(object? sender, EventArgs e)
    {
        if (sender is Button removeButton)
        {
            if (removeButton.CommandParameter is int locationID)
            {
                //delete it from SQLite
                await roadrunnerDatabase.deleteSavedLocations(locationID);


                //find the card that contains this trash button
                Grid locationRow = (Grid)removeButton.Parent;
                Border savedLocation = (Border)locationRow.Parent;


                //remove the card from the screen
                if (ParkingStack.Children.Contains(savedLocation))
                {
                    ParkingStack.Children.Remove(savedLocation);
                }
                else if (GasStack.Children.Contains(savedLocation))
                {
                    GasStack.Children.Remove(savedLocation);
                }
                else if (OtherStack.Children.Contains(savedLocation))
                {
                    OtherStack.Children.Remove(savedLocation);
                }


                //if that was the last location, show the empty message again
                if (ParkingStack.Children.Count == 0 &&
                    GasStack.Children.Count == 0 &&
                    OtherStack.Children.Count == 0)
                {
                    NoSavedLocationText.IsVisible = true;
                }
                else
                {
                    NoSavedLocationText.IsVisible = false;
                }
            }
        }
    }


    private async void OnOopsieSaveLocation(object? sender, EventArgs e)
    {
        await Navigation.PopAsync();
    }
}