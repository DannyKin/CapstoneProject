namespace Roadrunner;

public class LessonHistoryPage : ContentPage
{
    private readonly RoadrunnerDatabase database = new();
    private readonly VerticalStackLayout historyList = new()
    {
        Spacing = 15,
        Padding = 20
    };

    public LessonHistoryPage()
    {
        Title = "Lesson History";

        Content = new ScrollView
        {
            Content = historyList
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadHistory();
    }

    private async Task LoadHistory()
    {
        historyList.Children.Clear();

        try
        {
            var lessons = await database.GetLessonEvaluations();

            if (lessons.Count == 0)
            {
                historyList.Children.Add(new Label
                {
                    Text = "No completed lessons yet.",
                    FontSize = 18,
                    HorizontalTextAlignment = TextAlignment.Center
                });

                return;
            }

            foreach (var lesson in lessons)
            {
                var viewButton = new Button
                {
                    Text = "VIEW EVALUATION"
                };

                viewButton.Clicked += async (s, e) =>
                {
                    await DisplayAlert(
                        "Lesson Evaluation",
                        $"Date: {lesson.CompletedAt:g}\n" +
                        $"Planned duration: {lesson.DurationMinutes} minutes\n" +
                        $"Skills: {lesson.Skills}\n\n" +
                        (string.IsNullOrWhiteSpace(lesson.Notes)
                            ? "No evaluation notes recorded."
                            : lesson.Notes),
                        "Close");
                };

                var deleteButton = new Button
                {
                    Text = "DELETE",
                    BackgroundColor = Colors.DarkRed,
                    TextColor = Colors.White
                };

                deleteButton.Clicked += async (s, e) =>
                {
                    bool confirmed = await DisplayAlert(
                        "Delete Evaluation",
                        "Permanently delete this lesson evaluation?",
                        "Delete",
                        "Cancel");

                    if (!confirmed)
                        return;

                    try
                    {
                        await database.DeleteLessonEvaluation(lesson.Id);
                        await LoadHistory();
                    }
                    catch (Exception)
                    {
                        await DisplayAlert(
                            "Error",
                            "Unable to delete the evaluation.",
                            "OK");
                    }
                };

                historyList.Children.Add(new Label
                {
                    Text = lesson.CompletedAt.ToString("MMMM d, yyyy - h:mm tt"),
                    FontSize = 20,
                    FontAttributes = FontAttributes.Bold
                });

                historyList.Children.Add(new Label
                {
                    Text = $"Planned duration: {lesson.DurationMinutes} minutes"
                });

                historyList.Children.Add(new Label
                {
                    Text = $"Skills: {lesson.Skills}"
                });

                historyList.Children.Add(new Label
                {
                    Text = $"Evaluation notes: {lesson.NoteCount}"
                });

                historyList.Children.Add(viewButton);
                historyList.Children.Add(deleteButton);

                historyList.Children.Add(new BoxView
                {
                    HeightRequest = 1,
                    Color = Colors.Gray
                });
            }
        }
        catch (Exception)
        {
            await DisplayAlert(
                "Error",
                "Unable to load lesson history.",
                "OK");
        }
    }
}
