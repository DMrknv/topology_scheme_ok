using System;
using System.Linq;

namespace RemBuro.Domain
{
    public static class Demo
    {
        public static Workshop Create()
        {
            var s = new Workshop { Version = 1 }; var today = DateTime.Today;
            string[] categories = { "Стиральная машина", "Холодильник", "Посудомоечная машина", "Духовой шкаф", "Кофемашина", "Пылесос" };
            string[] brands = { "Линия", "Норд", "Аква", "Форма", "Зёрна", "Вихрь" };
            string[] models = { "М", "Фрост", "Дуо", "Термо", "Бар", "Циклон" };
            string[] faults = { "Не сливает воду", "Не охлаждает камеру", "Не набирает воду", "Не держит температуру", "Не подаёт воду", "Снизилась мощность" };
            for (int i = 0; i < 14; i++) {
                int j = i % 6;
                s.Devices.Add(new Device { Id = i + 1, Category = categories[j], Brand = brands[j], Model = models[j] + " " + (30 + i), Serial = "RB-" + (41001 + i),
                    Owner = "Клиент Д-" + (i + 1).ToString("000"), Branch = i % 3 == 0 ? "Северная" : "Центральная", WarrantyUntil = today.AddMonths(i % 3 == 0 ? -2 : 8) });
            }
            string[] team = { "И. Ладов", "А. Мирова", "М. Орлов" };
            for (int i = 0; i < team.Length; i++) s.Team.Add(new Tech { Id = i + 1, Name = team[i], Slots = 3 });
            string[] parts = { "Насос сливной", "Датчик температуры", "Клапан подачи воды", "Термостат", "Уплотнительное кольцо", "Фильтр воздуха" };
            for (int i = 0; i < parts.Length; i++) s.Stock.Add(new Part { Id = i + 1, Article = "ЗП-" + (101 + i), Name = parts[i], Stock = new[]{ 7, 2, 5, 0, 18, 4 }[i], Minimum = 3, Price = new decimal[]{ 1650, 480, 900, 1250, 190, 350 }[i] });
            // Twenty past service visits and eight current jobs. History is relative to first launch.
            for (int i = 0; i < 28; i++) {
                bool past = i < 20; int n = past ? i : i - 20;
                var d = s.Devices[past ? i % 12 : n]; var when = today.AddDays(past ? -38 + i : -5 + n / 2);
                string status = past ? Stage.Issued : new[]{ Stage.Repair, Stage.Intake, Stage.Diagnose, Stage.Ready, Stage.Repair, Stage.Intake, Stage.Intake, Stage.Diagnose }[n];
                var o = new Order { Id = i + 1, DeviceId = d.Id, Fault = faults[(d.Id - 1) % 6], Received = when, Due = past ? when.AddDays(3) : today.AddDays(n - 2),
                    Priority = n % 3 == 0 ? "Срочный" : "Обычный", Status = status, Warranty = d.WarrantyUntil >= when && n % 2 == 0,
                    TechId = !past && status == Stage.Intake ? (int?)null : n % 3 + 1 };
                o.Planned = o.TechId.HasValue ? (DateTime?)(past ? when.AddDays(1) : today.AddDays(n % 2)) : null;
                o.History.Add(new Entry { At = when.AddHours(9), Action = "Приёмка", Reason = o.Fault });
                if (o.TechId.HasValue) o.History.Add(new Entry { At = when.AddHours(10), Action = "Назначение", Reason = s.TechName(o.TechId) });
                int last = Array.IndexOf(Stage.All, status);
                if (last >= 2) o.Diagnosis = "Износ узла: " + parts[(d.Id - 1) % 6].ToLowerInvariant() + ".";
                if (last >= 3) { o.Works = "Замена узла и контрольный запуск."; o.Labor = 1100 + (i % 4) * 250; var p = s.Stock[(d.Id - 1) % 6]; o.Parts.Add(new Usage { PartId = p.Id, UnitPrice = p.Price, Quantity = 1 }); }
                for (int j = 1; j <= last; j++) o.History.Add(new Entry { At = when.AddDays(j / 2).AddHours(10 + j), Action = Stage.All[j - 1] + " → " + Stage.All[j], Reason = new[]{ "", "Начат осмотр", "Причина установлена", "Проверка пройдена", "Возвращено владельцу" }[j] });
                if (past) o.IssuedAt = o.History.Last().At;
                s.Orders.Add(o);
            }
            return s;
        }
    }
}
