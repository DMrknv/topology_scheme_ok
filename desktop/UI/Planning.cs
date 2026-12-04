using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RemBuro.Domain;
using static RemBuro.UI.Kit;

namespace RemBuro.UI
{
    internal sealed partial class Shell
    {
        DateTime boardDay = DateTime.Today, calendarDay = DateTime.Today; bool week;
        const string DragKey = "RemBuro.OrderId";
        void BoardPage()
        {
            Heading("График работ","Перенесите карточку на мастера. Без мыши: откройте заявку → Назначить.");
            var p = new DockPanel(); var date = Date(boardDay); date.SelectedDateChanged += (s,e) => { if (date.SelectedDate.HasValue) { boardDay = date.SelectedDate.Value; Render(); } };
            Dock(p,Bar(Button("← День",() => { boardDay = boardDay.AddDays(-1); Render(); }),date,Button("День →",() => { boardDay = boardDay.AddDays(1); Render(); }),Button("Сегодня",() => { boardDay = DateTime.Today; Render(); })),System.Windows.Controls.Dock.Top);
            if (Manager) Dock(p,Bar(Button("Добавить мастера",() => {
                var f=new Editor(this,"Новый мастер","Мастер — ресурс графика, а не роль входа."); var name=f.Field("Имя мастера",Input()); var slots=f.Field("Мест в день (1–24)",Input());
                f.Run(()=>service.AddTech(name.Text,Count(slots)),Saved);
            })),System.Windows.Controls.Dock.Top);
            var cols = Columns(Enumerable.Repeat(1d,data.Team.Count+1).ToArray()); var team = new Tech[]{ null }.Concat(data.Team).ToArray();
            for (int i = 0; i < team.Length; i++) {
                var t = team[i]; var jobs = data.Orders.Where(o => o.IsOpen && o.TechId == t?.Id && (t == null || o.Planned == boardDay)).OrderBy(o => o.Due).ToList();
                var list = new StackPanel(); var header = Text(t == null ? "Без назначения" : t.Name,16,Ink,true); list.Children.Add(header); var count = Text(t == null ? jobs.Count + " в очереди" : jobs.Count + " / " + t.Slots + " мест",12,t != null && jobs.Count >= t.Slots ? Rust : Muted,true); count.Margin = M(0,2,0,9); list.Children.Add(count);
                foreach (var o in jobs) {
                    var card = Button("",() => ShowOrder(o.Id)); card.Content = Stack(Text(o.Number,12,Green,true),Text(Operations.FindDevice(data,o.DeviceId).Caption,15,Ink,true),Text(o.Status + "   ·   до " + Day(o.Due),12,Muted)); card.HorizontalContentAlignment = HorizontalAlignment.Left; card.Padding = new Thickness(8); card.Margin = M(0,0,0,7);
                    Point start = new Point(); card.PreviewMouseLeftButtonDown += (s,e) => start = e.GetPosition(card);
                    card.PreviewMouseMove += (s,e) => { var delta = e.GetPosition(card) - start; if (e.LeftButton == MouseButtonState.Pressed && (Math.Abs(delta.X) >= SystemParameters.MinimumHorizontalDragDistance || Math.Abs(delta.Y) >= SystemParameters.MinimumVerticalDragDistance)) DragDrop.DoDragDrop(card,new DataObject(DragKey,o.Id),DragDropEffects.Move); }; list.Children.Add(card);
                }
                if (jobs.Count == 0) list.Children.Add(Text("Нет заявок",13,Muted));
                var lane = Box(Scroll(list),Pale,10,Line); lane.Margin = M(0,0,6,0); lane.AllowDrop = true;
                lane.DragOver += (s,e) => { e.Effects = e.Data.GetDataPresent(DragKey) ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true; };
                lane.Drop += (s,e) => { if (!e.Data.GetDataPresent(DragKey)) return; int id = (int)e.Data.GetData(DragKey); e.Handled = true; Do(async () => Saved(await service.Assign(id,t?.Id,t == null ? null : (DateTime?)boardDay))); };
                At(cols,lane,i);
            }
            p.Children.Add(cols); content.Content = p;
        }
        static DateTime Monday(DateTime d) { return d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7)); }
        void CalendarPage()
        {
            Heading("Календарь сроков","Дата в ячейке — обещанный срок выдачи. Нажмите заказ-наряд, чтобы открыть заявку.");
            var p = new DockPanel(); string range = week ? Day(Monday(calendarDay)) + " — " + Day(Monday(calendarDay).AddDays(6)) : calendarDay.ToString("MMMM yyyy",Report.Russian);
            Action<int> move = n => { calendarDay = week ? calendarDay.AddDays(7*n) : calendarDay.AddMonths(n); Render(); };
            Dock(p,Bar(Button("←",() => move(-1)),Text(range,17,Ink,true),Button("→",() => move(1)),Button("Сегодня",() => { calendarDay = DateTime.Today; Render(); }),Button("Месяц",() => { week = false; Render(); },!week),Button("Неделя",() => { week = true; Render(); },week)),System.Windows.Controls.Dock.Top);
            Dock(p,Bar(Text("● Просрочено",12,Rust,true),Text("● Сегодня",12,"#926214",true),Text("● Впереди",12,Green,true),Text("● Архив",12,Muted,true)),System.Windows.Controls.Dock.Top);
            var month = new DateTime(calendarDay.Year,calendarDay.Month,1); var start = Monday(week ? calendarDay : month); int days = week ? 7 : ((month.AddMonths(1).AddDays(-1) - start).Days / 7 + 1)*7;
            var grid = Columns(1,1,1,1,1,1,1); var dayNames = new[]{"Пн","Вт","Ср","Чт","Пт","Сб","Вс"}; grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int i = 0; i < 7; i++) { var label = Text(dayNames[i],12,Muted,true); label.Margin = M(6,4,0,4); At(grid,label,i); }
            for (int j = 0; j < days; j++) {
                if (j % 7 == 0) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); var d = start.AddDays(j); bool today = d == DateTime.Today;
                var cell = Stack(Text(today ? d.Day + " · сегодня" : d.Day.ToString(),13,today ? Green : Muted,true));
                foreach (var o in data.Orders.Where(x => x.Due == d).OrderBy(x => x.Id)) {
                    var b = Button(o.Number,() => ShowOrder(o.Id)); bool live = o.IsOpen; b.MinHeight = 24; b.FontSize = 12; b.Padding = M(3,2,3,2); b.Margin = M(0,3,0,0);
                    b.Background = B(!live ? "#EBEEEB" : o.Overdue ? Blush : today ? "#FAE9BB" : "#DAEFD9"); b.Foreground = B(!live ? Muted : o.Overdue ? Rust : Ink); b.ToolTip = o.Status + " · " + o.Fault; cell.Children.Add(b);
                }
                var bg = Box(cell,!week && d.Month != calendarDay.Month ? "#F1F4F0" : "White",5,today ? Green : Line,4); bg.MinHeight = week ? 200 : 76; bg.Margin = new Thickness(1); At(grid,bg,j%7,1+j/7);
            }
            p.Children.Add(Scroll(grid)); content.Content = p;
        }
    }
}
