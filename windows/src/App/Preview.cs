using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Kit;
using Valigia.Core;

namespace Valigia;

/// What a file from a suitcase holds, and what would change, before it is put in place.
static class Preview
{
    public static void Show(Window owner, Item i, IReadOnlyList<Diff.Line>? lines)
    {
        var w = new Window { Title = i.Title, Owner = owner, Width = 760, Height = 560, MinWidth = 420, MinHeight = 300, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false, Content = Content(i, lines) };
        w.PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) w.Close(); }; w.ShowDialog();
    }
    public static Grid Content(Item i, IReadOnlyList<Diff.Line>? lines)
    {
        bool replaces = lines?.Any(l => l.Kind != Diff.Kind.New) == true;
        var words = lines == null ? "This is not plain text, so it can’t be shown. Leave it out unless you know what it is." : replaces ? "Lines with + come in, lines with − go. The rest stays." : "This file is new here. This is all of it.";
        var head = Ui.Column(2, Ui.Text(i.Title, 20, bold: true), Ui.Text((i.Detail is { } d ? d + "\\" : "") + i.Title, 13, faint: true), Ui.Text(words, 13, faint: true)); head.Margin = new Thickness(24, 18, 24, 14);
        // A list that only draws what is on show, so that long files open at once.
        var list = new ListBox { ItemsSource = lines ?? [], BorderThickness = new Thickness(0), Background = Brushes.Transparent, Padding = new Thickness(16, 8, 16, 8), HorizontalContentAlignment = HorizontalAlignment.Stretch }; AutomationProperties.SetName(list, "Content");
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled); VirtualizingPanel.SetScrollUnit(list, ScrollUnit.Pixel);
        list.ItemTemplate = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(LineView)) };
        var style = new Style(typeof(ListBoxItem)); foreach (var (p, v) in new (DependencyProperty, object)[] { (Control.PaddingProperty, new Thickness(0)), (FrameworkElement.MarginProperty, new Thickness(0)), (FrameworkElement.MinHeightProperty, 0.0), (Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch), (UIElement.FocusableProperty, false) }) style.Setters.Add(new Setter(p, v));
        var box = new FrameworkElementFactory(typeof(ContentPresenter)); style.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(ListBoxItem)) { VisualTree = box })); list.ItemContainerStyle = style;
        var g = new Grid(); foreach (var (e, h) in new (UIElement, GridLength)[] { (head, GridLength.Auto), (Ui.Divider(), GridLength.Auto), (list, new GridLength(1, GridUnitType.Star)) }) { Grid.SetRow(e, g.RowDefinitions.Count); g.RowDefinitions.Add(new RowDefinition { Height = h }); g.Children.Add(e); }
        return g;
    }
    sealed class LineView : TextBlock
    {
        public LineView()
        {
            FontFamily = new FontFamily("Cascadia Mono, Consolas"); FontSize = 13; TextWrapping = TextWrapping.Wrap; Padding = new Thickness(8, 2, 8, 2);
            DataContextChanged += (_, _) =>
            {
                if (DataContext is not Diff.Line l) return; Inlines.Clear(); Inlines.Add(new Run((l.Kind switch { Diff.Kind.New => "+ ", Diff.Kind.Gone => "− ", _ => "  " }) + l.Text));
                Foreground = new SolidColorBrush(Theme.Text); Background = l.Kind switch { Diff.Kind.New => new SolidColorBrush(Color.FromArgb(46, 60, 170, 90)), Diff.Kind.Gone => new SolidColorBrush(Color.FromArgb(46, 220, 70, 50)), _ => Brushes.Transparent };
            };
        }
    }
}
