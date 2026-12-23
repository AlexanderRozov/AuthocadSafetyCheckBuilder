using System;
using System.Drawing;
using System.Windows.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace Pt.ui
{
    public sealed class HotkeyArmedIndicatorWindow : Form
    {
        private static HotkeyArmedIndicatorWindow _instance;
        private readonly Label _message;

        private HotkeyArmedIndicatorWindow()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(560, 76);
            BackColor = Color.FromArgb(230, 126, 34);
            _message = new Label { Dock = DockStyle.Fill, ForeColor = Color.White,
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 12, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter, Padding = new Padding(10) };
            Controls.Add(_message);
        }

        public static void ShowIndicator(string message, int timeoutSeconds)
        {
            EnsureInstance();
            if (_instance.InvokeRequired)
            {
                _instance.BeginInvoke(new Action(() => ShowIndicator(message, timeoutSeconds)));
                return;
            }
            _instance._message.Text = message + Environment.NewLine +
                "Esc — выход · таймаут " + timeoutSeconds + " с";
            var area = Screen.PrimaryScreen.WorkingArea;
            _instance.Location = new Point(area.Left + (area.Width - _instance.Width) / 2, area.Top + 12);
            var owner = AcApp.MainWindow.Handle;
            if (owner != IntPtr.Zero)
                NativeMethods.SetWindowLongPtr(_instance.Handle, NativeMethods.GWLP_HWNDPARENT, owner);
            if (!_instance.Visible) _instance.Show();
            NativeMethods.ShowWindow(_instance.Handle, NativeMethods.SW_SHOWNOACTIVATE);
        }

        public static void HideIndicator()
        {
            if (_instance == null || _instance.IsDisposed) return;
            if (_instance.InvokeRequired) _instance.BeginInvoke(new Action(HideIndicator));
            else _instance.Hide();
        }

        private static void EnsureInstance()
        {
            if (_instance == null || _instance.IsDisposed) _instance = new HotkeyArmedIndicatorWindow();
        }

        private static class NativeMethods
        {
            internal const int SW_SHOWNOACTIVATE = 4;
            internal const int GWLP_HWNDPARENT = -8;
            [System.Runtime.InteropServices.DllImport("user32.dll")]
            internal static extern bool ShowWindow(IntPtr handle, int command);
            [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
            internal static extern IntPtr SetWindowLongPtr(IntPtr handle, int index, IntPtr value);
        }
    }
}
