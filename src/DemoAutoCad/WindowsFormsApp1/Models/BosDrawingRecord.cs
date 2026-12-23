using System;
using System.Collections.Generic;

namespace Pt.Models
{
    /// <summary>Persistent drawing metadata for one BOS marker or cable route.</summary>
    public sealed class BosDrawingRecord
    {
        public int SchemaVersion { get; set; } = 1;
        public string RecordType { get; set; }
        public string BosModel { get; set; }
        public int BosNumber { get; set; }
        public string ZoneName { get; set; }
        public int Channels { get; set; }
        public double PlannedCableLengthMeters { get; set; }
        public double ActualCableLengthMeters { get; set; }
        public long EntityHandle { get; set; }
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    }

    public sealed class BosDrawingData
    {
        public int SchemaVersion { get; set; } = 1;
        public List<BosDrawingRecord> Records { get; set; } = new List<BosDrawingRecord>();
    }
}
