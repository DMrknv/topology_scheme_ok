using System;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using RemBuro.Domain;

namespace RemBuro.UI
{
    public sealed class Row
    {
        public int Id { get; }
        public string[] Cells { get; }
        public Row(int id, params string[] cells) { Id = id; Cells = cells; }
    }
    internal static class Kit
    {
        internal const string Ink = "#193732", Muted = "#526C60", Pine = "#193E36", Green = "#176756", Lime = "#C3E9AA", Pale = "#ECF4EB", Paper = "#F4F7F2", Rust = "#9D482C", Blush = "#F9EDE4", Line = "#D4E0D5";
        internal static Brush B(string hex) { var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex); b.Freeze(); return b; }
        internal static Thickness M(double l, double t, double r, double b) { return new Thickness(l,t,r,b); }
        internal static TextBlock Text(string value, double size = 14, string color = Ink, bool bold = false)
        {
            return new TextBlock { Text = value ?? "", FontSize = size, Foreground = B(color), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        }
        internal static TextBlock Glyph(string glyph, int size = 18, string color = Green) { var t = Text(glyph, size, color); t.FontFamily = new FontFamily("Segoe MDL2 Assets"); return t; }
        internal static Border Box(UIElement child, string fill = "#FFFFFF", int pad = 16, string edge = Line, int radius = 10)
        { return new Border { Child = child, Background = B(fill), BorderBrush = B(edge), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(radius), Padding = new Thickness(pad) }; }
        internal static Button Button(string caption, Action click, bool primary = false)
        {
            var b = new Button { Content = caption, VerticalAlignment = VerticalAlignment.Center };
            if (primary) b.SetResourceReference(FrameworkElement.StyleProperty, "Primary");
            if (click != null) b.Click += (s,e) => click(); return b;
        }
        internal static WrapPanel Bar(params UIElement[] items)
        { var b = new WrapPanel(); foreach (FrameworkElement i in items) { i.Margin = M(0,0,8,7); b.Children.Add(i); } return b; }
        internal static StackPanel Stack(params UIElement[] items) { var p = new StackPanel(); foreach (var i in items) p.Children.Add(i); return p; }
        internal static Grid Columns(params double[] widths) { var g = new Grid(); foreach (var w in widths) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) }); return g; }
        internal static void At(Grid g, UIElement child, int column, int row = 0) { Grid.SetColumn(child,column); Grid.SetRow(child,row); g.Children.Add(child); }
        internal static void Dock(DockPanel panel, UIElement child, Dock where) { DockPanel.SetDock(child,where); panel.Children.Add(child); }
        internal static ScrollViewer Scroll(UIElement child) { return new ScrollViewer { Content = child, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }; }
        internal static TextBox Input(string value = "", int width = 0) { var t = new TextBox { Text = value ?? "" }; if (width > 0) t.Width = width; return t; }
        internal static ComboBox Select(IEnumerable values, object selected = null) { var c = new ComboBox { ItemsSource = values }; if (selected != null) c.SelectedItem = selected; if (c.SelectedIndex < 0 && c.Items.Count > 0) c.SelectedIndex = 0; return c; }
        internal static DatePicker Date(DateTime? value) { return new DatePicker { SelectedDate = value }; }
        internal static DateTime NeedDate(DatePicker date) { return date.SelectedDate ?? throw new DeskError("Выберите дату."); }
        internal static int Count(TextBox t) { int n; if (!int.TryParse(t.Text, out n) || n <= 0) throw new DeskError("Введите положительное целое количество."); return n; }
        internal static string Day(DateTime? d) { return d?.ToString("dd.MM.yyyy") ?? "—"; }
        internal static DataGrid Table(params string[] headers)
        {
            var table = new DataGrid();
            for (int i = 0; i < headers.Length; i++) {
                var h = headers[i].Split('|'); int weight = h.Length == 2 ? int.Parse(h[1]) : 1;
                var style = new Style(typeof(TextBlock)); style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
                style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, new Binding("Cells[" + i + "]")));
                table.Columns.Add(new DataGridTextColumn { Header = h[0], Binding = new Binding("Cells[" + i + "]"), Width = new DataGridLength(weight, DataGridLengthUnitType.Star), CanUserSort = false, ElementStyle = style });
            }
            return table;
        }
        internal static void OpenRow(DataGrid g, Action<int> open)
        {
            g.MouseDoubleClick += (s,e) => { var src = e.OriginalSource as DependencyObject; if (src != null && ItemsControl.ContainerFromElement(g,src) is DataGridRow && g.SelectedItem is Row r) open(r.Id); };
            g.PreviewKeyDown += (s,e) => { if (e.Key == Key.Enter && g.SelectedItem is Row r) { e.Handled = true; open(r.Id); } };
        }
        internal static void Selected(DataGrid g, Action<int> action) { if (g.SelectedItem is Row r) action(r.Id); else MessageBox.Show("Сначала выберите строку.", "РемБюро", MessageBoxButton.OK, MessageBoxImage.Information); }
        internal static string Message(Exception ex) { return ex is System.Text.DecoderFallbackException ? "Не удалось прочитать текст. Сохраните CSV в кодировке UTF-8." : ex.Message; }
    }

    // Reusable modal editor: validation/storage errors stay in the form and keep entered values.
    internal sealed class Editor : Window
    {
        readonly StackPanel fields = new StackPanel(); readonly TextBlock error = Kit.Text("", 13, Kit.Rust); readonly Button save;
        bool writing;
        internal Editor(Window owner, string title, string hint, string submit = "Сохранить")
        {
            SetResourceReference(StyleProperty, typeof(Window)); Owner = owner; Title = title + " · РемБюро"; Width = 540; Height = 590; MinHeight = 350; MinWidth = 440; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var p = new DockPanel { Margin = new Thickness(22) }; var head = Kit.Stack(Kit.Text(title,25,Kit.Ink,true), Kit.Text(hint,13,Kit.Muted)); head.Margin = Kit.M(0,0,0,12); Kit.Dock(p,head,Dock.Top);
            save = Kit.Button(submit,null,true); save.IsDefault = true;
            var cancel = Kit.Button("Отмена", () => Close()); cancel.IsCancel = true;
            error.Margin = Kit.M(0,8,0,8); Kit.Dock(p,Kit.Stack(error,Kit.Bar(save,cancel)),Dock.Bottom); p.Children.Add(Kit.Scroll(fields)); Content = p;
            Closing += (s,e) => { if (writing) e.Cancel = true; };
        }
        internal T Field<T>(string label, T control) where T : FrameworkElement
        { var l = Kit.Text(label,13,Kit.Muted,true); l.Margin = Kit.M(0,8,0,4); fields.Children.Add(l); fields.Children.Add(control); return control; }
        internal void Run(Func<Task<Workshop>> change, Action<Workshop> done)
        {
            save.Click += async (s,e) => {
                if (writing) return; error.Text = ""; writing = true; IsEnabled = false;
                try { var data = await change(); writing = false; Close(); done(data); }
                catch (Exception ex) { error.Text = Kit.Message(ex); } finally { writing = false; IsEnabled = true; }
            }; ShowDialog();
        }
    }
}
