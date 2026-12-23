using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using Pt.Models;
using Pt.Services;

namespace Pt.ui
{
    public partial class PtMainWindow
    {
        private readonly ObservableCollection<BosZoneInput> _bosZoneInputs =
            new ObservableCollection<BosZoneInput>();
        private BosPlanResult _lastBosPlan;

        private void InitBosTab()
        {
            dgvBosZones.ItemsSource = _bosZoneInputs;
            cmbBosArModule.ItemsSource = BosPlanningService.GetArModules();
            cmbBosArModule.SelectedIndex = 2;
            GenerateBosZones();
        }

        private void GenerateBosZones()
        {
            if (!int.TryParse(txtBosZoneCount.Text, out var count) || count < 0 || count > 89)
            {
                MessageBox.Show("Укажите количество ЗКСПС от 0 до 89.", "БОС и кабели",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _bosZoneInputs.Clear();
            for (var i = 0; i < count; i++)
            {
                _bosZoneInputs.Add(new BosZoneInput
                {
                    IsActive = true,
                    Name = "ЗКСПС " + (i + 1),
                    ZoneLengthMeters = 0,
                    LeadLengthMeters = 0
                });
            }

            _lastBosPlan = null;
            btnPlaceBos.IsEnabled = false;
            lblBosCalculationResult.Text = "Введите длины зон и подводящих участков, затем выполните расчёт.";
        }

        private void BtnGenerateBosZones_OnClick(object sender, RoutedEventArgs e) => GenerateBosZones();

        private void BtnCalculateBos_OnClick(object sender, RoutedEventArgs e)
        {
            try
            {
                var request = new BosPlanRequest
                {
                    Zones = _bosZoneInputs.ToList(),
                    ArModule = cmbBosArModule.SelectedItem as BosArModule,
                    ServiceChannels = ParseNonNegativeInt(txtBosServiceChannels.Text, "Служебные каналы"),
                    FireExtinguishing = chkBosFireExtinguishing.IsChecked == true,
                    DuControl = chkBosDuControl.IsChecked == true,
                    CableCostPerMeter = ParseNonNegativeDouble(txtBosCableRate.Text, "Цена кабеля"),
                    BosUnitCost = ParseNonNegativeDouble(txtBosUnitCost.Text, "Цена БОС"),
                    ArUnitCost = ParseNonNegativeDouble(txtBosArUnitCost.Text, "Цена АР")
                };

                _lastBosPlan = BosPlanningService.Calculate(request);
                var result = _lastBosPlan;
                var assignments = string.Join(Environment.NewLine, result.Assignments.Select(unit =>
                    string.Format(CultureInfo.CurrentCulture,
                        "БОС {0}: {1} каналов, {2:N0} м, зоны: {3}",
                        unit.Number, unit.UsedChannels, unit.CableLengthMeters,
                        unit.Zones.Count == 0 ? "только служебные сигналы" :
                            string.Join(", ", unit.Zones.Select(z => z.Name)))));

                var costsProvided = request.CableCostPerMeter > 0 || request.BosUnitCost > 0 || request.ArUnitCost > 0;
                lblBosCalculationResult.Text =
                    string.Format(CultureInfo.CurrentCulture,
                        "Алгоритм: {0}{1}Активных ЗКСПС: {2}; служебных каналов: {3}; всего каналов: {4}{1}" +
                        "ЧЭ без коэффициента: {5:N0} м; расчётная длина: {6:N0} м{1}" +
                        "БОС: {7} ({8}), по каналам — не более {9} на устройство{1}" +
                        "АР: {10} × {11} (по {12} каналов){1}" +
                        "Стоимость: {13}{1}{1}{14}",
                        result.Algorithm, Environment.NewLine,
                        result.ActiveZoneCount, result.ServiceChannels, result.TotalChannels,
                        result.BaseCableLengthMeters, result.CalculatedCableLengthMeters,
                        result.BosCount, result.BosModel.Name, result.BosModel.MaxChannels,
                        result.ArCount, result.ArModule.Name, result.ArModule.Channels,
                        costsProvided ? result.TotalCost.ToString("N2", CultureInfo.CurrentCulture) : "не рассчитана — задайте ставки",
                        assignments);

                btnPlaceBos.IsEnabled = result.TotalChannels > 0 && result.Assignments.Count > 0;
            }
            catch (Exception ex)
            {
                _lastBosPlan = null;
                btnPlaceBos.IsEnabled = false;
                MessageBox.Show(ex.Message, "Ошибка расчёта БОС", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnPlaceBos_OnClick(object sender, RoutedEventArgs e)
        {
            if (_lastBosPlan == null || _lastBosPlan.Assignments.Count == 0)
            {
                MessageBox.Show("Сначала выполните расчёт.", "БОС и кабели",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            BosPlacementSession.Set(_lastBosPlan);
            Hide();
            SendPickCommand("PTPLACEBOS");
        }

        private static int ParseNonNegativeInt(string value, string fieldName)
        {
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.CurrentCulture, out var parsed) || parsed < 0)
                throw new InvalidOperationException(fieldName + ": укажите целое неотрицательное число.");
            return parsed;
        }

        private static double ParseNonNegativeDouble(string value, string fieldName)
        {
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out var parsed) ||
                double.IsNaN(parsed) || double.IsInfinity(parsed) || parsed < 0)
                throw new InvalidOperationException(fieldName + ": укажите неотрицательное число.");
            return parsed;
        }
    }
}
