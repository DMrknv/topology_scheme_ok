using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RemBuro.Domain
{
    public sealed class Metric { public string Name { get; set; } public string Value { get; set; } }
    public sealed class Report
    {
        public string Period { get; set; }
        public List<Metric> Rows { get; set; } = new List<Metric>();
        public static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
        public static string Money(decimal value) { return value.ToString("N2", Russian) + " ₽"; }
        public string ExportCsv() { return "Период;Показатель;Значение\r\n" + string.Join("\r\n", Rows.Select(v => Csv.Cell(Period) + ";" + Csv.Cell(v.Name) + ";" + Csv.Cell(v.Value))) + "\r\n"; }
    }
}
