using System;
using System.Threading.Tasks;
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
                    var endpoint = Session.Endpoint(Environment.GetEnvironmentVariable("REMBURO_API_URL"));
                    app.Startup += async (sender,args) => {
                        await Task.Yield();
                        try {
                            using (var service = new DeskService(endpoint)) {
                                while (true) {
                                    var login=new Login(service); app.MainWindow=login;
                                    if (login.ShowDialog()!=true) break;
                                    var shell=new Shell(service); app.MainWindow=shell;
                                    Action expired=() => shell.Dispatcher.BeginInvoke(new Action(shell.EndSession));
                                    service.Expired+=expired;
                                    try { shell.ShowDialog(); } finally { service.Expired-=expired; }
                                    try { await service.Logout(); } catch (Exception) { MessageBox.Show("Локальный сеанс закрыт. Сервер не подтвердил отзыв; токен ограничен сроком действия.","РемБюро"); }
                                    if (!shell.SignedOut) break;
                                }
                            }
                        } catch (Exception e) { MessageBox.Show(e.Message,"РемБюро"); }
                        finally { app.Shutdown(); }
                    };
                    app.Run();
                } catch (Exception ex) { MessageBox.Show("Не удалось запустить РемБюро.\n" + ex.GetBaseException().Message, "РемБюро", MessageBoxButton.OK, MessageBoxImage.Error); }
            }
        }
    }
}
