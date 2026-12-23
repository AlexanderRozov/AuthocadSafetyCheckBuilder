using System;
using System.Collections.Generic;
using System.Linq;
using Pt.Models;

namespace Pt.Services
{
    public static class BosPlanningService
    {
        private static readonly BosModel[] Models =
        {
            new BosModel { Name = "БОС 2х1", MaxCableLengthMeters = 2000 },
            new BosModel { Name = "БОС 2х4", MaxCableLengthMeters = 8000 },
            new BosModel { Name = "БОС 5х1", MaxCableLengthMeters = 5000 },
            new BosModel { Name = "БОС 5х4", MaxCableLengthMeters = 20000 },
            new BosModel { Name = "БОС 10х4", MaxCableLengthMeters = 40000 },
            new BosModel { Name = "БОС 20х8", MaxCableLengthMeters = 160000 },
            new BosModel { Name = "БОС 30х8", MaxCableLengthMeters = 240000 },
            new BosModel { Name = "БОС 40х8", MaxCableLengthMeters = 320000 }
        };

        private static readonly BosArModule[] ArModules =
        {
            new BosArModule { Name = "Рубеж АР-1", Channels = 1 },
            new BosArModule { Name = "Рубеж АР-4", Channels = 4 },
            new BosArModule { Name = "Болид АР-8", Channels = 8 }
        };

        public static IList<BosModel> GetBosModels() => Models.ToList();
        public static IList<BosArModule> GetArModules() => ArModules.ToList();

        public static BosPlanResult Calculate(BosPlanRequest request)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));
            if (request.ServiceChannels < 0)
                throw new ArgumentOutOfRangeException(nameof(request.ServiceChannels));
            if (request.ArModule == null || request.ArModule.Channels <= 0)
                throw new InvalidOperationException("Выберите устройство АР с корректной ёмкостью каналов.");

            var activeZones = (request.Zones ?? new List<BosZoneInput>())
                .Where(z => z != null && z.IsActive)
                .ToList();

            foreach (var zone in activeZones)
            {
                if (zone.ZoneLengthMeters < 0 || zone.LeadLengthMeters < 0)
                    throw new InvalidOperationException("Длины зон и подводящих участков не могут быть отрицательными.");
                if (string.IsNullOrWhiteSpace(zone.Name))
                    throw new InvalidOperationException("У каждой активной зоны должно быть имя.");
            }

            var algorithm = request.FireExtinguishing || request.DuControl ? "С" : "В";
            var lengthMultiplier = algorithm == "С" ? 2.0 : 1.0;
            var baseLength = activeZones.Sum(z => z.ZoneLengthMeters + z.LeadLengthMeters);
            var calculatedLength = baseLength * lengthMultiplier;
            var totalChannels = activeZones.Count + request.ServiceChannels;

            BosModel selectedModel = null;
            List<BosUnitAssignment> selectedAssignments = null;

            foreach (var model in Models.OrderBy(m => m.MaxCableLengthMeters))
            {
                var assignments = TryDistribute(activeZones, request.ServiceChannels, model, lengthMultiplier);
                if (assignments == null)
                    continue;

                if (selectedAssignments == null ||
                    assignments.Count < selectedAssignments.Count ||
                    (assignments.Count == selectedAssignments.Count &&
                     model.MaxCableLengthMeters < selectedModel.MaxCableLengthMeters))
                {
                    selectedModel = model;
                    selectedAssignments = assignments;
                }
            }

            if (selectedModel == null)
                throw new InvalidOperationException(
                    "Невозможно распределить зоны по доступным БОС: проверьте длину отдельной зоны. " +
                    "Максимальная длина для одного БОС составляет 320000 м.");

            var arCount = totalChannels == 0 ? 0 :
                (int)Math.Ceiling(totalChannels / (double)request.ArModule.Channels);

            var result = new BosPlanResult
            {
                Algorithm = algorithm,
                ActiveZoneCount = activeZones.Count,
                ServiceChannels = request.ServiceChannels,
                TotalChannels = totalChannels,
                BaseCableLengthMeters = baseLength,
                CalculatedCableLengthMeters = calculatedLength,
                BosModel = selectedModel,
                ArModule = request.ArModule,
                ArCount = arCount,
                BosCount = selectedAssignments.Count,
                Assignments = selectedAssignments,
                CableCost = calculatedLength * Math.Max(0, request.CableCostPerMeter),
                BosCost = selectedAssignments.Count * Math.Max(0, request.BosUnitCost),
                ArCost = arCount * Math.Max(0, request.ArUnitCost)
            };
            result.TotalCost = result.CableCost + result.BosCost + result.ArCost;
            return result;
        }

        private static List<BosUnitAssignment> TryDistribute(
            IList<BosZoneInput> zones,
            int serviceChannels,
            BosModel model,
            double lengthMultiplier)
        {
            var result = new List<BosUnitAssignment>();
            BosUnitAssignment current = null;

            Action startUnit = () =>
            {
                current = new BosUnitAssignment { Number = result.Count + 1 };
                result.Add(current);
            };

            while (serviceChannels > 0)
            {
                if (current == null || current.UsedChannels >= model.MaxChannels)
                    startUnit();

                var free = model.MaxChannels - current.UsedChannels;
                var take = Math.Min(free, serviceChannels);
                current.ServiceChannels += take;
                serviceChannels -= take;
            }

            foreach (var zone in zones)
            {
                var zoneLength = (zone.ZoneLengthMeters + zone.LeadLengthMeters) * lengthMultiplier;
                if (zoneLength > model.MaxCableLengthMeters)
                    return null;

                if (current == null || current.UsedChannels >= model.MaxChannels ||
                    current.CableLengthMeters + zoneLength > model.MaxCableLengthMeters)
                    startUnit();

                current.Zones.Add(zone);
                current.CableLengthMeters += zoneLength;
            }

            if (result.Count == 0)
                startUnit();

            return result;
        }
    }

    public static class BosPlacementSession
    {
        private static BosPlanResult _pending;

        public static void Set(BosPlanResult result) => _pending = result;

        public static BosPlanResult Take()
        {
            var result = _pending;
            _pending = null;
            return result;
        }
    }
}
