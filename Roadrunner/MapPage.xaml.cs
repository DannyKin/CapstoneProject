using Microsoft.Maui.Controls.Maps;
using Microsoft.Maui.Maps;

namespace Roadrunner;

public partial class MapPage : ContentPage
{
    double PullUpStarting = 0;
    private int SelectedRoute;
    private LessonSettings Settings;

    
    
        public MapPage(LessonSettings settings)
        {
            InitializeComponent();

            Settings = settings;

            
            Loaded += async (s, e) =>
            {
                if (Settings.StartLocationType == "EnteredAddress")
                {
                    await CenterMapOnEnteredAddress();
                }
                else
                {
                    await CenterMapOnCurrentLocation();
                }
            };

        }

        private async Task CenterMapOnCurrentLocation()
        {
            var permission = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();

            if (permission != PermissionStatus.Granted)
                return;

            var location = await Geolocation.Default.GetLocationAsync();

            if (location == null)
                return;
            Settings.StartLatitude = location.Latitude;
            Settings.StartLongitude = location.Longitude;

            var mapSpan = MapSpan.FromCenterAndRadius(
                new Location(location.Latitude, location.Longitude),
                Distance.FromMiles(2));

            FullScreenMap.MoveToRegion(mapSpan);
        }

        private async Task CenterMapOnEnteredAddress()
        {
            try
            {
                var locations = await Geocoding.Default.GetLocationsAsync(
                    Settings.StartAddress);

                var location = locations?.FirstOrDefault();

                if (location == null)
                {
                    await DisplayAlert(
                        "Address Not Found",
                        "Please enter a valid starting address.",
                        "OK");
                    return;
                }
                Settings.StartLatitude = location.Latitude;
                Settings.StartLongitude = location.Longitude;

                var mapSpan = MapSpan.FromCenterAndRadius(
                    new Location(location.Latitude, location.Longitude),
                    Distance.FromMiles(2));

                FullScreenMap.MoveToRegion(mapSpan);
            }
            catch (Exception)
            {
                await DisplayAlert(
                    "Location Error",
                    "Unable to find that address. Please try again.",
                    "OK");
            }
        }


        private async void OnPullUpSheetPanUpdated(object sender, PanUpdatedEventArgs e)
        {
            if (e.StatusType == GestureStatus.Started)
            {
                PullUpStarting = PullUpSheetGrid.TranslationY;
            }

            else if (e.StatusType == GestureStatus.Running)
            {
                PullUpSheetGrid.TranslationY = Math.Clamp(
                    PullUpStarting + e.TotalY,
                    -150,
                    500
                );
            }

            else if (e.StatusType == GestureStatus.Completed)
            {
                double CurrentPosition = PullUpSheetGrid.TranslationY;

                if (CurrentPosition < -100)
                {
                    // TOP
                    await PullUpSheetGrid.TranslateTo(
                        0,
                        -150,
                        200,
                        Easing.CubicOut
                    );
                }

                else if (CurrentPosition < 200)
                {
                    // MIDDLE
                    await PullUpSheetGrid.TranslateTo(
                        0,
                        100,
                        200,
                        Easing.CubicOut
                    );
                }

                else
                {
                    // BOTTOM
                    await PullUpSheetGrid.TranslateTo(
                        0,
                        500,
                        200,
                        Easing.CubicOut
                    );
                }
            }
        }
        private void OnRoute1Go(object sender, EventArgs e)
        {
            SelectedRoute = 1;

            PullUpSheetGrid.IsVisible = false;
            ActiveNavigationPage.IsVisible = true;
        }   

        private void OnRoute2Go(object sender, EventArgs e)
        {
            SelectedRoute = 1;

            PullUpSheetGrid.IsVisible = false;
            ActiveNavigationPage.IsVisible = true;
        }

        private void OnRoute3Go(object sender, EventArgs e)
        {
            SelectedRoute = 1;

            PullUpSheetGrid.IsVisible = false;
            ActiveNavigationPage.IsVisible = true;
        }

}