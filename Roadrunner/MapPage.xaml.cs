namespace Roadrunner;

public partial class MapPage : ContentPage
{
    double PullUpStarting = 0;

    public MapPage()
    {
        InitializeComponent();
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
        }

        private void OnRoute2Go(object sender, EventArgs e)
        {
        }

        private void OnRoute3Go(object sender, EventArgs e)
        {
        }

}