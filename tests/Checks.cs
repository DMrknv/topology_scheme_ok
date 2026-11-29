using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using RemBuro.Domain;
using RemBuro.Services;
using RemBuro.UI;

namespace RemBuro.Checks
{
    internal static class Checks
    {
        static int count;
        internal static void Ok(bool test,string label) { if (!test) throw new Exception(label); Console.WriteLine("OK  " + label); count++; }
        static void Reject(Action f,string name) { try { f(); } catch (DeskError) { Ok(true,name); return; } throw new Exception("Expected rejection: " + name); }
        static Device Device(string serial) { return new Device { Serial=serial, Brand="А", Model="Б", Owner="Клиент Т", Branch="Тест", Category="Печь", WarrantyUntil=DateTime.Today.AddMonths(1) }; }
        [STAThread] static int Main(string[] args)
        {
            string temp = Path.Combine(Path.GetTempPath(),"RemBuro-test-" + Guid.NewGuid().ToString("N"));
            try {
                Domain(); Import(); Paging(); Store(temp).GetAwaiter().GetResult();
                Ok(Session.Verify(" DESK@REMBURO.TEST ","Praktika-42!") && !Session.Verify(Session.Email,"incorrect"),"demo login");
                if (args.Contains("--windows")) WindowsChecks.Run(temp);
                Console.WriteLine("Passed: " + count); return 0;
            } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            finally { if (Directory.Exists(temp)) Directory.Delete(temp,true); }
        }
        static void Domain()
        {
            var s = Demo.Create(); var today = DateTime.Today; Ok(s.Devices.Count == 14 && s.Orders.Count(o => o.Status == Stage.Issued) == 20 && s.Orders.Count(o => Stage.Open(o.Status)) == 8,"seed");
            var d = Operations.SaveDevice(s,Device(" Test-1 ")); Ok(d.Serial=="Test-1","trim on create"); Reject(() => Operations.SaveDevice(s,Device("test-1")),"duplicate serial");
            d.Brand="Новая марка"; Operations.SaveDevice(s,d); Ok(s.Devices.Count==15 && Operations.FindDevice(s,d.Id).Brand=="Новая марка","edit device");
            Reject(() => Operations.CreateOrder(s,d.Id,"Отказ","Срочный",today.AddDays(-1),false),"past due at intake");
            Reject(() => Operations.CreateOrder(s,s.Devices[9].Id,"Отказ","Срочный",today,true),"expired warranty");
            var order = Operations.CreateOrder(s,d.Id,"Не греет","Срочный",today,true); Reject(() => Operations.CreateOrder(s,d.Id,"Отказ","Срочный",today,false),"one open order per device");
            Reject(() => Operations.DeleteDevice(s,d.Id),"history protects device"); Reject(() => Operations.ChangeStage(s,order.Id,Stage.Diagnose,"Осмотр"),"assign before diagnosis");
            var tech = s.Team[0]; var schedule = today.AddDays(10); Operations.Assign(s,order.Id,tech.Id,schedule);
            for (int i=1;i<tech.Slots;i++) { var other = s.Orders.Where(o=>Stage.Open(o.Status) && o.Id != order.Id && o.Planned != schedule).First(); Operations.Assign(s,other.Id,tech.Id,schedule); }
            var extra = s.Orders.First(o=>Stage.Open(o.Status) && o.Planned != schedule); Reject(() => Operations.Assign(s,extra.Id,tech.Id,schedule),"capacity guard"); Operations.Assign(s,order.Id,tech.Id,schedule); Ok(s.Load(tech.Id,schedule)==tech.Slots,"self reassignment does not double count");
            Reject(() => Operations.ChangeStage(s,order.Id,Stage.Cancel," "),"reason required"); Operations.ChangeStage(s,order.Id,Stage.Diagnose,"Мастер принял");
            Reject(() => Operations.ChangeStage(s,order.Id,Stage.Ready,"Пропуск"),"no skipped stages"); Reject(() => Operations.ChangeStage(s,order.Id,Stage.Repair,"Ремонт"),"diagnosis required");
            Operations.Protocol(s,order.Id,"Отказ датчика","",250m); Operations.ChangeStage(s,order.Id,Stage.Repair,"Согласовано"); Reject(() => Operations.ChangeStage(s,order.Id,Stage.Ready,"Готово"),"works required");
            var p = s.Stock.First(); int stock = p.Stock; Reject(() => Operations.Consume(s,order.Id,p.Id,stock+1),"no negative stock"); Operations.Consume(s,order.Id,p.Id,2); var unit = p.Price; p.Price+=10; Ok(p.Stock==stock-2 && order.Materials==2*unit,"consumption and price snapshot");
            Operations.Receive(s,p.Id,1); Ok(p.Stock==stock-1,"receipt"); Operations.Protocol(s,order.Id,"Отказ датчика","Датчик заменён, контроль пройден",250m); Operations.ChangeStage(s,order.Id,Stage.Ready,"Контроль");
            Reject(() => Operations.Consume(s,order.Id,p.Id,1),"closed protocol immutable"); Operations.ChangeStage(s,order.Id,Stage.Issued,"Возврат");
            Ok(order.IssuedAt?.Date==today && order.Total==0 && s.Condition(d.Id)=="Исправна" && order.History.Last().Reason=="Возврат","warranty issued with audit");
            var report=Report.Build(s,today,today); Ok(report.Rows[0].Value=="1" && report.Rows[1].Value=="1" && report.Rows[2].Value==Report.Money(0) && report.Rows[5].Value==Report.Money(2*unit+250m),"report by issue day, warranty not revenue");
            var paid=Operations.CreateOrder(s,d.Id,"Шум","Обычный",today,false); Operations.Protocol(s,paid.Id,"Осмотр","Замена",300m); Operations.Consume(s,paid.Id,p.Id,1); Ok(paid.Total==300m+p.Price,"paid price");
            Operations.ChangeStage(s,paid.Id,Stage.Cancel,"Владелец отказался"); Ok(s.Condition(d.Id)=="Без ремонта" && s.Active(d.Id)==null,"cancel without false serviceability");
            var free=Operations.SaveDevice(s,Device("FREE")); Operations.DeleteDevice(s,free.Id); Ok(!s.Devices.Any(x=>x.Id==free.Id),"delete unlinked device");
            Reject(() => Report.Build(s,today,today.AddDays(-1)),"range validation");
        }
        static void Import()
        {
            var s=Demo.Create(); string content="\ufeff"+Csv.Header+"\r\nПечь;А;\"Б; \"\"C\"\"\";X-1;Клиент;Центр;\r\nПечь;А;Б;x-1;К;Ц;\r\nПечь;А;Б;X-2;К;Ц;2026-02-30\r\nПечь;А;Б;RB-41001;К;Ц;\r\n\"bad";
            var rows=Csv.Preview(s,content); Ok(rows.Count==5 && rows[0].Device.Model=="Б; \"C\"" && rows.Skip(1).All(r=>r.Device==null) && rows.Last().Line==6,"CSV lines, quotes, duplicates, dates"); Ok(s.Devices.Count==14,"preview read only");
            Reject(()=>Csv.Preview(s,"bad\n"),"CSV header"); Ok(Csv.Cell("=1+1")=="\"'=1+1\"" && Csv.Cell("A;B")=="\"A;B\"","CSV safe output");
        }
        static void Paging()
        {
            var vm = new PagedRows();
            vm.Set(Enumerable.Range(1, 17).Select(i => new Row(i, "RB-" + i, i % 2 == 0 ? "Готова" : "Принята")), 1);
            vm.Move(2); Ok(vm.Items.Single().Id == 17 && vm.HasPrevious && !vm.HasNext, "last partial page");
            vm.Filter = "Готова"; vm.Apply(); Ok(!vm.HasPrevious && !vm.HasNext && vm.Items.Count() == 8, "filter resets and repaginates");
            vm.Query = "rb-16"; vm.Apply(); Ok(vm.Items.Single().Id == 16, "case insensitive filtered search");
            vm.Query = "нет такого номера"; vm.Apply(); Ok(!vm.Items.Any() && !vm.HasPrevious && !vm.HasNext, "empty search result");
        }
        static async Task Store(string temp)
        {
            var a=new LocalDeskService(temp); var start=await a.Read(); await a.Save(Device("PERSIST")); var b=new LocalDeskService(temp); var reopened=await b.Read();
            Ok(reopened.Devices.Count==start.Devices.Count+1 && reopened.Devices.Any(d=>d.Serial=="PERSIST"),"persistent reopen");
            try { await b.Import(new[]{ Device("ROLLBACK"),Device("PERSIST") }); throw new Exception("accepted invalid batch"); } catch (DeskError) { }
            Ok(!(await b.Read()).Devices.Any(d=>d.Serial=="ROLLBACK"),"failed import is atomic"); var before=(await b.Read()).Stock[0].Stock;
            await Task.WhenAll(b.Receive(1,2),b.Receive(1,3)); Ok((await b.Read()).Stock[0].Stock==before+5,"serialized updates");
            var path=Path.Combine(temp,"workshop.xml"); Ok(File.Exists(path+".bak"),"backup created");
            string orphan=File.ReadAllText(path).Replace("<DeviceId>1</DeviceId>","<DeviceId>9999</DeviceId>"); File.WriteAllText(path,orphan);
            try { await b.Read(); throw new Exception("accepted orphan reference"); } catch (DeskError) { Ok(File.ReadAllText(path)==orphan,"invalid references detected without overwriting data"); }
            File.WriteAllText(path,"broken");
            try { await b.Read(); throw new Exception("accepted corrupt file"); } catch (DeskError) { Ok(File.ReadAllText(path)=="broken","corrupt file never overwritten"); }
        }
    }
}
