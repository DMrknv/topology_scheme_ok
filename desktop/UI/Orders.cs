using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using RemBuro.Domain;
using static RemBuro.UI.Kit;

namespace RemBuro.UI
{
    internal sealed partial class Shell
    {
        void OrdersPage()
        {
            Heading("Заявки на ремонт","Приёмка, гарантийные обращения и история каждого заказ-наряда.");
            ordersList.Set(data.Orders.OrderByDescending(o => Stage.Open(o.Status)).ThenBy(o => o.Due).Select(o => new Row(o.Id,o.Number,Operations.FindDevice(data,o.DeviceId).Caption,o.Priority,o.Status,data.TechName(o.TechId),Day(o.Due),o.Warranty ? "Гарантия" : "Платный")),3);
            var g = Table("Заказ|3","Техника|5","Приоритет|3","Статус|4","Мастер|4","Срок|3","Тип|3"); OpenRow(g,ShowOrder);
            ListPage(ordersList,g,Stage.All,Bar(Button("+  Принять заявку",() => NewOrder(),true),Button("Карточка заявки",() => Selected(g,ShowOrder))));
        }
        void NewOrder(int? onDevice = null)
        {
            var choices = data.Devices.Where(d => data.Active(d.Id) == null && (!onDevice.HasValue || onDevice == d.Id)).ToList();
            if (choices.Count == 0) { MessageBox.Show(this,"Нет свободной техники. Добавьте технику или завершите её текущую заявку.","Приёмка"); return; }
            var f = new Editor(this,"Приёмка в ремонт","Одна открытая заявка на единицу техники.","Создать заявку");
            var appliance = f.Field("Техника · серийный номер",Select(choices)); var fault = f.Field("Заявленная неисправность",Memo("")); var priority = f.Field("Приоритет",Select(Operations.Priorities));
            var due = f.Field("Срок выдачи",Date(DateTime.Today.AddDays(3))); var warranty = f.Field("Тип обращения",new CheckBox { Content = "Гарантийный случай · для клиента бесплатно" });
            f.Run(() => service.OpenOrder(((Device)appliance.SelectedItem).Id,fault.Text,(string)priority.SelectedItem,NeedDate(due),warranty.IsChecked == true),s => { data = s; ShowOrder(s.Orders.Last().Id); });
        }
        static TextBox Memo(string text) { var t = Input(text); t.MinHeight = 65; t.MaxHeight = 120; t.AcceptsReturn = true; t.TextWrapping = TextWrapping.Wrap; t.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; return t; }
        void OrderPage()
        {
            var o = Operations.FindOrder(data,orderId); var d = Operations.FindDevice(data,o.DeviceId);
            Heading(o.Number + "   /   " + o.Status, d.Caption + "   ·   " + d.Serial + "   ·   " + d.Owner); var p = new StackPanel(); bool open = Stage.Open(o.Status), editable = open && o.Status != Stage.Ready;
            var assign = Button("Назначить",() => AssignForm(o)); assign.IsEnabled = open; var state = Button("Сменить статус",() => StageForm(o),true); state.IsEnabled = open;
            var protocol = Button("Заполнить протокол",() => ProtocolForm(o)); protocol.IsEnabled = editable; var consume = Button("Списать деталь",() => ConsumeForm(o,null)); consume.IsEnabled = editable;
            p.Children.Add(Bar(Button("←  Назад",() => Go(orderBack)),assign,protocol,consume,state,Button("Печать",() => Do(() => Output.PrintOrder(data,o)))));
            var two = Columns(3,2); var left = Section("Приёмка и назначение",Stack(Text(o.Fault,17,Ink,true),Text("Приёмка: " + Day(o.Received) + "    ·    Срок: " + Day(o.Due),14,Muted),Text("Мастер: " + data.TechName(o.TechId) + "    ·    План: " + Day(o.Planned),14,Muted),Text("Приоритет: " + o.Priority,14,Muted))); left.Margin = M(0,0,8,0); At(two,left,0);
            At(two,Section(o.Warranty ? "Гарантийный случай" : "Платный ремонт",Stack(Text(Report.Money(o.Total),24,Green,true),Text("К оплате   ·   Работы: " + Report.Money(o.Labor) + "   ·   Детали: " + Report.Money(o.Materials),13,Muted))),1); p.Children.Add(two);
            var prot = Section("Диагностический протокол",Stack(Text("Заключение: " + (o.Diagnosis == "" ? "не заполнено" : o.Diagnosis)), Text("Работы: " + (o.Works == "" ? "не заполнены" : o.Works)),Text("Детали: " + (o.Parts.Count == 0 ? "не списывались" : string.Join(", ",o.Parts.Select(u => Operations.FindPart(data,u.PartId).Name + " × " + u.Quantity))),13,Muted))); prot.Margin = M(0,10,0,10); p.Children.Add(prot);
            var trace = Table("Дата и время|3","Событие|4","Основание|7"); trace.Height = 220; trace.ItemsSource = o.History.AsEnumerable().Reverse().Select(h => new Row(0,h.At.ToString("dd.MM.yyyy HH:mm"),h.Action,h.Reason)); p.Children.Add(Section("История заявки",trace)); content.Content = Scroll(p);
        }
        void AssignForm(Order o)
        {
            var f = new Editor(this,"Назначение мастера",o.Number + "   ·   Проверяется лимит заявок на выбранный день.");
            var people = new[]{ new Tech { Id = 0, Name = "Без назначения" } }.Concat(data.Team).ToList(); var who = f.Field("Мастер",Select(people,people.FirstOrDefault(t => t.Id == (o.TechId ?? 0)))); var date = f.Field("День работы",Date(o.Planned ?? DateTime.Today));
            f.Run(() => { var t = (Tech)who.SelectedItem; return service.Assign(o.Id,t.Id == 0 ? (int?)null : t.Id,t.Id == 0 ? null : (DateTime?)NeedDate(date)); },Saved);
        }
        void StageForm(Order o)
        {
            var f = new Editor(this,"Смена статуса",o.Number + "   ·   Сейчас: " + o.Status);
            var status = f.Field("Новый статус",Select(Stage.Next(o.Status))); var reason = f.Field("Основание перехода (обязательно)",Memo(""));
            f.Run(() => service.SetStage(o.Id,(string)status.SelectedItem,reason.Text),Saved);
        }
        void ProtocolForm(Order o)
        {
            var f = new Editor(this,"Диагностический протокол",o.Number + "   ·   После готовности протокол нельзя изменить.");
            var diagnosis = f.Field("Заключение диагностики",Memo(o.Diagnosis)); var work = f.Field("Выполненные работы и результат проверки",Memo(o.Works)); var price = f.Field("Стоимость работ, ₽ (без деталей)",Input(o.Labor.ToString(Report.Russian)));
            f.Run(() => { decimal v; if (!decimal.TryParse(price.Text.Replace('.',','),NumberStyles.Number,Report.Russian,out v)) throw new DeskError("Введите стоимость числом."); return service.SetProtocol(o.Id,diagnosis.Text,work.Text,v); },Saved);
        }
        void ConsumeForm(Order order, Part part)
        {
            var orders = data.Orders.Where(o => Stage.Open(o.Status) && o.Status != Stage.Ready && (order == null || order.Id == o.Id)).ToList(); var parts = data.Stock.Where(p => part == null || part.Id == p.Id).ToList();
            if (orders.Count == 0 || parts.Count == 0) { MessageBox.Show(this,"Для списания нужны запчасть и открытый протокол.","Склад"); return; }
            var f = new Editor(this,"Расход запчасти","Остаток уменьшится одновременно с записью в заказ-наряд.","Списать");
            var item = f.Field("Запчасть",Select(parts)); var job = f.Field("Заявка",Select(orders)); var qty = f.Field("Количество, шт.",Input("1"));
            f.Run(() => service.Consume(((Order)job.SelectedItem).Id,((Part)item.SelectedItem).Id,Count(qty)),Saved);
        }
    }
}
