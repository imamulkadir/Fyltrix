using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using Fyltrix.Core;
using Fyltrix.Core.Web;

namespace Fyltrix.UI;

/// <summary>Which columns there is room for; the name gets the rest.</summary>
internal sealed class DownloadColumns : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public GridLength Size { get; private set; } = new(84);
    public GridLength Status { get; private set; } = new(190);
    public GridLength Speed { get; private set; } = new(92);
    public GridLength Added { get; private set; } = new(140);
    public GridLength Server { get; private set; } = new(150);

    internal void Fit(double width)
    {
        static GridLength Shown(bool shown, double width) => new(shown ? width : 0);
        var now = (Shown(width >= 520, width >= 900 ? 84 : 74), new GridLength(width >= 900 ? 190 : width >= 720 ? 150 : 130), Shown(width >= 420, width >= 900 ? 92 : 82), Shown(width >= 640, width >= 900 ? 140 : 130), Shown(width >= 960, 150));
        if (now == (Size, Status, Speed, Added, Server)) return;
        (Size, Status, Speed, Added, Server) = now;
        PropertyChanged?.Invoke(this, new(null));
    }
}

/// <summary>A row of the download manager. <see cref="Update"/> reads the job; speed comes from the last seconds.</summary>
internal sealed class DownloadRow(DownloadJob job, DownloadColumns columns) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    internal DownloadJob Job { get; } = job;
    public DownloadColumns Columns { get; } = columns;
    private readonly Queue<(long At, long Done)> _last = new();

    private bool _checked;
    public bool Checked { get => _checked; set { if (_checked == value) return; _checked = value; PropertyChanged?.Invoke(this, new(nameof(Checked))); CheckedChanged?.Invoke(); } }
    internal event Action? CheckedChanged;

    public string Name { get; } = job.Source.Name;
    public string Server { get; } = new Uri(job.Source.Url).Authority;
    public ImageSource? Icon { get; } = ShellInfo.Icon(job.Source.Url, job.Source.IsDirectory, assumeType: true);
    /// <summary>"12 of 200 files", after the name of a folder.</summary>
    public string Files { get; private set; } = "";
    public string Size { get; private set; } = "";
    /// <summary>"39%" beside the bar, or what it is doing.</summary>
    public string Status { get; private set; } = "";
    public string Speed { get; private set; } = "";
    /// <summary>What is left while it runs, otherwise when it was added.</summary>
    public string Added { get; private set; } = "";
    public double Fraction { get; private set; }
    public bool Unknown { get; private set; }
    public Visibility BarShown { get; private set; }
    public string MainGlyph { get; private set; } = "";
    public string MainTip { get; private set; } = "";
    public string EndTip { get; private set; } = "";
    public Brush StatusBrush { get; private set; } = Theme.Brush("Fg2");
    internal long PerSecond { get; private set; }

    internal void Update()
    {
        var state = Job.State;
        long done = Job.Done, total = Job.Total, now = Environment.TickCount64;
        if (state == DownloadState.Downloading)
        {
            _last.Enqueue((now, done));
            while (_last.Count > 2 && now - _last.Peek().At > 5000) _last.Dequeue();
            var (at, first) = _last.Peek();
            PerSecond = now - at >= 900 ? Math.Max(0, (done - first) * 1000 / (now - at)) : 0;
        }
        else { _last.Clear(); PerSecond = 0; }

        Fraction = total > 0 ? Math.Min(1, (double)done / total) : 0;
        Unknown = state == DownloadState.Downloading && total <= 0;
        BarShown = state is DownloadState.Downloading or DownloadState.Pausing || state == DownloadState.Paused && done > 0 ? Visibility.Visible : Visibility.Collapsed;
        var percent = total > 0 ? $"{Math.Floor(Fraction * 100):0}%" : FileOps.FormatSize(done);
        Status = state switch
        {
            DownloadState.Queued => "Queued", DownloadState.Connecting => Job.Source.IsDirectory && Job.Target == null ? "Reading the folder…" : "Connecting…", DownloadState.Pausing => "Stopping…",
            DownloadState.Paused => done > 0 ? $"Paused {percent}" : "Paused", DownloadState.Completed => "Completed", DownloadState.Failed => "Failed: " + Job.Error, DownloadState.Cancelled => "Stopped", _ => percent,
        };
        StatusBrush = Theme.Brush(state == DownloadState.Failed ? "Danger" : state == DownloadState.Downloading ? "Fg1" : "Fg2");
        Size = total > 0 ? FileOps.FormatSize(Math.Max(done, total)) : state == DownloadState.Completed || done > 0 ? FileOps.FormatSize(done) : "";
        Files = Job.Source.IsDirectory && Job.Target != null ? $"{Job.FilesDone:N0} of {Job.Files:N0} files" : "";
        Speed = PerSecond > 0 ? FileOps.FormatSize(PerSecond) + "/s" : "";
        Added = PerSecond > 0 && total > done ? "Remaining " + Left((total - done) / (double)PerSecond) : When(Job.Added.ToLocalTime(), DateTime.Now);
        (MainGlyph, MainTip) = state switch
        {
            DownloadState.Queued or DownloadState.Connecting or DownloadState.Downloading => ("\uE769", "Pause"),
            DownloadState.Paused or DownloadState.Pausing => ("\uE768", "Resume"),
            DownloadState.Failed or DownloadState.Cancelled => ("\uE72C", "Try again"),
            _ => ("\uE838", "Show in folder"),
        };
        EndTip = Job.IsFinished ? "Remove from this list" + (state == DownloadState.Completed ? " (the file stays)" : "") : "Cancel";
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null)); // all of them
    }

    internal static string Left(double seconds) => seconds < 60 ? $"{Math.Max(1, seconds):0}s" : seconds < 3600 ? $"{(int)seconds / 60}m {(int)seconds % 60}s" : $"{(int)seconds / 3600}h {(int)seconds % 3600 / 60}m";
    internal static string When(DateTime then, DateTime now) => then.Date == now.Date ? "Today " + then.ToString("t") : then.Date == now.Date.AddDays(-1) ? "Yesterday " + then.ToString("t") : then.ToString("d");
}

/// <summary>The Downloads tab: every download of this window with its progress; pause, resume, cancel, try again.</summary>
internal sealed class DownloadsPage : Grid, ITabContent
{
    private const string Row = """
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <Grid Margin="10,3,6,3">
            <Grid.ColumnDefinitions>COLUMNS</Grid.ColumnDefinitions>
            <CheckBox IsChecked="{Binding Checked, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}" AutomationProperties.Name="{Binding Name}" VerticalAlignment="Center"/>
            <Image Grid.Column="1" Source="{Binding Icon}" Width="18" Height="18" HorizontalAlignment="Left" VerticalAlignment="Center"/>
            <DockPanel Grid.Column="2" VerticalAlignment="Center" Margin="0,0,12,0" LastChildFill="False">
              <TextBlock DockPanel.Dock="Right" Text="{Binding Files}" Foreground="{DynamicResource Fg2Brush}" Margin="8,0,0,0"/>
              <TextBlock Text="{Binding Name}" ToolTip="{Binding Name}" Foreground="{DynamicResource Fg1Brush}" TextTrimming="CharacterEllipsis"/>
            </DockPanel>
            <TextBlock Grid.Column="3" Text="{Binding Size}" Foreground="{DynamicResource Fg1Brush}" VerticalAlignment="Center"/>
            <DockPanel Grid.Column="4" VerticalAlignment="Center" Margin="0,0,14,0">
              <TextBlock Text="{Binding Status}" ToolTip="{Binding Status}" Foreground="{Binding StatusBrush}" TextTrimming="CharacterEllipsis" VerticalAlignment="Center">
                <TextBlock.Style><Style TargetType="TextBlock"><Setter Property="Margin" Value="0"/><Setter Property="DockPanel.Dock" Value="Left"/>
                  <Style.Triggers><DataTrigger Binding="{Binding BarShown}" Value="Visible"><Setter Property="DockPanel.Dock" Value="Right"/><Setter Property="Margin" Value="8,0,0,0"/></DataTrigger></Style.Triggers></Style></TextBlock.Style>
              </TextBlock>
              <ProgressBar Height="10" Maximum="1" Value="{Binding Fraction, Mode=OneWay}" IsIndeterminate="{Binding Unknown, Mode=OneWay}" Visibility="{Binding BarShown}" AutomationProperties.Name="{Binding Name}" VerticalAlignment="Center"/>
            </DockPanel>
            <TextBlock Grid.Column="5" Text="{Binding Speed}" Foreground="{DynamicResource Fg1Brush}" VerticalAlignment="Center"/>
            <TextBlock Grid.Column="6" Text="{Binding Added}" ToolTip="{Binding Added}" Foreground="{DynamicResource Fg1Brush}" TextTrimming="CharacterEllipsis" VerticalAlignment="Center" Margin="0,0,10,0"/>
            <TextBlock Grid.Column="7" Text="{Binding Server}" ToolTip="{Binding Server}" Foreground="{DynamicResource Fg2Brush}" TextTrimming="CharacterEllipsis" VerticalAlignment="Center" Margin="0,0,10,0"/>
            <Button Grid.Column="8" Tag="main" Content="{Binding MainGlyph}" ToolTip="{Binding MainTip}" AutomationProperties.Name="{Binding MainTip}" FontFamily="ICONS" Width="32" Height="30" Padding="0" VerticalAlignment="Center"/>
            <Button Grid.Column="9" Tag="end" Content="&#xE711;" ToolTip="{Binding EndTip}" AutomationProperties.Name="{Binding EndTip}" FontFamily="ICONS" Width="32" Height="30" Padding="0" Margin="4,0,0,0" VerticalAlignment="Center"/>
          </Grid>
        </DataTemplate>
        """;

    /// <summary>The same for the headings and every row.</summary>
    private const string Columns = """<ColumnDefinition Width="28"/><ColumnDefinition Width="30"/><ColumnDefinition/><ColumnDefinition Width="{Binding Columns.Size}"/><ColumnDefinition Width="{Binding Columns.Status}"/><ColumnDefinition Width="{Binding Columns.Speed}"/><ColumnDefinition Width="{Binding Columns.Added}"/><ColumnDefinition Width="{Binding Columns.Server}"/><ColumnDefinition Width="32"/><ColumnDefinition Width="36"/>""";
    private const string Headings = """
        <Grid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Margin="18,4,14,4">
          <Grid.ColumnDefinitions>COLUMNS</Grid.ColumnDefinitions>
          <Grid.Resources><Style TargetType="TextBlock"><Setter Property="Foreground" Value="{DynamicResource Fg2Brush}"/><Setter Property="TextTrimming" Value="CharacterEllipsis"/></Style></Grid.Resources>
          <TextBlock Grid.Column="2" Text="Name"/><TextBlock Grid.Column="3" Text="Size"/><TextBlock Grid.Column="4" Text="Status"/><TextBlock Grid.Column="5" Text="Speed"/><TextBlock Grid.Column="6" Text="Added"/><TextBlock Grid.Column="7" Text="Server"/>
        </Grid>
        """;
    private readonly DownloadColumns _columns = new();
    private readonly Border _headings;
    /// <summary>Of all together, in the middle at the top.</summary>
    internal TextBlock TotalSpeed { get; } = new() { FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(12, 0, 12, 0), Foreground = Theme.Brush("Ok") };

    private readonly DownloadManager _downloads;
    private readonly Action<DownloadJob> _show, _open;
    private readonly Action<IReadOnlyList<DownloadJob>> _delete;
    private readonly TextBlock _summary = new() { VerticalAlignment = VerticalAlignment.Center, Foreground = Theme.Brush("Fg2"), TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _empty = new() { Text = "No downloads. Files come here from web servers opened in Fyltrix, and from your browser: Settings > Downloads.", Foreground = Theme.Brush("Fg2"), Margin = new Thickness(20, 24, 20, 0), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
    internal ObservableCollection<DownloadRow> Rows { get; } = new();
    internal ListBox List { get; } = new() { BorderThickness = new Thickness(0), Background = Brushes.Transparent, HorizontalContentAlignment = HorizontalAlignment.Stretch, SelectionMode = SelectionMode.Extended };
    /// <summary>For the selected downloads; there only while several are selected. One has its own buttons and the right-click menu.</summary>
    internal CheckBox CheckAll { get; } = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 10, 0), ToolTip = "Select all (Ctrl+A)" };
    internal Button Start { get; } = Tool("\uE768");
    internal Button Pause { get; } = Tool("\uE769");
    internal Button Stop { get; } = Tool("\uE71A");
    internal Button Remove { get; } = Tool("\uE894");
    internal Button Delete { get; } = Tool("\uE74D");
    internal Button Clear { get; } = Tool("\uE8FB");

    /// <summary>Only an icon; its name is in the tooltip, also when it can't be used, and for screen readers.</summary>
    private static Button Tool(string glyph)
    {
        var b = Theme.SmallButton(glyph, "", "");
        b.MinWidth = Metrics.Now.ToolbarButtonWidth;
        b.MinHeight = Metrics.Now.ToolbarButtonHeight;
        b.HorizontalContentAlignment = HorizontalAlignment.Center;
        ToolTipService.SetShowOnDisabled(b, true);
        return b;
    }
    private static void Name(Button b, string name, string? more = null)
    {
        var tip = more == null ? name : name + "\n" + more;
        if (Equals(b.ToolTip, tip)) return;
        b.ToolTip = tip;
        AutomationProperties.SetName(b, name);
    }
    internal string Summary => _summary.Text;
    public event Action? Closed;

    internal DownloadsPage(DownloadManager downloads, Action<DownloadJob> show, Action<DownloadJob> open, Action<IReadOnlyList<DownloadJob>> delete)
    {
        (_downloads, _show, _open, _delete) = (downloads, show, open, delete);
        SetResourceReference(BackgroundProperty, "Bg1Brush");
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition());

        Start.Click += (_, _) => { foreach (var j in Chosen) downloads.Resume(j); };
        Pause.Click += (_, _) => { foreach (var j in Chosen.AsEnumerable().Reverse()) downloads.Pause(j); }; // the waiting ones first, so that none starts meanwhile
        Stop.Click += (_, _) => { foreach (var j in Chosen.AsEnumerable().Reverse()) downloads.Cancel(j); };
        Remove.Click += (_, _) => { foreach (var j in Chosen.AsEnumerable().Reverse()) downloads.Remove(j); };
        Delete.Click += (_, _) => _delete(Chosen);
        Clear.Click += (_, _) => downloads.ClearFinished();
        Name(Start, "Start", "Goes on with paused downloads, and tries failed and stopped ones again");
        Name(Pause, "Pause");
        Name(Stop, "Stop", "Ends the download and removes what has arrived of an unfinished file. To go on later, use Pause.");
        Name(Remove, "Remove from list", "Finished files stay on the disk.");
        Name(Delete, "Delete files", "Moves the files to the Recycle Bin and takes them off this list");
        Name(Clear, "Clear finished", "Takes finished and stopped downloads off this list. The files stay.");
        AutomationProperties.SetName(CheckAll, "Select all downloads");
        CheckAll.Click += (_, _) => TickAll(CheckAll.IsChecked == true);
        var bar = new Grid { Margin = new Thickness(12, 10, 12, 8) };
        bar.ColumnDefinitions.Add(new ColumnDefinition());
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition());
        var left = new DockPanel();
        DockPanel.SetDock(CheckAll, Dock.Left);
        left.Children.Add(CheckAll);
        left.Children.Add(_summary);
        bar.Children.Add(left);
        TotalSpeed.FontSize = Metrics.Now.TextSmall + 4;
        AutomationProperties.SetName(TotalSpeed, "Total speed");
        SetColumn(TotalSpeed, 1);
        bar.Children.Add(TotalSpeed);
        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right }; // two rows in a narrow window
        foreach (var b in new[] { Start, Pause, Stop, Remove, Delete, Clear }) { b.Margin = new Thickness(2, 0, 0, 0); buttons.Children.Add(b); }
        SetColumn(buttons, 2);
        bar.Children.Add(buttons);
        Children.Add(bar);

        _headings = new Border { Child = (Grid)XamlReader.Parse(Headings.Replace("COLUMNS", Columns)), DataContext = new { Columns = _columns }, BorderBrush = Theme.Brush("Line"), BorderThickness = new Thickness(0, 0, 0, 1) };
        SetRow(_headings, 1);
        Children.Add(_headings);
        SizeChanged += (_, e) => _columns.Fit(e.NewSize.Width);

        AutomationProperties.SetName(List, "Downloads");
        List.ItemsSource = Rows;
        List.ItemTemplate = (DataTemplate)XamlReader.Parse(Row.Replace("ICONS", Theme.IconFont).Replace("COLUMNS", Columns));
        TextSearch.SetTextPath(List, nameof(DownloadRow.Name)); // also what a screen reader says for the row
        var item = new Style(typeof(ListBoxItem), TryFindResource(typeof(ListBoxItem)) as Style);
        item.Setters.Add(new Setter(AutomationProperties.NameProperty, new System.Windows.Data.Binding(nameof(DownloadRow.Name))));
        item.Setters.Add(new Setter(HorizontalAlignmentProperty, HorizontalAlignment.Stretch));
        List.ItemContainerStyle = item;
        ScrollViewer.SetHorizontalScrollBarVisibility(List, ScrollBarVisibility.Disabled);
        VirtualizingPanel.SetIsVirtualizing(List, true);
        VirtualizingPanel.SetVirtualizationMode(List, VirtualizationMode.Recycling);
        // highlighted and ticked are the same, as in the file list with check boxes
        List.SelectionChanged += (_, e) =>
        {
            if (_ticking) return;
            _ticking = true;
            foreach (var r in e.RemovedItems.OfType<DownloadRow>()) r.Checked = false;
            foreach (var r in e.AddedItems.OfType<DownloadRow>()) r.Checked = true;
            _ticking = false;
            ShowChosen();
        };
        // a click on empty space, or once more on the only selected one, selects nothing
        List.PreviewMouseLeftButtonDown += (_, e) =>
        {
            _sole = null;
            if (e.OriginalSource is not DependencyObject at || VisualTree.FindAncestor<ScrollBar>(at) != null || VisualTree.FindAncestor<ButtonBase>(at) != null) return;
            if (VisualTree.FindAncestor<ListBoxItem>(at) is not { DataContext: DownloadRow row }) TickAll(false);
            else if (e.ClickCount == 1 && Keyboard.Modifiers == ModifierKeys.None && row.Checked && Chosen.Count == 1) _sole = row;
        };
        // a right-click on one that isn't selected selects it, as in the file list
        List.PreviewMouseRightButtonDown += (_, e) =>
        {
            if (e.OriginalSource is not DependencyObject at) return;
            if (VisualTree.FindAncestor<ListBoxItem>(at) is not { DataContext: DownloadRow row }) TickAll(false);
            else if (!row.Checked) { TickAll(false); row.Checked = true; }
            e.Handled = true;
        };
        List.ContextMenuOpening += (_, e) => { e.Handled = true; if (Rows.Count == 0) return; var menu = BuildMenu(); menu.PlacementTarget = List; menu.Placement = e.CursorLeft < 0 ? PlacementMode.Center : PlacementMode.MousePoint; menu.IsOpen = true; };
        List.ContextMenu = new ContextMenu(); // so that the menu key asks for one, too
        List.PreviewMouseLeftButtonUp += (_, e) => { if (_sole is { } row && e.OriginalSource is DependencyObject at && VisualTree.FindAncestor<ListBoxItem>(at)?.DataContext == row) TickAll(false); _sole = null; };
        List.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((_, e) =>
        {
            if (e.OriginalSource is not Button { Tag: string what, DataContext: DownloadRow row }) return;
            if (what == "main") Main(row); else End(row);
        }));
        List.MouseDoubleClick += (_, e) => { if (e.OriginalSource is FrameworkElement { DataContext: DownloadRow { Job.State: DownloadState.Completed } row } at && VisualTree.FindAncestor<ButtonBase>(at) == null) _open(row.Job); };
        List.KeyDown += (_, e) =>
        {
            if (e.Key == Key.A && Keyboard.Modifiers == ModifierKeys.Control) { TickAll(true); e.Handled = true; return; }
            if (e.Key == Key.Escape && Chosen.Count > 0) { TickAll(false); e.Handled = true; return; }
            if (Keyboard.FocusedElement is not ListBoxItem { DataContext: DownloadRow row }) return;
            if (e.Key == Key.Enter && row.Job.State == DownloadState.Completed) _open(row.Job);
            else if (e.Key == Key.Enter) Main(row);
            else if (e.Key == Key.Delete) { if (row.Checked) foreach (var r in Rows.Where(r => r.Checked).ToList()) End(r); else End(row); }
            else return;
            e.Handled = true;
        };
        SetRow(List, 2);
        Children.Add(List);
        SetRow(_empty, 2);
        Children.Add(_empty);
        IsVisibleChanged += (_, _) => { if (IsVisible) Follow(); };
        Follow();
    }

    /// <summary>The button that fits the state: pause, resume, try again, or show the file.</summary>
    internal void Main(DownloadRow row)
    {
        switch (row.Job.State)
        {
            case DownloadState.Queued or DownloadState.Connecting or DownloadState.Downloading: _downloads.Pause(row.Job); break;
            case DownloadState.Completed: _show(row.Job); break;
            default: _downloads.Resume(row.Job); break;
        }
    }

    /// <summary>Cancels what isn't finished; otherwise takes it off the list. Never deletes a complete file.</summary>
    internal void End(DownloadRow row)
    {
        if (row.Job.IsFinished) _downloads.Remove(row.Job); else _downloads.Cancel(row.Job);
    }

    /// <summary>Shows the downloads as they are now.</summary>
    internal void Follow()
    {
        var jobs = _downloads.Jobs;
        var there = jobs.ToHashSet();
        for (int i = Rows.Count - 1; i >= 0; i--) if (!there.Contains(Rows[i].Job)) Rows.RemoveAt(i);
        for (int i = Rows.Count; i < jobs.Count; i++) { var row = new DownloadRow(jobs[i], _columns); row.CheckedChanged += () => TickChanged(row); Rows.Add(row); } // they only ever come at the end
        foreach (var r in Rows) r.Update();
        int Count(params DownloadState[] states) => jobs.Count(j => states.Contains(j.State));
        int active = Count(DownloadState.Connecting, DownloadState.Downloading, DownloadState.Pausing), waiting = Count(DownloadState.Queued), paused = Count(DownloadState.Paused), failed = Count(DownloadState.Failed), done = Count(DownloadState.Completed);
        long speed = Rows.Sum(r => r.PerSecond);
        _summary.Text = string.Join(" · ", new[] { (active, "running"), (waiting, "in queue"), (paused, "paused"), (failed, "failed"), (done, "finished") }.Where(p => p.Item1 > 0).Select(p => p.Item2 == "in queue" ? $"in queue {p.Item1:N0}" : $"{p.Item1:N0} {p.Item2}"));
        TotalSpeed.Text = speed > 0 ? FileOps.FormatSize(speed) + "/s" : "";
        Clear.IsEnabled = done + Count(DownloadState.Cancelled) > 0;
        ShowChosen();
        _headings.Visibility = jobs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _empty.Visibility = jobs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The ticked downloads, in their order.</summary>
    internal List<DownloadJob> Chosen => Rows.Where(r => r.Checked).Select(r => r.Job).ToList();

    private bool _ticking;
    internal void TickAll(bool on)
    {
        _ticking = true;
        foreach (var r in Rows) r.Checked = on;
        if (on) List.SelectAll(); else List.UnselectAll();
        _ticking = false;
        ShowChosen();
    }

    private DownloadRow? _sole;
    /// <summary>Its box was clicked: the others stay as they are.</summary>
    private void TickChanged(DownloadRow row)
    {
        if (_ticking) return;
        _ticking = true;
        if (row.Checked) List.SelectedItems.Add(row); else List.SelectedItems.Remove(row);
        _ticking = false;
        ShowChosen();
    }

    /// <summary>What the buttons would do now.</summary>
    private void ShowChosen()
    {
        if (_ticking) return;
        var chosen = Chosen;
        bool any = chosen.Count > 0;
        CheckAll.IsChecked = !any ? false : chosen.Count == Rows.Count ? true : null;
        CheckAll.Visibility = Rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (any) _summary.Text = $"{chosen.Count:N0} selected";
        foreach (var b in new[] { Start, Pause, Stop, Remove, Delete, Clear }) b.Visibility = chosen.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        Start.IsEnabled = chosen.Any(CanStart);
        Pause.IsEnabled = chosen.Any(CanPause);
        Stop.IsEnabled = chosen.Any(j => !j.IsFinished);
    }

    private static bool CanStart(DownloadJob j) => j.State is DownloadState.Paused or DownloadState.Failed or DownloadState.Cancelled;
    private static bool CanPause(DownloadJob j) => j.State is DownloadState.Queued or DownloadState.Connecting or DownloadState.Downloading;

    /// <summary>Everything that can be done with the selected ones, by name.</summary>
    internal ContextMenu BuildMenu()
    {
        var chosen = Chosen;
        var menu = new ContextMenu();
        void Add(Button button, string name, string glyph, bool enabled) => menu.Items.Add(Theme.MenuItem(name, glyph, () => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)), null, enabled));
        if (chosen.Count == 1 && chosen[0].State == DownloadState.Completed)
        {
            menu.Items.Add(Theme.MenuItem("Open", "\uE8E5", () => _open(chosen[0]), "Enter"));
            menu.Items.Add(Theme.MenuItem("Show in folder", "\uE838", () => _show(chosen[0])));
            menu.Items.Add(new Separator());
        }
        if (chosen.Count > 0)
        {
            Add(Start, "Start", "\uE768", chosen.Any(CanStart));
            Add(Pause, "Pause", "\uE769", chosen.Any(CanPause));
            Add(Stop, "Stop", "\uE71A", chosen.Any(j => !j.IsFinished));
            menu.Items.Add(new Separator());
            Add(Remove, "Remove from list", "\uE894", true);
            Add(Delete, chosen.Count == 1 ? "Delete file" : "Delete files", "\uE74D", true);
            menu.Items.Add(new Separator());
        }
        menu.Items.Add(Theme.MenuItem("Pause all", "\uE769", _downloads.PauseAll, null, Rows.Any(r => CanPause(r.Job))));
        menu.Items.Add(Theme.MenuItem("Start all paused", "\uE768", _downloads.ResumeAll, null, Rows.Any(r => r.Job.State == DownloadState.Paused)));
        menu.Items.Add(Theme.MenuItem("Clear finished", "\uE8FB", _downloads.ClearFinished, null, Rows.Any(r => r.Job.State is DownloadState.Completed or DownloadState.Cancelled)));
        return menu;
    }

    /// <summary>The keyboard goes there; nothing is selected by it.</summary>
    internal void FocusList() { if (List.ItemContainerGenerator.ContainerFromIndex(Math.Max(0, List.SelectedIndex)) is ListBoxItem item) item.Focus(); else List.Focus(); }

    string ITabContent.TabTitle => "Download manager";
    string ITabContent.TabTip => "Download manager";
    (string Glyph, string Brush) ITabContent.TabIcon => (LocationIcons.DownloadManager, "IconGreen");
    void ITabContent.Shown() => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () => { if (IsVisible && !IsKeyboardFocusWithin) FocusList(); });
    /// <summary>Only the tab: the downloads go on.</summary>
    bool ITabContent.CloseTab() { Closed?.Invoke(); return true; }
}
