using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Reflection;
using Microsoft.Win32;

[assembly: AssemblyTitle("LEGO Marvel Super Heroes Translation Editor")]
[assembly: AssemblyDescription("Translation editor for LEGO Marvel Super Heroes Korean Patch (reads English directly from genuine GAME.DAT)")]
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
    public class TranslationRow
    {
        public string FileName;
        public string FilePath;
        public bool IsCredits;
        public string Key;
        public string Type;
        public string Speaker;
        public string OriginalEn;
        public string OriginalKorean;
        public string Korean;
        public string Warning;

        public bool IsModified { get { return !string.Equals(Korean, OriginalKorean, StringComparison.Ordinal); } }
    }

    public class EditorForm : Form
    {
        ThemePalette theme;
        string dataDir = "";
        string gameDir = "";
        Dictionary<string, OriginalCsvEntry> origCsvMap = new Dictionary<string, OriginalCsvEntry>(StringComparer.Ordinal);
        List<TranslationRow> allRows = new List<TranslationRow>();
        List<TranslationRow> viewRows = new List<TranslationRow>();

        Panel pnlTop;
        SplitContainer split;
        TableLayoutPanel pnlEdit;
        StatusStrip statusStrip;

        Label lblFile;
        Label lblSpeaker;
        Label lblSearch;
        Label lblNotice;
        Label lblOrigHeader;
        Label lblKorHeader;

        ComboBox cmbFile;
        ComboBox cmbSpeaker;
        TextBox txtSearch;
        CheckBox chkOnlyWarn;
        CheckBox chkOnlyMod;
        CheckBox chkOnlyEmpty;
        Button btnSave;
        Button btnSaveApply;
        Button btnGlossary;
        Button btnPaths;
        Button btnLicense;

        DataGridView grid;
        Label lblCurrentMeta;
        Label lblTagStatus;
        TextBox txtOrigEn;
        TextBox txtKorean;
        Button btnPrev;
        Button btnNext;
        Button btnRevertRow;
        ToolStripStatusLabel lblStatusSummary;
        ToolStripProgressBar statusProg;

        bool suppressEditEvent;
        bool isApplying;
        TranslationRow currentRow;
        Form glossaryWindow;
        TextBox glossaryTextBox;

        public EditorForm()
        {
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("맑은 고딕", 9.2f, FontStyle.Regular);
            ThemeHelper.ApplyInitialWindowSize(this, 1440, 840, 1080, 660);
            KeyPreview = true;

            ThemeHelper.ApplyAppIcon(this);
            BuildUi();
            ApplyTheme();
            UpdateWindowTitle();

            Load += (s, e) =>
            {
                if (split != null && split.Height > 300)
                    split.SplitterDistance = (int)(split.Height * 0.56);
            };

            dataDir = SteamLocator.FindDataDirectory();
            gameDir = SteamLocator.FindGameDirectory();
            LoadAllData();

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
                    BeginInvoke((Action)(() => { ApplyTheme(); UpdateTagStatusLabel(currentRow); grid.Invalidate(); }));
            }
        }

        void BuildUi()
        {
            // Top toolbar panel (AutoSize rows so buttons never clip or overlap at any DPI!)
            pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(12, 8, 12, 8)
            };

            var topStack = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 2
            };

            var row1 = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 6)
            };

            lblFile = new Label { Text = "파일:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) };
            cmbFile = new ComboBox { Width = ThemeHelper.ScalePx(195), DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 2, 10, 0) };
            cmbFile.SelectedIndexChanged += (s, e) => ApplyFilter();

            lblSpeaker = new Label { Text = "화자:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) };
            cmbSpeaker = new ComboBox { Width = ThemeHelper.ScalePx(150), DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 2, 10, 0) };
            cmbSpeaker.SelectedIndexChanged += (s, e) => ApplyFilter();

            lblSearch = new Label { Text = "검색:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) };
            txtSearch = new TextBox { Width = ThemeHelper.ScalePx(260), BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 3, 10, 0) };
            txtSearch.TextChanged += (s, e) => ApplyFilter();

            chkOnlyWarn = new CheckBox { Text = "태그 경고만", AutoSize = true, Margin = new Padding(6, 5, 6, 0) };
            chkOnlyWarn.CheckedChanged += (s, e) => ApplyFilter();

            chkOnlyMod = new CheckBox { Text = "수정됨만", AutoSize = true, Margin = new Padding(6, 5, 6, 0) };
            chkOnlyMod.CheckedChanged += (s, e) => ApplyFilter();

            chkOnlyEmpty = new CheckBox { Text = "미번역만", AutoSize = true, Margin = new Padding(6, 5, 6, 0) };
            chkOnlyEmpty.CheckedChanged += (s, e) => ApplyFilter();

            row1.Controls.Add(lblFile);
            row1.Controls.Add(cmbFile);
            row1.Controls.Add(lblSpeaker);
            row1.Controls.Add(cmbSpeaker);
            row1.Controls.Add(lblSearch);
            row1.Controls.Add(txtSearch);
            row1.Controls.Add(chkOnlyWarn);
            row1.Controls.Add(chkOnlyMod);
            row1.Controls.Add(chkOnlyEmpty);

            var row2 = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0)
            };

            btnSave = new Button
            {
                Text = "저장 (Ctrl+S)",
                Padding = new Padding(14, 5, 14, 5),
                MinimumSize = new Size(0, 32),
                Font = new Font("맑은 고딕", 9f, FontStyle.Bold),
                Margin = new Padding(0, 0, 8, 0)
            };
            btnSave.Click += (s, e) => SaveAllModified(true);

            btnSaveApply = new Button
            {
                Text = "저장 + 게임에 바로 적용",
                Padding = new Padding(16, 5, 16, 5),
                MinimumSize = new Size(0, 32),
                Font = new Font("맑은 고딕", 9f, FontStyle.Bold),
                Margin = new Padding(0, 0, 8, 0)
            };
            btnSaveApply.Click += (s, e) => SaveAndApplyToGame();

            btnGlossary = new Button
            {
                Text = "용어집 / 말투 가이드",
                Padding = new Padding(14, 5, 14, 5),
                MinimumSize = new Size(0, 32),
                Margin = new Padding(0, 0, 8, 0)
            };
            btnGlossary.Click += (s, e) => ShowGlossary();

            btnPaths = new Button
            {
                Text = "게임/데이터 폴더 설정",
                Padding = new Padding(14, 5, 14, 5),
                MinimumSize = new Size(0, 32),
                Margin = new Padding(0, 0, 8, 0)
            };
            btnPaths.Click += (s, e) => ConfigurePaths();

            btnLicense = new Button
            {
                Text = "라이선스",
                Padding = new Padding(12, 5, 12, 5),
                MinimumSize = new Size(0, 32),
                Margin = new Padding(0, 0, 12, 0)
            };
            btnLicense.Click += (s, e) => ThemeHelper.ShowLicenseDialog(this, theme);

            lblNotice = new Label
            {
                Text = "※ 저장 시 저작권 보호를 위해 KEY + 한국어(2열)만 저장됩니다 (원문은 정품 GAME.DAT에서 실시간 참조)",
                AutoSize = true,
                Font = new Font("맑은 고딕", 8.4f),
                Margin = new Padding(0, 8, 0, 0)
            };

            row2.Controls.Add(btnSave);
            row2.Controls.Add(btnSaveApply);
            row2.Controls.Add(btnGlossary);
            row2.Controls.Add(btnPaths);
            row2.Controls.Add(btnLicense);
            row2.Controls.Add(lblNotice);

            topStack.Controls.Add(row1, 0, 0);
            topStack.Controls.Add(row2, 0, 1);
            pnlTop.Controls.Add(topStack);

            // Main SplitContainer
            split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 420,
                SplitterWidth = 6
            };

            // Top Grid (Virtual Mode + DoubleBuffered)
            grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                VirtualMode = true,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowHeadersVisible = false,
                BorderStyle = BorderStyle.None,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                RowTemplate = { Height = ThemeHelper.ScalePx(26) }
            };
            typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(grid, true, null);

            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "State", HeaderText = "상태", Width = ThemeHelper.ScalePx(46) });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "File", HeaderText = "파일", Width = ThemeHelper.ScalePx(155) });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Key", HeaderText = "KEY", Width = ThemeHelper.ScalePx(240) });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Type", HeaderText = "분류", Width = ThemeHelper.ScalePx(76) });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "OrigEn", HeaderText = "영어 원문 (GAME.DAT)", Width = ThemeHelper.ScalePx(380) });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Korean", HeaderText = "한국어 번역", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });

            grid.CellValueNeeded += Grid_CellValueNeeded;
            grid.CellFormatting += Grid_CellFormatting;
            grid.SelectionChanged += Grid_SelectionChanged;

            split.Panel1.Controls.Add(grid);

            // Bottom Editor Panel
            pnlEdit = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(12, 8, 12, 10),
                ColumnCount = 2,
                RowCount = 4
            };
            pnlEdit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48f));
            pnlEdit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52f));
            pnlEdit.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            pnlEdit.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            pnlEdit.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            pnlEdit.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            lblCurrentMeta = new Label
            {
                Text = "항목을 선택하세요.",
                AutoSize = true,
                Font = new Font("맑은 고딕", 9.2f, FontStyle.Bold)
            };
            lblTagStatus = new Label
            {
                Text = "",
                AutoSize = true,
                Font = new Font("맑은 고딕", 9f, FontStyle.Bold),
                Anchor = AnchorStyles.Right
            };

            lblOrigHeader = new Label { Text = "영어 원문 (읽기 전용)", AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
            lblKorHeader = new Label { Text = "한국어 번역 (Enter: 줄바꿈 · Ctrl+Enter: 다음 행 · Ctrl+S: 저장)", AutoSize = true, Margin = new Padding(8, 4, 0, 0) };

            txtOrigEn = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("맑은 고딕", 10.5f),
                Margin = new Padding(0, 4, 8, 4)
            };

            txtKorean = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("맑은 고딕", 10.5f),
                AcceptsReturn = true,
                Margin = new Padding(8, 4, 0, 4)
            };
            txtKorean.TextChanged += TxtKorean_TextChanged;
            txtKorean.KeyDown += TxtKorean_KeyDown;

            var pnlNav = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                Margin = new Padding(0, 6, 0, 0)
            };
            btnNext = new Button { Text = "다음 행 (Ctrl+Enter)", Padding = new Padding(12, 4, 12, 4), MinimumSize = new Size(0, 30), Margin = new Padding(8, 0, 0, 0) };
            btnNext.Click += (s, e) => MoveSelection(1);
            btnPrev = new Button { Text = "이전 행 (Ctrl+Shift+Enter)", Padding = new Padding(12, 4, 12, 4), MinimumSize = new Size(0, 30), Margin = new Padding(8, 0, 0, 0) };
            btnPrev.Click += (s, e) => MoveSelection(-1);
            btnRevertRow = new Button { Text = "이 항목 되돌리기", Padding = new Padding(12, 4, 12, 4), MinimumSize = new Size(0, 30), Margin = new Padding(0) };
            btnRevertRow.Click += (s, e) => RevertCurrentRow();

            pnlNav.Controls.Add(btnNext);
            pnlNav.Controls.Add(btnPrev);
            pnlNav.Controls.Add(btnRevertRow);

            pnlEdit.Controls.Add(lblCurrentMeta, 0, 0);
            pnlEdit.Controls.Add(lblTagStatus, 1, 0);
            pnlEdit.Controls.Add(lblOrigHeader, 0, 1);
            pnlEdit.Controls.Add(lblKorHeader, 1, 1);
            pnlEdit.Controls.Add(txtOrigEn, 0, 2);
            pnlEdit.Controls.Add(txtKorean, 1, 2);
            pnlEdit.Controls.Add(pnlNav, 0, 3);
            pnlEdit.SetColumnSpan(pnlNav, 2);

            split.Panel2.Controls.Add(pnlEdit);

            statusStrip = new StatusStrip();
            lblStatusSummary = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            statusProg = new ToolStripProgressBar { Width = 160, Visible = false };
            statusStrip.Items.Add(lblStatusSummary);
            statusStrip.Items.Add(statusProg);

            Controls.Add(split);
            Controls.Add(pnlTop);
            Controls.Add(statusStrip);

            KeyDown += EditorForm_KeyDown;
            FormClosing += EditorForm_FormClosing;
        }

        void ApplyTheme()
        {
            theme = ThemeHelper.GetCurrentPalette();
            ThemeHelper.ApplyTitleBarTheme(this, theme.IsDark);

            BackColor = theme.WindowBg;
            ForeColor = theme.TextPrimary;

            pnlTop.BackColor = theme.SurfaceBg;
            split.BackColor = theme.Border;
            pnlEdit.BackColor = theme.WindowBg;

            foreach (var lbl in new[] { lblFile, lblSpeaker, lblSearch, lblNotice, lblOrigHeader })
                lbl.ForeColor = theme.TextSecondary;
            lblCurrentMeta.ForeColor = theme.TextPrimary;
            lblKorHeader.ForeColor = theme.Accent;

            foreach (var chk in new[] { chkOnlyWarn, chkOnlyMod, chkOnlyEmpty })
                chk.ForeColor = theme.TextPrimary;

            foreach (var cb in new[] { cmbFile, cmbSpeaker })
            {
                cb.BackColor = theme.InputBg;
                cb.ForeColor = theme.TextPrimary;
            }
            txtSearch.BackColor = theme.InputBg;
            txtSearch.ForeColor = theme.TextPrimary;

            txtOrigEn.BackColor = theme.InputReadOnlyBg;
            txtOrigEn.ForeColor = theme.TextPrimary;

            txtKorean.BackColor = theme.InputBg;
            txtKorean.ForeColor = theme.TextPrimary;

            ThemeHelper.StylePrimaryButton(btnSave, theme.Accent, Color.White);
            ThemeHelper.StylePrimaryButton(btnSaveApply, theme.SuccessBg, Color.White);
            ThemeHelper.StyleSecondaryButton(btnGlossary, theme);
            ThemeHelper.StyleSecondaryButton(btnPaths, theme);
            ThemeHelper.StyleSecondaryButton(btnLicense, theme);
            ThemeHelper.StyleSecondaryButton(btnPrev, theme);
            ThemeHelper.StyleSecondaryButton(btnNext, theme);
            ThemeHelper.StyleSecondaryButton(btnRevertRow, theme);

            ThemeHelper.StyleGrid(grid, theme);
            ThemeHelper.StyleStatusStrip(statusStrip, theme);

            if (glossaryWindow != null && !glossaryWindow.IsDisposed)
            {
                ThemeHelper.ApplyTitleBarTheme(glossaryWindow, theme.IsDark);
                glossaryWindow.BackColor = theme.WindowBg;
                if (glossaryTextBox != null)
                {
                    glossaryTextBox.BackColor = theme.InputBg;
                    glossaryTextBox.ForeColor = theme.TextPrimary;
                }
            }
        }

        void LoadAllData()
        {
            origCsvMap.Clear();
            allRows.Clear();

            if (SteamLocator.IsValidGameDirectory(gameDir))
            {
                try
                {
                    string srcDat;
                    byte[] csvBytes = DatReader.ExtractFromGameDir(gameDir, "stuff\\text\\text.csv", out srcDat);
                    if (csvBytes != null)
                        origCsvMap = TextPatcher.ParseOriginalCsvEntries(csvBytes);
                }
                catch { }
            }

            if (string.IsNullOrEmpty(dataDir) && EmbeddedAssets.HasEmbeddedTranslations())
            {
                string localData = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
                EmbeddedAssets.ExtractEmbeddedDataTo(localData);
                dataDir = localData;
            }

            if (!string.IsNullOrEmpty(dataDir) && Directory.Exists(Path.Combine(dataDir, "translations")))
            {
                string tsvDir = Path.Combine(dataDir, "translations");
                string[] files = Directory.GetFiles(tsvDir, "*.tsv");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);

                foreach (string f in files)
                {
                    string fname = Path.GetFileName(f);
                    foreach (string rawLine in File.ReadAllLines(f, Encoding.UTF8))
                    {
                        if (string.IsNullOrWhiteSpace(rawLine) || rawLine.StartsWith("#")) continue;
                        string[] p = rawLine.Split('\t');
                        string key, kor;
                        string fallbackType = "", fallbackEn = "";
                        if (p.Length == 2)
                        {
                            key = p[0].Trim();
                            kor = TextPatcher.UnescapeTsv(p[1]);
                        }
                        else if (p.Length >= 4)
                        {
                            key = p[0].Trim();
                            fallbackType = p[1];
                            fallbackEn = TextPatcher.UnescapeTsv(p[2]);
                            kor = TextPatcher.UnescapeTsv(p[3]);
                        }
                        else continue;

                        if (string.IsNullOrEmpty(key)) continue;

                        OriginalCsvEntry orig;
                        string type = fallbackType;
                        string en = fallbackEn;
                        if (origCsvMap.TryGetValue(key, out orig))
                        {
                            type = orig.Type;
                            en = orig.English;
                        }

                        var r = new TranslationRow
                        {
                            FileName = fname,
                            FilePath = f,
                            IsCredits = false,
                            Key = key,
                            Type = type,
                            OriginalEn = en,
                            OriginalKorean = kor,
                            Korean = kor
                        };
                        r.Speaker = ExtractSpeaker(r.Korean, r.OriginalEn);
                        r.Warning = TextPatcher.ValidateTagsDetail(r.OriginalEn, r.Korean);
                        allRows.Add(r);
                    }
                }

                string creditsPath = Path.Combine(dataDir, "credits_titles.tsv");
                if (File.Exists(creditsPath))
                {
                    foreach (string rawLine in File.ReadAllLines(creditsPath, Encoding.UTF8))
                    {
                        if (string.IsNullOrWhiteSpace(rawLine) || rawLine.StartsWith("#")) continue;
                        string[] p = rawLine.Split('\t');
                        if (p.Length < 2) continue;
                        string key = p[0].Trim();
                        string kor = TextPatcher.UnescapeTsv(p[1]);
                        allRows.Add(new TranslationRow
                        {
                            FileName = "credits_titles.tsv",
                            FilePath = creditsPath,
                            IsCredits = true,
                            Key = key,
                            Type = "Credits",
                            Speaker = "",
                            OriginalEn = key,
                            OriginalKorean = kor,
                            Korean = kor,
                            Warning = ""
                        });
                    }
                }
            }

            PopulateDropdowns();
            ApplyFilter();
        }

        static string ExtractSpeaker(string kor, string en)
        {
            if (!string.IsNullOrEmpty(kor))
            {
                int idx = kor.IndexOf(':');
                if (idx > 0 && idx <= 20 && !kor.Substring(0, idx).Contains("\n"))
                    return kor.Substring(0, idx).Trim();
            }
            if (!string.IsNullOrEmpty(en))
            {
                int idx = en.IndexOf(':');
                if (idx > 0 && idx <= 24 && !en.Substring(0, idx).Contains("\n"))
                    return en.Substring(0, idx).Trim();
            }
            return "";
        }

        void PopulateDropdowns()
        {
            cmbFile.BeginUpdate();
            cmbFile.Items.Clear();
            cmbFile.Items.Add("전체 파일");
            var seenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in allRows)
            {
                if (seenFiles.Add(r.FileName)) cmbFile.Items.Add(r.FileName);
            }
            cmbFile.SelectedIndex = 0;
            cmbFile.EndUpdate();

            var spkCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var r in allRows)
            {
                if (string.IsNullOrEmpty(r.Speaker)) continue;
                int c;
                spkCounts.TryGetValue(r.Speaker, out c);
                spkCounts[r.Speaker] = c + 1;
            }
            var spkList = new List<KeyValuePair<string, int>>(spkCounts);
            spkList.Sort((a, b) => b.Value.CompareTo(a.Value));

            cmbSpeaker.BeginUpdate();
            cmbSpeaker.Items.Clear();
            cmbSpeaker.Items.Add("전체 화자");
            foreach (var kv in spkList)
            {
                if (kv.Value >= 2) cmbSpeaker.Items.Add(kv.Key);
            }
            cmbSpeaker.SelectedIndex = 0;
            cmbSpeaker.EndUpdate();
        }

        void ApplyFilter()
        {
            string selFile = cmbFile.SelectedIndex > 0 ? cmbFile.SelectedItem.ToString() : "";
            string selSpk = cmbSpeaker.SelectedIndex > 0 ? cmbSpeaker.SelectedItem.ToString() : "";
            string q = (txtSearch.Text ?? "").Trim();
            bool onlyWarn = chkOnlyWarn.Checked;
            bool onlyMod = chkOnlyMod.Checked;
            bool onlyEmpty = chkOnlyEmpty.Checked;

            viewRows.Clear();
            foreach (var r in allRows)
            {
                if (selFile.Length > 0 && !r.FileName.Equals(selFile, StringComparison.OrdinalIgnoreCase)) continue;
                if (selSpk.Length > 0 && !r.Speaker.Equals(selSpk, StringComparison.Ordinal)) continue;
                if (onlyWarn && string.IsNullOrEmpty(r.Warning)) continue;
                if (onlyMod && !r.IsModified) continue;
                if (onlyEmpty && !string.IsNullOrWhiteSpace(r.Korean)) continue;
                if (q.Length > 0)
                {
                    bool hit = (r.Key != null && r.Key.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                               (r.OriginalEn != null && r.OriginalEn.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                               (r.Korean != null && r.Korean.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (!hit) continue;
                }
                viewRows.Add(r);
            }

            grid.RowCount = viewRows.Count;
            grid.Invalidate();

            if (viewRows.Count > 0)
            {
                grid.ClearSelection();
                grid.Rows[0].Selected = true;
                SelectRow(viewRows[0]);
            }
            else
            {
                SelectRow(null);
            }
            UpdateStatusBar();
        }

        void Grid_CellValueNeeded(object sender, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= viewRows.Count) return;
            var r = viewRows[e.RowIndex];
            switch (e.ColumnIndex)
            {
                case 0:
                    if (!string.IsNullOrEmpty(r.Warning)) e.Value = "⚠";
                    else if (r.IsModified) e.Value = "●";
                    else e.Value = "";
                    break;
                case 1: e.Value = r.FileName; break;
                case 2: e.Value = r.Key; break;
                case 3: e.Value = r.Type; break;
                case 4: e.Value = (r.OriginalEn ?? "").Replace("\n", " ↵ "); break;
                case 5: e.Value = (r.Korean ?? "").Replace("\n", " ↵ "); break;
            }
        }

        void Grid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (theme == null || e.RowIndex < 0 || e.RowIndex >= viewRows.Count) return;
            var r = viewRows[e.RowIndex];
            if (!string.IsNullOrEmpty(r.Warning))
                e.CellStyle.BackColor = theme.GridWarnBg;
            else if (r.IsModified)
                e.CellStyle.BackColor = theme.GridModBg;
            else
                e.CellStyle.BackColor = theme.GridBg;
            e.CellStyle.ForeColor = theme.TextPrimary;
        }

        void Grid_SelectionChanged(object sender, EventArgs e)
        {
            if (grid.SelectedRows.Count == 0) return;
            int idx = grid.SelectedRows[0].Index;
            if (idx >= 0 && idx < viewRows.Count)
                SelectRow(viewRows[idx]);
        }

        void SelectRow(TranslationRow r)
        {
            currentRow = r;
            suppressEditEvent = true;
            if (r == null)
            {
                lblCurrentMeta.Text = "선택된 항목 없음";
                lblTagStatus.Text = "";
                txtOrigEn.Text = "";
                txtKorean.Text = "";
                txtKorean.Enabled = false;
            }
            else
            {
                lblCurrentMeta.Text = string.Format("[{0}]  {1}  ({2})", r.FileName, r.Key, string.IsNullOrEmpty(r.Type) ? "-" : r.Type);
                txtOrigEn.Text = (r.OriginalEn ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");
                txtKorean.Text = (r.Korean ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");
                txtKorean.Enabled = true;
                UpdateTagStatusLabel(r);
            }
            suppressEditEvent = false;
        }

        void UpdateTagStatusLabel(TranslationRow r)
        {
            if (r == null || theme == null) { lblTagStatus.Text = ""; return; }
            if (string.IsNullOrEmpty(r.Warning))
            {
                lblTagStatus.Text = "✓ 태그 정상";
                lblTagStatus.ForeColor = theme.SuccessText;
            }
            else
            {
                lblTagStatus.Text = "⚠ " + r.Warning;
                lblTagStatus.ForeColor = theme.WarningText;
            }
        }

        void TxtKorean_TextChanged(object sender, EventArgs e)
        {
            if (suppressEditEvent || currentRow == null) return;
            string normalized = txtKorean.Text.Replace("\r\n", "\n").Replace("\r", "\n");
            currentRow.Korean = normalized;
            currentRow.Warning = currentRow.IsCredits ? "" : TextPatcher.ValidateTagsDetail(currentRow.OriginalEn, currentRow.Korean);
            UpdateTagStatusLabel(currentRow);

            if (grid.SelectedRows.Count > 0)
                grid.InvalidateRow(grid.SelectedRows[0].Index);
            UpdateStatusBar();
            UpdateWindowTitle();
        }

        void TxtKorean_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                MoveSelection(e.Shift ? -1 : 1);
            }
        }

        void EditorForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.S)
            {
                e.SuppressKeyPress = true;
                SaveAllModified(true);
            }
        }

        void MoveSelection(int delta)
        {
            if (viewRows.Count == 0 || grid.SelectedRows.Count == 0) return;
            int idx = grid.SelectedRows[0].Index + delta;
            if (idx < 0) idx = 0;
            if (idx >= viewRows.Count) idx = viewRows.Count - 1;
            grid.ClearSelection();
            grid.Rows[idx].Selected = true;
            grid.FirstDisplayedScrollingRowIndex = Math.Max(0, idx - 3);
            SelectRow(viewRows[idx]);
            txtKorean.Focus();
            txtKorean.SelectionStart = txtKorean.Text.Length;
        }

        void RevertCurrentRow()
        {
            if (currentRow == null) return;
            currentRow.Korean = currentRow.OriginalKorean;
            currentRow.Warning = currentRow.IsCredits ? "" : TextPatcher.ValidateTagsDetail(currentRow.OriginalEn, currentRow.Korean);
            SelectRow(currentRow);
            if (grid.SelectedRows.Count > 0)
                grid.InvalidateRow(grid.SelectedRows[0].Index);
            UpdateStatusBar();
            UpdateWindowTitle();
        }

        int CountModified()
        {
            int m = 0;
            foreach (var r in allRows) if (r.IsModified) m++;
            return m;
        }

        void UpdateWindowTitle()
        {
            int mod = CountModified();
            Text = string.Format("{0}레고 마블 슈퍼 히어로즈 번역 에디터 v{1} [{2}]",
                mod > 0 ? "* " : "", PatchService.AppVersion, PatchService.BuildConfigLabel);
        }

        void UpdateStatusBar()
        {
            int mod = 0, warn = 0;
            foreach (var r in allRows)
            {
                if (r.IsModified) mod++;
                if (!string.IsNullOrEmpty(r.Warning)) warn++;
            }
            string datInfo = origCsvMap.Count > 0
                ? string.Format("GAME.DAT 원문 {0:N0}개 연동됨", origCsvMap.Count)
                : "GAME.DAT 미연동 (폴더 설정에서 게임 경로 지정)";
            lblStatusSummary.Text = string.Format("전체 {0:N0}개  |  표시 {1:N0}개  |  수정됨 {2}개  |  태그 경고 {3}개  |  {4}",
                allRows.Count, viewRows.Count, mod, warn, datInfo);
        }

        bool SaveAllModified(bool showToast)
        {
            var dirtyFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in allRows)
            {
                if (r.IsModified) dirtyFiles.Add(r.FilePath);
            }
            if (dirtyFiles.Count == 0)
            {
                if (showToast)
                    lblStatusSummary.Text = "변경된 항목이 없습니다.";
                return true;
            }

            try
            {
                foreach (string filePath in dirtyFiles)
                {
                    bool isCredits = Path.GetFileName(filePath).Equals("credits_titles.tsv", StringComparison.OrdinalIgnoreCase);
                    var lines = new List<string>();
                    if (isCredits)
                        lines.Add("# Credits heading/title Korean translations (developer names & library names preserved in English)");
                    else
                        lines.Add("# KEY(LABEL|PLATFORM)\tKOREAN");

                    foreach (var r in allRows)
                    {
                        if (!r.FilePath.Equals(filePath, StringComparison.OrdinalIgnoreCase)) continue;
                        lines.Add(r.Key + "\t" + TextPatcher.EscapeTsv(r.Korean));
                        r.OriginalKorean = r.Korean;
                    }
                    File.WriteAllLines(filePath, lines, new UTF8Encoding(false));
                }

                grid.Invalidate();
                UpdateWindowTitle();
                UpdateStatusBar();
                if (showToast)
                    lblStatusSummary.Text = string.Format("✓ {0}개 파일 저장 완료 (저작권 준수 2열 형식)", dirtyFiles.Count);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "저장 중 오류가 발생했습니다:\n" + ex.Message, "저장 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        void SaveAndApplyToGame()
        {
            if (isApplying) return;
            if (!SaveAllModified(false)) return;

            if (!SteamLocator.IsValidGameDirectory(gameDir))
            {
                MessageBox.Show(this, "게임 폴더가 설정되지 않았습니다. '게임/데이터 폴더 설정'에서 Steam 게임 폴더를 지정해 주세요.", "경로 확인", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string dllPath = SteamLocator.FindProxyDllPath();
            var opt = new PatchInstallOptions
            {
                GameDir = gameDir,
                DataDir = dataDir,
                ProxyDllPath = dllPath,
                FontFamilyName = "Noto Sans KR",
                AtlasSize = 4096,
                ReuseCachedFont = true,
                IncludeCredits = true,
                InstallProxyDll = !string.IsNullOrEmpty(dllPath) || EmbeddedAssets.HasEmbeddedProxyDll()
            };

            isApplying = true;
            btnSave.Enabled = false;
            btnSaveApply.Enabled = false;
            statusProg.Visible = true;
            statusProg.Value = 0;

            var th = new Thread(() =>
            {
                try
                {
                    var sw = Stopwatch.StartNew();
                    PatchService.Install(opt, (pct, msg) =>
                    {
                        BeginInvoke((Action)(() =>
                        {
                            statusProg.Value = Math.Max(0, Math.Min(100, pct));
                            lblStatusSummary.Text = msg;
                        }));
                    }, s => { });
                    sw.Stop();
                    BeginInvoke((Action)(() =>
                    {
                        isApplying = false;
                        btnSave.Enabled = true;
                        btnSaveApply.Enabled = true;
                        statusProg.Visible = false;
                        lblStatusSummary.Text = string.Format("✓ 저장 및 게임 PATCH.DAT 적용 완료! ({0:F1}초)", sw.Elapsed.TotalSeconds);
                        MessageBox.Show(this,
                            string.Format("번역 저장 및 게임 PATCH.DAT 적용이 완료되었습니다! ({0:F1}초)", sw.Elapsed.TotalSeconds),
                            "적용 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }));
                }
                catch (Exception ex)
                {
                    BeginInvoke((Action)(() =>
                    {
                        isApplying = false;
                        btnSave.Enabled = true;
                        btnSaveApply.Enabled = true;
                        statusProg.Visible = false;
                        UpdateStatusBar();
                        MessageBox.Show(this, "패치 적용 중 오류가 발생했습니다:\n\n" + ex.Message, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
            });
            th.SetApartmentState(ApartmentState.STA);
            th.IsBackground = true;
            th.Start();
        }

        void ShowGlossary()
        {
            string glossPath = string.IsNullOrEmpty(dataDir) ? "" : Path.Combine(dataDir, "glossary.md");
            string glossText = (!string.IsNullOrEmpty(glossPath) && File.Exists(glossPath))
                ? File.ReadAllText(glossPath, Encoding.UTF8)
                : EmbeddedAssets.GetEmbeddedGlossary();
            if (string.IsNullOrEmpty(glossText))
            {
                MessageBox.Show(this, "glossary.md 파일을 찾을 수 없습니다.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (glossaryWindow != null && !glossaryWindow.IsDisposed)
            {
                glossaryWindow.BringToFront();
                return;
            }
            glossaryWindow = new Form
            {
                Text = "용어집 및 원작 관계별 말투 가이드 (glossary.md)",
                Size = new Size(ThemeHelper.ScalePx(780), ThemeHelper.ScalePx(620)),
                StartPosition = FormStartPosition.CenterParent,
                Font = new Font("맑은 고딕", 9.5f),
                BackColor = theme.WindowBg,
                ForeColor = theme.TextPrimary
            };
            ThemeHelper.ApplyAppIcon(glossaryWindow);
            glossaryWindow.HandleCreated += (s, e) => ThemeHelper.ApplyTitleBarTheme(glossaryWindow, theme.IsDark);

            glossaryTextBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = true,
                BorderStyle = BorderStyle.None,
                BackColor = theme.InputBg,
                ForeColor = theme.TextPrimary,
                Font = new Font("맑은 고딕", 9.5f),
                Text = glossText.Replace("\r\n", "\n").Replace("\n", "\r\n")
            };
            glossaryWindow.Controls.Add(glossaryTextBox);
            glossaryWindow.Show(this);
        }

        void ConfigurePaths()
        {
            using (var dlg = new FolderBrowserDialog { Description = "LEGO Marvel Super Heroes Steam 게임 폴더 선택 (취소 시 유지)", SelectedPath = gameDir })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK && SteamLocator.IsValidGameDirectory(dlg.SelectedPath))
                    gameDir = dlg.SelectedPath;
            }
            using (var dlg = new FolderBrowserDialog { Description = "번역 데이터(data) 폴더 선택 (취소 시 유지)", SelectedPath = dataDir })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK && Directory.Exists(Path.Combine(dlg.SelectedPath, "translations")))
                    dataDir = dlg.SelectedPath;
            }
            LoadAllData();
        }

        void EditorForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            int mod = CountModified();
            if (mod > 0)
            {
                var res = MessageBox.Show(this,
                    string.Format("저장하지 않은 수정 항목이 {0}개 있습니다. 저장하고 종료할까요?", mod),
                    "저장 확인", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (res == DialogResult.Cancel) { e.Cancel = true; return; }
                if (res == DialogResult.Yes && !SaveAllModified(false)) { e.Cancel = true; return; }
            }
        }
    }

    static class EditorEntry
    {
        [STAThread]
        static int Main(string[] args)
        {
            ThemeHelper.EnableDpiAwareness();

            if (args.Length > 0 && args[0].Equals("--verify-env", StringComparison.OrdinalIgnoreCase))
            {
                string gameDir = SteamLocator.FindGameDirectory();
                string dataDir = SteamLocator.FindDataDirectory();
                int origCount = 0;
                if (SteamLocator.IsValidGameDirectory(gameDir))
                {
                    string srcDat;
                    byte[] csvBytes = DatReader.ExtractFromGameDir(gameDir, "stuff\\text\\text.csv", out srcDat);
                    if (csvBytes != null)
                        origCount = TextPatcher.ParseOriginalCsvEntries(csvBytes).Count;
                }
                var tsvMap = !string.IsNullOrEmpty(dataDir)
                    ? TextPatcher.LoadTranslationsDirectory(Path.Combine(dataDir, "translations"))
                    : EmbeddedAssets.LoadEmbeddedTranslations();
                var crMap = (!string.IsNullOrEmpty(dataDir) && File.Exists(Path.Combine(dataDir, "credits_titles.tsv")))
                    ? TextPatcher.LoadTsvTranslations(Path.Combine(dataDir, "credits_titles.tsv"))
                    : EmbeddedAssets.LoadEmbeddedCredits();
                int embDllLen = EmbeddedAssets.HasEmbeddedProxyDll() ? EmbeddedAssets.GetEmbeddedProxyDll().Length : 0;
                int embFontLen = EmbeddedAssets.HasEmbeddedFont() ? EmbeddedAssets.GetEmbeddedFontBytes().Length : 0;
                string embOfl = EmbeddedAssets.GetEmbeddedFontLicense();
                int embOflLen = string.IsNullOrEmpty(embOfl) ? 0 : embOfl.Length;
                string embCc = EmbeddedAssets.GetEmbeddedTranslationLicense();
                int embCcLen = string.IsNullOrEmpty(embCc) ? 0 : embCc.Length;
                string report = string.Format(
                    "App=LMSH_Translation_Editor\r\nVersion={0}\r\nConfig={1}\r\nSystemDarkMode={2}\r\nGameDir={3}\r\nDataDir={4}\r\nOrigCsvEntries={5}\r\nTsvEntries={6}\r\nCreditEntries={7}\r\nEmbeddedProxyDllBytes={8}\r\nEmbeddedFontBytes={9}\r\nEmbeddedOflLicenseChars={10}\r\nEmbeddedCcLicenseChars={11}\r\n",
                    PatchService.AppVersion, PatchService.BuildConfigLabel, ThemeHelper.IsSystemDarkMode(), gameDir, dataDir, origCount, tsvMap.Count, crMap != null ? crMap.Count : 0, embDllLen, embFontLen, embOflLen, embCcLen);
                if (args.Length > 1) File.WriteAllText(args[1], report, Encoding.UTF8);
                return (origCount > 3000 && tsvMap.Count == 3702 && crMap != null && crMap.Count > 100 && embDllLen > 10000 && embFontLen > 1000000 && embOflLen > 1000 && embCcLen > 10000) ? 0 : 2;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new EditorForm());
            return 0;
        }
    }
}
