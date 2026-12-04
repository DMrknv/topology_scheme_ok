using System;
using System.Collections.Generic;
using System.Linq;

namespace RemBuro.Domain
{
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
        public int? ActiveOrderId { get; set; }
        public string Condition { get; set; }
        public string Caption { get { return Brand + " " + Model; } }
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
        public bool NeedsRestock { get; set; }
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
        public string[] NextStages { get; set; }
        public bool IsOpen { get; set; }
        public bool CanEditProtocol { get; set; }
        public bool Overdue { get; set; }
        public int? DaysInService { get; set; }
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
        public string Number { get; set; }
        public decimal Materials { get; set; }
        public decimal Total { get; set; }
        public override string ToString() { return Number + " · " + Fault; }
    }
    public sealed class Workshop
    {
        public DateTime RefreshedAt { get; internal set; }
        public int ChangedId { get; set; }
        public List<Device> Devices { get; set; } = new List<Device>();
        public List<Tech> Team { get; set; } = new List<Tech>();
        public List<Order> Orders { get; set; } = new List<Order>();
        public List<Part> Stock { get; set; } = new List<Part>();
        public string TechName(int? id) { return Team.FirstOrDefault(t => t.Id == id)?.Name ?? "Без назначения"; }
    }
}
