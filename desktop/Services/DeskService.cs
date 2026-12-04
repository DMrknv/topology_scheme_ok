using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using RemBuro.Domain;

namespace RemBuro.Services
{
    public interface IDeskService
    {
        Session Identity { get; }
        Task<Workshop> Read();
        Task<Workshop> Save(Device device);
        Task<Workshop> Remove(int device);
        Task<Workshop> Import(IEnumerable<Device> devices);
        Task<Workshop> OpenOrder(int device, string fault, string priority, DateTime due, bool warranty);
        Task<Workshop> Assign(int order, int? tech, DateTime? date);
        Task<Workshop> SetStage(int order, string status, string reason);
        Task<Workshop> SetProtocol(int order, string diagnosis, string works, decimal price);
        Task<Workshop> Consume(int order, int part, int qty);
        Task<Workshop> Receive(int part, int qty);
        Task<Workshop> AddPart(string article,string name,decimal price,int minimum);
        Task<Workshop> AddTech(string name,int slots);
        Task<Report> GetReport(DateTime from,DateTime to);
    }
    public sealed class DeskService : IDeskService, IDisposable
    {
        readonly HttpClient http;
        readonly Uri endpoint;
        public Session Identity { get; private set; }
        public event Action Expired;
        public DeskService(Uri endpoint) : this(endpoint,new HttpClientHandler { AllowAutoRedirect=false, UseCookies=false }) { }
        internal DeskService(Uri endpoint,HttpMessageHandler handler) {
            this.endpoint=Session.Endpoint(endpoint.AbsoluteUri);
            http=new HttpClient(handler) { Timeout=TimeSpan.FromSeconds(25), MaxResponseContentBufferSize=16*1024*1024 };
        }
        public sealed class Envelope<T> { public T data { get; set; } public string error { get; set; } }
        public sealed class Changed { public int Id { get; set; } }
        async Task<T> Send<T>(string action, object args)
        {
            var json=new JavaScriptSerializer { MaxJsonLength=16*1024*1024 };
            using (var request=new HttpRequestMessage(HttpMethod.Post,endpoint)) {
                if (Identity!=null) request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",Identity.Token);
                request.Content=new StringContent(json.Serialize(new {action,args}),Encoding.UTF8,"application/json");
                try {
                    using (var response=await http.SendAsync(request)) {
                        if (response.StatusCode==HttpStatusCode.Unauthorized && Identity!=null) { Identity=null; Expired?.Invoke(); }
                        if (response.Content.Headers.ContentType?.MediaType!="application/json") throw new DeskError("Служба вернула не JSON. Проверьте HTTPS-адрес и установку шлюза.");
                        var body=await response.Content.ReadAsStringAsync();
                        if (!response.IsSuccessStatusCode) {
                            var problem=json.Deserialize<Envelope<object>>(body);
                            throw new DeskError(problem?.error ?? "Служба отклонила запрос.");
                        }
                        var result=json.Deserialize<Envelope<T>>(body);
                        if (result==null || (object)result.data==null) throw new DeskError("Неполный ответ службы.");
                        return result.data;
                    }
                } catch (HttpRequestException) { throw new DeskError("Нет защищённого соединения со службой. Проверьте сеть и сертификат. Перед повтором записи обновите реестр."); }
                  catch (TaskCanceledException) { throw new DeskError("Истекло время ожидания. Перед повтором операции проверьте результат по F5."); }
            }
        }
        public async Task Login(string email,string password) {
            var session=await Send<Session>("login",new { email,password }); session.Validate(); Identity=session;
        }
        public async Task Logout() { try { if (Identity!=null) await Send<Changed>("logout",new object()); } finally { Identity=null; } }
        public void Dispose() { Identity=null; http.Dispose(); }
        public async Task<Workshop> Read() {
            var snapshot=await Send<Workshop>("read",new object()); snapshot.RefreshedAt=DateTime.Now; return snapshot;
        }
        static string Day(DateTime? date) { return date?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture); }
        static object Payload(Device d) { return new { d.Serial,d.Category,d.Brand,d.Model,d.Owner,d.Branch,WarrantyUntil=Day(d.WarrantyUntil) }; }
        async Task<Workshop> Change(string action,object args) {
            var changed=await Send<Changed>(action,args);
            try { var s=await Read(); s.ChangedId=changed.Id; return s; }
            catch (Exception) { throw new DeskError("Операция проведена в БД, но перечитать данные не удалось. Не повторяйте запись: обновите реестр (F5) или войдите снова."); }
        }
        public Task<Workshop> Save(Device d) { return Change("save",new {id=d.Id,row=Payload(d)}); }
        public Task<Workshop> Remove(int id) { return Change("remove",new {id}); }
        public Task<Workshop> Import(IEnumerable<Device> devices) { return Change("import",new {rows=devices.Select(Payload).ToArray()}); }
        public Task<Workshop> OpenOrder(int id,string fault,string priority,DateTime due,bool warranty) { return Change("open",new {id,fault,priority,due=Day(due),warranty}); }
        public Task<Workshop> Assign(int id,int? tech,DateTime? date) { return Change("assign",new {id,tech,day=Day(date)}); }
        public Task<Workshop> SetStage(int id,string stage,string reason) { return Change("stage",new {id,stage,reason}); }
        public Task<Workshop> SetProtocol(int id,string diagnosis,string works,decimal labor) { return Change("protocol",new {id,diagnosis,works,labor}); }
        public Task<Workshop> Consume(int id,int part,int qty) { return Change("consume",new {id,part,qty}); }
        public Task<Workshop> Receive(int part,int qty) { return Change("receive",new {part,qty}); }
        public Task<Workshop> AddPart(string article,string name,decimal price,int minimum) { return Change("part",new {article,name,price,minimum}); }
        public Task<Workshop> AddTech(string name,int slots) { return Change("tech",new {name,slots}); }
        public async Task<Report> GetReport(DateTime from,DateTime to) {
            var rows=await Send<List<Metric>>("report",new {from=Day(from),to=Day(to)});
            return new Report { Period=from.ToString("dd.MM.yyyy")+" — "+to.ToString("dd.MM.yyyy"),Rows=rows };
        }
    }
}
