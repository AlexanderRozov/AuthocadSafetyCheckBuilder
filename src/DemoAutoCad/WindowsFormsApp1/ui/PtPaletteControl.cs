using System;
using System.Drawing;
using System.Windows.Forms;

namespace Pt.ui
{
    /// <summary>
    /// AutoCAD-hosted, modeless command palette. All drawing interaction is delegated
    /// to registered AutoCAD commands; UI callbacks never access a DWG database.
    /// </summary>
    public sealed class PtPaletteControl : UserControl
    {
        private readonly Label _documentLabel;
        private readonly Label _statusLabel;

        public PtPaletteControl()
        {
            Dock = DockStyle.Fill;
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = SystemColors.Control;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(8),
                AutoScroll = true
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(root);

            _documentLabel = new Label
            {
                AutoSize = true,
                Text = "Активный чертёж",
                Font = new Font(Font, FontStyle.Bold),
                Padding = new Padding(0, 0, 0, 8)
            };
            root.Controls.Add(_documentLabel, 0, 0);

            var tabs = new TabControl { Dock = DockStyle.Fill };
            root.Controls.Add(tabs, 0, 1);

            var bos = new TabPage("БОС");
            bos.Controls.Add(CreateBosPage());
            tabs.TabPages.Add(bos);

            var placement = new TabPage("Размещение");
            placement.Controls.Add(CreateInfoPage(
                "Размещение объектов",
                "Команды размещения вызываются из контекста AutoCAD. " +
                "Панель остаётся открытой и не блокирует чертёж.",
                new[] { "PLACEPT", "PTPICKNEWTABLE", "PTPICKLEGENDTABLE" }));
            tabs.TabPages.Add(placement);

            var detectors = new TabPage("Извещатели");
            detectors.Controls.Add(CreateInfoPage(
                "Зоны и извещатели",
                "Размещение по контуру и редактирование зон выполняются командами AutoCAD.",
                new[] { "PTPICKDETECTOR" }));
            tabs.TabPages.Add(detectors);

            var templates = new TabPage("Шаблоны");
            templates.Controls.Add(CreateInfoPage(
                "Библиотека шаблонов",
                "Создание шаблона из выбранных объектов запускается в чертеже.",
                new[] { "PTPICKPRECREATE" }));
            tabs.TabPages.Add(templates);

            _statusLabel = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Text = "Готово. Выберите действие.",
                Padding = new Padding(0, 8, 0, 0)
            };
            root.Controls.Add(_statusLabel, 0, 2);
        }

        public void RefreshDocument(string name)
        {
            _documentLabel.Text = string.IsNullOrWhiteSpace(name)
                ? "Активный чертёж не выбран"
                : "Чертёж: " + name;
        }

        public void SetStatus(string message)
        {
            _statusLabel.Text = message ?? string.Empty;
        }

        private Control CreateBosPage()
        {
            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(8)
            };
            panel.Controls.Add(new Label
            {
                AutoSize = true,
                MaximumSize = new Size(340, 0),
                Text = "Расчёт БОС, размещение оборудования и кабельные трассы. " +
                       "Расчётные параметры должны быть подтверждены исходной методикой."
            });
            panel.Controls.Add(CreateCommandButton("Открыть расчёт БОС", "PTBOSCALC"));
            panel.Controls.Add(CreateCommandButton("Разместить БОС на чертеже", "PTBOSPLACE"));
            panel.Controls.Add(CreateCommandButton("Проложить кабельную трассу", "PTBOSCABLE"));
            panel.Controls.Add(CreateCommandButton("Сформировать ведомость", "PTBOSREPORT"));
            return panel;
        }

        private Control CreateInfoPage(string heading, string description, string[] commands)
        {
            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(8)
            };
            panel.Controls.Add(new Label { AutoSize = true, Font = new Font(Font, FontStyle.Bold), Text = heading });
            panel.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(340, 0), Text = description });
            foreach (var command in commands)
                panel.Controls.Add(CreateCommandButton(command, command));
            return panel;
        }

        private Button CreateCommandButton(string caption, string command)
        {
            var button = new Button
            {
                AutoSize = true,
                MinimumSize = new Size(220, 30),
                Text = caption,
                Margin = new Padding(3, 8, 3, 3)
            };
            button.Click += (sender, args) =>
            {
                var doc = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;
                if (doc == null)
                {
                    SetStatus("Нет активного чертежа.");
                    return;
                }

                doc.SendStringToExecute(command + " ", true, false, false);
                SetStatus("Команда передана AutoCAD: " + command);
            };
            return button;
        }
    }
}
