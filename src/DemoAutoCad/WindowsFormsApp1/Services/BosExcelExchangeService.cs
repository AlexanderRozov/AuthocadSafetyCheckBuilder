using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using Pt.Models;

namespace Pt.Services
{
    public sealed class BosExcelDocument
    {
        public string Algorithm { get; set; }
        public int ServiceChannels { get; set; }
        public string ArModule { get; set; }
        public List<BosExcelUnit> Units { get; set; } = new List<BosExcelUnit>();
    }

    public sealed class BosExcelUnit
    {
        public int Number { get; set; }
        public string Model { get; set; }
        public int Channels { get; set; }
        public double PlannedLengthMeters { get; set; }
        public double ActualLengthMeters { get; set; }
        public List<BosExcelZone> Zones { get; set; } = new List<BosExcelZone>();
    }

    public sealed class BosExcelZone
    {
        public string Name { get; set; }
        public bool IsActive { get; set; } = true;
        public double ZoneLengthMeters { get; set; }
        public double LeadLengthMeters { get; set; }
        public int Channels { get; set; } = 1;
        public double CalculatedLengthMeters { get; set; }
    }

    /// <summary>
    /// Excel interchange format. Each BOS is represented independently, so one workbook
    /// can contain different BOS models and their own zone assignments.
    /// </summary>
    public static class BosExcelExchangeService
    {
        private const string BosSheet = "БОС";
        private const string ZonesSheet = "Зоны";
        private const string SettingsSheet = "Параметры";

        public static BosExcelDocument CreateTemplate()
        {
            var document = new BosExcelDocument { Algorithm = string.Empty, ServiceChannels = 0, ArModule = string.Empty };
            var unit = new BosExcelUnit { Number = 1, Model = string.Empty, Channels = 0 };
            unit.Zones.Add(new BosExcelZone
            {
                Name = "ЗКСПС 1",
                IsActive = true,
                ZoneLengthMeters = 0,
                LeadLengthMeters = 0,
                Channels = 1
            });
            document.Units.Add(unit);
            return document;
        }

        public static BosExcelDocument FromPlan(BosPlanResult plan)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            var document = new BosExcelDocument
            {
                Algorithm = plan.Algorithm,
                ServiceChannels = plan.ServiceChannels,
                ArModule = plan.ArModule == null ? string.Empty : plan.ArModule.Name
            };

            foreach (var assignment in plan.Assignments)
            {
                var unit = new BosExcelUnit
                {
                    Number = assignment.Number,
                    Model = plan.BosModel.Name,
                    Channels = assignment.UsedChannels,
                    PlannedLengthMeters = assignment.CableLengthMeters
                };
                foreach (var zone in assignment.Zones)
                {
                    unit.Zones.Add(new BosExcelZone
                    {
                        Name = zone.Name,
                        IsActive = zone.IsActive,
                        ZoneLengthMeters = zone.ZoneLengthMeters,
                        LeadLengthMeters = zone.LeadLengthMeters,
                        CalculatedLengthMeters = (zone.ZoneLengthMeters + zone.LeadLengthMeters) *
                            (plan.Algorithm == "С" ? 2.0 : 1.0)
                    });
                }
                document.Units.Add(unit);
            }
            return document;
        }

        public static void Export(string path, BosExcelDocument document)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Не задан путь Excel-файла.", nameof(path));
            if (document == null) throw new ArgumentNullException(nameof(document));

            using (var workbook = new XLWorkbook())
            {
                var bos = workbook.Worksheets.Add(BosSheet);
                bos.Cell(1, 1).Value = "Номер БОС";
                bos.Cell(1, 2).Value = "Модель БОС";
                bos.Cell(1, 3).Value = "Каналов";
                bos.Cell(1, 4).Value = "Расчётная длина, м";
                bos.Cell(1, 5).Value = "Фактическая длина, м";

                var zones = workbook.Worksheets.Add(ZonesSheet);
                zones.Cell(1, 1).Value = "Номер БОС";
                zones.Cell(1, 2).Value = "Зона";
                zones.Cell(1, 3).Value = "Активна";
                zones.Cell(1, 4).Value = "Длина зоны, м";
                zones.Cell(1, 5).Value = "Подвод, м";
                zones.Cell(1, 6).Value = "Расчётная длина, м";
                zones.Cell(1, 7).Value = "Каналов";

                var bosRow = 2;
                var zoneRow = 2;
                foreach (var unit in document.Units.OrderBy(x => x.Number))
                {
                    bos.Cell(bosRow, 1).Value = unit.Number;
                    bos.Cell(bosRow, 2).Value = unit.Model ?? string.Empty;
                    bos.Cell(bosRow, 3).Value = unit.Channels;
                    bos.Cell(bosRow, 4).Value = unit.PlannedLengthMeters;
                    bos.Cell(bosRow, 5).Value = unit.ActualLengthMeters;
                    bosRow++;

                    foreach (var zone in unit.Zones)
                    {
                        zones.Cell(zoneRow, 1).Value = unit.Number;
                        zones.Cell(zoneRow, 2).Value = zone.Name ?? string.Empty;
                        zones.Cell(zoneRow, 3).Value = zone.IsActive ? "Да" : "Нет";
                        zones.Cell(zoneRow, 4).Value = zone.ZoneLengthMeters;
                        zones.Cell(zoneRow, 5).Value = zone.LeadLengthMeters;
                        zones.Cell(zoneRow, 6).Value = zone.CalculatedLengthMeters;
                        zones.Cell(zoneRow, 7).Value = zone.Channels;
                        zoneRow++;
                    }
                }

                var settings = workbook.Worksheets.Add(SettingsSheet);
                settings.Cell(1, 1).Value = "Параметр";
                settings.Cell(1, 2).Value = "Значение";
                settings.Cell(2, 1).Value = "Алгоритм";
                settings.Cell(2, 2).Value = document.Algorithm ?? string.Empty;
                settings.Cell(3, 1).Value = "Служебные каналы";
                settings.Cell(3, 2).Value = document.ServiceChannels;
                settings.Cell(4, 1).Value = "Модуль АР";
                settings.Cell(4, 2).Value = document.ArModule ?? string.Empty;
                settings.Cell(6, 1).Value = "Формат";
                settings.Cell(6, 2).Value = "BOS-EXCHANGE-1";

                foreach (var sheet in workbook.Worksheets)
                {
                    var header = sheet.Row(1);
                    header.Style.Font.Bold = true;
                    header.Style.Fill.BackgroundColor = XLColor.LightBlue;
                    sheet.SheetView.FreezeRows(1);
                    sheet.Columns().AdjustToContents();
                }

                var directory = Path.GetDirectoryName(Path.GetFullPath(path));
                if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
                workbook.SaveAs(path);
            }
        }

        public static BosExcelDocument Import(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                throw new FileNotFoundException("Excel-файл не найден.", path);

            using (var workbook = new XLWorkbook(path))
            {
                if (!workbook.TryGetWorksheet(BosSheet, out var bosSheet) ||
                    !workbook.TryGetWorksheet(ZonesSheet, out var zonesSheet))
                    throw new InvalidDataException("Книга должна содержать листы «БОС» и «Зоны». Сначала создайте шаблон кнопкой экспорта.");

                var document = new BosExcelDocument();
                if (workbook.TryGetWorksheet(SettingsSheet, out var settings))
                {
                    document.Algorithm = ReadSetting(settings, "Алгоритм");
                    document.ArModule = ReadSetting(settings, "Модуль АР");
                    int serviceChannels;
                    if (int.TryParse(ReadSetting(settings, "Служебные каналы"), NumberStyles.Integer, CultureInfo.InvariantCulture, out serviceChannels))
                        document.ServiceChannels = serviceChannels;
                }

                var units = new Dictionary<int, BosExcelUnit>();
                var bosHeader = HeaderMap(bosSheet);
                RequireHeaders(bosHeader, "Номер БОС", "Модель БОС");
                var lastBosRow = bosSheet.LastRowUsed();
                for (var row = 2; lastBosRow != null && row <= lastBosRow.RowNumber(); row++)
                {
                    if (bosSheet.Row(row).IsEmpty()) continue;
                    var number = ReadInt(bosSheet, row, bosHeader, "Номер БОС");
                    var model = ReadText(bosSheet, row, bosHeader, "Модель БОС");
                    if (number <= 0) throw RowError(BosSheet, row, "Номер БОС должен быть больше нуля.");
                    if (string.IsNullOrWhiteSpace(model)) throw RowError(BosSheet, row, "Не указана модель БОС.");
                    if (units.ContainsKey(number)) throw RowError(BosSheet, row, "Номер БОС повторяется.");
                    var channels = ReadOptionalInt(bosSheet, row, bosHeader, "Каналов");
                    var plannedLength = ReadOptionalDouble(bosSheet, row, bosHeader, "Расчётная длина, м");
                    var actualLength = ReadOptionalDouble(bosSheet, row, bosHeader, "Фактическая длина, м");
                    if (channels < 0 || plannedLength < 0 || actualLength < 0)
                        throw RowError(BosSheet, row, "Каналы и длины не могут быть отрицательными.");
                    units.Add(number, new BosExcelUnit
                    {
                        Number = number,
                        Model = model,
                        Channels = channels,
                        PlannedLengthMeters = plannedLength,
                        ActualLengthMeters = actualLength
                    });
                }

                var zoneHeader = HeaderMap(zonesSheet);
                RequireHeaders(zoneHeader, "Номер БОС", "Зона", "Длина зоны, м", "Подвод, м");
                var lastZoneRow = zonesSheet.LastRowUsed();
                for (var row = 2; lastZoneRow != null && row <= lastZoneRow.RowNumber(); row++)
                {
                    if (zonesSheet.Row(row).IsEmpty()) continue;
                    var number = ReadInt(zonesSheet, row, zoneHeader, "Номер БОС");
                    BosExcelUnit unit;
                    if (!units.TryGetValue(number, out unit))
                        throw RowError(ZonesSheet, row, "Не найден БОС №" + number + " на листе «БОС».");
                    var zoneLength = ReadDouble(zonesSheet, row, zoneHeader, "Длина зоны, м");
                    var leadLength = ReadDouble(zonesSheet, row, zoneHeader, "Подвод, м");
                    if (zoneLength < 0 || leadLength < 0)
                        throw RowError(ZonesSheet, row, "Длины не могут быть отрицательными.");
                    var activeText = ReadOptionalText(zonesSheet, row, zoneHeader, "Активна");
                    var zoneName = ReadText(zonesSheet, row, zoneHeader, "Зона");
                    if (string.IsNullOrWhiteSpace(zoneName))
                        throw RowError(ZonesSheet, row, "Не указано имя зоны.");
                    var zoneChannels = ReadOptionalInt(zonesSheet, row, zoneHeader, "Каналов");
                    if (zoneChannels < 0)
                        throw RowError(ZonesSheet, row, "Количество каналов не может быть отрицательным.");
                    if (zoneChannels == 0) zoneChannels = 1;
                    unit.Zones.Add(new BosExcelZone
                    {
                        Name = zoneName,
                        IsActive = !string.Equals(activeText, "Нет", StringComparison.OrdinalIgnoreCase) &&
                                   !string.Equals(activeText, "No", StringComparison.OrdinalIgnoreCase) &&
                                   activeText != "0",
                        ZoneLengthMeters = zoneLength,
                        LeadLengthMeters = leadLength,
                        CalculatedLengthMeters = ReadOptionalDouble(zonesSheet, row, zoneHeader, "Расчётная длина, м"),
                        Channels = zoneChannels
                    });
                }

                document.Units = units.Values.OrderBy(x => x.Number).ToList();
                if (document.Units.Count == 0) throw new InvalidDataException("На листе «БОС» нет ни одной записи.");
                return document;
            }
        }

        private static Dictionary<string, int> HeaderMap(IXLWorksheet sheet)
        {
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var last = sheet.Row(1).LastCellUsed();
            if (last == null) return map;
            for (var column = 1; column <= last.Address.ColumnNumber; column++)
            {
                var name = sheet.Cell(1, column).GetString().Trim();
                if (!string.IsNullOrWhiteSpace(name)) map[name] = column;
            }
            return map;
        }

        private static void RequireHeaders(Dictionary<string, int> map, params string[] names)
        {
            var missing = names.Where(x => !map.ContainsKey(x)).ToList();
            if (missing.Count > 0) throw new InvalidDataException("Не найдены столбцы: " + string.Join(", ", missing) + ".");
        }

        private static string ReadSetting(IXLWorksheet sheet, string name)
        {
            var lastRow = sheet.LastRowUsed();
            for (var row = 2; lastRow != null && row <= lastRow.RowNumber(); row++)
                if (string.Equals(sheet.Cell(row, 1).GetString().Trim(), name, StringComparison.OrdinalIgnoreCase))
                    return sheet.Cell(row, 2).GetString();
            return string.Empty;
        }

        private static string ReadText(IXLWorksheet sheet, int row, Dictionary<string, int> map, string name)
        {
            return sheet.Cell(row, map[name]).GetString().Trim();
        }

        private static string ReadOptionalText(IXLWorksheet sheet, int row, Dictionary<string, int> map, string name)
        {
            int column;
            return map.TryGetValue(name, out column) ? sheet.Cell(row, column).GetString().Trim() : string.Empty;
        }

        private static int ReadInt(IXLWorksheet sheet, int row, Dictionary<string, int> map, string name)
        {
            int value;
            if (!int.TryParse(sheet.Cell(row, map[name]).GetString(), NumberStyles.Integer, CultureInfo.CurrentCulture, out value) &&
                !int.TryParse(sheet.Cell(row, map[name]).GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                throw RowError(sheet.Name, row, "В столбце «" + name + "» ожидается целое число.");
            return value;
        }

        private static int ReadOptionalInt(IXLWorksheet sheet, int row, Dictionary<string, int> map, string name)
        {
            int column;
            if (!map.TryGetValue(name, out column) || sheet.Cell(row, column).IsEmpty()) return 0;
            return ReadInt(sheet, row, map, name);
        }

        private static double ReadDouble(IXLWorksheet sheet, int row, Dictionary<string, int> map, string name)
        {
            double value;
            var cell = sheet.Cell(row, map[name]);
            if (!cell.TryGetValue<double>(out value) || double.IsNaN(value) || double.IsInfinity(value))
                throw RowError(sheet.Name, row, "В столбце «" + name + "» ожидается число.");
            return value;
        }

        private static double ReadOptionalDouble(IXLWorksheet sheet, int row, Dictionary<string, int> map, string name)
        {
            int column;
            if (!map.TryGetValue(name, out column) || sheet.Cell(row, column).IsEmpty()) return 0;
            return ReadDouble(sheet, row, map, name);
        }

        private static InvalidDataException RowError(string sheet, int row, string message)
        {
            return new InvalidDataException("Лист «" + sheet + "», строка " + row + ": " + message);
        }
    }
}