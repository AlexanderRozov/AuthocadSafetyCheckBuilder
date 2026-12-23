using Autodesk.AutoCAD.Geometry;
using System.Collections.Generic;
using Pt.Models;

namespace AutoCadPlugin.Commands
{
    public sealed partial class BosCommands
    {
        private sealed class BosZoneRoute
        {
            public BosZoneInput Zone { get; set; }
            public List<Point3d> Points { get; set; }
        }
    }
}
