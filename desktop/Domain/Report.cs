using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RemBuro.Domain
{
    public sealed class Metric { public string Name { get; set; } public string Value { get; set; } }
    public sealed class Report
    {
        public string Period { get; private set; }
        public List<Metric> Rows { get; } = new List<Metric>();
        public static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
        public static string Money(decimal value) { return value.ToString("N2", Russian) + " ₽"; }
        public static Report Build(Workshop s, DateTime from, DateTime to)
        {
            from = from.Date; to = to.Date; if (to < from) throw new DeskError("Конец периода раньше начала.");
            var r = new Report { Period = from.ToString("dd.MM.yyyy") + " — " + to.ToString("dd.MM.yyyy") };
            var done = s.Orders.Where(o => o.IssuedAt.HasValue && o.IssuedAt.Value.Date >= from && o.IssuedAt.Value.Date <= to).ToList();
            Action<string, string> add = (k, v) => r.Rows.Add(new Metric { Name = k, Value = v });
            add("Выдано заказов", done.Count.ToString()); add("Из них по гарантии", done.Count(o => o.Warranty).ToString());
            add("Выручка к получению", Money(done.Sum(o => o.Total))); add("Стоимость работ по выданным заказам", Money(done.Sum(o => o.Labor)));
            add("Материалы по выданным заказам", Money(done.Sum(o => o.Materials))); add("Гарантийные затраты (работы + детали)", Money(done.Where(o => o.Warranty).Sum(o => o.Labor + o.Materials)));
            foreach (var t in s.Team) add("В плане · " + t.Name, s.Orders.Count(o => Stage.Open(o.Status) && o.TechId == t.Id && o.Planned >= from && o.Planned <= to) + " заявок");
            return r;
        }
        public string ExportCsv() { return "Период;Показатель;Значение\r\n" + string.Join("\r\n", Rows.Select(v => Csv.Cell(Period) + ";" + Csv.Cell(v.Name) + ";" + Csv.Cell(v.Value))) + "\r\n"; }
    }
}
