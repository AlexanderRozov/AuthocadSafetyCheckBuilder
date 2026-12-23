using System;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using AutoCadPlugin.Commands;
using Pt.Models;
using Pt.Services;

namespace Pt.ui
{
    public sealed class PtPaletteControl : UserControl
    {
        private readonly Label _documentLabel;
        private readonly Label _statusLabel;
        private readonly BindingList<BosZoneInput> _zones = new BindingList<BosZoneInput>();
        private readonly DataGridView _zonesGrid;
        private readonly ComboBox _arModule;
        private readonly NumericUpDown _zoneCount;
        private readonly NumericUpDown _serviceChannels;
        private readonly NumericUpDown _cableRate;
        private readonly NumericUpDown _bosRate;
        private readonly NumericUpDown _arRate;
        private readonly CheckBox _fire;
        private readonly CheckBox _du;
        private readonly TextBox _result;
        private ComboBox _detectorTable;
        private ListBox _detectorZones;
        private NumericUpDown _detectorRadius;
        private ComboBox _detectorDirection;
        private ComboBox _detectorHatch;
        private Label _detectorStepHint;
        private ListBox _templatesList;
        private TextBox _templateName;
        private BosPlanResult _lastPlan;
        private BosExcelDocument _excelDocument;

        public PtPaletteControl()
        {
            Dock = DockStyle.Fill;
            AutoScaleMode = AutoScaleMode.Font;
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(8), AutoScroll = true };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(root);

            _documentLabel = new Label { AutoSize = true, Font = new Font(Font, FontStyle.Bold), Padding = new Padding(0, 0, 0, 8), Text = "Активный чертёж" };
            root.Controls.Add(_documentLabel, 0, 0);
            var tabs = new TabControl { Dock = DockStyle.Fill };
            root.Controls.Add(tabs, 0, 1);

            var bosTab = new TabPage("БОС");
            var bos = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 9, AutoScroll = true, Padding = new Padding(6) };
            bos.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bos.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bos.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            bos.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bos.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bos.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bos.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            bos.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bos.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bosTab.Controls.Add(bos);
            tabs.TabPages.Add(bosTab);

            var top = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            top.Controls.Add(new Label { Text = "Количество ЗКСПС:", AutoSize = true, Margin = new Padding(3, 8, 3, 3) });
            _zoneCount = Number(0, 89, 1); top.Controls.Add(_zoneCount);
            var generate = new Button { Text = "Создать строки зон", AutoSize = true };
            generate.Click += (s, e) => GenerateZones();
            top.Controls.Add(generate);
            bos.Controls.Add(top, 0, 0);

            var note = new Label { AutoSize = true, MaximumSize = new Size(360, 0), Text = "Введите длину внутри каждой зоны и подводящего участка. Параметры моделей и коэффициенты расчёта пока считаются предварительными и требуют сверки с исходной методикой." };
            bos.Controls.Add(note, 0, 1);

            _zonesGrid = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = false, RowHeadersVisible = false, DataSource = _zones };
            _zonesGrid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = nameof(BosZoneInput.IsActive), HeaderText = "Уч.", Width = 36 });
            _zonesGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(BosZoneInput.Name), HeaderText = "Зона", Width = 90 });
            _zonesGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(BosZoneInput.ZoneLengthMeters), HeaderText = "Длина зоны, м", Width = 85 });
            _zonesGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(BosZoneInput.LeadLengthMeters), HeaderText = "Подвод, м", Width = 75 });
            bos.Controls.Add(_zonesGrid, 0, 2);

            var settings = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            settings.Controls.Add(new Label { Text = "АР:", AutoSize = true, Margin = new Padding(3, 8, 2, 3) });
            _arModule = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130, DataSource = BosPlanningService.GetArModules().ToList() };
            settings.Controls.Add(_arModule);
            settings.Controls.Add(new Label { Text = "Служебные каналы:", AutoSize = true, Margin = new Padding(3, 8, 2, 3) });
            _serviceChannels = Number(0, 10000, 10); settings.Controls.Add(_serviceChannels);
            bos.Controls.Add(settings, 0, 3);

            var flags = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            _fire = new CheckBox { Text = "Тушение", AutoSize = true };
            _du = new CheckBox { Text = "Управление ДУ", AutoSize = true };
            flags.Controls.Add(_fire); flags.Controls.Add(_du);
            bos.Controls.Add(flags, 0, 4);

            var rates = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            rates.Controls.Add(new Label { Text = "Кабель/м:", AutoSize = true, Margin = new Padding(3, 8, 2, 3) });
            _cableRate = Money(); rates.Controls.Add(_cableRate);
            rates.Controls.Add(new Label { Text = "БОС:", AutoSize = true, Margin = new Padding(3, 8, 2, 3) });
            _bosRate = Money(); rates.Controls.Add(_bosRate);
            rates.Controls.Add(new Label { Text = "АР:", AutoSize = true, Margin = new Padding(3, 8, 2, 3) });
            _arRate = Money(); rates.Controls.Add(_arRate);
            bos.Controls.Add(rates, 0, 5);

            _result = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
            bos.Controls.Add(_result, 0, 6);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            var calculate = new Button { Text = "Рассчитать", AutoSize = true };
            calculate.Click += (s, e) => CalculateBos();
            var place = new Button { Text = "Разместить БОС и трассы", AutoSize = true };
            place.Click += (s, e) => PlaceBos();
            var report = new Button { Text = "Ведомость БОС", AutoSize = true };
            report.Click += (s, e) => RunCommand("PTBOSREPORT");
            actions.Controls.Add(calculate); actions.Controls.Add(place); actions.Controls.Add(report);
            bos.Controls.Add(actions, 0, 7);

            var excelActions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            var importExcel = new Button { Text = "Импорт Excel", AutoSize = true };
            importExcel.Click += (s, e) => ImportBosExcel();
            var exportExcel = new Button { Text = "Экспорт Excel", AutoSize = true };
            exportExcel.Click += (s, e) => ExportBosExcel();
            var templateExcel = new Button { Text = "Шаблон Excel", AutoSize = true };
            templateExcel.Click += (s, e) => ExportBosTemplate();
            excelActions.Controls.Add(importExcel);
            excelActions.Controls.Add(exportExcel);
            excelActions.Controls.Add(templateExcel);
            bos.Controls.Add(excelActions, 0, 8);

            tabs.TabPages.Add(CreateInfoPage("Размещение объектов", "Создание таблицы и импорт легенды выполняются в контексте чертежа.", new[] { "PTPICKNEWTABLE", "PTPICKLEGENDTABLE" }));
            tabs.TabPages.Add(CreateDetectorPage());
            tabs.TabPages.Add(CreateTemplatePage());

            _statusLabel = new Label { AutoSize = true, Dock = DockStyle.Fill, Text = "Готово.", Padding = new Padding(0, 8, 0, 0) };
            root.Controls.Add(_statusLabel, 0, 2);
            GenerateZones();
        }

        public void RefreshDocument(string name)
        {
            _documentLabel.Text = string.IsNullOrWhiteSpace(name) ? "Активный чертёж не выбран" : "Чертёж: " + name;
            RefreshDetectorTables();
            RefreshTemplates();
        }
        public void SetStatus(string message) => _statusLabel.Text = message ?? string.Empty;

        private void GenerateZones()
        {
            _zones.Clear();
            for (var i = 0; i < (int)_zoneCount.Value; i++)
                _zones.Add(new BosZoneInput { IsActive = true, Name = "ЗКСПС " + (i + 1), ZoneLengthMeters = 0, LeadLengthMeters = 0 });
            _lastPlan = null;
            _excelDocument = null;
            _result.Text = "Введите длины зон и выполните расчёт.";
        }

        private void CalculateBos()
        {
            try
            {
                _zonesGrid.EndEdit();
                var request = new BosPlanRequest {
                    Zones = _zones.ToList(), ArModule = _arModule.SelectedItem as BosArModule,
                    ServiceChannels = (int)_serviceChannels.Value, FireExtinguishing = _fire.Checked, DuControl = _du.Checked,
                    CableCostPerMeter = (double)_cableRate.Value, BosUnitCost = (double)_bosRate.Value, ArUnitCost = (double)_arRate.Value
                };
                _lastPlan = BosPlanningService.Calculate(request);
                _excelDocument = null;

                var costsEntered = request.CableCostPerMeter > 0 || request.BosUnitCost > 0 || request.ArUnitCost > 0;


                string status_string = String.Join("\r\n", _lastPlan.Assignments.Select(a =>
                        string.Format("БОС {0}: {1} каналов, {2:N2} м; {3}", a.Number, a.UsedChannels, a.CableLengthMeters,
                            string.Join(", ", a.Zones.Select(z => z.Name)))));

                _result.Text = string.Format(CultureInfo.CurrentCulture,
                    "Алгоритм: {0}\r\nАктивных зон: {1}; каналов всего: {2}\r\nДлина без коэффициента: {3:N2} м; расчётная длина: {4:N2} м\r\nБОС: {5} × {6}\r\nАР: {7} × {8}\r\nСтоимость: {9}\r\n\r\n{10}",
                    _lastPlan.Algorithm, _lastPlan.ActiveZoneCount, _lastPlan.TotalChannels,
                    _lastPlan.BaseCableLengthMeters, _lastPlan.CalculatedCableLengthMeters,
                    _lastPlan.BosCount, _lastPlan.BosModel.Name, _lastPlan.ArCount, _lastPlan.ArModule.Name,
                    costsEntered ? _lastPlan.TotalCost.ToString("N2", CultureInfo.CurrentCulture) : "не рассчитана — задайте ставки",
                    status_string);
                    
                    SetStatus("Расчёт выполнен. Перед применением проверьте исходные коэффициенты и характеристики оборудования.");
            }
            catch (Exception ex)
            {
                _lastPlan = null;
                MessageBox.Show(ex.Message, "Расчёт БОС", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ExportBosTemplate()
        {
            using (var dialog = new SaveFileDialog
            {
                Filter = "Книга Excel (*.xlsx)|*.xlsx",
                DefaultExt = "xlsx",
                AddExtension = true,
                FileName = "Шаблон_входных_данных_БОС.xlsx",
                Title = "Создать шаблон входных данных БОС"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    BosExcelExchangeService.Export(dialog.FileName, BosExcelExchangeService.CreateTemplate());
                    SetStatus("Шаблон Excel сохранён: " + dialog.FileName);
                    MessageBox.Show("Шаблон создан. Заполните модели БОС и зоны на листах «БОС» и «Зоны», затем импортируйте файл.",
                        "Шаблон Excel", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Шаблон Excel", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void ImportBosExcel()
        {
            using (var dialog = new OpenFileDialog
            {
                Filter = "Книга Excel (*.xlsx)|*.xlsx",
                Title = "Импорт исходных данных БОС из Excel"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    _excelDocument = BosExcelExchangeService.Import(dialog.FileName);
                    _lastPlan = null;
                    var lines = _excelDocument.Units.OrderBy(x => x.Number).Select(unit =>
                        string.Format(CultureInfo.CurrentCulture,
                            "БОС №{0}: {1}; каналов {2}; зон {3}; длина {4:N2} м",
                            unit.Number, unit.Model, unit.Channels, unit.Zones.Count, unit.PlannedLengthMeters));
                    _result.Text = "Загружено из Excel: " + Path.GetFileName(dialog.FileName) +
                        "\r\nБОС: " + _excelDocument.Units.Count +
                        "\r\nАлгоритм: " + (_excelDocument.Algorithm ?? string.Empty) +
                        "\r\nАР: " + (_excelDocument.ArModule ?? string.Empty) +
                        "\r\n\r\n" + string.Join("\r\n", lines) +
                        "\r\n\r\nДанные разных моделей БОС сохранены раздельно. Для повторного обмена используйте экспорт Excel.";
                    SetStatus("Excel загружен. Обнаружено БОС: " + _excelDocument.Units.Count + ".");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Импорт Excel", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    SetStatus("Импорт Excel не выполнен.");
                }
            }
        }

        private void ExportBosExcel()
        {
            try
            {
                BosExcelDocument document;
                if (_lastPlan != null)
                    document = BosExcelExchangeService.FromPlan(_lastPlan);
                else if (_excelDocument != null)
                    document = _excelDocument;
                else
                {
                    MessageBox.Show("Сначала выполните расчёт или импортируйте Excel-книгу.", "Экспорт Excel",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                using (var dialog = new SaveFileDialog
                {
                    Filter = "Книга Excel (*.xlsx)|*.xlsx",
                    DefaultExt = "xlsx",
                    AddExtension = true,
                    FileName = "Ведомость_БОС.xlsx",
                    Title = "Экспорт данных БОС в Excel"
                })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    BosExcelExchangeService.Export(dialog.FileName, document);
                    SetStatus("Excel сохранён: " + dialog.FileName);
                    MessageBox.Show("Файл Excel успешно сформирован.", "Экспорт Excel",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Экспорт Excel", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetStatus("Экспорт Excel не выполнен.");
            }
        }

        private void PlaceBos()
        {
            if (_lastPlan == null || _lastPlan.Assignments.Count == 0)
            {
                MessageBox.Show("Сначала выполните расчёт.", "БОС", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var doc = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;
            if (doc == null) { SetStatus("Нет активного чертежа."); return; }
            BosPlacementSession.Set(_lastPlan);
            doc.SendStringToExecute("PTPLACEBOS ", true, false, false);
            SetStatus("Выберите точки размещения БОС и задайте маршруты в чертеже.");
        }

        private static NumericUpDown Number(int min, int max, int value) => new NumericUpDown { Minimum = min, Maximum = max, Value = value, Width = 62 };
        private static NumericUpDown Money() => new NumericUpDown { Minimum = 0, Maximum = 100000000, DecimalPlaces = 2, Increment = 1, Width = 90, ThousandsSeparator = true };

        private TabPage CreateDetectorPage()
        {
            var page = new TabPage("Извещатели");
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, Padding = new Padding(8), AutoScroll = true };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.Controls.Add(root);

            var tableRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            tableRow.Controls.Add(new Label { Text = "Таблица:", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
            _detectorTable = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230 };
            _detectorTable.Format += (s, e) => { if (e.ListItem is PtTableSession t) e.Value = t.Name; };
            _detectorTable.SelectedIndexChanged += (s, e) => RefreshDetectorZones();
            tableRow.Controls.Add(_detectorTable);
            var refresh = new Button { Text = "Обновить", AutoSize = true };
            refresh.Click += (s, e) => RefreshDetectorTables();
            tableRow.Controls.Add(refresh);
            root.Controls.Add(tableRow, 0, 0);

            var radiusRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            radiusRow.Controls.Add(new Label { Text = "Радиус, м:", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
            _detectorRadius = new NumericUpDown { Minimum = 0.01m, Maximum = 100000m, DecimalPlaces = 2, Increment = 0.1m, Value = (decimal)PtLayoutConstants.DefaultDetectorRadius, Width = 90 };
            _detectorRadius.ValueChanged += (s, e) => UpdateDetectorStepHint();
            radiusRow.Controls.Add(_detectorRadius);
            _detectorStepHint = new Label { AutoSize = true, Margin = new Padding(8, 7, 3, 3) };
            radiusRow.Controls.Add(_detectorStepHint);
            root.Controls.Add(radiusRow, 0, 1);

            var directionRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            directionRow.Controls.Add(new Label { Text = "Направление:", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
            _detectorDirection = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
            _detectorDirection.Items.Add(new DirectionItem("Авто", DetectorGridDirection.Auto));
            _detectorDirection.Items.Add(new DirectionItem("Горизонтальные ряды", DetectorGridDirection.HorizontalRows));
            _detectorDirection.Items.Add(new DirectionItem("Вертикальные столбцы", DetectorGridDirection.VerticalColumns));
            _detectorDirection.SelectedIndex = 0;
            directionRow.Controls.Add(_detectorDirection);
            root.Controls.Add(directionRow, 0, 2);

            var hatchRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            hatchRow.Controls.Add(new Label { Text = "Штриховка:", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
            _detectorHatch = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
            _detectorHatch.Items.AddRange(new object[] { "ANSI31", "SOLID", "ANSI32", "ANSI37", "AR-SAND" });
            _detectorHatch.SelectedItem = "SOLID";
            hatchRow.Controls.Add(_detectorHatch);
            root.Controls.Add(hatchRow, 0, 3);

            _detectorZones = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            _detectorZones.Format += (s, e) =>
            {
                if (e.ListItem is PtDetectorZone z)
                    e.Value = string.Format(CultureInfo.CurrentCulture, "{0} — {1} извещателей; {2}", z.Name, z.DetectorObjectIds.Count, z.HatchPattern);
            };
            _detectorZones.SelectedIndexChanged += (s, e) =>
            {
                var zone = _detectorZones.SelectedItem as PtDetectorZone;
                if (zone != null && !string.IsNullOrWhiteSpace(zone.HatchPattern))
                    _detectorHatch.SelectedItem = zone.HatchPattern;
            };
            root.Controls.Add(_detectorZones, 0, 4);

            var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            var place = new Button { Text = "Расставить в области", AutoSize = true };
            place.Click += (s, e) => BeginDetectorPlacement();
            actions.Controls.Add(place);
            var applyHatch = new Button { Text = "Применить штриховку", AutoSize = true };
            applyHatch.Click += (s, e) => ApplyDetectorHatch();
            actions.Controls.Add(applyHatch);
            var delete = new Button { Text = "Удалить зону", AutoSize = true };
            delete.Click += (s, e) => DeleteDetectorZone();
            actions.Controls.Add(delete);
            root.Controls.Add(actions, 0, 5);
            var hint = new Label { AutoSize = true, Text = "Шаг сетки: R × √2. Операции с чертежом выполняются командами AutoCAD." };
            root.Controls.Add(hint, 0, 6);
            RefreshDetectorTables();
            UpdateDetectorStepHint();
            return page;
        }

        private TabPage CreateTemplatePage()
        {
            var page = new TabPage("Шаблоны");
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(8), AutoScroll = true };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.Controls.Add(root);

            root.Controls.Add(new Label { AutoSize = true, Text = "Библиотека шаблонов текущего чертежа" }, 0, 0);
            var nameRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            _templateName = new TextBox { Width = 210 };
            _templateName.Text = "Новый шаблон";
            nameRow.Controls.Add(_templateName);
            var create = new Button { Text = "Создать из выбранных объектов", AutoSize = true };
            create.Click += (s, e) =>
            {
                var name = _templateName.Text.Trim();
                if (string.IsNullOrWhiteSpace(name))
                {
                    MessageBox.Show("Введите имя шаблона.", "Шаблоны", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                PtInteractionSession.BeginCreatePrecreatedTemplate(name);
                RunCommand("PTPICKPRECREATE");
            };
            nameRow.Controls.Add(create);
            root.Controls.Add(nameRow, 0, 1);

            _templatesList = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            _templatesList.Format += (s, e) =>
            {
                if (e.ListItem is PrecreatedTemplate t)
                    e.Value = t.DisplayLabel + " [" + t.BlockName + "]";
            };
            root.Controls.Add(_templatesList, 0, 2);

            var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            var importLegend = new Button { Text = "Импорт из таблицы легенды", AutoSize = true };
            importLegend.Click += (s, e) => RunCommand("PTPICKLEGENDTABLE");
            actions.Controls.Add(importLegend);
            var importCsv = new Button { Text = "Импорт CSV", AutoSize = true };
            importCsv.Click += (s, e) => ImportTemplatesFromCsv();
            actions.Controls.Add(importCsv);
            var importDwg = new Button { Text = "Импорт блока из DWG", AutoSize = true };
            importDwg.Click += (s, e) => ImportTemplateFromDwg();
            actions.Controls.Add(importDwg);
            var delete = new Button { Text = "Удалить выбранный шаблон", AutoSize = true };
            delete.Click += (s, e) => DeleteSelectedTemplate();
            actions.Controls.Add(delete);
            var refresh = new Button { Text = "Обновить список", AutoSize = true };
            refresh.Click += (s, e) => RefreshTemplates();
            actions.Controls.Add(refresh);
            root.Controls.Add(actions, 0, 3);
            root.Controls.Add(new Label { AutoSize = true, Text = "CSV и DWG импортируются в контексте активного чертежа; блоки из DWG копируются в текущий документ." }, 0, 4);
            RefreshTemplates();
            return page;
        }

        private void ImportTemplateFromDwg()
        {
            using (var fileDialog = new OpenFileDialog
            {
                Filter = "Чертёж AutoCAD (*.dwg)|*.dwg",
                Title = "Выберите DWG с блоком шаблона"
            })
            {
                if (fileDialog.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    var blockNames = PrecreatedBlockService.ListBlockNames(fileDialog.FileName);
                    if (blockNames.Count == 0)
                    {
                        MessageBox.Show("В выбранном DWG не найдено именованных блоков.", "Импорт DWG",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }

                    using (var dialog = new Form
                    {
                        Text = "Импорт блока из DWG",
                        FormBorderStyle = FormBorderStyle.FixedDialog,
                        StartPosition = FormStartPosition.CenterParent,
                        MinimizeBox = false,
                        MaximizeBox = false,
                        Width = 430,
                        Height = 230
                    })
                    {
                        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 2, RowCount = 4 };
                        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
                        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                        dialog.Controls.Add(layout);

                        var block = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, DataSource = blockNames };
                        var name = new TextBox { Dock = DockStyle.Fill, Text = Path.GetFileNameWithoutExtension(fileDialog.FileName) };
                        var description = new TextBox { Dock = DockStyle.Fill };
                        layout.Controls.Add(new Label { Text = "Блок:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
                        layout.Controls.Add(block, 1, 0);
                        layout.Controls.Add(new Label { Text = "Имя шаблона:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
                        layout.Controls.Add(name, 1, 1);
                        layout.Controls.Add(new Label { Text = "Описание:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
                        layout.Controls.Add(description, 1, 2);
                        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
                        var ok = new Button { Text = "Импортировать", DialogResult = DialogResult.OK, AutoSize = true };
                        var cancel = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel, AutoSize = true };
                        buttons.Controls.Add(ok);
                        buttons.Controls.Add(cancel);
                        layout.Controls.Add(buttons, 0, 3);
                        layout.SetColumnSpan(buttons, 2);
                        dialog.AcceptButton = ok;
                        dialog.CancelButton = cancel;

                        if (dialog.ShowDialog(this) != DialogResult.OK) return;
                        if (block.SelectedItem == null || string.IsNullOrWhiteSpace(name.Text))
                        {
                            MessageBox.Show("Выберите блок и укажите имя шаблона.", "Импорт DWG",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }

                        PtCommands.PendingDwgImportPath = fileDialog.FileName;
                        PtCommands.PendingDwgBlockName = block.SelectedItem.ToString();
                        PtCommands.PendingDwgDisplayName = name.Text.Trim();
                        PtCommands.PendingDwgDescription = description.Text.Trim();
                        RunCommand("PTIMPORTDWGTEMPLATE");
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Импорт DWG", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void ImportTemplatesFromCsv()
        {
            using (var dialog = new OpenFileDialog
            {
                Filter = "CSV / TXT (*.csv;*.txt)|*.csv;*.txt|Все файлы (*.*)|*.*",
                Title = "Выберите CSV-файл экспорта легенды"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                PtCommands.PendingCsvImportPath = dialog.FileName;
                RunCommand("PTIMPORTCSV");
            }
        }

        private void DeleteSelectedTemplate()
        {
            var template = _templatesList.SelectedItem as PrecreatedTemplate;
            if (template == null)
            {
                MessageBox.Show("Выберите шаблон в списке.", "Шаблоны", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (MessageBox.Show(
                "Удалить шаблон «" + template.DisplayLabel + "» из библиотеки? Определение блока останется в чертеже.",
                "Шаблоны", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            RunCommandWithArguments("PTDELETETEMPLATE", template.Id);
        }

        private void RefreshTemplates()
        {
            if (_templatesList == null) return;
            var selectedId = (_templatesList.SelectedItem as PrecreatedTemplate)?.Id;
            var templates = PrecreatedTemplateRepository.All.ToList();
            _templatesList.DataSource = null;
            _templatesList.DataSource = templates;
            if (!string.IsNullOrEmpty(selectedId))
                _templatesList.SelectedItem = templates.FirstOrDefault(t => t.Id == selectedId);
        }

        private void RefreshDetectorTables()
        {
            if (_detectorTable == null) return;
            var selectedId = (_detectorTable.SelectedItem as PtTableSession)?.Id;
            var tables = PtTableRepository.All.ToList();
            _detectorTable.DataSource = null;
            _detectorTable.DataSource = tables;
            if (selectedId.HasValue)
                _detectorTable.SelectedItem = tables.FirstOrDefault(t => t.Id == selectedId.Value);
            if (_detectorTable.SelectedIndex < 0 && tables.Count > 0)
                _detectorTable.SelectedIndex = 0;
            RefreshDetectorZones();
        }

        private void RefreshDetectorZones()
        {
            if (_detectorZones == null) return;
            var table = _detectorTable.SelectedItem as PtTableSession;
            _detectorZones.DataSource = table == null ? null : PtDetectorZoneRepository.GetByTable(table.Id).ToList();
        }

        private void UpdateDetectorStepHint()
        {
            if (_detectorStepHint != null)
                _detectorStepHint.Text = string.Format(CultureInfo.CurrentCulture, "Шаг ≈ {0:N2} м", (double)_detectorRadius.Value * Math.Sqrt(2));
        }

        private void BeginDetectorPlacement()
        {
            var table = _detectorTable.SelectedItem as PtTableSession;
            if (table == null) { MessageBox.Show("Сначала создайте или выберите таблицу.", "Извещатели", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            var direction = (_detectorDirection.SelectedItem as DirectionItem)?.Value ?? DetectorGridDirection.Auto;
            PtInteractionSession.BeginPlaceDetectors(table.Id, (double)_detectorRadius.Value, direction, _detectorHatch.SelectedItem as string ?? "ANSI31");
            RunCommand("PTPICKDETECTOR");
        }

        private void ApplyDetectorHatch()
        {
            var zone = _detectorZones.SelectedItem as PtDetectorZone;
            if (zone == null) { MessageBox.Show("Выберите зону.", "Извещатели", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            var pattern = _detectorHatch.SelectedItem as string;
            if (string.IsNullOrWhiteSpace(pattern)) { MessageBox.Show("Выберите шаблон штриховки.", "Извещатели", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            RunCommandWithArguments("PTSETHATCH", zone.Id.ToString("D") + " " + pattern);
        }

        private void DeleteDetectorZone()
        {
            var zone = _detectorZones.SelectedItem as PtDetectorZone;
            if (zone == null) { MessageBox.Show("Выберите зону.", "Извещатели", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            if (MessageBox.Show("Удалить зону «" + zone.Name + "» и все её извещатели?", "Извещатели", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            RunCommandWithArguments("PTDELETEDETECTORZONE", zone.Id.ToString("D"));
        }

        private sealed class DirectionItem
        {
            public string Name { get; }
            public DetectorGridDirection Value { get; }
            public DirectionItem(string name, DetectorGridDirection value) { Name = name; Value = value; }
            public override string ToString() => Name;
        }

        private TabPage CreateInfoPage(string heading, string description, string[] commands)
        {
            var page = new TabPage(heading);
            var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(8) };
            panel.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(330, 0), Text = description });
            foreach (var command in commands)
            {
                var button = new Button { Text = command, AutoSize = true, MinimumSize = new Size(220, 30) };
                button.Click += (s, e) => RunCommand(command);
                panel.Controls.Add(button);
            }
            page.Controls.Add(panel);
            return page;
        }

        private void RunCommandWithArguments(string command, string arguments)
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;
            if (doc == null) { SetStatus("Нет активного чертежа."); return; }
            doc.SendStringToExecute(command + " " + arguments + " ", true, false, false);
            SetStatus("Команда передана AutoCAD: " + command);
        }

        private void RunCommand(string command)
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;
            if (doc == null) { SetStatus("Нет активного чертежа."); return; }
            if (command == "PTBOSREPORT")
            {
                doc.SendStringToExecute(command + " ", true, false, false);
                SetStatus("Формирование ведомости БОС...");
                return;
            }
            if (command == "PTPICKNEWTABLE")
                PtInteractionSession.BeginCreateTable();
            else if (command == "PTPICKLEGENDTABLE")
                PtInteractionSession.BeginImportLegendTable();
            else if (command == "PTIMPORTCSV" || command == "PTIMPORTDWGTEMPLATE")
            {
                // The selected file and import options are passed through the pending import request.
            }
            else if (command == "PTPICKDETECTOR" || command == "PTPICKPRECREATE")
            {
                if (PtInteractionSession.Type == PtInteractionSession.InteractionType.None)
                {
                    SetStatus("Сначала задайте параметры операции.");
                    return;
                }
            }
            else
            {
                SetStatus("Для команды " + command + " ещё не перенесены параметры интерфейса.");
                return;
            }

            doc.SendStringToExecute(command + " ", true, false, false);
            SetStatus("Команда передана AutoCAD: " + command);
        }
    }
}
