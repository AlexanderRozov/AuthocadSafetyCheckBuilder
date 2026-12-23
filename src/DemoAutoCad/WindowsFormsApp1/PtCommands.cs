using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using Pt.Services;
using Pt.Services.Infrastructure;
using Pt.ui;
using System;
using System.Linq;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace AutoCadPlugin.Commands
{
    public class PtCommands
    {
        private static readonly Pt.Abstractions.ILayoutManager Layout = PtServiceRegistry.LayoutManager;
        public static string PendingCsvImportPath { get; set; }
        public static string PendingDwgImportPath { get; set; }
        public static string PendingDwgBlockName { get; set; }
        public static string PendingDwgDisplayName { get; set; }
        public static string PendingDwgDescription { get; set; }


        [CommandMethod("PLACEPT")]
        public void PlacePt()
        {
            PtInteractionScheduler.RunWhenIdle(ShowMainWindowNow);
        }

        [CommandMethod("PTBOS")]
        public void ShowBosPanel()
        {
            PtInteractionScheduler.RunWhenIdle(ShowMainWindowNow);
        }

        [CommandMethod("PTPANEL")]
        public void ShowPanel()
        {
            PtInteractionScheduler.RunWhenIdle(ShowMainWindowNow);
        }

        [CommandMethod("PTPICKADD", CommandFlags.Modal | CommandFlags.Interruptible)]
        public void PickAddDevice()
        {
            ExecutePickAdd();
        }

        [CommandMethod("PTPICKNEWTABLE", CommandFlags.Modal | CommandFlags.Interruptible)]
        public void PickNewTable()
        {
            ExecutePickNewTable();
        }

        [CommandMethod("PTPICKDETECTOR", CommandFlags.Modal | CommandFlags.Interruptible)]
        public void PickDetectorZone()
        {
            ExecutePickDetector();
        }

        [CommandMethod("PTDELETEDETECTORZONE", CommandFlags.Modal)]
        public void DeleteDetectorZone()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var idPrompt = new PromptStringOptions("\\nID зоны для удаления: ") { AllowSpaces = false };
            var idResult = doc.Editor.GetString(idPrompt);
            if (idResult.Status != PromptStatus.OK) return;
            Guid zoneId;
            if (!Guid.TryParse(idResult.StringResult, out zoneId))
            {
                doc.Editor.WriteMessage("\\nНекорректный ID зоны.");
                return;
            }

            try
            {
                DetectorPlacementService.DeleteZone(doc.Database, zoneId);
                doc.Editor.WriteMessage("\\nЗона и связанные извещатели удалены.");
                PtPaletteHost.RefreshForActiveDocument();
                doc.Editor.Regen();
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage("\\nОшибка удаления зоны: " + ex.Message);
            }
        }

        [CommandMethod("PTSETHATCH", CommandFlags.Modal)]
        public void SetDetectorHatch()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var idPrompt = new PromptStringOptions("\\nID зоны для изменения штриховки: ") { AllowSpaces = false };
            var idResult = doc.Editor.GetString(idPrompt);
            if (idResult.Status != PromptStatus.OK) return;
            Guid zoneId;
            if (!Guid.TryParse(idResult.StringResult, out zoneId))
            {
                doc.Editor.WriteMessage("\\nНекорректный ID зоны.");
                return;
            }

            var patternPrompt = new PromptStringOptions("\\nИмя шаблона штриховки (например ANSI31 или SOLID): ") { AllowSpaces = false };
            var patternResult = doc.Editor.GetString(patternPrompt);
            if (patternResult.Status != PromptStatus.OK) return;
            var pattern = patternResult.StringResult.Trim();
            if (string.IsNullOrWhiteSpace(pattern))
            {
                doc.Editor.WriteMessage("\\nИмя штриховки не задано.");
                return;
            }

            try
            {
                DetectorPlacementService.ApplyHatchPattern(doc.Database, zoneId, pattern);
                doc.Editor.WriteMessage("\\nШтриховка зоны обновлена: " + pattern);
                PtPaletteHost.RefreshForActiveDocument();
                doc.Editor.Regen();
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage("\\nОшибка изменения штриховки: " + ex.Message);
            }
        }

        [CommandMethod("PTIMPORTCSV", CommandFlags.Modal)]
        public void ImportTemplatesFromCsv()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var path = PendingCsvImportPath;
            PendingCsvImportPath = null;
            if (doc == null || string.IsNullOrWhiteSpace(path)) return;

            try
            {
                var result = LegendImportService.ImportFromCsvFile(doc.Database, path);
                PtPersistenceService.Save(doc.Database, PtDocumentRegistry.GetByDatabase(doc.Database));
                doc.Editor.WriteMessage(string.Format("\\nИмпорт CSV завершён. Добавлено: {0}; пропущено: {1}.",
                    result.Imported, result.Skipped));
                foreach (var message in result.Messages.Take(8))
                    doc.Editor.WriteMessage("\\n  " + message);
                PtPaletteHost.RefreshForActiveDocument();
                doc.Editor.Regen();
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage("\\nОшибка импорта CSV: " + ex.Message);
            }
        }

        [CommandMethod("PTIMPORTDWGTEMPLATE", CommandFlags.Modal)]
        public void ImportTemplateFromDwg()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var path = PendingDwgImportPath;
            var blockName = PendingDwgBlockName;
            var displayName = PendingDwgDisplayName;
            var description = PendingDwgDescription;
            PendingDwgImportPath = PendingDwgBlockName = PendingDwgDisplayName = PendingDwgDescription = null;
            if (doc == null || string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(blockName))
                return;

            try
            {
                var template = PrecreatedBlockService.ImportFromDrawing(
                    doc.Database, path, blockName,
                    string.IsNullOrWhiteSpace(displayName) ? blockName : displayName,
                    string.IsNullOrWhiteSpace(displayName) ? blockName : displayName,
                    description);
                PtPersistenceService.Save(doc.Database, PtDocumentRegistry.GetByDatabase(doc.Database));
                doc.Editor.WriteMessage("\\nИмпортирован шаблон «" + template.DisplayLabel + "», блок: " + template.BlockName);
                PtPaletteHost.RefreshForActiveDocument();
                doc.Editor.Regen();
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage("\\nОшибка импорта DWG: " + ex.Message);
            }
        }

        [CommandMethod("PTDELETETEMPLATE", CommandFlags.Modal)]
        public void DeletePrecreatedTemplate()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var prompt = new PromptStringOptions("\\nID шаблона для удаления: ") { AllowSpaces = false };
            var result = doc.Editor.GetString(prompt);
            if (result.Status != PromptStatus.OK) return;

            try
            {
                var template = PrecreatedTemplateRepository.Get(result.StringResult);
                if (template == null)
                {
                    doc.Editor.WriteMessage("\\nШаблон не найден в библиотеке текущего чертежа.");
                    return;
                }

                if (PrecreatedBlockService.IsTemplateInUse(template.Id))
                {
                    doc.Editor.WriteMessage("\\nШаблон используется размещёнными объектами. Удаление запрещено.");
                    return;
                }

                PrecreatedTemplateRepository.Remove(template.Id);
                PtPersistenceService.Save(doc.Database, PtDocumentRegistry.GetByDatabase(doc.Database));
                doc.Editor.WriteMessage("\\nШаблон удалён из библиотеки. Определение блока сохранено в чертеже.");
                PtPaletteHost.RefreshForActiveDocument();
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage("\\nОшибка удаления шаблона: " + ex.Message);
            }
        }

        [CommandMethod("PTPICKPRECREATE", CommandFlags.Modal | CommandFlags.Interruptible)]
        public void PickPrecreatedTemplate()
        {
            ExecutePickPrecreatedTemplate();
        }

        [CommandMethod("PTPICKLEGENDTABLE", CommandFlags.Modal | CommandFlags.Interruptible)]
        public void PickLegendTable()
        {
            ExecutePickLegendTable();
        }

        private static void ExecutePickAdd()
        {
            if (PtInteractionSession.Type != PtInteractionSession.InteractionType.AddDevice)
                return;

            var request = PtInteractionSession.DeviceRequest;
            PtInteractionSession.Clear();

            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null || request == null || request.DeviceType == null)
            {
                NotifyInteractionFinished(false);
                return;
            }

            HidePluginWindow();

            var picked = doc.Editor.GetPoint("\nЩёлкните точку вставки объекта (позиция курсора):");
            if (picked.Status != PromptStatus.OK)
            {
                NotifyInteractionFinished(false);
                return;
            }

            request.InsertionPoint = picked.Value;
            request.Number = PtObjectRepository.GetNextNumber(request.DeviceType.Code);

            try
            {
                var ptObject = Layout.AddDevice(doc.Database, request);
                doc.Editor.WriteMessage($"\nОбъект {ptObject.Label} добавлен в таблицу.");
                doc.Editor.UpdateScreen();
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage($"\nОшибка: {ex.Message}");
                NotifyInteractionFinished(false);
                return;
            }

            NotifyInteractionFinished(true);
        }

        private static void ExecutePickNewTable()
        {
            if (PtInteractionSession.Type != PtInteractionSession.InteractionType.CreateTable)
                return;

            PtInteractionSession.Clear();

            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null)
            {
                NotifyInteractionFinished(false);
                return;
            }

            HidePluginWindow();

            var picked = doc.Editor.GetPoint("\nУкажите точку вставки таблицы:");
            if (picked.Status != PromptStatus.OK)
            {
                NotifyInteractionFinished(false);
                return;
            }

            try
            {
                var session = Layout.CreateTableAtPoint(doc.Database, picked.Value);
                doc.Editor.WriteMessage($"\nТаблица \"{session.Name}\" создана.");
                doc.Editor.UpdateScreen();
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage($"\nОшибка: {ex.Message}");
                NotifyInteractionFinished(false);
                return;
            }

            NotifyInteractionFinished(true);
        }

        private static void ExecutePickDetector()
        {
            if (PtInteractionSession.Type != PtInteractionSession.InteractionType.PlaceDetectors)
                return;

            var tableId = PtInteractionSession.DetectorTableId;
            var radius = PtInteractionSession.DetectorRadius;
            var direction = PtInteractionSession.DetectorDirection;
            var hatchPattern = PtInteractionSession.DetectorHatchPattern;
            PtInteractionSession.Clear();

            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null)
            {
                NotifyInteractionFinished(false);
                return;
            }

            HidePluginWindow();

            var boundary = DetectorAreaPicker.PickPolyline(doc.Editor);
            if (boundary == null || boundary.Count < 3)
            {
                NotifyInteractionFinished(false);
                return;
            }

            try
            {
                var zone = DetectorPlacementService.PlaceInArea(
                    doc.Database,
                    tableId,
                    boundary,
                    radius,
                    null,
                    direction,
                    hatchPattern);

                doc.Editor.WriteMessage(
                    $"\nЗона «{zone.Name}»: расставлено {zone.DetectorObjectIds.Count} извещателей.");
                doc.Editor.UpdateScreen();
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage($"\nОшибка: {ex.Message}");
                NotifyInteractionFinished(false);
                return;
            }

            NotifyInteractionFinished(true);
        }

        private static void ExecutePickPrecreatedTemplate()
        {
            if (PtInteractionSession.Type != PtInteractionSession.InteractionType.CreatePrecreatedTemplate)
                return;

            var templateName = PtInteractionSession.PrecreatedTemplateName;
            PtInteractionSession.Clear();

            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null || string.IsNullOrWhiteSpace(templateName))
            {
                NotifyInteractionFinished(false);
                return;
            }

            HidePluginWindow();

            try
            {
                var template = PrecreatedBlockService.CreateFromSelection(
                    doc.Database,
                    doc.Editor,
                    templateName);

                if (template == null)
                {
                    NotifyInteractionFinished(false);
                    return;
                }

                PtPersistenceService.Save(doc.Database, PtDocumentRegistry.GetByDatabase(doc.Database));
                doc.Editor.WriteMessage($"\nШаблон «{template.Name}» создан (блок {template.BlockName}).");
                doc.Editor.UpdateScreen();
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage($"\nОшибка: {ex.Message}");
                NotifyInteractionFinished(false);
                return;
            }

            NotifyInteractionFinished(true, refreshTemplates: true);
        }

        private static void ExecutePickLegendTable()
        {
            if (PtInteractionSession.Type != PtInteractionSession.InteractionType.ImportLegendTable)
                return;

            PtInteractionSession.Clear();

            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null)
            {
                NotifyInteractionFinished(false);
                return;
            }

            HidePluginWindow();

            var tableId = LegendTablePicker.PickTable(doc.Editor);
            if (!tableId.HasValue)
            {
                NotifyInteractionFinished(false);
                return;
            }

            try
            {
                LegendImportService.ImportResult result = null;
                DocumentLockHelper.Run((_, db) =>
                {
                    result = LegendImportService.ImportFromAutoCadTable(db, tableId.Value);
                    PtPersistenceService.Save(db, PtDocumentRegistry.GetByDatabase(db));
                });

                doc.Editor.WriteMessage(
                    $"\nИмпорт из таблицы: добавлено {result.Imported}, пропущено {result.Skipped}.");
                doc.Editor.UpdateScreen();
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage($"\nОшибка: {ex.Message}");
                NotifyInteractionFinished(false);
                return;
            }

            NotifyInteractionFinished(true, refreshTemplates: true);
        }

        internal static void CompleteExternalInteraction(bool success) => NotifyInteractionFinished(success);

        private static void HidePluginWindow()
        {
            // PaletteSet remains available while the user interacts with the drawing.
            PtPaletteHost.Notify("Ожидание выбора объектов в чертеже...");
        }

        private static void NotifyInteractionFinished(bool success, bool refreshTemplates = false)
        {
            PtPaletteHost.Notify(success ? "Операция завершена." : "Операция отменена или завершилась ошибкой.");
            PtPaletteHost.RefreshForActiveDocument();
        }

        private static void ShowMainWindowNow()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null)
                return;

            PtDocumentRegistry.EnsureLoaded(doc);
            PtPaletteHost.Show();
        }
    }
}
