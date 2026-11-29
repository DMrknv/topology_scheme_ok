using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RemBuro.Domain;
using static RemBuro.UI.Kit;

namespace RemBuro.UI
{
    internal static class Output
    {
        static Task Print(string heading, IEnumerable<string> lines)
        {
            var dialog = new PrintDialog(); if (dialog.ShowDialog() != true) return Task.CompletedTask;
            var doc = new FlowDocument { PageWidth = dialog.PrintableAreaWidth, PageHeight = dialog.PrintableAreaHeight, ColumnWidth = dialog.PrintableAreaWidth, PagePadding = new Thickness(36), FontFamily = new FontFamily("Segoe UI"), FontSize = 13 };
            doc.Blocks.Add(new Paragraph(new Run("РемБюро   /   МАСТЕРСКАЯ")) { Foreground = B(Green), FontWeight = FontWeights.SemiBold });
            doc.Blocks.Add(new Paragraph(new Run(heading)) { FontSize = 23, FontWeight = FontWeights.Bold });
            foreach (var line in lines) doc.Blocks.Add(new Paragraph(new Run(line)) { Margin = new Thickness(0,3,0,3) });
            dialog.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator,heading); return Task.CompletedTask;
        }
        internal static Task PrintDevice(Workshop s, Device d)
        {
            var lines = new List<string> { d.Category + " · " + d.Caption, "Серийный №: " + d.Serial, "Владелец: " + d.Owner, "Мастерская: " + d.Branch, "Гарантия по: " + Day(d.WarrantyUntil), "Состояние: " + s.Condition(d.Id), "История обслуживания:" };
            lines.AddRange(s.Orders.Where(o => o.DeviceId == d.Id).OrderByDescending(o => o.Id).Select(o => o.Number + " · " + Day(o.Received) + " · " + o.Fault + " · " + o.Status)); return Print("Карточка техники · " + d.Serial,lines);
        }
        internal static Task PrintOrder(Workshop s, Order o)
        {
            var d = Operations.FindDevice(s,o.DeviceId); var lines = new List<string> { d + " · " + d.Owner, "Приёмка: " + Day(o.Received) + " · Срок: " + Day(o.Due), "Неисправность: " + o.Fault, "Статус: " + o.Status + " · " + s.TechName(o.TechId), "Заключение: " + o.Diagnosis, "Работы: " + o.Works };
            lines.AddRange(o.Parts.Select(u => Operations.FindPart(s,u.PartId).Name + " × " + u.Quantity + " по " + Report.Money(u.UnitPrice)));
            lines.Add((o.Warranty ? "Гарантия" : "Платный ремонт") + " · К оплате: " + Report.Money(o.Total)); lines.Add("История:"); lines.AddRange(o.History.Select(h => h.At.ToString("dd.MM.yyyy HH:mm") + " · " + h.Action + " · " + h.Reason)); return Print("Заказ-наряд " + o.Number,lines);
        }
        internal static Task SaveReportPdf(string path, Report report)
        {
            // WPF bitmap rendering needs STA, but should not occupy the window dispatcher.
            var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() => {
                try { WritePdf(path, ReportPage(report)); done.SetResult(true); }
                catch (Exception ex) { done.SetException(ex); }
            }) { IsBackground = true, Name = "RemBuro PDF" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return done.Task;
        }
        // Render Cyrillic with Windows fonts. PDF pages are raster (192 dpi), independent of printer drivers.
        const int W = 595, H = 842, PerPage = 16;
        internal static List<byte[]> ReportPage(Report report)
        {
            var result = new List<byte[]>(); int pages = (report.Rows.Count + PerPage - 1)/PerPage;
            for (int i = 0; i < pages; i++) {
                var visual = new DrawingVisual(); using (var c = visual.RenderOpen()) {
                    c.DrawRectangle(Brushes.White,null,new Rect(0,0,W,H)); c.DrawRectangle(B(Pine),null,new Rect(0,0,W,125));
                    Action<string,double,double,double,string,bool> text = (v,x,top,size,color,bold) => {
                        var face = new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,bold ? FontWeights.SemiBold : FontWeights.Normal,FontStretches.Normal);
                        var ft = new FormattedText(v,Report.Russian,FlowDirection.LeftToRight,face,size,B(color),1.0); c.DrawText(ft,new Point(x,top)); };
                    text("РемБюро   /   СЕРВИС БЫТОВОЙ ТЕХНИКИ",32,25,12,Lime,true); text("Отчёт мастерской",32,50,27,"White",true); text(report.Period,32,92,13,"#D2E7D6",false);
                    int y = 151; foreach (var row in report.Rows.Skip(i*PerPage).Take(PerPage)) { text(row.Name,32,y,12,Ink,false); text(row.Value,421,y,12,Green,true); c.DrawLine(new Pen(B(Line),1),new Point(32,y+25),new Point(562,y+25)); y += 38; }
                    text("Локальное издание  ·  " + DateTime.Now.ToString("dd.MM.yyyy HH:mm"),32,800,10,Muted,false); text((i+1) + " / " + pages,520,800,10,Muted,true);
                }
                var bmp = new RenderTargetBitmap(W*2,H*2,192,192,PixelFormats.Pbgra32); bmp.Render(visual); var jpg = new JpegBitmapEncoder { QualityLevel = 91 }; jpg.Frames.Add(BitmapFrame.Create(bmp)); using (var ms = new MemoryStream()) { jpg.Save(ms); result.Add(ms.ToArray()); }
            } return result;
        }
        internal static void WritePdf(string path, List<byte[]> pages)
        {
            using (var f = File.Create(path)) {
                Action<string> put = str => { byte[] buf = Encoding.ASCII.GetBytes(str); f.Write(buf,0,buf.Length); }; var offsets = new List<long> { 0 };
                Action<int,string> obj = (id,body) => { offsets.Add(f.Position); put(id + " 0 obj\n" + body + "\nendobj\n"); };
                put("%PDF-1.4\n"); obj(1,"<< /Type /Catalog /Pages 2 0 R >>"); obj(2,"<< /Type /Pages /Count " + pages.Count + " /Kids [" + string.Join(" ",Enumerable.Range(0,pages.Count).Select(i => (3+3*i) + " 0 R")) + "] >>");
                for (int i = 0; i < pages.Count; i++) { int id = 3+3*i; obj(id,"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /XObject << /Img " + (id+2) + " 0 R >> >> /Contents " + (id+1) + " 0 R >>");
                    const string cmd = "q 595 0 0 842 0 0 cm /Img Do Q\n"; obj(id+1,"<< /Length " + cmd.Length + " >>\nstream\n" + cmd + "endstream"); offsets.Add(f.Position);
                    put((id+2) + " 0 obj\n<< /Type /XObject /Subtype /Image /Width 1190 /Height 1684 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length " + pages[i].Length + " >>\nstream\n"); f.Write(pages[i],0,pages[i].Length); put("\nendstream\nendobj\n");
                }
                long xref = f.Position; put("xref\n0 " + offsets.Count + "\n0000000000 65535 f \n"); foreach (long n in offsets.Skip(1)) put(n.ToString("0000000000",CultureInfo.InvariantCulture) + " 00000 n \n"); put("trailer\n<< /Size " + offsets.Count + " /Root 1 0 R >>\nstartxref\n" + xref + "\n%%EOF\n");
            }
        }
    }
}
