using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using System;
using System.Collections.Generic;
using System.Linq;
using Pt.Models;
using Pt.Services;

namespace AutoCadPlugin.Commands
{
    public sealed class BosCommands
    {
        [CommandMethod("PTBOSREPORT", CommandFlags.Modal)]
        public void ReportBosData()
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var editor = doc.Editor;
            try
            {
                using (var tr = doc.Database.TransactionManager.StartTransaction())
                {
                    var data = BosDrawingPersistence.Load(tr, doc.Database);
                    var records = data.Records ?? new List<BosDrawingRecord>();
                    editor.WriteMessage("\\n--- Ведомость БОС и кабельных трасс ---");
                    foreach (var bos in records.Where(r => r.RecordType == "BOS").OrderBy(r => r.BosNumber))
                        editor.WriteMessage(string.Format(
                            "\\nБОС №{0} ({1}): каналов {2}, расчётная длина {3:N2} м, фактическая длина {4:N2} м.",
                            bos.BosNumber, bos.BosModel, bos.Channels, bos.PlannedCableLengthMeters, bos.ActualCableLengthMeters));
                    foreach (var route in records.Where(r => r.RecordType == "CABLE_ROUTE").OrderBy(r => r.BosNumber).ThenBy(r => r.ZoneName))
                        editor.WriteMessage(string.Format(
                            "\\n  Трасса БОС №{0} → {1}: фактическая длина {2:N2} м.",
                            route.BosNumber, route.ZoneName, route.ActualCableLengthMeters));
                    if (records.Count == 0)
                        editor.WriteMessage("\\nВ текущем чертеже нет сохранённых данных БОС.");
                    tr.Commit();
                }
            }
            catch (System.Exception ex)
            {
                editor.WriteMessage("\\nОшибка чтения ведомости БОС: " + ex.Message);
            }
        }

        [CommandMethod("PTPLACEBOS", CommandFlags.Modal | CommandFlags.Interruptible)]
        public void PlaceBosAndCableRoutes()
        {
            var plan = BosPlacementSession.Take();
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null || plan == null)
            {
                PtCommands.CompleteExternalInteraction(false);
                return;
            }

            var editor = doc.Editor;
            var placements = new List<BosUnitPlacement>();
            var completed = false;

            try
            {
                foreach (var unit in plan.Assignments)
                {
                    var bosPoint = editor.GetPoint(
                        string.Format("\nУкажите точку установки {0} {1}/{2}:",
                            plan.BosModel.Name, unit.Number, plan.BosCount));
                    if (bosPoint.Status != PromptStatus.OK)
                        return;

                    var placement = new BosUnitPlacement { Unit = unit, BosPoint = bosPoint.Value };
                    foreach (var zone in unit.Zones)
                    {
                        editor.WriteMessage(string.Format(
                            "\nМаршрут к {0}. Укажите точки трассы по порядку, включая конечную точку зоны; Enter — завершить.",
                            zone.Name));

                        var points = PickRoutePoints(editor, zone.Name);
                        if (points == null || points.Count == 0)
                            return;

                        placement.Routes.Add(new BosZoneRoute { Zone = zone, Points = points });
                    }

                    placement.ActualCableLengthMeters = CalculateActualCableLength(doc.Database, placement.BosPoint, placement.Routes);
                    if (placement.ActualCableLengthMeters > plan.BosModel.MaxCableLengthMeters)
                        throw new InvalidOperationException(string.Format(
                            "Фактическая длина трасс для БОС №{0} составляет {1:N2} м и превышает лимит модели {2:N2} м.",
                            unit.Number, placement.ActualCableLengthMeters, plan.BosModel.MaxCableLengthMeters));

                    placements.Add(placement);
                }

                using (var tr = doc.Database.TransactionManager.StartTransaction())
                {
                    var space = (BlockTableRecord)tr.GetObject(
                        doc.Database.CurrentSpaceId, OpenMode.ForWrite);
                    EnsureLayer(tr, doc.Database, "PT_BOS", 3);
                    EnsureLayer(tr, doc.Database, "PT_CABLE", 4);
                    EnsureLayer(tr, doc.Database, "PT_BOS_TEXT", 7);

                    var drawingRecords = new List<BosDrawingRecord>();
                    foreach (var placement in placements)
                    {
                        var markerId = DrawBosMarker(tr, space, placement, plan);
                        drawingRecords.Add(new BosDrawingRecord
                        {
                            RecordType = "BOS",
                            BosModel = plan.BosModel.Name,
                            BosNumber = placement.Unit.Number,
                            Channels = placement.Unit.UsedChannels,
                            PlannedCableLengthMeters = placement.Unit.CableLengthMeters,
                            ActualCableLengthMeters = placement.ActualCableLengthMeters,
                            EntityHandle = markerId.Handle.Value
                        });

                        foreach (var route in placement.Routes)
                        {
                            var routeId = DrawCableRoute(tr, space, placement.BosPoint, route);
                            drawingRecords.Add(new BosDrawingRecord
                            {
                                RecordType = "CABLE_ROUTE",
                                BosModel = plan.BosModel.Name,
                                BosNumber = placement.Unit.Number,
                                ZoneName = route.Zone.Name,
                                PlannedCableLengthMeters = (route.Zone.ZoneLengthMeters + route.Zone.LeadLengthMeters) * (plan.Algorithm == "С" ? 2.0 : 1.0),
                                ActualCableLengthMeters = CalculateActualCableLength(doc.Database, placement.BosPoint,
                                    new List<BosZoneRoute> { route }),
                                EntityHandle = routeId.Handle.Value
                            });
                        }
                    }

                    BosDrawingPersistence.Save(tr, doc.Database, drawingRecords);
                    tr.Commit();
                }

                var routeCount = placements.Sum(p => p.Routes.Count);
                var actualCableLength = placements.Sum(p => p.ActualCableLengthMeters);
                editor.WriteMessage(string.Format(
                    "\nРазмещено БОС: {0}; проложено кабельных трасс: {1}; фактическая длина трасс: {2:N2} м.",
                    placements.Count, routeCount, actualCableLength));
                editor.Regen();
                completed = true;
            }
            catch (System.Exception ex)
            {
                editor.WriteMessage("\nОшибка размещения БОС: " + ex.Message);
            }
            finally
            {
                PtCommands.CompleteExternalInteraction(completed);
            }
        }

        private static double CalculateActualCableLength(Database database, Point3d bosPoint, System.Collections.Generic.IList<BosZoneRoute> routes)
        {
            var unitName = database.Insunits.ToString();
            double metersPerDrawingUnit;
            switch (unitName)
            {
                case "Meters": metersPerDrawingUnit = 1.0; break;
                case "Millimeters": metersPerDrawingUnit = 0.001; break;
                case "Centimeters": metersPerDrawingUnit = 0.01; break;
                case "Kilometers": metersPerDrawingUnit = 1000.0; break;
                case "Inches": metersPerDrawingUnit = 0.0254; break;
                case "Feet": metersPerDrawingUnit = 0.3048; break;
                case "Yards": metersPerDrawingUnit = 0.9144; break;
                default:
                    throw new InvalidOperationException(
                        "Единицы чертежа не заданы или не поддерживаются (INSUNITS=" + unitName +
                        "). Установите единицы DWG: метры, миллиметры, сантиметры, километры, дюймы, футы или ярды.");
            }

            var total = 0.0;
            foreach (var route in routes)
            {
                var previous = bosPoint;
                foreach (var point in route.Points)
                {
                    var dx = point.X - previous.X;
                    var dy = point.Y - previous.Y;
                    total += Math.Sqrt(dx * dx + dy * dy) * metersPerDrawingUnit;
                    previous = point;
                }
            }
            return total;
        }

        private static List<Point3d> PickRoutePoints(Editor editor, string zoneName)
        {
            var points = new List<Point3d>();
            while (true)
            {
                var options = new PromptPointOptions(
                    points.Count == 0
                        ? "\nУкажите первую точку трассы для " + zoneName + ":"
                        : "\nСледующая точка трассы или Enter для завершения:");
                options.AllowNone = points.Count > 0;
                if (points.Count > 0)
                {
                    options.UseBasePoint = true;
                    options.BasePoint = points[points.Count - 1];
                }

                var picked = editor.GetPoint(options);
                if (picked.Status == PromptStatus.None && points.Count > 0)
                    break;
                if (picked.Status != PromptStatus.OK)
                    return null;

                points.Add(picked.Value);
            }

            return points;
        }

        private static ObjectId DrawBosMarker(
            Transaction tr,
            BlockTableRecord space,
            BosUnitPlacement placement,
            BosPlanResult plan)
        {
            var circle = new Circle(placement.BosPoint, Vector3d.ZAxis, 8)
            {
                Layer = "PT_BOS",
                ColorIndex = 3
            };
            space.AppendEntity(circle);
            tr.AddNewlyCreatedDBObject(circle, true);

            var label = new DBText
            {
                Position = new Point3d(placement.BosPoint.X + 10, placement.BosPoint.Y + 4, placement.BosPoint.Z),
                Height = 3,
                TextString = string.Format("{0} №{1}", plan.BosModel.Name, placement.Unit.Number),
                Layer = "PT_BOS_TEXT",
                ColorIndex = 7
            };
            space.AppendEntity(label);
            tr.AddNewlyCreatedDBObject(label, true);
            return circle.ObjectId;
        }

        private static ObjectId DrawCableRoute(
            Transaction tr,
            BlockTableRecord space,
            Point3d bosPoint,
            BosZoneRoute route)
        {
            var polyline = new Polyline(route.Points.Count + 1);
            polyline.AddVertexAt(0, new Point2d(bosPoint.X, bosPoint.Y), 0, 0, 0);
            for (var i = 0; i < route.Points.Count; i++)
            {
                var point = route.Points[i];
                polyline.AddVertexAt(i + 1, new Point2d(point.X, point.Y), 0, 0, 0);
            }

            polyline.Layer = "PT_CABLE";
            polyline.ColorIndex = 4;
            space.AppendEntity(polyline);
            tr.AddNewlyCreatedDBObject(polyline, true);

            var endpoint = route.Points[route.Points.Count - 1];
            var label = new DBText
            {
                Position = new Point3d(endpoint.X + 2, endpoint.Y + 2, endpoint.Z),
                Height = 2.5,
                TextString = route.Zone.Name,
                Layer = "PT_BOS_TEXT",
                ColorIndex = 7
            };
            space.AppendEntity(label);
            tr.AddNewlyCreatedDBObject(label, true);
            return polyline.ObjectId;
        }

        private static void EnsureLayer(Transaction tr, Database db, string name, short colorIndex)
        {
            var layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (layers.Has(name))
                return;

            layers.UpgradeOpen();
            var layer = new LayerTableRecord
            {
                Name = name,
                Color = Color.FromColorIndex(ColorMethod.ByAci, colorIndex)
            };
            layers.Add(layer);
            tr.AddNewlyCreatedDBObject(layer, true);
        }

        private sealed class BosUnitPlacement
        {
            public BosUnitAssignment Unit { get; set; }
            public Point3d BosPoint { get; set; }
            public double ActualCableLengthMeters { get; set; }
            public List<BosZoneRoute> Routes { get; } = new List<BosZoneRoute>();
        }

        private sealed class BosZoneRoute
        {
            public BosZoneInput Zone { get; set; }
            public List<Point3d> Points { get; set; }
        }
    }
}
