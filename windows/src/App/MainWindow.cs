using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Kit;
using Microsoft.Win32;
using Valigia.Core;

namespace Valigia;

sealed class MainWindow : Window
{
    const string Key = "\uE8D7", Down = "\uE70D", Right = "\uE76C", Suitcase = "\uE821", Tick = "\uE73E", Warning = "\uE7BA";
    readonly Engine engine;
    readonly HashSet<string> open = [];
    readonly List<SectionView> views = [];
    readonly Grid root = new() { Height = double.NaN };
    readonly TextBlock title = Ui.Text("", 28, bold: true), subtitle = Ui.Text("", 14, faint: true);
    readonly Border middle = new(), bar = new();
    readonly ScrollViewer scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
    readonly Button packTab, unpackTab; readonly Border packMark, unpackMark;
    bool unpacking;
    /// True while the boxes are being set from here and not by a person.
    bool refreshing;

    public MainWindow(Engine engine)
    {
        this.engine = engine; Title = "Valigia"; Width = 860; Height = 700; MinWidth = 700; MinHeight = 480; WindowStartupLocation = WindowStartupLocation.CenterScreen; AllowDrop = true;
        (var left, packTab, packMark) = Tab("Pack", false); (var right, unpackTab, unpackMark) = Tab("Unpack", true);
        var head = Ui.Between(Ui.Column(2, title, subtitle), left, right); head.Margin = new Thickness(28, 18, 28, 16);
        foreach (var (e, h) in new (UIElement, GridLength)[] { (head, GridLength.Auto), (Ui.Divider(), GridLength.Auto), (middle, new GridLength(1, GridUnitType.Star)), (Ui.Divider(), GridLength.Auto), (bar, GridLength.Auto) })
        {
            Grid.SetRow(e, root.RowDefinitions.Count); root.RowDefinitions.Add(new RowDefinition { Height = h }); root.Children.Add(e);
        }
        Content = root; engine.Changed += Rebuild; engine.Touched += Touch;
        Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || engine.Busy) return; if (!unpacking) engine.Add(files); else if (files is [var one] && System.IO.Directory.Exists(one)) engine.Open(one); };
        PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.F5 && !engine.Busy) { engine.Say((string?)null); if (!unpacking) engine.Look(); else if (engine.Folder is { } f) engine.Open(f, true); e.Handled = true; } };
        Rebuild();
    }
    (Grid, Button, Border) Tab(string name, bool unpack)
    {
        var b = new Button { Content = Ui.Text(name), Padding = new Thickness(14, 7, 14, 9), Background = Brushes.Transparent, BorderThickness = new Thickness(0) }; AutomationProperties.SetName(b, name); AutomationProperties.SetAutomationId(b, "tab" + name);
        var mark = new Border { Width = 18, Height = 3, CornerRadius = new CornerRadius(1.5), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, IsHitTestVisible = false }; mark.SetResourceReference(Border.BackgroundProperty, "AccentFillColorDefaultBrush");
        b.Click += (_, _) => { if (engine.Busy) return; engine.Say((string?)null); Unpacking = unpack; }; return (new Grid { Children = { b, mark } }, b, mark);
    }
    public bool Unpacking { get => unpacking; set { unpacking = value; scroll.ScrollToTop(); Rebuild(); } }
    public void OpenSections(params string[] titles) => open.UnionWith(titles);
    public void Front() { if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); Native.SetForegroundWindow(new WindowInteropHelper(this).Handle); }
    /// The content without its window, for pictures.
    public UIElement Detach() { Content = null; root.Height = 640; return root; }

    void Rebuild()
    {
        title.Text = unpacking ? "Unpack" : "Pack"; subtitle.Text = unpacking ? "Look first, then choose what goes in place." : "Choose what comes along. Nothing leaves this PC.";
        packMark.Visibility = unpacking ? Visibility.Hidden : Visibility.Visible; unpackMark.Visibility = unpacking ? Visibility.Visible : Visibility.Hidden; AutomationProperties.SetItemStatus(packTab, unpacking ? "" : "Selected"); AutomationProperties.SetItemStatus(unpackTab, unpacking ? "Selected" : "");
        views.Clear(); scroll.Content = null; middle.Child = null; var sections = unpacking ? engine.Incoming : engine.Sections;
        if (unpacking && engine.Arrived == null) middle.Child = Empty(Suitcase, "Open a suitcase", "Choose a folder that Valigia packed. You see every change before it happens.", Ui.Button("Choose…", Choose, main: true));
        else if (!unpacking && sections.Count == 0) { var p = new ProgressBar { IsIndeterminate = !Theme.Still, Width = 180 }; AutomationProperties.SetName(p, "Looking"); middle.Child = Empty(null, "Looking around this PC…", "Asking winget can take a minute.", p); }
        else
        {
            var all = new StackPanel { Margin = new Thickness(20, 8, 20, 8) };
            if (unpacking && engine.FromWeb) { var t = Ui.Text(Lists.FromWeb); t.Foreground = Orange; t.VerticalAlignment = VerticalAlignment.Center; var line = Ui.Line(10, Ui.Glyph(Warning, 16, Orange), t); line.Margin = new Thickness(9, 10, 8, 10); all.Children.Add(line); all.Children.Add(Ui.Divider()); }
            foreach (var s in sections) { var v = new SectionView(this, s); views.Add(v); all.Children.Add(v.View); }
            scroll.Content = all; middle.Child = scroll;
        }
        Touch();
    }
    static StackPanel Empty(string? glyph, string title, string words, UIElement action)
    {
        var all = Ui.Column(10); void Put(FrameworkElement e, double gap) { e.HorizontalAlignment = HorizontalAlignment.Center; e.Margin = new Thickness(0, gap, 0, 0); all.Children.Add(e); }
        if (glyph != null) Put(Ui.Glyph(glyph, 44), 0); Put(Ui.Text(title, 20, bold: true), 14); Put(Ui.Text(words, faint: true), 6); Put((FrameworkElement)action, 18); all.VerticalAlignment = VerticalAlignment.Center; return all;
    }

    void Touch() { refreshing = true; try { foreach (var v in views) v.Refresh(); } finally { refreshing = false; } Bar(); }
    /// Hears a box that was clicked, and also one that a screen reader switched, which is not a click.
    void Hear(CheckBox c, Action<bool> a) { void Told(object s, RoutedEventArgs e) { if (!refreshing) a(c.IsChecked == true); } c.Checked += Told; c.Unchecked += Told; }
    void Bar()
    {
        var buttons = new List<UIElement>(); var words = engine.Message ?? ""; bool free = !engine.Busy;
        Button Do(string s, Action a, bool main = false, bool on = true) { var b = Ui.Button(s, a, main); b.IsEnabled = on; buttons.Add(b); return b; }
        if (!unpacking)
        {
            Do("Add a file…", AddFile, on: free); Do($"Pack {Lists.Size(engine.Size)}…", PackIt, true, free && !engine.Loading && engine.Sections.Count > 0);
        }
        else if (engine.Asking is { } list)
        {
            words = $"Install {(list.Count == 1 ? list[0][(list[0].IndexOf(':') + 1)..] : $"these {list.Count} programs")} now? This accepts their licences. Windows may ask for your permission along the way."; Do("Cancel", engine.Cancel); Do("Install", engine.Install, true);
        }
        else if (engine.Installing) Do("Stop", engine.Cancel);
        else
        {
            if (engine.CanUndo) Do("Undo last", engine.Undo, on: free);
            if (engine.Arrived != null) { Do("Other…", Choose, on: free); if (engine.Installable > 0) Do($"Install {engine.Installable}…", engine.Ask, on: free); Do($"Put {engine.ToPlace} in place", engine.Place, true, free && engine.ToPlace > 0); }
        }
        var text = Ui.Text(words, 13, faint: engine.Asking == null); AutomationProperties.SetAutomationId(text, "message"); AutomationProperties.SetLiveSetting(text, AutomationLiveSetting.Polite); text.Margin = new Thickness(0, 0, 16, 0);
        var row = Ui.Between(text, [.. buttons]);
        if (engine.Busy && !Theme.Still) { var p = new ProgressBar { IsIndeterminate = true, Height = 3, VerticalAlignment = VerticalAlignment.Top }; AutomationProperties.SetName(p, "Busy"); row.Margin = new Thickness(28, 14, 28, 16); bar.Child = new Grid { Children = { p, row } }; }
        else { row.Margin = new Thickness(28, 14, 28, 16); bar.Child = row; }
    }

    void Choose() { var d = new OpenFolderDialog { Title = "Choose a folder that Valigia packed" }; if (d.ShowDialog(this) == true) engine.Open(d.FolderName); }
    void AddFile() { var d = new OpenFileDialog { Title = "Add a file", Multiselect = true, InitialDirectory = engine.From.Root, Filter = "All files|*.*", DereferenceLinks = false, RestoreDirectory = true }; if (d.ShowDialog(this) == true) engine.Add(d.FileNames); }
    void PackIt()
    {
        if (Host.CustomData != null && Here.File("PACK_TO") is { } to) { engine.Pack(to); return; } // for tests
        var d = new OpenFolderDialog { Title = "Where should the suitcase go? Choose a private place: it describes your PC" }; if (d.ShowDialog(this) == true) engine.Pack(d.FolderName);
    }

    static Brush Orange => new SolidColorBrush(Theme.Dark ? Color.FromRgb(255, 170, 70) : Color.FromRgb(168, 72, 0));
    static TextBlock Say(string s, Brush? brush = null, bool faint = true) { var t = Ui.Text(s, 13, faint: faint); t.TextWrapping = TextWrapping.NoWrap; t.VerticalAlignment = VerticalAlignment.Center; if (brush != null) t.Foreground = brush; return t; }

    /// One line that opens to show what is in it.
    sealed class SectionView
    {
        public readonly StackPanel View = new();
        readonly MainWindow w; readonly Section s; readonly CheckBox? all; readonly TextBlock count = Say(""), chevron = Ui.Glyph(Right, 12); readonly StackPanel held; readonly TextBlock heldText = Say("", Orange);
        readonly StackPanel rows = new() { Margin = new Thickness(40, 0, 10, 12) }; readonly List<(Item Item, CheckBox Box)> boxes = []; readonly Button head; bool filled;
        bool ByHand => s.Title == Lists.ByHand;
        bool IsOn(Item i) => w.unpacking ? w.engine.IsTicked(i) : w.engine.IsOn(i);
        void Set(IEnumerable<Item> i, bool on) { if (w.engine.Busy) { w.Touch(); return; } if (w.unpacking) w.engine.Tick(i, on); else w.engine.Set(i, on); }

        public SectionView(MainWindow w, Section s)
        {
            this.w = w; this.s = s; held = Ui.Line(6, Ui.Glyph(Key, 13, Orange), heldText); held.Margin = new Thickness(12, 0, 0, 0);
            FrameworkElement mark;
            if (s.Free.Any())
            {
                mark = all = new CheckBox { MinWidth = 0, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center }; AutomationProperties.SetName(all, s.Title);
                w.Hear(all, _ =>
                {
                    var easy = s.Easy.ToList(); if (!easy.All(IsOn)) Set(easy, true); else if (s.Free.Any(IsOn)) Set(s.Free, false);
                    else w.open.Add(s.Title); // only things that want a tick of their own: show them
                    w.Touch();
                });
            }
            else { mark = Ui.Glyph(s.Items.Count == 0 ? "\uE946" : ByHand ? "\uE8FD" : Tick, 14); mark.Margin = new Thickness(3, 0, 0, 0); }
            var name = Ui.Text(s.Title, 15, bold: true); name.VerticalAlignment = VerticalAlignment.Center;
            var line = Ui.Between(Ui.Line(0, name, held), count, chevron); line.HorizontalAlignment = HorizontalAlignment.Stretch;
            head = new Button { Content = line, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(6, 9, 6, 9) }; AutomationProperties.SetName(head, "Show " + s.Title);
            head.Click += (_, _) => { if (!w.open.Remove(s.Title)) w.open.Add(s.Title); w.Touch(); };
            var top = new Grid { Margin = new Thickness(6, 2, 4, 2) }; top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) }); top.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetColumn(head, 1); top.Children.Add(mark); top.Children.Add(head);
            View.Children.Add(top); View.Children.Add(rows); View.Children.Add(Ui.Divider());
        }
        public void Refresh()
        {
            bool shown = w.open.Contains(s.Title); if (shown && !filled) Fill(); rows.Visibility = shown ? Visibility.Visible : Visibility.Collapsed; chevron.Text = shown ? Down : Right; AutomationProperties.SetItemStatus(head, shown ? "Open" : "Closed");
            var free = s.Free.ToList(); int on = free.Count(IsOn), back = w.unpacking ? 0 : s.Items.Count(i => i.Warning != null && !IsOn(i)); int failed = w.unpacking ? s.Items.Count(i => w.engine.Failure(i) != null) : 0;
            if (all != null) { all.IsChecked = on == 0 ? false : on == free.Count ? true : null; all.IsEnabled = !w.engine.Busy; }
            foreach (var (item, box) in boxes) { box.IsChecked = item.Fixed ? item.Warning == null : IsOn(item); box.IsEnabled = !item.Fixed && !w.engine.Busy; }
            held.Visibility = back + failed > 0 ? Visibility.Visible : Visibility.Collapsed; heldText.Text = failed > 0 ? $"{failed} failed" : $"{back} held back"; ((TextBlock)held.Children[0]).Text = failed > 0 ? "\uE7BA" : Key;
            count.Text = s.Items.Count == 0 ? "" : free.Count == 0 ? (w.unpacking && !ByHand && s.Items.All(i => i.Warning == null) ? "All here" : $"{s.Items.Count}") : $"{on} of {s.Items.Count}";
        }
        void Fill()
        {
            filled = true; if (s.Note != null) { var n = Ui.Text(s.Note, 13, faint: true); n.Margin = new Thickness(0, 2, 0, 6); rows.Children.Add(n); }
            foreach (var i in s.Items) rows.Children.Add(Row(i));
        }
        Grid Row(Item i)
        {
            var g = new Grid { MinHeight = 32 }; foreach (var wide in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = wide });
            void Put(UIElement e, int column) { Grid.SetColumn(e, column); g.Children.Add(e); }
            if (ByHand && w.unpacking) { var t = Ui.Text(i.Title); t.VerticalAlignment = VerticalAlignment.Center; Put(t, 0); }
            else { var c = Ui.Check(i.Title, false, _ => { }); w.Hear(c, v => { Set([i], v); w.Touch(); }); c.MinWidth = 0; c.VerticalAlignment = VerticalAlignment.Center; ((TextBlock)c.Content).TextWrapping = TextWrapping.NoWrap; boxes.Add((i, c)); Put(c, 0); }
            if (i.Detail is { } d) { var t = Say(d); t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = d; t.Margin = new Thickness(12, 0, 12, 0); Put(t, 1); }
            var end = Ui.Line(8);
            void Add(FrameworkElement e) { e.VerticalAlignment = VerticalAlignment.Center; e.Margin = new Thickness(8, 0, 0, 0); end.Children.Add(e); }
            var trouble = w.unpacking ? w.engine.Failure(i) : null;
            if ((i.Warning ?? trouble) is { } warning) { Add(Ui.Glyph(i.Warning != null && !w.unpacking ? Key : "\uE7BA", 13, Orange)); Add(Say(warning, Orange)); }
            else if (i.State is { } state) Add(Say(state, faint: state != "Replaces yours"));
            if (w.unpacking && i.Id.StartsWith("file:") && !i.Fixed && Valigia.Core.Rules.GroupOf(i.Id[5..]) != Group.Wallpapers) { var look = Ui.Button("Look", () => Preview.Show(w, i, w.engine.Compare(i))); look.Padding = new Thickness(10, 3, 10, 4); AutomationProperties.SetName(look, "Look at " + i.Title); Add(look); }
            if (i.Store is { } store) Add(Ui.Button("Open Microsoft Store", () => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-windows-store://pdp/?PFN=" + store) { UseShellExecute = true })?.Dispose()));
            if (!w.unpacking && s.Title == Group.Yours.Title()) Add(Ui.Button("Remove", () => w.engine.Forget(i.Id)));
            Put(end, 2); return g;
        }
    }
}
