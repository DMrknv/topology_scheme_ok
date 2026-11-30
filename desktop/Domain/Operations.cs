using System;
using System.Linq;

namespace RemBuro.Domain
{
    public sealed class DeskError : Exception { public DeskError(string message) : base(message) { } }

    // All mutations pass here, whether started from a card, the board or CSV import.
    public static class Operations
    {
        public static readonly string[] Priorities = { "Обычный", "Срочный" };
        public static string Required(string value, string field, int max = 100)
        {
            value = (value ?? "").Trim();
            if (value.Length == 0 || value.Length > max || value.Any(char.IsControl) && max <= 100)
                throw new DeskError(field + ": введите от 1 до " + max + " символов.");
            return value;
        }
        public static Device FindDevice(Workshop s, int id) { return s.Devices.FirstOrDefault(d => d.Id == id) ?? throw new DeskError("Техника не найдена."); }
        public static Order FindOrder(Workshop s, int id) { return s.Orders.FirstOrDefault(o => o.Id == id) ?? throw new DeskError("Заявка не найдена."); }
        public static Part FindPart(Workshop s, int id) { return s.Stock.FirstOrDefault(p => p.Id == id) ?? throw new DeskError("Запчасть не найдена."); }
        public static Device SaveDevice(Workshop s, Device input)
        {
            string serial = Required(input.Serial, "Серийный номер", 64);
            if (s.Devices.Any(d => d.Id != input.Id && string.Equals(d.Serial, serial, StringComparison.OrdinalIgnoreCase)))
                throw new DeskError("Серийный номер уже зарегистрирован: " + serial);
            var item = new Device {
                Id = input.Id == 0 ? s.Devices.Select(d => d.Id).DefaultIfEmpty().Max() + 1 : input.Id,
                Category = Required(input.Category, "Вид техники"), Brand = Required(input.Brand, "Марка"),
                Model = Required(input.Model, "Модель"), Serial = serial, Owner = Required(input.Owner, "Владелец"),
                Branch = Required(input.Branch, "Мастерская"), WarrantyUntil = input.WarrantyUntil?.Date
            };
            if (input.Id == 0) s.Devices.Add(item); else s.Devices[s.Devices.IndexOf(FindDevice(s, input.Id))] = item;
            return item;
        }
        public static void DeleteDevice(Workshop s, int id)
        {
            if (s.Orders.Any(o => o.DeviceId == id)) throw new DeskError("Удаление невозможно: у техники есть история заявок.");
            s.Devices.Remove(FindDevice(s, id));
        }
        static void Record(Order o, string action, string reason) { o.History.Add(new Entry { At = DateTime.Now, Action = action, Reason = reason }); }
        public static Order CreateOrder(Workshop s, int device, string fault, string priority, DateTime due, bool warranty)
        {
            var d = FindDevice(s, device);
            if (s.Active(device) != null) throw new DeskError("У техники уже есть открытая заявка.");
            if (due.Date < DateTime.Today) throw new DeskError("Срок новой заявки не может быть в прошлом.");
            if (!Priorities.Contains(priority)) throw new DeskError("Выберите приоритет.");
            if (warranty && (!d.WarrantyUntil.HasValue || d.WarrantyUntil.Value < DateTime.Today)) throw new DeskError("Гарантия на дату приёмки не действует.");
            var o = new Order { Id = s.Orders.Select(x => x.Id).DefaultIfEmpty().Max() + 1, DeviceId = device, Fault = Required(fault, "Неисправность", 800),
                Priority = priority, Status = Stage.Intake, Received = DateTime.Today, Due = due.Date, Warranty = warranty };
            Record(o, "Приёмка", warranty ? "Открыт гарантийный случай" : "Открыт платный заказ"); s.Orders.Add(o); return o;
        }
        public static void Assign(Workshop s, int order, int? tech, DateTime? day)
        {
            var o = FindOrder(s, order);
            if (!Stage.Open(o.Status)) throw new DeskError("Архивную заявку нельзя назначить.");
            var t = s.Team.FirstOrDefault(x => x.Id == tech);
            if (tech.HasValue && (t == null || day == null)) throw new DeskError("Укажите мастера и день работы.");
            if (tech.HasValue && day.Value.Date < DateTime.Today) throw new DeskError("Нельзя назначать работу на прошедший день.");
            if (t != null && s.Load(t.Id, day.Value, o.Id) >= t.Slots) throw new DeskError("Мастер перегружен: все места на этот день заняты.");
            var planned = tech.HasValue ? day?.Date : null;
            if (o.TechId == tech && o.Planned == planned) return;
            o.TechId = tech; o.Planned = planned;
            Record(o, "Назначение", t == null ? "Назначение снято" : t.Name + " · " + planned.Value.ToString("dd.MM.yyyy"));
        }
        static void AllowWork(Order o)
        {
            if (!Stage.Open(o.Status) || o.Status == Stage.Ready) throw new DeskError("Протокол уже закрыт.");
        }
        public static void Protocol(Workshop s, int order, string diagnosis, string works, decimal labor)
        {
            var o = FindOrder(s, order); AllowWork(o);
            if (labor < 0 || labor > 1000000m || decimal.Round(labor, 2) != labor) throw new DeskError("Стоимость работ: от 0 до 1 000 000 ₽, не более двух знаков после запятой.");
            if ((diagnosis ?? "").Length > 2000 || (works ?? "").Length > 2000) throw new DeskError("Заключение и работы: до 2000 символов в каждом поле.");
            o.Diagnosis = (diagnosis ?? "").Trim(); o.Works = (works ?? "").Trim(); o.Labor = labor;
            Record(o, "Протокол", "Сохранены результаты диагностики и работ");
        }
        public static void ChangeStage(Workshop s, int order, string status, string reason)
        {
            var o = FindOrder(s, order);
            if (!Stage.Next(o.Status).Contains(status)) throw new DeskError("Недопустимый переход статуса.");
            reason = Required(reason, "Основание", 400);
            if (status != Stage.Cancel && !o.TechId.HasValue) throw new DeskError("Сначала назначьте мастера.");
            if (status == Stage.Repair && string.IsNullOrWhiteSpace(o.Diagnosis)) throw new DeskError("Заполните заключение диагностики в протоколе.");
            if (status == Stage.Ready && string.IsNullOrWhiteSpace(o.Works)) throw new DeskError("Для закрытия протокола укажите выполненные работы.");
            Record(o, o.Status + " → " + status, reason); o.Status = status;
            if (status == Stage.Issued) o.IssuedAt = DateTime.Now;
        }
        public static void Receive(Workshop s, int part, int qty)
        {
            var p = FindPart(s, part);
            if (qty < 1 || qty > 1000000 - p.Stock) throw new DeskError("Количество должно быть положительным; предельный остаток — 1 000 000 шт.");
            p.Stock += qty;
        }
        public static void Consume(Workshop s, int order, int part, int qty)
        {
            var o = FindOrder(s, order); AllowWork(o); var p = FindPart(s, part);
            if (qty < 1 || qty > p.Stock) throw new DeskError("Недостаточный остаток или некорректное количество.");
            p.Stock -= qty; o.Parts.Add(new Usage { PartId = part, Quantity = qty, UnitPrice = p.Price });
            Record(o, "Расход со склада", p.Article + " · " + p.Name + " × " + qty);
        }
    }
}
