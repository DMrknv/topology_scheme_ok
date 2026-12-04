using System;
using System.IO;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Web.Script.Serialization;
using RemBuro.Domain;
using RemBuro.Services;
namespace RemBuro.Checks
{
    internal static class Checks
    {
        static int count;
        internal static void Ok(bool ok,string name) { if (!ok) throw new Exception(name); count++; }
        static void Reject(Action action) { try { action(); } catch (DeskError) { count++; return; } throw new Exception("Expected rejection"); }
        [STAThread] static int Main(string[] args) {
            var tmp=Path.Combine(Path.GetTempPath(),"RemBuro-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(tmp);
            try {
                SessionChecks(); CsvChecks(); WireChecks(); TransportChecks().GetAwaiter().GetResult(); if (args.Contains("--windows")) WindowsChecks.Run(tmp);
                Console.WriteLine(count+" checks passed"); return 0;
            } catch (Exception e) { Console.Error.WriteLine(e); return 1; } finally { Directory.Delete(tmp,true); }
        }
        static void SessionChecks() {
            Reject(()=>Session.Endpoint("http://localhost/service")); Reject(()=>Session.Endpoint("https://example.invalid/a?secret=x"));
            Ok(Session.Endpoint("https://example.invalid/index.php").Scheme=="https","TLS only");
            Reject(()=>new Session { Role="admin",Token=new string('A',64) }.Validate()); Reject(()=>new Session { Role="manager" }.Validate());
            foreach (var role in new[]{"manager","duty"}) { var s=new Session { Role=role,Token=new string('A',64) }; s.Validate(); Ok(s.IsManager==(role=="manager"),"two roles"); }
        }
        static void CsvChecks() {
            var empty=new Workshop(); var input=Csv.Header+"\nПечь;А;Б;S-1;Клиент;Сервис;\nПечь;А;Б;s-1;К;Ц;\n";
            var rows=Csv.Preview(empty,input); Ok(rows.Count==2 && rows[0].Device!=null && rows[1].Device==null && empty.Devices.Count==0,"preview only");
            Ok(Csv.Cell("=1").StartsWith("\"'"),"spreadsheet formula");
        }
        // Only the test assembly defines this handler; the released EXE always uses HTTPS.
        internal sealed class TestGateway : HttpMessageHandler
        {
            internal readonly string Role;
            internal bool RefuseToken;
            internal TestGateway(string role) { Role = role; }
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct) {
                var json=new JavaScriptSerializer();
                var req=json.Deserialize<Dictionary<string,object>>(await request.Content.ReadAsStringAsync());
                var args=(Dictionary<string,object>)req["args"]; string action=(string)req["action"];
                Ok(request.Method==HttpMethod.Post && request.RequestUri.Scheme=="https" && !args.ContainsKey("role"),"client never selects a role");
                var token=new string('B',64); object data; var status=HttpStatusCode.OK;
                if (action=="login") {
                    Ok(request.Headers.Authorization==null && args.ContainsKey("password"),"login");
                    data=new { Name="CI", Role, Token=token };
                } else {
                    Ok(request.Headers.Authorization?.Scheme=="Bearer" && request.Headers.Authorization.Parameter==token,"authenticated CALL");
                    if (RefuseToken) { data=null; status=HttpStatusCode.Unauthorized; }
                    else if (action=="read") data=new Workshop();
                    else if (action=="save") { Ok(args.ContainsKey("row"),"device payload"); data=new { Id=42 }; }
                    else if (action=="report") data=new[]{ new Metric{ Name="Выдано заказов",Value="0" } };
                    else if (action=="logout") data=new { };
                    else throw new Exception("unexpected action: "+action);
                }
                var body=status==HttpStatusCode.OK ? json.Serialize(new {data}) : json.Serialize(new {error="Требуется вход"});
                return new HttpResponseMessage(status) {Content=new StringContent(body,Encoding.UTF8,"application/json")};
            }
        }
        static async Task TransportChecks() {
            var handler=new TestGateway("duty");
            using (var service=new DeskService(new Uri("https://example.invalid/index.php"),handler)) {
                await service.Login("employee@example.invalid","test request");
                Ok(!service.Identity.IsManager && service.Identity.Role=="duty","role from response");
                var state=await service.Save(new Device()); Ok(state.ChangedId==42,"actual mutation ID survives reload");
                bool expired=false; service.Expired+=()=>expired=true; handler.RefuseToken=true;
                try { await service.Read(); throw new Exception("expected 401"); } catch (DeskError) { Ok(expired && service.Identity==null,"401 clears session"); }
                handler.RefuseToken=false; await service.Login("employee@example.invalid","test request"); await service.Logout(); Ok(service.Identity==null,"logout clears session");
            }
        }
        static void WireChecks() {
            // The shape emitted by PDO (DECIMAL strings, ISO dates and nulls) must bind in .NET 4.8.
            var json=new JavaScriptSerializer(); var s=json.Deserialize<DeskService.Envelope<Workshop>>(
                "{\"data\":{\"Devices\":[{\"Id\":1,\"WarrantyUntil\":null}],\"Orders\":[{\"Id\":2,\"DeviceId\":1,\"Warranty\":true,\"Due\":\"2027-01-02\",\"Received\":\"2027-01-01 09:00:00\",\"Materials\":\"480.00\",\"Total\":0,\"Number\":\"ЗН-0008\",\"History\":[],\"Parts\":[]}]}}").data;
            Ok(s.Orders[0].Due.Day==2 && s.Orders[0].Materials==480 && s.Orders[0].Total==0 && s.Orders[0].Number=="ЗН-0008","server snapshot");
        }
    }
}
