using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Serialization;

namespace RemBuro.Domain
{
    public static class Stage
    {
        public const string Intake = "Принята", Diagnose = "Диагностика", Repair = "В ремонте", Ready = "Готова", Issued = "Выдана", Cancel = "Отменена";
        public static readonly string[] All = { Intake, Diagnose, Repair, Ready, Issued, Cancel };
        public static bool Open(string s) { return s != Issued && s != Cancel; }
        public static string[] Next(string s)
        {
            int i = Array.IndexOf(All, s);
            return i >= 0 && i < 4 ? new[] { All[i + 1], Cancel } : new string[0];
        }
    }
    public sealed class Device
    {
        public int Id { get; set; }
        public string Serial { get; set; }
        public string Category { get; set; }
        public string Brand { get; set; }
        public string Model { get; set; }
        public string Owner { get; set; }
        public string Branch { get; set; }
        public DateTime? WarrantyUntil { get; set; }
        [XmlIgnore] public string Caption { get { return Brand + " " + Model; } }
        public override string ToString() { return Caption + " · " + Serial; }
    }
    public sealed class Tech
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public int Slots { get; set; }
        public override string ToString() { return Name; }
    }
    public sealed class Part
    {
        public int Id { get; set; }
        public string Article { get; set; }
        public string Name { get; set; }
        public int Stock { get; set; }
        public int Minimum { get; set; }
        public decimal Price { get; set; }
        public override string ToString() { return Article + " · " + Name + " (" + Stock + " шт.)"; }
    }
    public sealed class Usage
    {
        public int PartId { get; set; }
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; } // Snapshot: later price changes must not change a closed order.
    }
    public sealed class Entry
    {
        public DateTime At { get; set; }
        public string Action { get; set; }
        public string Reason { get; set; }
    }
    public sealed class Order
    {
        public int Id { get; set; }
        public int DeviceId { get; set; }
        public string Fault { get; set; }
        public string Priority { get; set; }
        public string Status { get; set; }
        public DateTime Received { get; set; }
        public DateTime Due { get; set; }
        public int? TechId { get; set; }
        public DateTime? Planned { get; set; }
        public bool Warranty { get; set; }
        public string Diagnosis { get; set; } = "";
        public string Works { get; set; } = "";
        public decimal Labor { get; set; }
        public DateTime? IssuedAt { get; set; }
        public List<Entry> History { get; set; } = new List<Entry>();
        public List<Usage> Parts { get; set; } = new List<Usage>();
        [XmlIgnore] public string Number { get { return "ЗН-" + Id.ToString("0000"); } }
        [XmlIgnore] public decimal Materials { get { return Parts.Sum(p => p.Quantity * p.UnitPrice); } }
        [XmlIgnore] public decimal Total { get { return Warranty ? 0m : Labor + Materials; } }
        public override string ToString() { return Number + " · " + Fault; }
    }
    [XmlRoot("Workshop")]
    public sealed class Workshop
    {
        [XmlAttribute] public int Version { get; set; }
        public List<Device> Devices { get; set; } = new List<Device>();
        public List<Tech> Team { get; set; } = new List<Tech>();
        public List<Order> Orders { get; set; } = new List<Order>();
        public List<Part> Stock { get; set; } = new List<Part>();
        public string TechName(int? id) { return Team.FirstOrDefault(t => t.Id == id)?.Name ?? "Без назначения"; }
        public Order Active(int id) { return Orders.FirstOrDefault(o => o.DeviceId == id && Stage.Open(o.Status)); }
        public string Condition(int id)
        {
            var last = Orders.Where(o => o.DeviceId == id).OrderByDescending(o => o.Id).FirstOrDefault();
            if (last == null) return "На учёте";
            return last.Status == Stage.Issued ? "Исправна" : last.Status == Stage.Cancel ? "Без ремонта" : last.Status;
        }
        public int Load(int tech, DateTime day, int except = 0) { return Orders.Count(o => o.Id != except && o.TechId == tech && o.Planned == day.Date && Stage.Open(o.Status)); }
    }
}
