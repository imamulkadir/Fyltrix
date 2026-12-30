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

/// <summary>A row of the Downloads tab. <see cref="Update"/> reads the job; speed comes from the last seconds.</summary>
internal sealed class DownloadRow(DownloadJob job) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    internal DownloadJob Job { get; } = job;
    private readonly Queue<(long At, long Done)> _last = new();

    private bool _checked;
    public bool Checked { get => _checked; set { if (_checked == value) return; _checked = value; PropertyChanged?.Invoke(this, new(nameof(Checked))); CheckedChanged?.Invoke(); } }
    internal event Action? CheckedChanged;

    public string Name { get; } = job.Source.Name;
    public ImageSource? Icon { get; } = ShellInfo.Icon(job.Source.Url, job.Source.IsDirectory, assumeType: true);
    public string Text { get; private set; } = "";
    public double Fraction { get; private set; }
    public bool Unknown { get; private set; }
    public Visibility BarShown { get; private set; }
    public string MainGlyph { get; private set; } = "";
    public string MainTip { get; private set; } = "";
    public string EndTip { get; private set; } = "";
    public Brush TextBrush { get; private set; } = Theme.Brush("Fg2");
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

        var size = total > 0 ? $"{FileOps.FormatSize(done)} of {FileOps.FormatSize(Math.Max(done, total))}" : done > 0 ? FileOps.FormatSize(done) : "";
        var files = Job.Source.IsDirectory && Job.Target != null ? $"{Job.FilesDone:N0} of {Job.Files:N0} files" : "";
        Text = string.Join(" · ", new[]
        {
            state switch
            {
                DownloadState.Queued => "Waiting", DownloadState.Connecting => Job.Source.IsDirectory && Job.Target == null ? "Reading the folder…" : "Connecting…", DownloadState.Pausing => "Stopping…",
                DownloadState.Paused => "Paused", DownloadState.Completed => "Finished", DownloadState.Failed => Job.Error ?? "Failed", DownloadState.Cancelled => "Cancelled", _ => "",
            },
            state == DownloadState.Cancelled ? "" : files,
            state is DownloadState.Completed ? FileOps.FormatSize(done) : state is DownloadState.Cancelled or DownloadState.Failed ? "" : size,
            PerSecond > 0 ? FileOps.FormatSize(PerSecond) + "/s" : "",
            PerSecond > 0 && total > done ? Left((total - done) / (double)PerSecond) : "",
            new Uri(Job.Source.Url).Authority,
        }.Where(s => s.Length > 0));
        Unknown = state == DownloadState.Downloading && total <= 0;
        Fraction = total > 0 ? Math.Min(1, (double)done / total) : 0;
        BarShown = Job.IsFinished ? Visibility.Collapsed : Visibility.Visible;
        (MainGlyph, MainTip) = state switch
        {
            DownloadState.Queued or DownloadState.Connecting or DownloadState.Downloading => ("\uE769", "Pause"),
            DownloadState.Paused or DownloadState.Pausing => ("\uE768", "Resume"),
            DownloadState.Failed or DownloadState.Cancelled => ("\uE72C", "Try again"),
            _ => ("\uE838", "Show in folder"),
        };
        EndTip = Job.IsFinished ? "Remove from this list" + (state == DownloadState.Completed ? " (the file stays)" : "") : "Cancel";
        TextBrush = Theme.Brush(state == DownloadState.Failed ? "Danger" : "Fg2");
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null)); // all of them
    }

    private static string Left(double seconds) => seconds < 60 ? "less than a minute left" : seconds < 5400 ? $"{seconds / 60:0} min left" : $"{seconds / 3600:0.0} h left";
}

/// <summary>The Downloads tab: every download of this window with its progress; pause, resume, cancel, try again.</summary>
internal sealed class DownloadsPage : Grid, ITabContent
{
    private const string Row = """
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <Grid Margin="10,8,6,8">
            <Grid.ColumnDefinitions><ColumnDefinition Width="28"/><ColumnDefinition Width="32"/><ColumnDefinition/><ColumnDefinition Width="Auto"/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
            <CheckBox IsChecked="{Binding Checked, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}" AutomationProperties.Name="{Binding Name}" VerticalAlignment="Center"/>
            <Image Grid.Column="1" Source="{Binding Icon}" Width="20" Height="20" HorizontalAlignment="Left" VerticalAlignment="Center"/>
            <StackPanel Grid.Column="2" VerticalAlignment="Center" Margin="0,0,12,0">
              <TextBlock Text="{Binding Name}" ToolTip="{Binding Name}" Foreground="{DynamicResource Fg1Brush}" FontWeight="SemiBold" TextTrimming="CharacterEllipsis"/>
              <ProgressBar Height="4" Margin="0,5,0,1" Maximum="1" Value="{Binding Fraction, Mode=OneWay}" IsIndeterminate="{Binding Unknown, Mode=OneWay}" Visibility="{Binding BarShown}" AutomationProperties.Name="{Binding Name}"/>
              <TextBlock Text="{Binding Text}" ToolTip="{Binding Text}" Foreground="{Binding TextBrush}" TextTrimming="CharacterEllipsis" Margin="0,3,0,0"/>
            </StackPanel>
            <Button Grid.Column="3" Tag="main" Content="{Binding MainGlyph}" ToolTip="{Binding MainTip}" AutomationProperties.Name="{Binding MainTip}" FontFamily="ICONS" Width="32" Height="32" Padding="0" VerticalAlignment="Center"/>
            <Button Grid.Column="4" Tag="end" Content="&#xE711;" ToolTip="{Binding EndTip}" AutomationProperties.Name="{Binding EndTip}" FontFamily="ICONS" Width="32" Height="32" Padding="0" Margin="4,0,0,0" VerticalAlignment="Center"/>
          </Grid>
        </DataTemplate>
        """;

    private readonly DownloadManager _downloads;
    private readonly Action<DownloadJob> _show, _open;
    private readonly Action<IReadOnlyList<DownloadJob>> _delete;
    private readonly TextBlock _summary = new() { VerticalAlignment = VerticalAlignment.Center, Foreground = Theme.Brush("Fg2"), TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _empty = new() { Text = "Nothing has been downloaded yet. Right-click a file on a web server and choose Download.", Foreground = Theme.Brush("Fg2"), Margin = new Thickness(20, 24, 20, 0), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
    internal ObservableCollection<DownloadRow> Rows { get; } = new();
    internal ListBox List { get; } = new() { BorderThickness = new Thickness(0), Background = Brushes.Transparent, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    /// <summary>For the ticked downloads. Start and Pause are for all while none is ticked.</summary>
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
        RowDefinitions.Add(new RowDefinition());

        Start.Click += (_, _) => { if (Chosen is { Count: > 0 } some) foreach (var j in some) downloads.Resume(j); else downloads.ResumeAll(); };
        Pause.Click += (_, _) => { if (Chosen is { Count: > 0 } some) foreach (var j in some.AsEnumerable().Reverse()) downloads.Pause(j); else downloads.PauseAll(); }; // the waiting ones first, so that none starts meanwhile
        Stop.Click += (_, _) => { foreach (var j in Chosen.AsEnumerable().Reverse()) downloads.Cancel(j); };
        Remove.Click += (_, _) => { foreach (var j in Chosen.AsEnumerable().Reverse()) downloads.Remove(j); };
        Delete.Click += (_, _) => _delete(Chosen);
        Clear.Click += (_, _) => downloads.ClearFinished();
        Name(Clear, "Clear finished", "Takes finished and stopped downloads off this list. The files stay.");
        AutomationProperties.SetName(CheckAll, "Select all downloads");
        CheckAll.Click += (_, _) => TickAll(CheckAll.IsChecked == true);
        var bar = new DockPanel { Margin = new Thickness(12, 10, 12, 8) };
        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right }; // two rows in a narrow window
        foreach (var b in new[] { Start, Pause, Stop, Remove, Delete, Clear }) { b.Margin = new Thickness(2, 0, 0, 0); buttons.Children.Add(b); }
        DockPanel.SetDock(buttons, Dock.Right);
        bar.Children.Add(buttons);
        DockPanel.SetDock(CheckAll, Dock.Left);
        bar.Children.Add(CheckAll);
        bar.Children.Add(_summary);
        Children.Add(bar);

        AutomationProperties.SetName(List, "Downloads");
        List.ItemsSource = Rows;
        List.ItemTemplate = (DataTemplate)XamlReader.Parse(Row.Replace("ICONS", Theme.IconFont));
        TextSearch.SetTextPath(List, nameof(DownloadRow.Name)); // also what a screen reader says for the row
        var item = new Style(typeof(ListBoxItem), TryFindResource(typeof(ListBoxItem)) as Style);
        item.Setters.Add(new Setter(AutomationProperties.NameProperty, new System.Windows.Data.Binding(nameof(DownloadRow.Name))));
        item.Setters.Add(new Setter(HorizontalAlignmentProperty, HorizontalAlignment.Stretch));
        List.ItemContainerStyle = item;
        ScrollViewer.SetHorizontalScrollBarVisibility(List, ScrollBarVisibility.Disabled);
        VirtualizingPanel.SetIsVirtualizing(List, true);
        VirtualizingPanel.SetVirtualizationMode(List, VirtualizationMode.Recycling);
        List.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((_, e) =>
        {
            if (e.OriginalSource is not Button { Tag: string what, DataContext: DownloadRow row }) return;
            if (what == "main") Main(row); else End(row);
        }));
        List.MouseDoubleClick += (_, e) => { if (e.OriginalSource is FrameworkElement { DataContext: DownloadRow { Job.State: DownloadState.Completed } row } at && VisualTree.FindAncestor<ButtonBase>(at) == null) _open(row.Job); };
        List.KeyDown += (_, e) =>
        {
            if (e.Key == Key.A && Keyboard.Modifiers == ModifierKeys.Control) { TickAll(true); e.Handled = true; return; }
            if (List.SelectedItem is not DownloadRow row || Keyboard.FocusedElement is ButtonBase) return;
            if (e.Key == Key.Enter && row.Job.State == DownloadState.Completed) _open(row.Job);
            else if (e.Key is Key.Space or Key.Enter) Main(row);
            else if (e.Key == Key.Delete) End(row);
            else return;
            e.Handled = true;
        };
        SetRow(List, 1);
        Children.Add(List);
        SetRow(_empty, 1);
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
        for (int i = Rows.Count; i < jobs.Count; i++) { var row = new DownloadRow(jobs[i]); row.CheckedChanged += ShowChosen; Rows.Add(row); } // they only ever come at the end
        foreach (var r in Rows) r.Update();
        int Count(params DownloadState[] states) => jobs.Count(j => states.Contains(j.State));
        int active = Count(DownloadState.Connecting, DownloadState.Downloading, DownloadState.Pausing), waiting = Count(DownloadState.Queued), paused = Count(DownloadState.Paused), failed = Count(DownloadState.Failed), done = Count(DownloadState.Completed);
        long speed = Rows.Sum(r => r.PerSecond);
        _summary.Text = string.Join(" · ", new[] { (active, "running"), (waiting, "waiting"), (paused, "paused"), (failed, "failed"), (done, "finished") }.Where(p => p.Item1 > 0).Select(p => $"{p.Item1:N0} {p.Item2}")) + (speed > 0 ? $" · {FileOps.FormatSize(speed)}/s" : "");
        Clear.IsEnabled = done + Count(DownloadState.Cancelled) > 0;
        ShowChosen();
        _empty.Visibility = jobs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The ticked downloads, in their order.</summary>
    internal List<DownloadJob> Chosen => Rows.Where(r => r.Checked).Select(r => r.Job).ToList();

    private bool _ticking;
    internal void TickAll(bool on)
    {
        _ticking = true;
        foreach (var r in Rows) r.Checked = on;
        _ticking = false;
        ShowChosen();
    }

    /// <summary>What the buttons would do now.</summary>
    private void ShowChosen()
    {
        if (_ticking) return;
        var chosen = Chosen;
        bool any = chosen.Count > 0;
        var meant = any ? chosen : Rows.Select(r => r.Job).ToList();
        CheckAll.IsChecked = !any ? false : chosen.Count == Rows.Count ? true : null;
        CheckAll.Visibility = Rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (any) _summary.Text = $"{chosen.Count:N0} selected";
        Name(Start, any ? "Start" : "Start all paused", any ? "Goes on with paused downloads, and tries failed and stopped ones again" : null);
        Name(Pause, any ? "Pause" : "Pause all");
        Name(Stop, "Stop", any ? "Ends the download and removes what has arrived of an unfinished file. To go on later, use Pause." : "Select downloads first");
        Name(Remove, "Remove from list", any ? "Finished files stay on the disk." : "Select downloads first");
        Name(Delete, "Delete files", any ? "Moves the files to the Recycle Bin and takes them off this list" : "Select downloads first");
        Start.IsEnabled = meant.Any(j => j.State == DownloadState.Paused || any && (j.State is DownloadState.Failed or DownloadState.Cancelled));
        Pause.IsEnabled = meant.Any(j => j.State is DownloadState.Queued or DownloadState.Connecting or DownloadState.Downloading);
        Stop.IsEnabled = any && chosen.Any(j => !j.IsFinished);
        Remove.IsEnabled = Delete.IsEnabled = any;
    }

    internal void FocusList() { if (List.SelectedIndex < 0 && Rows.Count > 0) List.SelectedIndex = 0; if (List.ItemContainerGenerator.ContainerFromIndex(Math.Max(0, List.SelectedIndex)) is ListBoxItem item) item.Focus(); else List.Focus(); }

    string ITabContent.TabTitle => "Download manager";
    string ITabContent.TabTip => "Download manager";
    (string Glyph, string Brush) ITabContent.TabIcon => (LocationIcons.DownloadManager, "IconGreen");
    void ITabContent.Shown() => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () => { if (IsVisible && !IsKeyboardFocusWithin) FocusList(); });
    /// <summary>Only the tab: the downloads go on.</summary>
    bool ITabContent.CloseTab() { Closed?.Invoke(); return true; }
}
