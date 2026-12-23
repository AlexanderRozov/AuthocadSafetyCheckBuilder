using Autodesk.AutoCAD.Windows;
using System;
using System.Drawing;

namespace Pt.ui
{
    /// <summary>Owns the single AutoCAD PaletteSet instance for the plugin.</summary>
    public static class PtPaletteHost
    {
        private static PaletteSet _palette;
        private static PtPaletteControl _control;

        public static void Show()
        {
            if (_palette == null)
            {
                _control = new PtPaletteControl();
                _palette = new PaletteSet("ПТ — проектирование")
                {
                    Style = PaletteSetStyles.ShowAutoHideButton |
                            PaletteSetStyles.ShowCloseButton |
                            PaletteSetStyles.ShowPropertiesMenu,
                    MinimumSize = new Size(330, 420),
                    Size = new Size(390, 620),
                    DockEnabled = DockSides.Left | DockSides.Right
                };
                _palette.Add("Рабочая панель", _control);
                _palette.StateChanged += OnStateChanged;
            }

            RefreshForActiveDocument();
            _palette.Visible = true;
        }

        public static void RefreshForActiveDocument()
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;
            _control?.RefreshDocument(doc == null ? null : doc.Name);
        }

        public static void Notify(string message)
        {
            _control?.SetStatus(message);
        }

        private static void OnStateChanged(object sender, PaletteSetStateEventArgs e)
        {
            // Keep the palette alive across document switches; AutoCAD owns its window.
        }
    }
}
