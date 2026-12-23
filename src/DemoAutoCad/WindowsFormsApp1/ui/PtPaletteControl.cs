using System;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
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
        private BosPlanResult _lastPlan;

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
            var bos = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 8, AutoScroll = true, Padding = new Padding(6) };
            bos.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bos.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bos.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            bos.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bos.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bos.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bos.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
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

            tabs.TabPages.Add(CreateInfoPage("Размещение объектов", "Создание таблицы и импорт легенды выполняются в контексте чертежа.", new[] { "PTPICKNEWTABLE", "PTPICKLEGENDTABLE" }));
            tabs.TabPages.Add(CreateInfoPage("Извещатели", "Перенос настройки зон, выбора таблицы и параметров расстановки из прежнего интерфейса ещё не завершён.", new string[0]));
            tabs.TabPages.Add(CreateInfoPage("Шаблоны", "Перенос управления библиотекой шаблонов из прежнего интерфейса ещё не завершён.", new string[0]));

            _statusLabel = new Label { AutoSize = true, Dock = DockStyle.Fill, Text = "Готово.", Padding = new Padding(0, 8, 0, 0) };
            root.Controls.Add(_statusLabel, 0, 2);
            GenerateZones();
        }

        public void RefreshDocument(string name) => _documentLabel.Text = string.IsNullOrWhiteSpace(name) ? "Активный чертёж не выбран" : "Чертёж: " + name;
        public void SetStatus(string message) => _statusLabel.Text = message ?? string.Empty;

        private void GenerateZones()
        {
            _zones.Clear();
            for (var i = 0; i < (int)_zoneCount.Value; i++)
                _zones.Add(new BosZoneInput { IsActive = true, Name = "ЗКСПС " + (i + 1), ZoneLengthMeters = 0, LeadLengthMeters = 0 });
            _lastPlan = null;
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
                var costsEntered = request.CableCostPerMeter > 0 || request.BosUnitCost > 0 || request.ArUnitCost > 0;
                _result.Text = string.Format(CultureInfo.CurrentCulture,
                    "Алгоритм: {0}\r\nАктивных зон: {1}; каналов всего: {2}\r\nДлина без коэффициента: {3:N2} м; расчётная длина: {4:N2} м\r\nБОС: {5} × {6}\r\nАР: {7} × {8}\r\nСтоимость: {9}\r\n\r\n{10}",
                    _lastPlan.Algorithm, _lastPlan.ActiveZoneCount, _lastPlan.TotalChannels,
                    _lastPlan.BaseCableLengthMeters, _lastPlan.CalculatedCableLengthMeters,
                    _lastPlan.BosCount, _lastPlan.BosModel.Name, _lastPlan.ArCount, _lastPlan.ArModule.Name,
                    costsEntered ? _lastPlan.TotalCost.ToString("N2", CultureInfo.CurrentCulture) : "не рассчитана — задайте ставки",
                    string.Join("\r\n", _lastPlan.Assignments.Select(a =>
                        string.Format("БОС {0}: {1} каналов, {2:N2} м; {3}", a.Number, a.UsedChannels, a.CableLengthMeters,
                            string.Join(", ", a.Zones.Select(z => z.Name)))));
                SetStatus("Расчёт выполнен. Перед применением проверьте исходные коэффициенты и характеристики оборудования.");
            }
            catch (Exception ex)
            {
                _lastPlan = null;
                MessageBox.Show(ex.Message, "Расчёт БОС", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
