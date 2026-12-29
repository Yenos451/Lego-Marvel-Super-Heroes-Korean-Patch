using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LmshPatcher
{
    public class ThemePalette
    {
        public bool IsDark;
        public Color WindowBg;
        public Color SurfaceBg;
        public Color InputBg;
        public Color InputReadOnlyBg;
        public Color HeaderBg;
        public Color HeaderText;
        public Color HeaderSubText;
        public Color Border;
        public Color TextPrimary;
        public Color TextSecondary;
        public Color Accent;
        public Color SuccessBg;
        public Color SuccessText;
        public Color DangerText;
        public Color WarningText;
        public Color BtnSecondaryBg;
        public Color BtnSecondaryText;
        public Color GridBg;
        public Color GridHeaderBg;
        public Color GridHeaderText;
        public Color GridLine;
        public Color GridSelBg;
        public Color GridSelText;
        public Color GridModBg;
        public Color GridWarnBg;
        public Color StatusBg;
    }

    public static class ThemeHelper
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
        const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

        public static void EnableDpiAwareness()
        {
            try { SetProcessDPIAware(); } catch { }
        }

        public static float GetDpiScale()
        {
            try
            {
                using (var g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    if (g.DpiX > 0) return Math.Max(1.0f, g.DpiX / 96.0f);
                }
            }
            catch { }
            return 1.0f;
        }

        public static int ScalePx(int px)
        {
            return (int)Math.Round(px * GetDpiScale());
        }

        public static void ApplyInitialWindowSize(Form form, int logicalW, int logicalH, int minLogicalW, int minLogicalH)
        {
            float s = GetDpiScale();
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            int w = Math.Min((int)Math.Round(logicalW * s), (int)(work.Width * 0.94));
            int h = Math.Min((int)Math.Round(logicalH * s), (int)(work.Height * 0.90));
            int mw = Math.Min((int)Math.Round(minLogicalW * s), w);
            int mh = Math.Min((int)Math.Round(minLogicalH * s), h);
            form.MinimumSize = new Size(mw, mh);
            form.Size = new Size(w, h);
        }

        public static bool IsSystemDarkMode()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AppsUseLightTheme");
                        if (val is int) return ((int)val) == 0;
                    }
                }
            }
            catch { }
            return false;
        }

        public static ThemePalette GetCurrentPalette()
        {
            if (IsSystemDarkMode())
            {
                return new ThemePalette
                {
                    IsDark = true,
                    WindowBg = Color.FromArgb(27, 30, 38),
                    SurfaceBg = Color.FromArgb(36, 40, 51),
                    InputBg = Color.FromArgb(22, 25, 32),
                    InputReadOnlyBg = Color.FromArgb(30, 34, 44),
                    HeaderBg = Color.FromArgb(18, 21, 28),
                    HeaderText = Color.FromArgb(240, 244, 250),
                    HeaderSubText = Color.FromArgb(155, 170, 195),
                    Border = Color.FromArgb(58, 66, 84),
                    TextPrimary = Color.FromArgb(236, 240, 246),
                    TextSecondary = Color.FromArgb(160, 172, 192),
                    Accent = Color.FromArgb(59, 130, 246),
                    SuccessBg = Color.FromArgb(22, 145, 82),
                    SuccessText = Color.FromArgb(74, 222, 128),
                    DangerText = Color.FromArgb(248, 113, 113),
                    WarningText = Color.FromArgb(251, 191, 36),
                    BtnSecondaryBg = Color.FromArgb(48, 54, 68),
                    BtnSecondaryText = Color.FromArgb(232, 237, 245),
                    GridBg = Color.FromArgb(28, 32, 41),
                    GridHeaderBg = Color.FromArgb(40, 46, 59),
                    GridHeaderText = Color.FromArgb(224, 230, 240),
                    GridLine = Color.FromArgb(50, 57, 72),
                    GridSelBg = Color.FromArgb(38, 79, 120),
                    GridSelText = Color.White,
                    GridModBg = Color.FromArgb(30, 50, 74),
                    GridWarnBg = Color.FromArgb(68, 52, 24),
                    StatusBg = Color.FromArgb(22, 25, 32)
                };
            }

            return new ThemePalette
            {
                IsDark = false,
                WindowBg = Color.FromArgb(243, 245, 249),
                SurfaceBg = Color.White,
                InputBg = Color.White,
                InputReadOnlyBg = Color.FromArgb(238, 241, 246),
                HeaderBg = Color.FromArgb(27, 38, 59),
                HeaderText = Color.White,
                HeaderSubText = Color.FromArgb(185, 205, 232),
                Border = Color.FromArgb(202, 210, 222),
                TextPrimary = Color.FromArgb(30, 36, 48),
                TextSecondary = Color.FromArgb(95, 108, 128),
                Accent = Color.FromArgb(37, 99, 235),
                SuccessBg = Color.FromArgb(22, 145, 82),
                SuccessText = Color.FromArgb(21, 128, 61),
                DangerText = Color.FromArgb(185, 28, 28),
                WarningText = Color.FromArgb(180, 83, 9),
                BtnSecondaryBg = Color.FromArgb(248, 250, 252),
                BtnSecondaryText = Color.FromArgb(35, 44, 60),
                GridBg = Color.White,
                GridHeaderBg = Color.FromArgb(238, 242, 247),
                GridHeaderText = Color.FromArgb(30, 36, 48),
                GridLine = Color.FromArgb(220, 226, 236),
                GridSelBg = Color.FromArgb(219, 234, 254),
                GridSelText = Color.FromArgb(20, 28, 42),
                GridModBg = Color.FromArgb(232, 244, 255),
                GridWarnBg = Color.FromArgb(255, 243, 214),
                StatusBg = Color.FromArgb(236, 240, 246)
            };
        }

        public static void ApplyTitleBarTheme(Form form, bool isDark)
        {
            if (form == null || !form.IsHandleCreated) return;
            try
            {
                int val = isDark ? 1 : 0;
                if (DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref val, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref val, sizeof(int));
                }
            }
            catch { }
        }

        public static void ApplyAppIcon(Form form)
        {
            try
            {
                Icon ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (ico != null) form.Icon = ico;
            }
            catch { }
        }

        public static void StylePrimaryButton(Button btn, Color bg, Color fg)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = bg;
            btn.ForeColor = fg;
            btn.UseCompatibleTextRendering = false;
            btn.AutoSize = true;
            btn.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btn.Cursor = Cursors.Hand;
        }

        public static void StyleSecondaryButton(Button btn, ThemePalette p, Color? customFore = null)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = p.Border;
            btn.BackColor = p.BtnSecondaryBg;
            btn.ForeColor = customFore ?? p.BtnSecondaryText;
            btn.UseCompatibleTextRendering = false;
            btn.AutoSize = true;
            btn.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btn.Cursor = Cursors.Hand;
        }

        public static void StyleGrid(DataGridView grid, ThemePalette p)
        {
            grid.EnableHeadersVisualStyles = false;
            grid.BackgroundColor = p.GridBg;
            grid.GridColor = p.GridLine;
            grid.ForeColor = p.TextPrimary;

            grid.ColumnHeadersDefaultCellStyle.BackColor = p.GridHeaderBg;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = p.GridHeaderText;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = p.GridHeaderBg;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = p.GridHeaderText;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;

            grid.DefaultCellStyle.BackColor = p.GridBg;
            grid.DefaultCellStyle.ForeColor = p.TextPrimary;
            grid.DefaultCellStyle.SelectionBackColor = p.GridSelBg;
            grid.DefaultCellStyle.SelectionForeColor = p.GridSelText;
        }

        public static void StyleStatusStrip(StatusStrip strip, ThemePalette p)
        {
            strip.BackColor = p.StatusBg;
            strip.ForeColor = p.TextSecondary;
            strip.RenderMode = ToolStripRenderMode.System;
            foreach (ToolStripItem item in strip.Items)
            {
                item.ForeColor = p.TextPrimary;
                item.BackColor = p.StatusBg;
            }
        }

        public static void ShowLicenseDialog(Form owner, ThemePalette p)
        {
            string oflText = EmbeddedAssets.GetEmbeddedFontLicense();
            if (string.IsNullOrEmpty(oflText))
                oflText = "Noto Sans KR — SIL Open Font License 1.1 (https://scripts.sil.org/OFL)";

            string mplText = EmbeddedAssets.GetEmbeddedAppLicense();
            if (string.IsNullOrEmpty(mplText))
                mplText = "Mozilla Public License Version 2.0 (https://www.mozilla.org/en-US/MPL/2.0/)";

            using (var dlg = new Form())
            {
                dlg.Text = "라이선스 정보 (MPL-2.0 · Noto Sans KR SIL OFL 1.1)";
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.Font = new Font("맑은 고딕", 9.2f);
                dlg.BackColor = p.WindowBg;
                dlg.ForeColor = p.TextPrimary;
                ApplyInitialWindowSize(dlg, 820, 620, 640, 480);
                ApplyAppIcon(dlg);
                dlg.HandleCreated += (s, e) => ApplyTitleBarTheme(dlg, p.IsDark);

                var lblTop = new Label
                {
                    Dock = DockStyle.Top,
                    AutoSize = false,
                    Height = ScalePx(52),
                    Padding = new Padding(14, 10, 14, 6),
                    BackColor = p.HeaderBg,
                    ForeColor = p.HeaderText,
                    Font = new Font("맑은 고딕", 9.3f),
                    Text = "본 프로그램 및 한국어 번역 데이터: MPL-2.0  |  내장 한글 폰트 (Noto Sans KR Black): SIL Open Font License 1.1"
                };

                var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(12, 6) };

                var tabOfl = new TabPage("폰트 라이선스 — Noto Sans KR (SIL OFL 1.1)")
                {
                    BackColor = p.WindowBg,
                    ForeColor = p.TextPrimary,
                    Padding = new Padding(8)
                };
                var txtOfl = new TextBox
                {
                    Dock = DockStyle.Fill,
                    Multiline = true,
                    ReadOnly = true,
                    ScrollBars = ScrollBars.Vertical,
                    WordWrap = true,
                    BorderStyle = BorderStyle.FixedSingle,
                    Font = new Font("Consolas", 9.2f),
                    BackColor = p.InputBg,
                    ForeColor = p.TextPrimary,
                    Text = oflText.Replace("\r\n", "\n").Replace("\n", "\r\n")
                };
                tabOfl.Controls.Add(txtOfl);

                var tabMpl = new TabPage("프로젝트 라이선스 — MPL-2.0")
                {
                    BackColor = p.WindowBg,
                    ForeColor = p.TextPrimary,
                    Padding = new Padding(8)
                };
                var txtMpl = new TextBox
                {
                    Dock = DockStyle.Fill,
                    Multiline = true,
                    ReadOnly = true,
                    ScrollBars = ScrollBars.Vertical,
                    WordWrap = true,
                    BorderStyle = BorderStyle.FixedSingle,
                    Font = new Font("Consolas", 9.0f),
                    BackColor = p.InputBg,
                    ForeColor = p.TextPrimary,
                    Text = mplText.Replace("\r\n", "\n").Replace("\n", "\r\n")
                };
                tabMpl.Controls.Add(txtMpl);

                tabs.TabPages.Add(tabOfl);
                tabs.TabPages.Add(tabMpl);

                var pnlBottom = new FlowLayoutPanel
                {
                    Dock = DockStyle.Bottom,
                    AutoSize = true,
                    FlowDirection = FlowDirection.RightToLeft,
                    Padding = new Padding(10, 6, 12, 10),
                    BackColor = p.WindowBg
                };
                var btnClose = new Button
                {
                    Text = "닫기",
                    Padding = new Padding(18, 5, 18, 5),
                    MinimumSize = new Size(0, 32),
                    DialogResult = DialogResult.OK
                };
                StyleSecondaryButton(btnClose, p);
                pnlBottom.Controls.Add(btnClose);

                dlg.Controls.Add(tabs);
                dlg.Controls.Add(pnlBottom);
                dlg.Controls.Add(lblTop);
                dlg.AcceptButton = btnClose;
                dlg.CancelButton = btnClose;
                dlg.ShowDialog(owner);
            }
        }
    }
}
