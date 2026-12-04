using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using RemBuro.Domain;
using static RemBuro.UI.Kit;

namespace RemBuro.UI
{
    // Presentation model shared by registries. The view only binds a page and dispatches gestures.
    internal sealed class PagedRows : INotifyPropertyChanged
    {
        const int Size = 8; List<Row> source = new List<Row>(), matches = new List<Row>(); int page, statusIndex;
        internal string Query = "", Filter = "Все статусы";
        public IEnumerable<Row> Items { get { return matches.Skip(page * Size).Take(Size); } }
        public string Summary { get { return "Найдено: " + matches.Count + "     ·     Страница " + (page + 1) + " из " + Pages; } }
        int Pages { get { return Math.Max(1,(matches.Count + Size - 1) / Size); } }
        public bool HasPrevious { get { return page > 0; } } public bool HasNext { get { return page < Pages - 1; } }
        internal void Set(IEnumerable<Row> rows, int index) { source = rows.ToList(); statusIndex = index; Apply(false); }
        internal void Move(int step) { page = Math.Max(0,Math.Min(Pages-1,page+step)); Notify(); }
        internal void Apply(bool reset = true)
        {
            string q = Query.Trim(); matches = source.Where(r => (Filter == "Все статусы" || r.Cells[statusIndex] == Filter) && r.Cells.Any(c => c != null && c.IndexOf(q,StringComparison.OrdinalIgnoreCase) >= 0)).ToList(); page = reset ? 0 : Math.Min(page,Pages-1); Notify();
        }
        public event PropertyChangedEventHandler PropertyChanged;
        void Notify() { PropertyChanged?.Invoke(this,new PropertyChangedEventArgs("")); }
    }
    internal sealed partial class Shell
    {
        readonly PagedRows devicesList = new PagedRows(), ordersList = new PagedRows();
        void ListPage(PagedRows vm, DataGrid table, IEnumerable<string> options, UIElement actions)
        {
            var panel = new DockPanel { DataContext = vm }; var input = Input(vm.Query,270); searchField = input; input.ToolTip = "Поиск по всем колонкам · Ctrl+F";
            var filters = new[]{ "Все статусы" }.Concat(options.Distinct().OrderBy(x => x)).ToArray();
            if (!filters.Contains(vm.Filter)) { vm.Filter = filters[0]; vm.Apply(); }
            var select = Select(filters,vm.Filter); select.MinWidth = 150;
            input.TextChanged += (s,e) => { vm.Query = input.Text; vm.Apply(); }; select.SelectionChanged += (s,e) => { vm.Filter = (string)select.SelectedItem; vm.Apply(); };
            Dock(panel,Bar(Text("Поиск",13,Muted,true),input,Text("Статус",13,Muted,true),select),System.Windows.Controls.Dock.Top); Dock(panel,actions,System.Windows.Controls.Dock.Top);
            var prev = Button("← Назад",() => vm.Move(-1)); var next = Button("Далее →",() => vm.Move(1)); prev.SetBinding(IsEnabledProperty,new Binding("HasPrevious")); next.SetBinding(IsEnabledProperty,new Binding("HasNext"));
            var count = Text("",13,Muted,true); count.SetBinding(TextBlock.TextProperty,new Binding("Summary")); var pager = Bar(prev,next,count); pager.Margin = M(0,8,0,0); Dock(panel,pager,System.Windows.Controls.Dock.Bottom);
            table.SetBinding(ItemsControl.ItemsSourceProperty,new Binding("Items")); panel.Children.Add(table); content.Content = panel;
        }
        void DevicesPage()
        {
            Heading("Реестр техники","Поиск по номеру, модели, владельцу и мастерской. Двойной щелчок открывает карточку.");
            devicesList.Set(data.Devices.OrderBy(d => d.Serial).Select(d => new Row(d.Id,d.Serial,d.Category,d.Caption,d.Owner,d.Branch,d.Condition)),5);
            var grid = Table("Серийный №|3","Вид|4","Марка и модель|4","Владелец|3","Мастерская|3","Состояние|3"); OpenRow(grid,ShowDevice);
            var actions = Bar(Button("+  Добавить",() => EditDevice(null),true),Button("Карточка",() => Selected(grid,ShowDevice)),Button("Изменить",() => Selected(grid,id => EditDevice(Operations.FindDevice(data,id)))));
            if (Manager) actions.Children.Add(Button("Удалить",() => Selected(grid,RemoveDevice)));
            ListPage(devicesList,grid,data.Devices.Select(d => d.Condition),actions);
        }
        void RemoveDevice(int id)
        {
            if (MessageBox.Show(this,"Удалить технику " + Operations.FindDevice(data,id).Serial + "?", "Подтверждение удаления", MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No) == MessageBoxResult.Yes)
                Do(async () => Saved(await service.Remove(id)));
        }
        void EditDevice(Device d)
        {
            var form = new Editor(this,d == null ? "Новая техника" : "Изменить технику","Серийный номер уникален. Гарантия — необязательное поле.");
            var serial = form.Field("Серийный номер",Input(d?.Serial)); var kind = form.Field("Вид техники",Input(d?.Category)); var brand = form.Field("Марка",Input(d?.Brand)); var model = form.Field("Модель",Input(d?.Model));
            var owner = form.Field("Владелец / код клиента",Input(d?.Owner)); var branch = form.Field("Мастерская",Input(d?.Branch)); var warranty = form.Field("Гарантия действует по",Date(d?.WarrantyUntil));
            form.Run(() => service.Save(new Device { Id = d?.Id ?? 0, Serial = serial.Text, Category = kind.Text, Brand = brand.Text, Model = model.Text, Owner = owner.Text, Branch = branch.Text, WarrantyUntil = warranty.SelectedDate }),s => {
                data = s; if (d == null) ShowDevice(s.ChangedId); else Render(); });
        }
        void DevicePage()
        {
            var d = Operations.FindDevice(data,deviceId); Heading(d.Caption,d.Category + "   /   Карточка техники   /   " + d.Serial);
            var stack = new StackPanel(); stack.Children.Add(Bar(Button("←  Реестр",() => Go(Screen.Devices)),Button("Изменить",() => EditDevice(d)),Button("Принять заявку",() => NewOrder(d.Id),true),Button("Печать карточки",() => Do(() => Output.PrintDevice(data,d)))));
            var info = Columns(1,1); At(info,Stack(Text("ВЛАДЕЛЕЦ И МАСТЕРСКАЯ",11,Green,true),Text(d.Owner + "   ·   " + d.Branch,17)),0); At(info,Stack(Text("СОСТОЯНИЕ И ГАРАНТИЯ",11,Green,true),Text(d.Condition + "   ·   по " + Day(d.WarrantyUntil),17)),1);
            var box = Box(info); box.Margin = M(0,0,0,12); stack.Children.Add(box);
            var g = Table("Заказ","Дата приёмки","Неисправность|2","Статус","К оплате"); g.Height = 290; g.ItemsSource = data.Orders.Where(o => o.DeviceId == d.Id).OrderByDescending(o => o.Id).Select(o => new Row(o.Id,o.Number,Day(o.Received),o.Fault,o.Status,Report.Money(o.Total))); OpenRow(g,ShowOrder);
            stack.Children.Add(Section("История обслуживания",Stack(Bar(Button("Открыть заявку",() => Selected(g,ShowOrder))),g))); content.Content = Scroll(stack);
        }
    }
}
