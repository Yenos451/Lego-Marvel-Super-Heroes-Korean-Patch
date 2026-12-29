using System;
using System.IO;
using System.Drawing;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Reflection;
using Microsoft.Win32;

[assembly: AssemblyTitle("LEGO Marvel Super Heroes Korean Patcher")]
[assembly: AssemblyDescription("Non-destructive Korean localization patcher for Steam LEGO Marvel Super Heroes")]
[assembly: AssemblyProduct("LMSH Korean Patch")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
#if DEBUG
[assembly: AssemblyConfiguration("Debug")]
#else
[assembly: AssemblyConfiguration("Release")]
#endif

namespace LmshPatcher
{
    public class PatcherForm : Form
    {
        ThemePalette theme;
        Panel pnlHeader;
        Label lblTitle;
        Label lblSub;
        GroupBox grpPaths;
        GroupBox grpOpt;
        GroupBox grpLog;
        Label lblG;
        Label lblD;
        Label lblFont;
        Label lblFontInfo;
        Label lblAtlas;
        TextBox txtGameDir;
        TextBox txtDataDir;
        Label lblGameStatus;
        Label lblDataStatus;
        ComboBox cmbAtlas;
        CheckBox chkReuseCache;
        CheckBox chkCredits;
        CheckBox chkInstallDll;
        Button btnInstall;
        Button btnUninstall;
        Button btnOpenEditor;
        Button btnLicense;
        Button btnBrowseGame;
        Button btnBrowseData;
        ProgressBar progressBar;
        Label lblProgress;
        TextBox txtLog;

        bool isBusy;

        public PatcherForm()
        {
            Text = string.Format("레고 마블 슈퍼 히어로즈 한글 패처 v{0} [{1}]", PatchService.AppVersion, PatchService.BuildConfigLabel);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("맑은 고딕", 9.5f, FontStyle.Regular);
            ThemeHelper.ApplyInitialWindowSize(this, 960, 720, 820, 600);

            ThemeHelper.ApplyAppIcon(this);
            BuildUi();
            ApplyTheme();
            InitializeDefaults();

            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            FormClosed += (s, e) => SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ThemeHelper.ApplyTitleBarTheme(this, theme != null && theme.IsDark);
        }

        void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.General || e.Category == UserPreferenceCategory.Color)
            {
                if (!IsDisposed && IsHandleCreated)
                    BeginInvoke((Action)(() => { ApplyTheme(); RefreshStatus(); }));
            }
        }

        void BuildUi()
        {
            pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = ThemeHelper.ScalePx(76),
                Padding = new Padding(18, 12, 18, 10)
            };
            lblTitle = new Label
            {
                Text = "LEGO Marvel Super Heroes 한글 패처",
                Font = new Font("맑은 고딕", 13.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(ThemeHelper.ScalePx(18), ThemeHelper.ScalePx(10))
            };
            lblSub = new Label
            {
                Text = string.Format("버전 {0} ({1} 빌드)  |  원본 파일 무수정 · 정품 GAME.DAT 기반 로컬 패치 생성",
                    PatchService.AppVersion, PatchService.BuildConfigLabel),
                Font = new Font("맑은 고딕", 8.8f),
                AutoSize = true,
                Location = new Point(ThemeHelper.ScalePx(20), ThemeHelper.ScalePx(43))
            };
            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSub);

            var main = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14, 12, 14, 12),
                ColumnCount = 1,
                RowCount = 5
            };
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            main.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            main.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            main.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            main.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // 1. Paths group
            grpPaths = new GroupBox
            {
                Text = " 경로 설정 ",
                Dock = DockStyle.Fill,
                Padding = new Padding(12, 10, 12, 10),
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink
            };
            var tblPaths = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 3,
                RowCount = 4
            };
            tblPaths.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tblPaths.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tblPaths.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            lblG = new Label { Text = "게임 폴더:", Anchor = AnchorStyles.Left, AutoSize = true, Margin = new Padding(0, 5, 10, 3) };
            txtGameDir = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 3, 8, 3) };
            txtGameDir.TextChanged += (s, e) => RefreshStatus();
            btnBrowseGame = new Button { Text = "찾아보기...", Padding = new Padding(10, 2, 10, 2), MinimumSize = new Size(92, 28), Margin = new Padding(0, 1, 0, 1) };
            btnBrowseGame.Click += (s, e) => BrowseFolder(txtGameDir, "LEGO Marvel Super Heroes 게임 설치 폴더를 선택하세요.");

            lblGameStatus = new Label { Text = "", AutoSize = true, Padding = new Padding(0, 2, 0, 8) };

            lblD = new Label { Text = "번역 데이터:", Anchor = AnchorStyles.Left, AutoSize = true, Margin = new Padding(0, 5, 10, 3) };
            txtDataDir = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 3, 8, 3) };
            txtDataDir.TextChanged += (s, e) => RefreshStatus();
            btnBrowseData = new Button { Text = "찾아보기...", Padding = new Padding(10, 2, 10, 2), MinimumSize = new Size(92, 28), Margin = new Padding(0, 1, 0, 1) };
            btnBrowseData.Click += (s, e) => BrowseFolder(txtDataDir, "번역 데이터(data) 폴더를 선택하세요.");

            lblDataStatus = new Label { Text = "", AutoSize = true, Padding = new Padding(0, 2, 0, 2) };

            tblPaths.Controls.Add(lblG, 0, 0);
            tblPaths.Controls.Add(txtGameDir, 1, 0);
            tblPaths.Controls.Add(btnBrowseGame, 2, 0);
            tblPaths.Controls.Add(lblGameStatus, 1, 1);
            tblPaths.SetColumnSpan(lblGameStatus, 2);

            tblPaths.Controls.Add(lblD, 0, 2);
            tblPaths.Controls.Add(txtDataDir, 1, 2);
            tblPaths.Controls.Add(btnBrowseData, 2, 2);
            tblPaths.Controls.Add(lblDataStatus, 1, 3);
            tblPaths.SetColumnSpan(lblDataStatus, 2);

            grpPaths.Controls.Add(tblPaths);

            // 2. Options group
            grpOpt = new GroupBox
            {
                Text = " 패치 옵션 ",
                Dock = DockStyle.Fill,
                Padding = new Padding(12, 10, 12, 10),
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 8, 0, 0)
            };
            var tblOpt = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 4,
                RowCount = 3
            };
            tblOpt.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tblOpt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tblOpt.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tblOpt.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tblOpt.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tblOpt.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tblOpt.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            lblFont = new Label { Text = "적용 폰트:", Anchor = AnchorStyles.Left, AutoSize = true, Margin = new Padding(0, 5, 8, 3) };
            lblFontInfo = new Label
            {
                Text = "Noto Sans KR Black (단일 내장 폰트 · SIL OFL 1.1)",
                Anchor = AnchorStyles.Left,
                AutoSize = true,
                Font = new Font("맑은 고딕", 9.2f, FontStyle.Bold),
                Margin = new Padding(0, 5, 16, 3)
            };
            lblAtlas = new Label { Text = "폰트 해상도:", Anchor = AnchorStyles.Left, AutoSize = true, Margin = new Padding(0, 5, 8, 3) };
            cmbAtlas = new ComboBox
            {
                Width = ThemeHelper.ScalePx(215),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Margin = new Padding(0, 2, 0, 2)
            };
            cmbAtlas.Items.Add("4096x4096 (고화질 권장)");
            cmbAtlas.Items.Add("2048x2048 (경량)");
            cmbAtlas.SelectedIndex = 0;

            chkReuseCache = new CheckBox { Text = "캐시된 한글 폰트(font_nxg.ft2) 재사용 (빠른 재빌드)", Checked = true, AutoSize = true, Margin = new Padding(2, 8, 16, 2) };
            chkCredits = new CheckBox { Text = "크레딧 직책명·제목 번역 포함 (개발자 이름은 영문 유지)", Checked = true, AutoSize = true, Margin = new Padding(2, 8, 2, 2) };
            chkInstallDll = new CheckBox { Text = "XAPOFX1_5.dll 프록시 로더 설치 (PATCH.DAT 활성화 · 자막 설정/UTF-8 깨짐 버그 수정 · 디스코드 오버레이 호환)", Checked = true, AutoSize = true, Margin = new Padding(2, 6, 2, 2) };

            var pnlCheckRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Margin = new Padding(0)
            };
            pnlCheckRow.Controls.Add(chkReuseCache);
            pnlCheckRow.Controls.Add(chkCredits);

            tblOpt.Controls.Add(lblFont, 0, 0);
            tblOpt.Controls.Add(lblFontInfo, 1, 0);
            tblOpt.Controls.Add(lblAtlas, 2, 0);
            tblOpt.Controls.Add(cmbAtlas, 3, 0);
            tblOpt.Controls.Add(pnlCheckRow, 0, 1);
            tblOpt.SetColumnSpan(pnlCheckRow, 4);
            tblOpt.Controls.Add(chkInstallDll, 0, 2);
            tblOpt.SetColumnSpan(chkInstallDll, 4);

            grpOpt.Controls.Add(tblOpt);

            // 3. Action buttons (DPI-safe AutoSize!)
            var pnlBtns = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Padding(0, 10, 0, 8)
            };
            btnInstall = new Button
            {
                Text = "한글 패치 설치 / 업데이트",
                Padding = new Padding(20, 8, 20, 8),
                MinimumSize = new Size(0, 40),
                Font = new Font("맑은 고딕", 10f, FontStyle.Bold),
                Margin = new Padding(0, 0, 10, 0)
            };
            btnInstall.Click += (s, e) => RunInstall();

            btnUninstall = new Button
            {
                Text = "패치 제거 (원본 복구)",
                Padding = new Padding(16, 8, 16, 8),
                MinimumSize = new Size(0, 40),
                Font = new Font("맑은 고딕", 9.5f, FontStyle.Bold),
                Margin = new Padding(0, 0, 10, 0)
            };
            btnUninstall.Click += (s, e) => RunUninstall();

            btnOpenEditor = new Button
            {
                Text = "번역 에디터 열기",
                Padding = new Padding(16, 8, 16, 8),
                MinimumSize = new Size(0, 40),
                Font = new Font("맑은 고딕", 9.5f),
                Margin = new Padding(0, 0, 10, 0)
            };
            btnOpenEditor.Click += (s, e) => OpenEditor();

            btnLicense = new Button
            {
                Text = "라이선스 정보",
                Padding = new Padding(14, 8, 14, 8),
                MinimumSize = new Size(0, 40),
                Font = new Font("맑은 고딕", 9.5f),
                Margin = new Padding(0, 0, 0, 0)
            };
            btnLicense.Click += (s, e) => ThemeHelper.ShowLicenseDialog(this, theme);

            pnlBtns.Controls.Add(btnInstall);
            pnlBtns.Controls.Add(btnUninstall);
            pnlBtns.Controls.Add(btnOpenEditor);
            pnlBtns.Controls.Add(btnLicense);

            // 4. Progress bar
            var pnlProg = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0, 2, 0, 6)
            };
            pnlProg.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            lblProgress = new Label { Text = "준비 완료.", AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
            progressBar = new ProgressBar { Dock = DockStyle.Fill, Height = 20, Minimum = 0, Maximum = 100 };
            pnlProg.Controls.Add(lblProgress, 0, 0);
            pnlProg.Controls.Add(progressBar, 0, 1);

            // 5. Log box
            grpLog = new GroupBox
            {
                Text = " 작업 로그 ",
                Dock = DockStyle.Fill,
                Padding = new Padding(10, 8, 10, 10)
            };
            txtLog = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9.2f)
            };
            grpLog.Controls.Add(txtLog);

            main.Controls.Add(grpPaths, 0, 0);
            main.Controls.Add(grpOpt, 0, 1);
            main.Controls.Add(pnlBtns, 0, 2);
            main.Controls.Add(pnlProg, 0, 3);
            main.Controls.Add(grpLog, 0, 4);

            Controls.Add(main);
            Controls.Add(pnlHeader);
        }

        void ApplyTheme()
        {
            theme = ThemeHelper.GetCurrentPalette();
            ThemeHelper.ApplyTitleBarTheme(this, theme.IsDark);

            BackColor = theme.WindowBg;
            ForeColor = theme.TextPrimary;

            pnlHeader.BackColor = theme.HeaderBg;
            lblTitle.ForeColor = theme.HeaderText;
            lblSub.ForeColor = theme.HeaderSubText;

            foreach (var grp in new[] { grpPaths, grpOpt, grpLog })
            {
                grp.BackColor = theme.SurfaceBg;
                grp.ForeColor = theme.TextPrimary;
            }
            foreach (var lbl in new[] { lblG, lblD, lblFont, lblAtlas, lblProgress })
                lbl.ForeColor = theme.TextPrimary;
            lblFontInfo.ForeColor = theme.Accent;

            foreach (var chk in new[] { chkReuseCache, chkCredits, chkInstallDll })
                chk.ForeColor = theme.TextPrimary;

            foreach (var tb in new[] { txtGameDir, txtDataDir })
            {
                tb.BackColor = theme.InputBg;
                tb.ForeColor = theme.TextPrimary;
                tb.BorderStyle = BorderStyle.FixedSingle;
            }
            txtLog.BackColor = theme.InputBg;
            txtLog.ForeColor = theme.TextPrimary;

            cmbAtlas.BackColor = theme.InputBg;
            cmbAtlas.ForeColor = theme.TextPrimary;

            ThemeHelper.StylePrimaryButton(btnInstall, theme.Accent, Color.White);
            ThemeHelper.StyleSecondaryButton(btnUninstall, theme, theme.DangerText);
            ThemeHelper.StyleSecondaryButton(btnOpenEditor, theme);
            ThemeHelper.StyleSecondaryButton(btnLicense, theme);
            ThemeHelper.StyleSecondaryButton(btnBrowseGame, theme);
            ThemeHelper.StyleSecondaryButton(btnBrowseData, theme);
        }

        void InitializeDefaults()
        {
            txtGameDir.Text = SteamLocator.FindGameDirectory();
            txtDataDir.Text = SteamLocator.FindDataDirectory();
            RefreshStatus();

            AppendLog(string.Format("[Init] LMSH Korean Patcher v{0} ({1}, 테마={2})",
                PatchService.AppVersion, PatchService.BuildConfigLabel, theme.IsDark ? "시스템 다크" : "시스템 라이트"));
            AppendLog("[Init] 적용 폰트: Noto Sans KR Black (" + (EmbeddedAssets.HasEmbeddedFont() ? "단일 내장 폰트 · SIL OFL 1.1" : "시스템 폰트") + ")");
            string dll = SteamLocator.FindProxyDllPath();
            string dllInfo = !string.IsNullOrEmpty(dll) ? dll
                : (EmbeddedAssets.HasEmbeddedProxyDll() ? "(내장 XAPOFX1_5.dll 사용 - 단일 EXE)" : "(미발견)");
            AppendLog("[Init] 프록시 로더(XAPOFX1_5.dll): " + dllInfo);
            if (string.IsNullOrEmpty(txtDataDir.Text) && EmbeddedAssets.HasEmbeddedTranslations())
                AppendLog("[Init] 번역 데이터: 단일 EXE 내장 데이터 자동 사용 (외부 data 폴더 선택 시 우선 적용)");
        }

        void BrowseFolder(TextBox target, string desc)
        {
            using (var dlg = new FolderBrowserDialog { Description = desc, SelectedPath = target.Text })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    target.Text = dlg.SelectedPath;
            }
        }

        void RefreshStatus()
        {
            if (theme == null) return;
            var st = PatchService.CheckStatus(txtGameDir.Text.Trim());
            if (!st.ValidGameDir)
            {
                lblGameStatus.Text = "× LEGOMARVEL.exe 및 GAME.DAT가 있는 Steam 게임 폴더를 선택하세요.";
                lblGameStatus.ForeColor = theme.DangerText;
            }
            else
            {
                string patchState = st.HasPatchDat && st.HasXapoFxProxy
                    ? string.Format("한글 패치 설치됨 (PATCH.DAT {0:F1} MB + XAPOFX1_5.dll)", st.PatchDatSize / (1024.0 * 1024.0))
                    : (st.HasPatchDat ? "PATCH.DAT 있음 (XAPOFX1_5.dll 미설치)" : "원본 상태 (한글 패치 미설치)");
                lblGameStatus.Text = "✓ 정품 게임 확인됨  |  " + patchState;
                lblGameStatus.ForeColor = theme.SuccessText;
            }

            string dataDir = txtDataDir.Text.Trim();
            string tsvDir = string.IsNullOrEmpty(dataDir) ? "" : Path.Combine(dataDir, "translations");
            if (Directory.Exists(tsvDir) && Directory.GetFiles(tsvDir, "*.tsv").Length > 0)
            {
                int tsvCount = Directory.GetFiles(tsvDir, "*.tsv").Length;
                bool hasCredits = File.Exists(Path.Combine(dataDir, "credits_titles.tsv"));
                lblDataStatus.Text = string.Format("✓ 외부 번역 폴더 사용 ({0}개 TSV{1})", tsvCount, hasCredits ? " + 크레딧" : "");
                lblDataStatus.ForeColor = theme.SuccessText;
            }
            else if (EmbeddedAssets.HasEmbeddedTranslations())
            {
                lblDataStatus.Text = string.Format("✓ 내장 번역 데이터 사용 ({0}개 TSV + 크레딧 — 단일 EXE 모드, 외부 폴더 지정 시 우선 적용)",
                    EmbeddedAssets.ListEmbeddedTsvNames().Length);
                lblDataStatus.ForeColor = theme.SuccessText;
            }
            else
            {
                lblDataStatus.Text = "× 번역 데이터를 찾을 수 없습니다. data 폴더를 선택하세요.";
                lblDataStatus.ForeColor = theme.DangerText;
            }
        }

        void SetBusy(bool busy)
        {
            isBusy = busy;
            btnInstall.Enabled = !busy;
            btnUninstall.Enabled = !busy;
            btnBrowseGame.Enabled = !busy;
            btnBrowseData.Enabled = !busy;
            cmbAtlas.Enabled = !busy;
            chkReuseCache.Enabled = !busy;
            chkCredits.Enabled = !busy;
            chkInstallDll.Enabled = !busy;
        }

        void AppendLog(string msg)
        {
            if (InvokeRequired)
            {
                BeginInvoke((Action)(() => AppendLog(msg)));
                return;
            }
            txtLog.AppendText(string.Format("[{0:HH:mm:ss}] {1}\r\n", DateTime.Now, msg));
        }

        void SetProgress(int pct, string text)
        {
            if (InvokeRequired)
            {
                BeginInvoke((Action)(() => SetProgress(pct, text)));
                return;
            }
            progressBar.Value = Math.Max(0, Math.Min(100, pct));
            lblProgress.Text = text;
        }

        void RunInstall()
        {
            if (isBusy) return;
            string gameDir = txtGameDir.Text.Trim();
            string dataDir = txtDataDir.Text.Trim();
            string dllPath = SteamLocator.FindProxyDllPath();

            if (!SteamLocator.IsValidGameDirectory(gameDir))
            {
                MessageBox.Show(this, "유효한 게임 폴더를 선택해 주세요.", "경로 확인", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            bool hasDiskData = !string.IsNullOrEmpty(dataDir) && Directory.Exists(Path.Combine(dataDir, "translations"));
            if (!hasDiskData && !EmbeddedAssets.HasEmbeddedTranslations())
            {
                MessageBox.Show(this, "번역 데이터(data\\translations) 폴더를 선택해 주세요.", "경로 확인", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (chkInstallDll.Checked && string.IsNullOrEmpty(dllPath) && !EmbeddedAssets.HasEmbeddedProxyDll())
            {
                MessageBox.Show(this, "XAPOFX1_5.dll 파일을 찾을 수 없습니다.", "파일 누락", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            var opt = new PatchInstallOptions
            {
                GameDir = gameDir,
                DataDir = dataDir,
                ProxyDllPath = dllPath,
                FontFamilyName = "Noto Sans KR",
                AtlasSize = cmbAtlas.SelectedIndex == 1 ? 2048 : 4096,
                ReuseCachedFont = chkReuseCache.Checked,
                IncludeCredits = chkCredits.Checked,
                InstallProxyDll = chkInstallDll.Checked
            };

            SetBusy(true);
            SetProgress(0, "한글 패치 빌드 준비 중...");
            AppendLog("=== 한글 패치 설치 시작 ===");

            var th = new Thread(() =>
            {
                try
                {
                    var sw = Stopwatch.StartNew();
                    PatchService.Install(opt, SetProgress, AppendLog);
                    sw.Stop();
                    AppendLog(string.Format("완료! (소요 시간: {0:F1}초)", sw.Elapsed.TotalSeconds));
                    BeginInvoke((Action)(() =>
                    {
                        SetBusy(false);
                        RefreshStatus();
                        MessageBox.Show(this,
                            string.Format("한글 패치 설치가 완료되었습니다! ({0:F1}초)\nSteam에서 게임을 실행해 확인해 주세요.", sw.Elapsed.TotalSeconds),
                            "설치 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }));
                }
                catch (Exception ex)
                {
                    AppendLog("[ERROR] " + ex.Message);
#if DEBUG
                    AppendLog(ex.StackTrace);
#endif
                    BeginInvoke((Action)(() =>
                    {
                        SetBusy(false);
                        SetProgress(0, "오류 발생");
                        MessageBox.Show(this, "설치 중 오류가 발생했습니다:\n\n" + ex.Message, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
            });
            th.SetApartmentState(ApartmentState.STA);
            th.IsBackground = true;
            th.Start();
        }

        void RunUninstall()
        {
            if (isBusy) return;
            string gameDir = txtGameDir.Text.Trim();
            if (!Directory.Exists(gameDir))
            {
                MessageBox.Show(this, "유효한 게임 폴더를 선택해 주세요.", "경로 확인", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (MessageBox.Show(this,
                "게임 폴더에서 한글 패치 파일(PATCH.DAT, XAPOFX1_5.dll)만 제거하고 원본 상태로 복구할까요?\n(Steam 원본 게임 파일은 전혀 건드리지 않습니다.)",
                "패치 제거 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                PatchService.Uninstall(gameDir, AppendLog);
                RefreshStatus();
                SetProgress(0, "패치 제거 완료 (원본 상태).");
                MessageBox.Show(this, "한글 패치가 깔끔하게 제거되었습니다.", "제거 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                AppendLog("[ERROR] " + ex.Message);
                MessageBox.Show(this, "제거 중 오류가 발생했습니다:\n" + ex.Message, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void OpenEditor()
        {
            string editorExe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LMSH_Translation_Editor.exe");
            if (!File.Exists(editorExe))
            {
                MessageBox.Show(this, "같은 폴더에서 LMSH_Translation_Editor.exe를 찾을 수 없습니다.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Process.Start(editorExe);
        }
    }

    static class PatcherEntry
    {
        [STAThread]
        static int Main(string[] args)
        {
            ThemeHelper.EnableDpiAwareness();

            if (args.Length > 0 && args[0].Equals("--verify-env", StringComparison.OrdinalIgnoreCase))
            {
                string gameDir = SteamLocator.FindGameDirectory();
                string dataDir = SteamLocator.FindDataDirectory();
                string dllPath = SteamLocator.FindProxyDllPath();
                bool hasEmbTsv = EmbeddedAssets.HasEmbeddedTranslations();
                bool hasEmbDll = EmbeddedAssets.HasEmbeddedProxyDll();
                bool hasEmbFont = EmbeddedAssets.HasEmbeddedFont();
                int embTsvCount = hasEmbTsv ? EmbeddedAssets.LoadEmbeddedTranslations().Count : 0;
                int embDllLen = hasEmbDll ? EmbeddedAssets.GetEmbeddedProxyDll().Length : 0;
                int embFontLen = hasEmbFont ? EmbeddedAssets.GetEmbeddedFontBytes().Length : 0;
                string embOfl = EmbeddedAssets.GetEmbeddedFontLicense();
                int embOflLen = string.IsNullOrEmpty(embOfl) ? 0 : embOfl.Length;
                string embCc = EmbeddedAssets.GetEmbeddedTranslationLicense();
                int embCcLen = string.IsNullOrEmpty(embCc) ? 0 : embCc.Length;
                string report = string.Format(
                    "App=LMSH_Korean_Patcher\r\nVersion={0}\r\nConfig={1}\r\nSystemDarkMode={2}\r\nGameDir={3}\r\nDataDir={4}\r\nProxyDll={5}\r\nEmbeddedTsvCount={6}\r\nEmbeddedProxyDllBytes={7}\r\nEmbeddedFontBytes={8}\r\nEmbeddedOflLicenseChars={9}\r\nEmbeddedCcLicenseChars={10}\r\n",
                    PatchService.AppVersion, PatchService.BuildConfigLabel, ThemeHelper.IsSystemDarkMode(), gameDir, dataDir, dllPath, embTsvCount, embDllLen, embFontLen, embOflLen, embCcLen);
                if (args.Length > 1) File.WriteAllText(args[1], report, System.Text.Encoding.UTF8);
                bool ok = !string.IsNullOrEmpty(gameDir) &&
                          (!string.IsNullOrEmpty(dataDir) || embTsvCount == 3702) &&
                          (!string.IsNullOrEmpty(dllPath) || embDllLen > 10000) &&
                          embFontLen > 1000000 && embOflLen > 1000 && embCcLen > 10000;
                return ok ? 0 : 2;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new PatcherForm());
            return 0;
        }
    }
}
