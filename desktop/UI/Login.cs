using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using RemBuro.Services;
using static RemBuro.UI.Kit;

namespace RemBuro.UI
{
    internal sealed class Login : Window
    {
        internal Login(string dir)
        {
            SetResourceReference(StyleProperty, typeof(Window)); Title = "Вход · РемБюро"; Width = 1180; Height = 720; MinWidth = 1180; MinHeight = 720; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var grid = Columns(5,6); var hero = new Grid { Background = B(Pine) }; hero.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); hero.RowDefinitions.Add(new RowDefinition()); hero.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var brand = Text("▣   РемБюро",28,"#FFFFFF",true); brand.Margin = new Thickness(40); At(hero,brand,0,0);
            var label = Text("СЕРВИС БЫТОВОЙ ТЕХНИКИ    /    01",12,Lime,true); var headline = Text("От приёмки\nдо выдачи.",48,"#FFFFFF",true); headline.Margin = M(0,12,0,16);
            var intro = Stack(label,headline,Text("Заявки, диагностика и запчасти\nв одном рабочем месте.",18,"#CDDFD1")); intro.Margin = new Thickness(40); intro.VerticalAlignment = VerticalAlignment.Center; At(hero,intro,0,1);
            var foot = Text("DESKTOP   /   УЧЕБНАЯ МАСТЕРСКАЯ",12,Lime,true); foot.Margin = new Thickness(40); At(hero,foot,0,2); At(grid,hero,0);
            var email = Input(Session.Email); var pass = new PasswordBox { MaxLength = 128 }; var remember = new CheckBox { Content = "Запомнить вход на 12 часов", Margin = M(0,14,0,8) };
            var error = Text("",13,Rust); error.MinHeight = 24;
            var enter = Button("Войти в мастерскую   →",null,true); enter.IsDefault = true; enter.HorizontalContentAlignment = HorizontalAlignment.Center;
            var form = Stack(Text("РАБОЧЕЕ МЕСТО   /   ВХОД",12,Green,true),Text("Вход диспетчера",32,Ink,true),Text("Для локальной демонстрации сеть не требуется.",14,Muted));
            foreach (var f in new[] { new { Label = "E-mail", Control = (Control)email }, new { Label = "Пароль", Control = (Control)pass } }) { var l = Text(f.Label,13,Muted,true); l.Margin = M(0,17,0,4); form.Children.Add(l); form.Children.Add(f.Control); }
            form.Children.Add(remember); form.Children.Add(error); form.Children.Add(enter);
            var demo = Box(Stack(Text("ДЕМО-ДОСТУП",11,Green,true),Text(Session.Email + "   /   Praktika-42!",14)),Pale,13,Line); demo.Margin = M(0,18,0,0); form.Children.Add(demo);
            form.Width = 370; form.VerticalAlignment = VerticalAlignment.Center; At(grid,form,1); Content = grid;
            bool busy = false;
            enter.Click += async (s,e) => {
                if (busy) return; busy = true; form.IsEnabled = false; error.Text = "";
                try {
                    string user = email.Text, pwd = pass.Password;
                    if (!await Task.Run(() => Session.Verify(user,pwd))) { error.Text = "Неверный e-mail или пароль."; pass.SelectAll(); return; }
                    Session.Set(dir,remember.IsChecked == true); DialogResult = true;
                } catch (Exception ex) { error.Text = Message(ex); } finally { busy = false; form.IsEnabled = true; }
            };
            Closing += (s,e) => { if (busy && DialogResult != true) e.Cancel = true; };
            Loaded += (s,e) => pass.Focus();
        }
    }
}
