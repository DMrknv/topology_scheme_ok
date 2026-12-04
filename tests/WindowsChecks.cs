using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using System.Windows;
using System.Windows.Markup;
using RemBuro.Domain;
using RemBuro.Services;
using RemBuro.UI;
namespace RemBuro.Checks
{
    internal static class WindowsChecks
    {
        static IEnumerable<string> Labels(DependencyObject parent) {
            foreach (object child in LogicalTreeHelper.GetChildren(parent)) {
                if (child is TextBlock) yield return ((TextBlock)child).Text;
                if (child is DependencyObject) foreach (var text in Labels((DependencyObject)child)) yield return text;
            }
        }
        internal static void Run(string temp) {
            var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            using (var s=typeof(Shell).Assembly.GetManifestResourceStream("RemBuro.Theme.xaml")) app.Resources=(ResourceDictionary)XamlReader.Load(s);
            using (var service=new DeskService(new Uri("https://example.invalid/index.php"))) {
                var login=new Login(service); var size=new Size(1180,720); login.Measure(size); login.Arrange(new Rect(size));
                Checks.Ok(login.MinWidth==1180 && service.Identity==null,"login starts unauthenticated"); login.Close();
            }
            foreach (var role in new[]{"duty","manager"}) {
                using (var service=new DeskService(new Uri("https://example.invalid/index.php"),new Checks.TestGateway(role))) {
                    service.Login(role+"@example.invalid","test request").GetAwaiter().GetResult();
                    var shell=new Shell(service); shell.Saved(new Workshop()); var labels=Labels(shell).ToArray();
                    Checks.Ok(labels.Contains("Реестр техники") && labels.Contains("Импорт CSV")==service.Identity.IsManager && labels.Contains("Отчёты")==service.Identity.IsManager,"role navigation");
                    foreach (var screen in new[]{Screen.Devices,Screen.Orders,Screen.Board,Screen.Calendar,Screen.Stock,Screen.Monitor}) shell.Go(screen);
                    shell.Close();
                }
            }
            var r=new Report { Period="Период" }; r.Rows.Add(new Metric { Name="Выдано заказов",Value="0" });
            var path=Path.Combine(temp,"report.pdf"); Output.SaveReportPdf(path,r).GetAwaiter().GetResult();
            Checks.Ok(new FileInfo(path).Length>1000,"PDF export"); app.Shutdown();
        }
    }
}
