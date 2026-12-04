using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using RemBuro.Domain;
using RemBuro.Services;
using static RemBuro.UI.Kit;

namespace RemBuro.UI
{
    internal enum Screen { Home, Devices, Device, Orders, Order, Board, Calendar, Stock, Import, Monitor, Reports }
    internal sealed partial class Shell : Window
    {
        readonly IDeskService service;
        bool Manager { get { return service.Identity?.IsManager == true; } }
        Workshop data; Screen screen = Screen.Home, orderBack = Screen.Orders; int deviceId, orderId;
        readonly Dictionary<Screen,Button> nav = new Dictionary<Screen,Button>();
        readonly TextBlock title = Text("Открываем мастерскую…",30,Ink,true), subtitle = Text("",14,Muted), stamp = Text("",12,Muted);
        readonly ContentControl content = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) }; TextBox searchField; bool busy;
        internal bool SignedOut { get; private set; }
        internal Shell(IDeskService service)
        {
            this.service = service; SetResourceReference(StyleProperty,typeof(Window)); Title = "РемБюро · сервисная мастерская";
            Width = 1320; Height = 820; MinWidth = 1180; MinHeight = 720; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Width = Math.Max(MinWidth,Math.Min(Width,SystemParameters.WorkArea.Width)); Height = Math.Max(MinHeight,Math.Min(Height,SystemParameters.WorkArea.Height));
            var layout = new Grid(); layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(213) }); layout.ColumnDefinitions.Add(new ColumnDefinition());
            var rail = new DockPanel { Background = B(Pine), LastChildFill = true }; var identity = Stack(Text("▣   РемБюро",25,"White",true),Text("       СЕРВИС ТЕХНИКИ",11,"#B6D4BE",true)); identity.Margin = M(20,20,6,16); Dock(rail,identity,System.Windows.Controls.Dock.Top);
            var leave = Button("Выйти из профиля", EndSession); leave.HorizontalAlignment = HorizontalAlignment.Left; leave.Margin = M(0,6,0,0);
            var profile = Stack(Text(service.Identity.RoleName,15,"White",true),Text(service.Identity.Name,12,"#BED4C5"),leave); profile.Margin = M(17,8,8,14); Dock(rail,profile,System.Windows.Controls.Dock.Bottom);
            var links = new StackPanel { Margin = M(10,0,10,0) }; Action<string> group = name => { var l = Text(name,10,"#AFCCB8",true); l.Margin = M(11,10,0,4); links.Children.Add(l); };
            group("РАБОЧЕЕ МЕСТО"); Link(links,Screen.Home,"\uE80F","Обзор"); Link(links,Screen.Devices,"\uE7F8","Реестр техники"); Link(links,Screen.Orders,"\uE8FD","Заявки");
            group("ПЛАНИРОВАНИЕ"); Link(links,Screen.Board,"\uE8A9","График работ"); Link(links,Screen.Calendar,"\uE787","Календарь"); Link(links,Screen.Stock,"\uE7B8","Склад запчастей");
            group("ДАННЫЕ"); if (Manager) Link(links,Screen.Import,"\uE896","Импорт CSV"); Link(links,Screen.Monitor,"\uE9D9","Монитор"); if (Manager) Link(links,Screen.Reports,"\uE9EC","Отчёты"); rail.Children.Add(Scroll(links)); At(layout,rail,0);
            var work = new DockPanel { Margin = M(26,18,26,12) }; var top = new DockPanel(); var refresh = Button("Обновить   F5",Reload); Dock(top,refresh,System.Windows.Controls.Dock.Right);
            top.Children.Add(Text("МАСТЕРСКАЯ    /    РАБОЧЕЕ МЕСТО",11,Green,true)); Dock(work,top,System.Windows.Controls.Dock.Top);
            var heading = Stack(title,subtitle); heading.Margin = M(0,8,0,16); Dock(work,heading,System.Windows.Controls.Dock.Top);
            var footer = new DockPanel { Margin = M(0,8,0,0) }; Dock(footer,stamp,System.Windows.Controls.Dock.Right); footer.Children.Add(Text("●   Серверная мастерская     ·     Desktop 2.0",12,Muted)); Dock(work,footer,System.Windows.Controls.Dock.Bottom);
            work.Children.Add(content); At(layout,work,1); Content = layout;
            timer.Tick += (s,e) => { if (screen == Screen.Monitor && IsActive && !busy) Reload(); }; Loaded += (s,e) => { timer.Start(); Reload(); }; Closed += (s,e) => timer.Stop();
            Closing += (s,e) => { if (busy && !SignedOut) e.Cancel = true; };
            PreviewKeyDown += (s,e) => {
                if (busy) return;
                if (e.Key == Key.F5) { e.Handled = true; Reload(); }
                else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control && data != null) {
                    e.Handled = true;
                    if (searchField == null) Go(Screen.Devices);
                    // A newly navigated ContentPresenter is connected during layout.
                    Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => { searchField?.Focus(); searchField?.SelectAll(); }));
                }
                else if (e.Key == Key.Escape) { if (screen == Screen.Order) Go(orderBack); else if (screen == Screen.Device) Go(Screen.Devices); else return; e.Handled = true; }
            };
        }
        void Link(StackPanel rail, Screen page, string glyph, string name)
        {
            var item = Button("",() => Go(page)); item.Content = BarIcon(glyph,name); item.HorizontalContentAlignment = HorizontalAlignment.Left; item.BorderThickness = new Thickness(0); item.MinHeight = 34; item.Padding = M(10,5,8,5); item.Margin = M(0,0,0,2); nav.Add(page,item); rail.Children.Add(item);
        }
        UIElement BarIcon(string glyph,string name) { var p = new StackPanel { Orientation = Orientation.Horizontal }; var g = Glyph(glyph,16,"#C4E6C3"); g.Margin = M(0,0,12,0); p.Children.Add(g); p.Children.Add(Text(name,14,"White",true)); return p; }
        async void Do(Func<Task> action)
        {
            if (busy) return; busy = true; IsEnabled = false;
            try { await action(); } catch (Exception ex) { MessageBox.Show(this,Message(ex),"РемБюро · операция не выполнена",MessageBoxButton.OK,MessageBoxImage.Warning); }
            finally { busy = false; IsEnabled = true; }
        }
        internal void EndSession() { SignedOut=true; Close(); }
        void Reload() { Do(async () => { data = await service.Read(); if (screen==Screen.Reports) report=await service.GetReport(reportFrom,reportTo); Render(); }); }
        internal void Saved(Workshop s) { data = s; Render(); }
        internal void Go(Screen next) { if (data == null || (!Manager && (next==Screen.Reports || next==Screen.Import))) return;
            if (next==Screen.Reports) { Do(async () => { report=await service.GetReport(reportFrom,reportTo); screen=next; Render(); }); return; }
            screen = next; Render(); }
        internal void ShowDevice(int id) { deviceId = id; Go(Screen.Device); }
        internal void ShowOrder(int id) { if (screen != Screen.Order) orderBack = screen; orderId = id; Go(Screen.Order); }
        void Heading(string heading,string hint) { title.Text = heading; subtitle.Text = hint; }
        void Render()
        {
            if (screen==Screen.Device && !data.Devices.Any(d=>d.Id==deviceId)) screen=Screen.Devices;
            if (screen==Screen.Order && !data.Orders.Any(o=>o.Id==orderId)) screen=Screen.Orders;
            searchField = null; var active = screen == Screen.Device ? Screen.Devices : screen == Screen.Order ? Screen.Orders : screen;
            foreach (var kv in nav) kv.Value.Background = B(kv.Key == active ? "#37634F" : Pine);
            stamp.Text = "Получено с сервера   " + data.RefreshedAt.ToString("HH:mm:ss");
            switch (screen) {
                case Screen.Home: HomePage(); break; case Screen.Devices: DevicesPage(); break; case Screen.Device: DevicePage(); break;
                case Screen.Orders: OrdersPage(); break; case Screen.Order: OrderPage(); break; case Screen.Board: BoardPage(); break;
                case Screen.Calendar: CalendarPage(); break; case Screen.Stock: StockPage(); break; case Screen.Import: ImportPage(); break;
                case Screen.Monitor: MonitorPage(); break; case Screen.Reports: ReportsPage(); break;
            }
        }
        static Border Section(string name, UIElement body)
        { var h = Text(name,17,Ink,true); h.Margin = M(0,0,0,10); return Box(Stack(h,body)); }
        static Row SummaryRow(Order o, Workshop s) { return new Row(o.Id,o.Number,Operations.FindDevice(s,o.DeviceId).Caption,o.Status,Day(o.Due)); }
        static DataGrid SummaryTable() { return Table("Заказ", "Техника|2", "Статус", "Срок"); }
        int Late { get { return data.Orders.Count(o => o.Overdue); } }
        int Low { get { return data.Stock.Count(p => p.NeedsRestock); } }
        void HomePage()
        {
            Heading("Обзор мастерской", DateTime.Today.ToString("dddd, d MMMM yyyy",Report.Russian) + "   ·   Сводка рабочего места");
            var scroll = new StackPanel(); var cards = Columns(1,1,1,1);
            string[] labels = { "На учёте", "Исправна техника", "Открытые заявки", "Мастера в графике" };
            string[] numbers = { data.Devices.Count.ToString(), data.Devices.Count(d => d.Condition == "Исправна").ToString(), data.Orders.Count(o => o.IsOpen).ToString(), data.Team.Count.ToString() };
            Screen[] targets = { Screen.Devices,Screen.Devices,Screen.Orders,Screen.Board };
            for (int i = 0; i < 4; i++) { var dest = targets[i]; var b = Button("",() => Go(dest)); var l = Text(labels[i],13,Muted,true); var v = Text(numbers[i],26,Green,true); v.Margin = M(0,7,0,0); b.Content = Stack(l,v); b.Padding = new Thickness(15); b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Margin = M(0,0,8,0); At(cards,b,i); }
            scroll.Children.Add(cards); var strip = Button("",() => Go(Screen.Monitor)); strip.Background = B(Late > 0 || Low > 0 ? Blush : Pale); strip.Content = Text("Сигналы мастерской     /     Просрочено: " + Late + "     ·     Запчастей на минимуме: " + Low + "     →",14,Late > 0 || Low > 0 ? Rust : Green,true); strip.Margin = M(0,14,0,14); strip.Padding = new Thickness(12); strip.HorizontalContentAlignment = HorizontalAlignment.Left; scroll.Children.Add(strip);
            var next = data.Orders.Where(o => o.IsOpen).OrderBy(o => o.Due).Take(5).ToList(); var table = SummaryTable(); table.ItemsSource = next.Select(o => SummaryRow(o,data)); table.Height = 235; OpenRow(table,ShowOrder);
            var actions = Bar(Button("+  Принять заявку",() => NewOrder(),true),Button("Все заявки  →",() => Go(Screen.Orders))); scroll.Children.Add(Section("Ближайшие сроки",Stack(actions,table))); content.Content = Scroll(scroll);
        }
    }
}
