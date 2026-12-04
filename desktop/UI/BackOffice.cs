using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using RemBuro.Domain;
using static RemBuro.UI.Kit;

namespace RemBuro.UI
{
    internal sealed partial class Shell
    {
        List<ImportLine> preview; string importNote = "Файл ещё не выбран.";
        Report report;
        DateTime reportFrom = DateTime.Today.AddDays(-30), reportTo = DateTime.Today;
        void StockPage()
        {
            Heading("Склад запчастей","Приход пополняет остаток. Расход привязан к протоколу и сохраняет цену на момент списания.");
            var grid = Table("Артикул|2","Запчасть|4","Остаток|2","Минимум|2","Цена|2","Контроль|3"); grid.ItemsSource = data.Stock.OrderBy(p => p.Article).Select(p => new Row(p.Id,p.Article,p.Name,p.Stock.ToString(),p.Minimum.ToString(),Report.Money(p.Price),p.NeedsRestock ? "Пополнить" : "Достаточно"));
            var page = new DockPanel(); var actions=Bar(Button("Списать в заявку",() => Selected(grid,id => ConsumeForm(null,Operations.FindPart(data,id)))));
            if (Manager) {
                actions.Children.Add(Button("+ Приход",() => Selected(grid,id => {
                    var f=new Editor(this,"Приход запчасти",Operations.FindPart(data,id).Name); var qty=f.Field("Количество",Input()); f.Run(()=>service.Receive(id,Count(qty)),Saved);
                })));
                actions.Children.Add(Button("Новый артикул",() => {
                    var f=new Editor(this,"Запчасть","Остаток при создании — ноль. Поставку оформите приходом.");
                    var a=f.Field("Артикул",Input()); var n=f.Field("Название",Input()); var price=f.Field("Цена, ₽",Input()); var min=f.Field("Минимум, шт.",Input("0"));
                    f.Run(()=> { decimal v; int m; if (!decimal.TryParse(price.Text.Replace('.',','),out v) || !int.TryParse(min.Text,out m)) throw new DeskError("Проверьте цену и минимум."); return service.AddPart(a.Text,n.Text,v,m); },Saved);
                }));
            }
            Dock(page,actions,System.Windows.Controls.Dock.Top); page.Children.Add(grid); content.Content = page;
        }
        void ImportPage()
        {
            Heading("Импорт реестра","CSV в UTF-8 · разделитель «;» · одна единица техники на строку · до 1 МБ и 2000 записей.");
            var p = new DockPanel(); var instructions = Box(Stack(Text("ПОРЯДОК КОЛОНОК",11,Green,true),Text(Csv.Header,14,Ink,true),Text("Гарантия — дата ГГГГ-ММ-ДД или пусто. Пример в каталоге samples. Сначала проверка, затем запись.",13,Muted)),Pale,12); instructions.Margin = M(0,0,0,10); Dock(p,instructions,System.Windows.Controls.Dock.Top);
            var choose = Button("Выбрать CSV…",() => {
                var f = new OpenFileDialog { Filter = "CSV UTF-8 (*.csv)|*.csv",Title = "Импорт техники" }; if (f.ShowDialog(this) != true) return;
                preview = null; importNote = "Проверка не завершена: " + Path.GetFileName(f.FileName); Render();
                Do(async () => { var result = await Task.Run(() => Csv.Preview(data,Csv.ReadFile(f.FileName))); preview = result; int valid = result.Count(r => r.Device != null);
                    importNote = Path.GetFileName(f.FileName) + "    /    Готово: " + valid + "    ·    Ошибок: " + (result.Count-valid); Render(); });
            });
            var apply = Button("Импортировать корректные",() => {
                var good = preview?.Where(r => r.Device != null).ToArray(); if (good == null || good.Length == 0) return;
                if (MessageBox.Show(this,"Добавить единиц техники: " + good.Length + "? Строки с ошибками будут пропущены.","Подтвердить импорт",MessageBoxButton.YesNo,MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                Do(async () => { data = await service.Import(good.Select(v => v.Device)); foreach (var r in good) { r.Result = "Добавлено"; r.Device = null; } importNote = "Импорт завершён. Добавлено: " + good.Length + "   ·   Пропущено: " + (preview.Count-good.Length); Render(); });
            },true); apply.IsEnabled = preview != null && preview.Any(r => r.Device != null);
            Dock(p,Bar(choose,apply),System.Windows.Controls.Dock.Top); var note = Text(importNote,14,Muted,true); note.Margin = M(0,3,0,8); Dock(p,note,System.Windows.Controls.Dock.Top); var g = Table("Строка","Серийный номер|2","Результат проверки|6"); if (preview != null) g.ItemsSource = preview.Select(r => new Row(r.Line,r.Line.ToString(),r.Serial ?? "—",r.Result)); p.Children.Add(g); content.Content = p;
        }
        void MonitorPage()
        {
            Heading("Монитор мастерской","Состояние техники и простои открытых заказов. Обновление каждые 30 секунд, пока окно активно.");
            var p = new DockPanel(); var signals = Box(Stack(Text("ТРЕБУЮТ ВНИМАНИЯ",11,Rust,true),Text("Просрочено: " + Late + "   ·   Срочные заявки: " + data.Orders.Count(o => o.IsOpen && o.Priority == "Срочный") + "   ·   На минимуме: " + Low + " поз.",17,Ink,true),Text("Пополнить: " + (Low == 0 ? "нет" : string.Join(", ",data.Stock.Where(x => x.NeedsRestock).Select(x => x.Name))),13,Muted)),Late+Low > 0 ? Blush : Pale,12); signals.Margin = M(0,0,0,10); Dock(p,signals,System.Windows.Controls.Dock.Top);
            var g = Table("Серийный №|3","Модель|4","Мастерская|3","Состояние|3","В сервисе, дн.|3","Сигнал|3"); g.ItemsSource = data.Devices.Select(d => new { d, o = d.ActiveOrderId.HasValue ? Operations.FindOrder(data,d.ActiveOrderId.Value) : null }).OrderBy(x => x.o?.Due ?? DateTime.MaxValue).Select(x => new Row(x.d.Id,x.d.Serial,x.d.Caption,x.d.Branch,x.d.Condition,x.o == null ? "—" : x.o.DaysInService.ToString(),x.o == null ? "—" : x.o.Overdue ? "Просрочено" : x.o.Priority == "Срочный" ? "Срочно" : "По плану")); OpenRow(g,ShowDevice); p.Children.Add(g); content.Content = p;
        }
        void ReportsPage()
        {
            Heading("Отчёты мастерской","Выдачи и суммы — по дате выдачи, загрузка мастеров — по дню запланированной работы.");
            var p = new DockPanel(); var from = Date(reportFrom); var to = Date(reportTo);
            Dock(p,Bar(Text("С",13,Muted,true),from,Text("По",13,Muted,true),to,Button("Применить",() => { try { var a = NeedDate(from); var b = NeedDate(to); if (b < a) throw new DeskError("Конец периода раньше начала."); Do(async () => { var result=await service.GetReport(a,b); report=result; reportFrom=a; reportTo=b; Render(); }); } catch (DeskError ex) { MessageBox.Show(this,ex.Message,"Период"); } },true)),System.Windows.Controls.Dock.Top);
            var applied = Text("Отчёт за " + report.Period,17,Ink,true); applied.Margin = M(0,3,0,9); Dock(p,applied,System.Windows.Controls.Dock.Top);
            Dock(p,Bar(Button("Сохранить CSV…",() => Export(report,false)),Button("Сохранить PDF…",() => Export(report,true))),System.Windows.Controls.Dock.Top); var grid = Table("Показатель|3","Значение|2"); grid.ItemsSource = report.Rows.Select(r => new Row(0,r.Name,r.Value)); p.Children.Add(grid); content.Content = p;
        }
        void Export(Report r,bool pdf)
        {
            var ext = pdf ? "pdf" : "csv"; var f = new SaveFileDialog { Title = "Экспорт отчёта", Filter = ext.ToUpperInvariant() + "|*." + ext, DefaultExt = ext, FileName = "РемБюро_" + reportFrom.ToString("yyyyMMdd") + "_" + reportTo.ToString("yyyyMMdd") };
            if (f.ShowDialog(this) != true) return; Do(async () => { if (pdf) await Output.SaveReportPdf(f.FileName,r); else await Task.Run(() => File.WriteAllText(f.FileName,r.ExportCsv(),new UTF8Encoding(true))); MessageBox.Show(this,"Сохранено:\n" + f.FileName,"Отчёт"); });
        }
    }
}
