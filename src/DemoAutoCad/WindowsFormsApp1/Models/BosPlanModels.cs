using System.Collections.Generic;

namespace Pt.Models
{
    public sealed class BosZoneInput
    {
        public bool IsActive { get; set; } = true;
        public string Name { get; set; }
        public double ZoneLengthMeters { get; set; }
        public double LeadLengthMeters { get; set; }
    }

    public sealed class BosArModule
    {
        public string Name { get; set; }
        public int Channels { get; set; }
        public override string ToString() => Name;
    }

    public sealed class BosModel
    {
        public string Name { get; set; }
        public double MaxCableLengthMeters { get; set; }
        public int MaxChannels { get; set; } = 48;
        public override string ToString() => Name;
    }

    public sealed class BosPlanRequest
    {
        public List<BosZoneInput> Zones { get; set; } = new List<BosZoneInput>();
        public BosArModule ArModule { get; set; }
        public int ServiceChannels { get; set; } = 10;
        public bool FireExtinguishing { get; set; }
        public bool DuControl { get; set; }
        public double CableCostPerMeter { get; set; }
        public double BosUnitCost { get; set; }
        public double ArUnitCost { get; set; }
    }

    public sealed class BosUnitAssignment
    {
        public int Number { get; set; }
        public int ServiceChannels { get; set; }
        public int UsedChannels => ServiceChannels + Zones.Count;
        public double CableLengthMeters { get; set; }
        public List<BosZoneInput> Zones { get; set; } = new List<BosZoneInput>();
    }

    public sealed class BosPlanResult
    {
        public string Algorithm { get; set; }
        public int ActiveZoneCount { get; set; }
        public int ServiceChannels { get; set; }
        public int TotalChannels { get; set; }
        public double BaseCableLengthMeters { get; set; }
        public double CalculatedCableLengthMeters { get; set; }
        public BosModel BosModel { get; set; }
        public BosArModule ArModule { get; set; }
        public int ArCount { get; set; }
        public int BosCount { get; set; }
        public double CableCost { get; set; }
        public double BosCost { get; set; }
        public double ArCost { get; set; }
        public double TotalCost { get; set; }
        public List<BosUnitAssignment> Assignments { get; set; } = new List<BosUnitAssignment>();
    }
}
