using Autodesk.AutoCAD.Geometry;
using System.Collections.Generic;
using Pt.Models;

namespace AutoCadPlugin.Commands
{
    public sealed partial class BosCommands
    {
        private sealed class BosUnitPlacement
        {
            public BosUnitAssignment Unit { get; set; }
            public Point3d BosPoint { get; set; }
            public double ActualCableLengthMeters { get; set; }
            public List<BosZoneRoute> Routes { get; } = new List<BosZoneRoute>();
        }
    }
}
