using System;
using System.Linq;

namespace RemBuro.Domain
{
    public sealed class DeskError : Exception { public DeskError(string message) : base(message) { } }

    // Lookups for rendering only. All domain writes are MySQL stored procedures.
    public static class Operations
    {
        public static readonly string[] Priorities = { "Обычный", "Срочный" };
        public static Device FindDevice(Workshop s, int id) { return s.Devices.FirstOrDefault(d => d.Id == id) ?? throw new DeskError("Техника не найдена."); }
        public static Order FindOrder(Workshop s, int id) { return s.Orders.FirstOrDefault(o => o.Id == id) ?? throw new DeskError("Заявка не найдена."); }
        public static Part FindPart(Workshop s, int id) { return s.Stock.FirstOrDefault(p => p.Id == id) ?? throw new DeskError("Запчасть не найдена."); }
    }
}
