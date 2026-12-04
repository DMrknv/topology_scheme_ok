using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace RemBuro.Domain
{
    public sealed class ImportLine
    {
        public int Line { get; set; }
        public string Serial { get; set; }
        public string Result { get; set; }
        public Device Device { get; set; }
    }
    public static class Csv
    {
        public const string Header = "category;brand;model;serial;owner;workshop;warranty_until";
        public const int MaxBytes = 1024 * 1024, MaxRows = 2000;
        public static string ReadFile(string path)
        {
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                if (f.Length > MaxBytes) throw new DeskError("Файл больше 1 МБ.");
                using (var r = new StreamReader(f, new UTF8Encoding(false, true), false)) return r.ReadToEnd();
            }
        }
        // One physical line = one device. A quoted cell may contain ; and doubled quotes.
        static List<string> Split(string line)
        {
            var fields = new List<string>(); var cell = new StringBuilder(); bool quoted = false, closed = false;
            for (int i = 0; i < line.Length; i++) {
                char c = line[i];
                if (quoted) {
                    if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
                    else if (c == '"') { quoted = false; closed = true; } else cell.Append(c);
                } else if (c == ';') { fields.Add(cell.ToString().Trim()); cell.Clear(); closed = false; }
                else if (c == '"' && cell.Length == 0 && !closed) quoted = true;
                else if (c == '"' || closed && !char.IsWhiteSpace(c)) throw new DeskError("Некорректные кавычки в поле.");
                else cell.Append(c);
            }
            if (quoted) throw new DeskError("Кавычка не закрыта; перенос внутри поля не поддерживается.");
            fields.Add(cell.ToString().Trim()); return fields;
        }
        public static List<ImportLine> Preview(Workshop current, string text)
        {
            var rows = new List<ImportLine>();
            // Isolated scratch registry: preview must never mutate the live snapshot.
            var serials = new HashSet<string>(current.Devices.Select(d => d.Serial), StringComparer.OrdinalIgnoreCase);
            using (var r = new StringReader(text.TrimStart('\ufeff'))) {
                if (!string.Equals(r.ReadLine()?.Trim(), Header, StringComparison.OrdinalIgnoreCase)) throw new DeskError("Ожидается заголовок: " + Header);
                string line; int n = 1;
                while ((line = r.ReadLine()) != null) {
                    n++; if (string.IsNullOrWhiteSpace(line)) continue;
                    if (rows.Count >= MaxRows) throw new DeskError("Лимит импорта — 2000 записей.");
                    var row = new ImportLine { Line = n }; rows.Add(row);
                    try {
                        var v = Split(line); if (v.Count != 7) throw new DeskError("Должно быть 7 полей.");
                        row.Serial = v[3]; DateTime date; DateTime? warranty = null;
                        if (v[6] != "") {
                            if (!DateTime.TryParseExact(v[6], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) throw new DeskError("Дата гарантии: ГГГГ-ММ-ДД или пусто.");
                            warranty = date;
                        }
                        var d = new Device { Category = v[0], Brand = v[1], Model = v[2], Serial = v[3], Owner = v[4], Branch = v[5], WarrantyUntil = warranty };
                        if (v.Take(6).Any(string.IsNullOrWhiteSpace)) throw new DeskError("Заполните обязательные поля.");
                        if (!serials.Add(d.Serial)) throw new DeskError("Серийный номер уже есть в реестре или файле."); row.Device = d; row.Result = "Готово к импорту";
                    } catch (DeskError e) { row.Result = e.Message; }
                }
            }
            if (rows.Count == 0) throw new DeskError("Нет строк данных."); return rows;
        }
        public static string Cell(string value)
        {
            string s = value ?? ""; string head = s.TrimStart();
            if (head.Length > 0 && "=+-@".Contains(head[0]) || s.StartsWith("\t") || s.StartsWith("\r")) s = "'" + s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
    }
}
