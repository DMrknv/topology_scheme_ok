using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Markup;
using RemBuro.Domain;
using RemBuro.Services;
using RemBuro.UI;

namespace RemBuro.Checks
{
    // Optional Windows STA smoke checks. Does not use the operator's workshop or printer.
    internal static class WindowsChecks
    {
        internal static void Run(string temp)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            using (var stream = typeof(Shell).Assembly.GetManifestResourceStream("RemBuro.Theme.xaml")) app.Resources = (ResourceDictionary)XamlReader.Load(stream);
            Session.Set(temp,true); Checks.Ok(Session.Remembered(temp),"Windows DPAPI session"); Session.Set(temp,false); Checks.Ok(!Session.Remembered(temp),"sign out");
            var dir=Path.Combine(temp,"ui"); var login = new Login(dir); var shell = new Shell(new LocalDeskService(dir),dir); var size = new Size(1180,720);
            login.Measure(size); login.Arrange(new Rect(size)); shell.Measure(size); shell.Arrange(new Rect(size)); Checks.Ok(login.MinWidth==1180 && shell.MinHeight==720,"WPF windows and resources");
            var demo=Demo.Create(); shell.Saved(demo);
            foreach (Screen screen in Enum.GetValues(typeof(Screen))) {
                if (screen==Screen.Device) shell.ShowDevice(demo.Devices.First().Id);
                else if (screen==Screen.Order) shell.ShowOrder(demo.Orders.Last().Id);
                else shell.Go(screen);
                shell.Measure(size); shell.Arrange(new Rect(size)); shell.UpdateLayout();
            }
            Checks.Ok(true,"all desktop screens construct at minimum size");
            var report=Report.Build(demo,DateTime.Today.AddMonths(-2),DateTime.Today); var target=Path.Combine(temp,"test.pdf"); Output.SaveReportPdf(target,report).GetAwaiter().GetResult();
            Checks.Ok(new FileInfo(target).Length>10000 && File.ReadLines(target).First()=="%PDF-1.4","WPF report PDF"); shell.Close(); login.Close(); app.Shutdown();
        }
    }
}
