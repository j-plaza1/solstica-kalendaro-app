using System.Windows.Input;
using SolsticaKalendaro.App.Resources.Strings;
using SolsticaKalendaro.Core;

namespace SolsticaKalendaro.App;

public partial class MainPage : ContentPage
{
    /// <summary>The one calendar, from wherever the reader has said it begins.</summary>
    private static SolsticaCalendar Cal => CalendarStart.Calendar;

    /// <summary>The years this calendar has. Below the first there is no calendar to show.</summary>
    private static int FirstYear => Cal.Epoch.FirstSolsticaYear;
    private static int LastYear => ValidityPeriod.Table[^1].LastYear;

    /// <summary>
    /// Opens a day. Pushing rather than replacing is what keeps the year where the reader left
    /// it: this page stays alive behind the detail, scroll position and all.
    /// </summary>
    public ICommand OpenDay { get; }

    private IReadOnlyList<RowView> _rows = [];
    private DayView? _highlighted;
    private int _todayRow = -1;
    private int _shownYear;
    private int _firstVisibleRow;
    private int _resumeRow;

    /// <summary>Where the reader was, for a page that replaces this one to carry on from.</summary>
    public (int Year, int Row) Place => (_shownYear, _firstVisibleRow);

    /// <param name="resume">
    /// Where to open, when this page is replacing one the reader was already reading. The year
    /// is kept if the calendar still has it, and the row with it, because the shape of a year
    /// does not depend on when the calendar begins. Otherwise the first year, from the top,
    /// where the first day and the wait are.
    /// </param>
    public MainPage((int Year, int Row)? resume = null)
    {
        InitializeComponent();
        OpenDay = new Command<SolsticaDate>(date => Navigation.PushAsync(new DayDetailPage(Cal, date)));
        NameEverything();
        StyleYearControls();

        Rows.Scrolled += RememberPlace;

        if (resume is { } place)
        {
            bool kept = place.Year >= FirstYear && place.Year <= LastYear;
            ShowYear(kept ? place.Year : FirstYear);

            // The list has not scrolled yet, so nothing has told us where it is. Say it here:
            // a page replaced a second time before the reader ever touched it would otherwise
            // hand on row zero and lose the place.
            _resumeRow = _firstVisibleRow = kept ? place.Row : 0;
            Rows.Loaded += ScrollToPlaceOnce;
        }
        else
        {
            ShowYear(YearOf(Today()) ?? FirstYear);

            // The first attempt scrolled from the constructor and landed a month short: the
            // CollectionView had no native view yet, so the request went nowhere useful.
            // Loaded is the event that says it does. Every row has a fixed height, so scrolling
            // by index is exact whether or not the rows have been realised.
            Rows.Loaded += ScrollToTodayOnce;
        }

        Loaded += WatchForResume;

        // The first launch, and only that: the year has already been built and scrolled to
        // where it belongs, so closing the introduction leaves the reader where they would
        // have been. A page rebuilt for a change of language or of start is not a first launch.
        if (resume is null && !Introduction.Seen) Loaded += ShowIntroductionOnce;
    }

    private void ShowIntroductionOnce(object? sender, EventArgs e)
    {
        Loaded -= ShowIntroductionOnce;
        Navigation.PushModalAsync(new IntroPage(firstTime: true), animated: false);
    }

    private void RememberPlace(object? sender, ItemsViewScrolledEventArgs e) =>
        _firstVisibleRow = e.FirstVisibleItemIndex;

    private static DateOnly Today() => DateOnly.FromDateTime(DateTime.Now);

    /// <summary>The Solstica year a Gregorian date falls in, or null before the calendar starts.</summary>
    private static int? YearOf(DateOnly date) => Cal.IsInRange(FirstYear) && date >= Cal.Epoch.AdoptionDate
        ? Cal.FromGregorian(date).Year
        : null;

    // ---------- the year on screen ----------

    private void ShowYear(int year)
    {
        _shownYear = Math.Clamp(year, FirstYear, LastYear);
        var today = Today();

        YearButton.Text = _shownYear.ToString(Language.Culture);
        PreviousYearButton.IsEnabled = _shownYear > FirstYear;
        NextYearButton.IsEnabled = _shownYear < LastYear;
        PreviousYearButton.Opacity = PreviousYearButton.IsEnabled ? 1 : 0.3;
        NextYearButton.Opacity = NextYearButton.IsEnabled ? 1 : 0.3;

        ShowPeriodLine(today);

        _rows = YearView.Build(Cal.Outline(_shownYear), today, Palette());
        Rows.ItemsSource = _rows;

        // A new source starts at the top, and the row we were on belonged to the old year.
        // Whatever scrolls next — Today, or the reader — says so through Scrolled. The rows
        // are new objects, so a day marked in the year before is not marked here: the mark
        // belongs to the day the reader asked for, not to a position in the grid.
        _firstVisibleRow = 0;

        (_todayRow, _highlighted) = YearView.Locate(_rows, today);
    }

    /// <summary>
    /// The line under the header: the period of the year on screen, always, and the way into
    /// what that means. What comes before it is either nothing, or the one thing worth saying
    /// about this year — that it is long, or that the calendar has not reached it yet.
    ///
    /// The link is last because "› ·" would put two separators together.
    /// </summary>
    private void ShowPeriodLine(DateOnly today)
    {
        var period = SolsticaCalendar.PeriodFor(_shownYear);
        PeriodButton.Text = string.Format(
            Language.Culture, AppStrings.Period, period.FirstYear, period.LastYear);

        var opens = Cal.Epoch.AdoptionDate;
        int days = opens.DayNumber - today.DayNumber;

        // One line, so one thing. The last year is long and also runs out of Gregorian dates,
        // and of the two that is the one worth saying: the Supertago's own band shows the year
        // is long, while nothing else on screen explains a column of days with no date under
        // them. The Jarfino closes the year, so it is the day to ask about.
        string? prefix =
            _shownYear == FirstYear && today < opens ? Wait(days, opens)
            : !Cal.CanConvert(SolsticaDate.Jarfino(_shownYear)) ? AppStrings.GregorianUpTo
            : SolsticaCalendar.IsLeapYear(_shownYear) ? AppStrings.LeapYear
            : null;

        PrefixLabel.IsVisible = prefix is not null;
        if (prefix is not null) PrefixLabel.Text = $"{prefix} · ";
    }

    /// <summary>
    /// How long until the calendar starts. Counted in days while a count still means something,
    /// and given as a date once it does not: "begins in 18,000 days" is a number, not an answer.
    /// </summary>
    private static string Wait(int days, DateOnly opens) => days switch
    {
        1 => AppStrings.StartsOne,
        <= 365 => string.Format(Language.Culture, AppStrings.StartsMany, days),
        _ => string.Format(Language.Culture, AppStrings.StartsOn, Text.LongDateAccusative(opens))
    };

    private void OnPreviousYear(object? sender, EventArgs e) => ShowYear(_shownYear - 1);

    private void OnNextYear(object? sender, EventArgs e) => ShowYear(_shownYear + 1);

    private void OnYearClicked(object? sender, EventArgs e) =>
        Navigation.PushAsync(new GoToPage(_shownYear, GoToYear, GoToDate));

    /// <summary>
    /// Where the panel sends the reader. A year arrived at deliberately opens at its beginning:
    /// they asked for the year, not for the part of it they happened to be reading.
    /// </summary>
    private void GoToYear(int year)
    {
        ShowYear(year);
        Rows.ScrollTo(0, position: ScrollToPosition.Start, animate: false);
    }

    /// <summary>
    /// A single day, asked for by name in one calendar or the other. The year opens on it and
    /// it is marked, because a day reached by naming it is one the reader is looking for and
    /// would otherwise have to find again among six hundred numbers. Located by Solstica date:
    /// the last year has days with no Gregorian date, and they can be asked for like any other.
    /// </summary>
    private void GoToDate(SolsticaDate date)
    {
        ShowYear(date.Year);

        var (row, cell, band) = YearView.Locate(_rows, date);
        if (row < 0) return;

        if (cell is not null) cell.IsMarked = true;
        if (band is not null) band.IsMarked = true;

        Rows.ScrollTo(row, position: ScrollToPosition.Center, animate: false);
    }

    private void OnPeriodClicked(object? sender, EventArgs e) =>
        Navigation.PushAsync(new PeriodPage(SolsticaCalendar.PeriodFor(_shownYear)));

    // ---------- the menu ----------

    private void OnMenuClicked(object? sender, EventArgs e) => MenuOverlay.IsVisible = true;

    private void OnDismissMenu(object? sender, TappedEventArgs e) => MenuOverlay.IsVisible = false;

    private void OnOptionsClicked(object? sender, EventArgs e)
    {
        MenuOverlay.IsVisible = false;
        Navigation.PushAsync(new OptionsPage());
    }

    /// <summary>The introduction again, asked for: the same three screens, closing rather than starting.</summary>
    private void OnHowToReadClicked(object? sender, EventArgs e)
    {
        MenuOverlay.IsVisible = false;
        Navigation.PushModalAsync(new IntroPage(firstTime: false));
    }

    private void OnAcknowledgementsClicked(object? sender, EventArgs e)
    {
        MenuOverlay.IsVisible = false;
        Navigation.PushAsync(new AcknowledgementsPage());
    }

    private void OnAboutClicked(object? sender, EventArgs e)
    {
        MenuOverlay.IsVisible = false;
        Navigation.PushAsync(new AboutPage());
    }

    // ---------- today ----------

    private void ScrollToTodayOnce(object? sender, EventArgs e)
    {
        Rows.Loaded -= ScrollToTodayOnce;
        GoToToday(animate: false);
    }

    /// <summary>
    /// Where the reader was, restored once. Loaded fires again every time the page becomes
    /// visible — coming back from a day, for one — and a handler left attached would drag the
    /// list back to a place the reader has since left.
    /// </summary>
    private void ScrollToPlaceOnce(object? sender, EventArgs e)
    {
        Rows.Loaded -= ScrollToPlaceOnce;
        Rows.ScrollTo(_resumeRow, position: ScrollToPosition.Start, animate: false);
    }

    /// <summary>
    /// Today is in some year, which may not be the one on screen — and, before the calendar
    /// begins, is in none of them. The button stays live either way: a button that has gone
    /// grey leaves the reader to work out why, and "the calendar has not started yet, and
    /// starts on this day" is not something anyone guesses.
    /// </summary>
    private void OnTodayClicked(object? sender, EventArgs e)
    {
        if (YearOf(Today()) is not { } year)
        {
            MessageOverlay.Show(this, string.Format(Language.Culture, AppStrings.TodayNotStarted,
                                                    Text.LongDateAccusative(Cal.Epoch.AdoptionDate)),
                                moreInfo: true);
            return;
        }

        if (year != _shownYear) ShowYear(year);
        GoToToday(animate: true);
    }

    /// <summary>
    /// The system's back button closes the message first: it is the topmost thing on screen,
    /// and leaving the year view is not what closing it means.
    /// </summary>
    protected override bool OnBackButtonPressed() =>
        MessageOverlay.Dismiss() || base.OnBackButtonPressed();

    private void GoToToday(bool animate)
    {
        if (_todayRow >= 0) Rows.ScrollTo(_todayRow, position: ScrollToPosition.Center, animate: animate);
    }

    // ---------- coming back on a later day ----------

    private void WatchForResume(object? sender, EventArgs e)
    {
        Loaded -= WatchForResume;
        if (Window is not null) Window.Resumed += OnResumed;
    }

    /// <summary>
    /// The app may have sat in the background across midnight. Move the highlight to the new
    /// day, but leave the scroll alone: the reader was looking at some part of the year, and
    /// it is not for us to decide they meant to stop.
    ///
    /// It may also have sat there while the reader changed the system's font size, and the
    /// rows' heights were settled before that. Those cannot change under a live page, so the
    /// pages are built again — keeping the place, as a change of language does.
    /// </summary>
    private void OnResumed(object? sender, EventArgs e)
    {
        if (TextScale.HasChanged)
        {
            RebuildForTextSize();
            return;
        }

        var today = Today();
        if (_highlighted?.Date == today) return;

        var (row, cell) = YearView.Locate(_rows, today);
        if (row < 0)
        {
            // Today is in another year, or the epoch has arrived: the rows themselves are stale.
            ShowYear(YearOf(today) ?? _shownYear);
            GoToToday(animate: false);
            return;
        }

        if (_highlighted is not null) _highlighted.IsToday = false;
        if (cell is not null) cell.IsToday = true;

        _todayRow = row;
        _highlighted = cell;
    }

    /// <summary>
    /// Everything on screen was measured at the old text size, so it is all built again from a
    /// fresh set of sizes. The reader keeps the year and the row they were on.
    /// </summary>
    private void RebuildForTextSize()
    {
        if (Window is not null) Window.Resumed -= OnResumed;

        TextScale.Apply(Application.Current!.Resources);
        Rebuild.WhereTheReaderStands();
    }

    // ---------- appearance ----------

    /// <summary>
    /// The header is part of the grid, not of the text: it has to keep fitting on one row at
    /// the narrowest phone, so it follows the grid's scale and stops where the grid stops.
    /// </summary>
    private void StyleYearControls()
    {
        double scale = TextScale.Grid;

        foreach (var text in new[] { YearButton, PreviousYearButton, NextYearButton, TodayButton,
                                     MenuButton, PeriodButton })
            text.FontAutoScalingEnabled = false;

        PrefixLabel.FontAutoScalingEnabled = false;
        PrefixLabel.FontSize = 12 * scale;
        PeriodButton.FontSize = 12 * scale;
        TodayButton.FontSize = 12 * scale;
        MenuButton.FontSize = 20 * scale;

        YearButton.FontFamily = "SpectralSemiBold";
        YearButton.FontSize = 23 * scale;
        YearButton.TextColor = (Color)Application.Current!.Resources["Ink"];
        YearButton.BackgroundColor = Colors.Transparent;
        YearButton.BorderWidth = 0;
        YearButton.Padding = new Thickness(6, 0, 24, 0);
        YearButton.MinimumHeightRequest = 44;

        foreach (var arrow in new[] { PreviousYearButton, NextYearButton })
        {
            arrow.FontFamily = "Plex";
            arrow.FontSize = 22 * scale;
            arrow.TextColor = (Color)Application.Current!.Resources["Muted"];
            arrow.BackgroundColor = Colors.Transparent;
            arrow.BorderWidth = 0;
            arrow.Padding = new Thickness(0);
            arrow.MinimumHeightRequest = 44;

            // Equal widths, so the year sits between equal gaps rather than nearer one arrow.
            arrow.WidthRequest = Math.Round(38 * scale);
        }

        // The menu is a list of words, not part of the grid, so it grows with the text.
        foreach (var item in new[] { OptionsItem, HowToReadItem, AcknowledgementsItem, AboutItem })
            StyleMenuItem(item);
    }

    /// <summary>The menu reads as a list of things to do, so its text is the ordinary ink.</summary>
    private static void StyleMenuItem(Button item)
    {
        item.FontFamily = "Plex";
        item.FontSize = 15;
        item.TextColor = (Color)Application.Current!.Resources["Ink"];
        item.BackgroundColor = Colors.Transparent;
        item.BorderWidth = 0;
        item.Padding = new Thickness(16, 10);
        item.MinimumHeightRequest = 44;
        item.HorizontalOptions = LayoutOptions.Start;
        item.LineBreakMode = LineBreakMode.WordWrap;
    }

    /// <summary>
    /// Monday to Sunday: the Solstica week, which every block of the year begins on. It is not
    /// the Gregorian week of the same days, and after the first Jarfino the two do not agree.
    /// </summary>
    private void NameEverything()
    {
        TodayButton.Text = AppStrings.Today;
        OptionsItem.Text = AppStrings.MenuOptions;
        HowToReadItem.Text = AppStrings.MenuHowToRead;
        AcknowledgementsItem.Text = AppStrings.MenuAcknowledgements;
        AboutItem.Text = AppStrings.MenuAbout;

        SemanticProperties.SetHint(PreviousYearButton, AppStrings.HintPreviousYear);
        SemanticProperties.SetHint(NextYearButton, AppStrings.HintNextYear);
        SemanticProperties.SetHint(YearButton, AppStrings.HintYear);
        SemanticProperties.SetHint(TodayButton, AppStrings.HintToday);
        SemanticProperties.SetHint(MenuButton, AppStrings.HintMenu);

        Weekdays.Content = WeekdayHeader.Build(withRule: true);
    }

    private YearPalette Palette() => new(
        (Color)Application.Current!.Resources["SeasonFirst"],
        (Color)Application.Current!.Resources["SeasonSecond"],
        (Color)Application.Current!.Resources["SeasonThird"],
        (Color)Application.Current!.Resources["SeasonFourth"]);
}
