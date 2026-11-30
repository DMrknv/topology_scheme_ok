using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using RemBuro.Domain;
using RemBuro.Services;
using RemBuro.UI;

namespace RemBuro
{
    internal static class Program
    {
        [STAThread] static void Main()
        {
            bool first;
            using (var instance = new Mutex(true, @"Local\RemBuro.Desktop.v1", out first)) {
                if (!first) { MessageBox.Show("Рабочее место уже открыто.", "РемБюро"); return; }
                try {
                    Thread.CurrentThread.CurrentCulture = Report.Russian; Thread.CurrentThread.CurrentUICulture = Report.Russian;
                    FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("ru-RU")));
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream("RemBuro.Theme.xaml")) app.Resources = (ResourceDictionary)XamlReader.Load(r);
                    string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RemBuro");
                    app.Startup += (sender,args) => app.Dispatcher.BeginInvoke(new Action(() => {
                        bool remembered = Session.Remembered(dir); var service = new LocalDeskService(dir);
                        while (true) {
                            if (!remembered) { var login = new Login(dir); app.MainWindow = login; if (login.ShowDialog() != true) break; }
                            var shell = new Shell(service, dir); app.MainWindow = shell; shell.ShowDialog();
                            if (!shell.SignedOut) break; remembered = false;
                        }
                        app.Shutdown();
                    }));
                    app.Run();
                } catch (Exception ex) { MessageBox.Show("Не удалось запустить РемБюро.\n" + ex.GetBaseException().Message, "РемБюро", MessageBoxButton.OK, MessageBoxImage.Error); }
            }
        }
    }
}
