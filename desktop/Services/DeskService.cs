using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Serialization;
using RemBuro.Domain;

namespace RemBuro.Services
{
    // The view depends on operations, not on paths or SQL. A future HTTP adapter can implement this contract.
    public interface IDeskService
    {
        Task<Workshop> Read();
        Task<Workshop> Save(Device d);
        Task<Workshop> Remove(int device);
        Task<Workshop> Import(IEnumerable<Device> devices);
        Task<Workshop> OpenOrder(int device, string fault, string priority, DateTime due, bool warranty);
        Task<Workshop> Assign(int order, int? tech, DateTime? date);
        Task<Workshop> SetStage(int order, string status, string reason);
        Task<Workshop> SetProtocol(int order, string diagnosis, string works, decimal price);
        Task<Workshop> Consume(int order, int part, int qty);
        Task<Workshop> Receive(int part, int qty);
    }
    public sealed class LocalDeskService : IDeskService
    {
        readonly object gate = new object();
        readonly string path;
        static readonly XmlSerializer Serializer = new XmlSerializer(typeof(Workshop));
        public LocalDeskService(string directory) { path = Path.Combine(directory, "workshop.xml"); }
        Workshop Load()
        {
            if (!File.Exists(path)) {
                if (File.Exists(path + ".bak")) throw new DeskError("Основной файл отсутствует. Восстановите workshop.xml из резервной копии (см. README).");
                var demo = Demo.Create(); Persist(demo); return demo;
            }
            using (var stream = File.OpenRead(path))
            using (var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })) {
                Workshop s;
                try { s = (Workshop)Serializer.Deserialize(reader); }
                catch (InvalidOperationException) { throw new DeskError("Не удалось прочитать workshop.xml. Файл не изменён. Порядок восстановления — в README."); }
                if (s.Version != 1) throw new DeskError("Неизвестная версия файла мастерской. Данные не изменены.");
                if (!Intact(s)) throw new DeskError("Нарушена целостность workshop.xml. Снимок не изменён; восстановите резервную копию (см. README).");
                return s;
            }
        }
        static bool Intact(Workshop s)
        {
            if (s.Devices == null || s.Team == null || s.Stock == null || s.Orders == null) return false;
            if (s.Devices.Any(d => d == null || d.Id <= 0 || string.IsNullOrWhiteSpace(d.Serial)) ||
                s.Team.Any(t => t == null || t.Id <= 0 || t.Slots < 1) ||
                s.Stock.Any(p => p == null || p.Id <= 0 || p.Stock < 0 || p.Minimum < 0 || p.Price < 0) ||
                s.Orders.Any(o => o == null || o.Id <= 0 || o.Parts == null || o.History == null || !Stage.All.Contains(o.Status))) return false;
            var devices = new HashSet<int>(s.Devices.Select(d => d.Id));
            var team = new HashSet<int>(s.Team.Select(t => t.Id));
            var parts = new HashSet<int>(s.Stock.Select(p => p.Id));
            return devices.Count == s.Devices.Count && team.Count == s.Team.Count && parts.Count == s.Stock.Count &&
                s.Devices.Select(d => d.Serial).Distinct(StringComparer.OrdinalIgnoreCase).Count() == devices.Count &&
                s.Orders.Select(o => o.Id).Distinct().Count() == s.Orders.Count &&
                !s.Orders.Where(o => Stage.Open(o.Status)).GroupBy(o => o.DeviceId).Any(g => g.Count() > 1) &&
                s.Orders.All(o => devices.Contains(o.DeviceId) && o.TechId.HasValue == o.Planned.HasValue &&
                    (!o.TechId.HasValue || team.Contains(o.TechId.Value)) && o.Labor >= 0 &&
                    (o.Status == Stage.Issued) == o.IssuedAt.HasValue && o.History.All(h => h != null) &&
                    o.Parts.All(u => u != null && parts.Contains(u.PartId) && u.Quantity > 0 && u.UnitPrice >= 0));
        }
        void Persist(Workshop s)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)); var temp = path + ".tmp";
            try {
                using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None)) { Serializer.Serialize(file, s); file.Flush(true); }
                if (File.Exists(path)) File.Replace(temp, path, path + ".bak"); else File.Move(temp, path);
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        Task<Workshop> Run(Action<Workshop> edit = null)
        {
            return Task.Run(() => { lock (gate) { var s = Load(); if (edit != null) { edit(s); Persist(s); } return s; } });
        }
        public Task<Workshop> Read() { return Run(); }
        public Task<Workshop> Save(Device d) { return Run(s => Operations.SaveDevice(s, d)); }
        public Task<Workshop> Remove(int id) { return Run(s => Operations.DeleteDevice(s, id)); }
        public Task<Workshop> Import(IEnumerable<Device> devices) { return Run(s => { foreach (var d in devices) Operations.SaveDevice(s, d); }); }
        public Task<Workshop> OpenOrder(int id, string fault, string priority, DateTime due, bool warranty) { return Run(s => Operations.CreateOrder(s, id, fault, priority, due, warranty)); }
        public Task<Workshop> Assign(int order, int? tech, DateTime? day) { return Run(s => Operations.Assign(s, order, tech, day)); }
        public Task<Workshop> SetStage(int order, string status, string reason) { return Run(s => Operations.ChangeStage(s, order, status, reason)); }
        public Task<Workshop> SetProtocol(int order, string diagnosis, string works, decimal labor) { return Run(s => Operations.Protocol(s, order, diagnosis, works, labor)); }
        public Task<Workshop> Consume(int order, int part, int qty) { return Run(s => Operations.Consume(s, order, part, qty)); }
        public Task<Workshop> Receive(int part, int qty) { return Run(s => Operations.Receive(s, part, qty)); }
    }
}
