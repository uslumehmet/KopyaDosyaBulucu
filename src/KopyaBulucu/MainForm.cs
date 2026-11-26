using System.Diagnostics;
using KopyaBulucu.Core;

namespace KopyaBulucu;

/// <summary>
/// Uygulamanın tek penceresi: klasörler → tara → gruplanmış sonuçlar → seç → Geri Dönüşüm Kutusu'na gönder.
/// </summary>
internal sealed class MainForm : Form
{
    private static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(100);

    private readonly SettingsStore _store = new();
    private readonly AppSettings _settings;
    private readonly Font _headerFont;
    private readonly Icon? _appIcon;

    private readonly Label _foldersHeader;
    private readonly Label _languageLabel;
    private readonly ComboBox _languageBox;
    private readonly ListBox _folderList;
    private readonly Button _addFolderButton;
    private readonly Button _removeFolderButton;
    private readonly CheckBox _subfoldersCheck;
    private readonly CheckBox _hiddenCheck;
    private readonly Label _minimumLabel;
    private readonly NumericUpDown _minimumBox;
    private readonly Button _scanButton;
    private readonly Button _stopButton;
    private readonly ProgressBar _progressBar;
    private readonly Label _statusLabel;
    private readonly ListView _resultList;
    private readonly ColumnHeader _nameColumn;
    private readonly ColumnHeader _folderColumn;
    private readonly ColumnHeader _sizeColumn;
    private readonly ColumnHeader _dateColumn;
    private readonly Label _keepLabel;
    private readonly ComboBox _keepBox;
    private readonly Button _autoSelectButton;
    private readonly Button _clearSelectionButton;
    private readonly Label _selectionLabel;
    private readonly Button _deleteButton;
    private readonly ContextMenuStrip _itemMenu;
    private readonly ToolStripMenuItem _openItem;
    private readonly ToolStripMenuItem _showItem;
    private readonly ToolStripMenuItem _copyPathItem;

    private List<DuplicateGroup> _groups = [];
    private IReadOnlyList<string> _scannedRoots = [];
    private ScanResult? _lastResult;
    private CancellationTokenSource? _cancel;
    private readonly Stopwatch _progressClock = Stopwatch.StartNew();
    private bool _bulkUpdate;

    public MainForm()
    {
        _settings = _store.Load() ?? new AppSettings();
        Lang.Current = _settings.Language ?? Lang.Detect();

        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(980, 700);
        MinimumSize = new Size(780, 560);
        Padding = new Padding(12);
        AllowDrop = true;
        _appIcon = Environment.ProcessPath is { } exe ? Icon.ExtractAssociatedIcon(exe) : null;
        Icon = _appIcon;

        _headerFont = new Font(Font.FontFamily, 9.75f, FontStyle.Bold);

        // --- Klasörler ---
        _foldersHeader = new Label { AutoSize = true, Font = _headerFont, Anchor = AnchorStyles.Left, Margin = new Padding(3, 0, 3, 4) };
        _languageLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Right, Text = "Dil / Language:", Margin = new Padding(3, 6, 3, 0) };
        _languageBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110, Anchor = AnchorStyles.Right };
        _languageBox.Items.AddRange(["Türkçe", "English"]);
        _languageBox.SelectedIndex = (int)Lang.Current;
        _languageBox.SelectedIndexChanged += (_, _) => ChangeLanguage((AppLanguage)_languageBox.SelectedIndex);

        var headerRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, Margin = Padding.Empty };
        headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        headerRow.Controls.Add(_foldersHeader, 0, 0);
        headerRow.Controls.Add(_languageLabel, 1, 0);
        headerRow.Controls.Add(_languageBox, 2, 0);

        _folderList = new ListBox { Dock = DockStyle.Fill, Height = 84, IntegralHeight = false, HorizontalScrollbar = true, SelectionMode = SelectionMode.MultiExtended };
        _folderList.Items.AddRange(_settings.Folders.Cast<object>().ToArray());
        _folderList.SelectedIndexChanged += (_, _) => UpdateButtons();
        _folderList.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete)
            {
                RemoveSelectedFolders();
            }
        };

        _addFolderButton = new Button { AutoSize = true, Dock = DockStyle.Top };
        _addFolderButton.Click += (_, _) => AddFolders();
        _removeFolderButton = new Button { AutoSize = true, Dock = DockStyle.Top };
        _removeFolderButton.Click += (_, _) => RemoveSelectedFolders();

        var folderButtons = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Dock = DockStyle.Fill, Margin = new Padding(6, 0, 0, 0) };
        folderButtons.Controls.Add(_addFolderButton);
        folderButtons.Controls.Add(_removeFolderButton);

        var folderRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Height = 90, Margin = Padding.Empty };
        folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        folderRow.Controls.Add(_folderList, 0, 0);
        folderRow.Controls.Add(folderButtons, 1, 0);

        // --- Seçenekler ---
        _subfoldersCheck = new CheckBox { AutoSize = true, Checked = _settings.IncludeSubfolders, Margin = new Padding(3, 6, 12, 0) };
        _hiddenCheck = new CheckBox { AutoSize = true, Checked = _settings.SkipHiddenAndSystem, Margin = new Padding(3, 6, 12, 0) };
        _minimumLabel = new Label { AutoSize = true, Margin = new Padding(3, 8, 0, 0) };
        _minimumBox = new NumericUpDown
        {
            Minimum = 0,
            Maximum = AppSettings.MaxMinimumSizeKb,
            Value = _settings.MinimumSizeKb,
            Width = 80,
            TextAlign = HorizontalAlignment.Right,
            Margin = new Padding(3, 4, 3, 0),
        };
        var kbLabel = new Label { AutoSize = true, Text = "KB", Margin = new Padding(0, 8, 3, 0) };
        var optionsRow = Flow(_subfoldersCheck, _hiddenCheck, _minimumLabel, _minimumBox, kbLabel);
        optionsRow.Margin = new Padding(0, 6, 0, 0);

        // --- Tara ---
        _scanButton = new Button { AutoSize = true, MinimumSize = new Size(110, 30), Font = _headerFont };
        _scanButton.Click += async (_, _) => await ScanAsync();
        _stopButton = new Button { AutoSize = true, MinimumSize = new Size(90, 30), Enabled = false };
        _stopButton.Click += (_, _) => _cancel?.Cancel();
        _progressBar = new ProgressBar { Width = 260, Height = 20, Margin = new Padding(12, 8, 3, 0), Visible = false };
        _statusLabel = new Label { AutoSize = true, Margin = new Padding(8, 10, 3, 0) };
        var scanRow = Flow(_scanButton, _stopButton, _progressBar, _statusLabel);
        scanRow.Margin = new Padding(0, 10, 0, 6);

        // --- Sonuçlar ---
        _nameColumn = new ColumnHeader();
        _folderColumn = new ColumnHeader();
        _sizeColumn = new ColumnHeader { TextAlign = HorizontalAlignment.Right };
        _dateColumn = new ColumnHeader();
        _resultList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            CheckBoxes = true,
            FullRowSelect = true,
            ShowGroups = true,
            HideSelection = false,
            ShowItemToolTips = true,
        };
        _resultList.Columns.AddRange([_nameColumn, _folderColumn, _sizeColumn, _dateColumn]);
        _resultList.ItemChecked += (_, _) =>
        {
            if (!_bulkUpdate)
            {
                UpdateSelectionSummary();
            }
        };
        _resultList.DoubleClick += (_, _) => ForFocusedFile(FileActions.ShowInExplorer);

        _openItem = new ToolStripMenuItem(string.Empty, null, (_, _) => ForFocusedFile(FileActions.Open));
        _showItem = new ToolStripMenuItem(string.Empty, null, (_, _) => ForFocusedFile(FileActions.ShowInExplorer));
        _copyPathItem = new ToolStripMenuItem(string.Empty, null, (_, _) => ForFocusedFile(Clipboard.SetText));
        _itemMenu = new ContextMenuStrip();
        _itemMenu.Items.AddRange([_showItem, _openItem, _copyPathItem]);
        _itemMenu.Opening += (_, e) => e.Cancel = _resultList.FocusedItem is null;
        _resultList.ContextMenuStrip = _itemMenu;

        // --- Alt çubuk ---
        _keepLabel = new Label { AutoSize = true, Margin = new Padding(3, 8, 3, 0) };
        _keepBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190, Margin = new Padding(3, 4, 3, 0) };
        _autoSelectButton = new Button { AutoSize = true };
        _autoSelectButton.Click += (_, _) => AutoSelect();
        _clearSelectionButton = new Button { AutoSize = true };
        _clearSelectionButton.Click += (_, _) => SetAllChecked(false);
        _selectionLabel = new Label { AutoSize = true, Margin = new Padding(12, 8, 3, 0) };
        _deleteButton = new Button { AutoSize = true, MinimumSize = new Size(0, 30), Anchor = AnchorStyles.Right };
        _deleteButton.Click += (_, _) => DeleteSelected();

        var bottomRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 8, 0, 0) };
        bottomRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottomRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottomRow.Controls.Add(Flow(_keepLabel, _keepBox, _autoSelectButton, _clearSelectionButton, _selectionLabel), 0, 0);
        bottomRow.Controls.Add(_deleteButton, 1, 0);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(headerRow, 0, 0);
        root.Controls.Add(folderRow, 0, 1);
        root.Controls.Add(optionsRow, 0, 2);
        root.Controls.Add(scanRow, 0, 3);
        root.Controls.Add(_resultList, 0, 4);
        root.Controls.Add(bottomRow, 0, 5);
        Controls.Add(root);

        AcceptButton = _scanButton;
        DragEnter += OnDragEnter;
        DragDrop += OnDragDrop;
        _folderList.AllowDrop = true;
        _folderList.DragEnter += OnDragEnter;
        _folderList.DragDrop += OnDragDrop;

        ApplyTexts();
        UpdateButtons();
    }

    // ------------------------------------------------------------------ metinler

    /// <summary>Bütün yazıları o anki dilde (yeniden) yazar.</summary>
    private void ApplyTexts()
    {
        Text = Lang.T("Kopya Dosya Bulucu", "Duplicate File Finder");
        _foldersHeader.Text = Lang.T("Taranacak klasörler", "Folders to scan");
        _addFolderButton.Text = Lang.T("Klasör ekle...", "Add folder...");
        _removeFolderButton.Text = Lang.T("Kaldır", "Remove");
        _subfoldersCheck.Text = Lang.T("Alt klasörleri de tara", "Include subfolders");
        _hiddenCheck.Text = Lang.T("Gizli ve sistem dosyalarını atla", "Skip hidden and system files");
        _minimumLabel.Text = Lang.T("Şundan küçükleri atla:", "Skip files smaller than:");
        _scanButton.Text = Lang.T("Tara", "Scan");
        _stopButton.Text = Lang.T("Durdur", "Stop");
        _nameColumn.Text = Lang.T("Ad", "Name");
        _folderColumn.Text = Lang.T("Klasör", "Folder");
        _sizeColumn.Text = Lang.T("Boyut", "Size");
        _dateColumn.Text = Lang.T("Oluşturulma", "Created");
        _showItem.Text = Lang.T("Klasörde göster", "Show in folder");
        _openItem.Text = Lang.T("Aç", "Open");
        _copyPathItem.Text = Lang.T("Yolu kopyala", "Copy path");
        _keepLabel.Text = Lang.T("Her gruptan bırakılacak:", "Keep in each group:");
        _autoSelectButton.Text = Lang.T("Diğerlerini seç", "Select the others");
        _clearSelectionButton.Text = Lang.T("Seçimi temizle", "Clear selection");
        _deleteButton.Text = Lang.T("Seçilenleri Geri Dönüşüm Kutusu'na gönder", "Move selected to Recycle Bin");

        int keep = _keepBox.SelectedIndex >= 0 ? _keepBox.SelectedIndex : (int)_settings.KeepRule;
        _keepBox.Items.Clear();
        _keepBox.Items.AddRange([
            Lang.T("En eski (asıl dosya)", "Oldest (the original)"),
            Lang.T("En yeni", "Newest"),
            Lang.T("Klasör yolu en kısa olan", "Shortest folder path"),
        ]);
        _keepBox.SelectedIndex = keep;

        if (_lastResult is null)
        {
            _statusLabel.Text = Lang.T("Klasör ekleyip Tara'ya basın.", "Add a folder and click Scan.");
        }
        else
        {
            _statusLabel.Text = DescribeResult(_lastResult);
        }

        PopulateResults(keepChecks: true);
        UpdateSelectionSummary();
    }

    private void ChangeLanguage(AppLanguage language)
    {
        if (Lang.Current == language)
        {
            return;
        }

        Lang.Current = language;
        _settings.Language = language;
        SaveSettings();
        SuspendLayout();
        ApplyTexts();
        ResumeLayout(performLayout: true);
    }

    // ------------------------------------------------------------------ klasörler

    private void AddFolders()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = Lang.T("Taranacak klasörleri seçin", "Choose folders to scan"),
            UseDescriptionForTitle = true,
            Multiselect = true,
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            AddFolderPaths(dialog.SelectedPaths);
        }
    }

    private void AddFolderPaths(IEnumerable<string> paths)
    {
        foreach (string path in paths)
        {
            if (Directory.Exists(path) && !_folderList.Items.Cast<string>().Contains(path, StringComparer.OrdinalIgnoreCase))
            {
                _folderList.Items.Add(path);
            }
        }

        UpdateButtons();
    }

    private void RemoveSelectedFolders()
    {
        foreach (var item in _folderList.SelectedItems.Cast<object>().ToList())
        {
            _folderList.Items.Remove(item);
        }

        UpdateButtons();
    }

    private void OnDragEnter(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true && _cancel is null)
        {
            e.Effect = DragDropEffects.Copy;
        }
    }

    private void OnDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] paths)
        {
            AddFolderPaths(paths.Where(Directory.Exists));
        }
    }

    // ------------------------------------------------------------------ tarama

    private async Task ScanAsync()
    {
        if (_folderList.Items.Count == 0)
        {
            AddFolders();
            if (_folderList.Items.Count == 0)
            {
                return;
            }
        }

        SaveSettings();
        var options = _settings.ToScanOptions();
        _scannedRoots = options.Folders;
        _cancel = new CancellationTokenSource();
        var token = _cancel.Token;
        var progress = new Progress<ScanProgress>(OnProgress);

        SetScanning(true);
        _groups = [];
        _lastResult = null;
        PopulateResults(keepChecks: false);
        _statusLabel.Text = Lang.T("Dosyalar listeleniyor...", "Listing files...");

        try
        {
            var result = await Task.Run(() => DuplicateScanner.Scan(options, progress, token), token);
            _lastResult = result;
            _groups = result.Groups.ToList();
            PopulateResults(keepChecks: false);
            _statusLabel.Text = DescribeResult(result);
        }
        catch (OperationCanceledException)
        {
            _statusLabel.Text = Lang.T("Tarama durduruldu.", "Scan stopped.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _statusLabel.Text = Lang.T("Tarama tamamlanamadı: ", "The scan could not finish: ") + ex.Message;
        }
        finally
        {
            _cancel.Dispose();
            _cancel = null;
            SetScanning(false);
            UpdateSelectionSummary();
        }
    }

    private void OnProgress(ScanProgress p)
    {
        bool final = p.Stage == ScanStage.Comparing && p.FilesCompared == p.FilesToCompare;
        if (!final && _progressClock.Elapsed < ProgressInterval)
        {
            return;
        }

        _progressClock.Restart();
        if (p.Stage == ScanStage.Listing)
        {
            _progressBar.Style = ProgressBarStyle.Marquee;
            _statusLabel.Text = Lang.T(
                $"Dosyalar listeleniyor: {SizeText.Count(p.FilesFound)}",
                $"Listing files: {SizeText.Count(p.FilesFound)}");
        }
        else
        {
            _progressBar.Style = ProgressBarStyle.Continuous;
            _progressBar.Maximum = Math.Max(1, p.FilesToCompare);
            _progressBar.Value = Math.Min(p.FilesCompared, _progressBar.Maximum);
            _statusLabel.Text = Lang.T(
                $"Karşılaştırılıyor: {SizeText.Count(p.FilesCompared)} / {SizeText.Count(p.FilesToCompare)}",
                $"Comparing: {SizeText.Count(p.FilesCompared)} / {SizeText.Count(p.FilesToCompare)}");
        }
    }

    private static string DescribeResult(ScanResult result)
    {
        string scanned = SizeText.Count(result.FilesScanned);
        string text = result.Groups.Count == 0
            ? Lang.T($"{scanned} dosya tarandı · kopya bulunamadı.", $"{scanned} files scanned · no duplicates found.")
            : Lang.T(
                $"{scanned} dosya tarandı · {SizeText.Count(result.Groups.Count)} grup · {SizeText.Count(result.DuplicateCount)} gereksiz kopya · {SizeText.Format(result.TotalWastedBytes)} boşa",
                $"{scanned} files scanned · {SizeText.Count(result.Groups.Count)} groups · {SizeText.Count(result.DuplicateCount)} extra copies · {SizeText.Format(result.TotalWastedBytes)} wasted");

        if (result.FilesSkipped > 0)
        {
            text += Lang.T($" ({SizeText.Count(result.FilesSkipped)} dosya okunamadı)", $" ({SizeText.Count(result.FilesSkipped)} files could not be read)");
        }

        return text;
    }

    private void SetScanning(bool scanning)
    {
        _scanButton.Enabled = !scanning;
        _stopButton.Enabled = scanning;
        _addFolderButton.Enabled = !scanning;
        _folderList.Enabled = !scanning;
        _subfoldersCheck.Enabled = !scanning;
        _hiddenCheck.Enabled = !scanning;
        _minimumBox.Enabled = !scanning;
        _progressBar.Style = ProgressBarStyle.Continuous;
        _progressBar.Value = 0;
        _progressBar.Visible = scanning;
        UpdateButtons();
    }

    // ------------------------------------------------------------------ sonuç listesi

    private void PopulateResults(bool keepChecks)
    {
        var checkedPaths = keepChecks ? CheckedFiles().Select(f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase) : [];

        _bulkUpdate = true;
        _resultList.BeginUpdate();
        _resultList.Items.Clear();
        _resultList.Groups.Clear();
        foreach (var group in _groups)
        {
            string header = Lang.T(
                $"{group.Files.Count} kopya · her biri {SizeText.Format(group.Size)} · {SizeText.Format(group.WastedBytes)} boşa",
                $"{group.Files.Count} copies · {SizeText.Format(group.Size)} each · {SizeText.Format(group.WastedBytes)} wasted");
            var listGroup = new ListViewGroup(header);
            _resultList.Groups.Add(listGroup);
            foreach (var file in group.Files)
            {
                var item = new ListViewItem([file.Name, PathDisplay.Folder(file.Folder, _scannedRoots), SizeText.Format(file.Size), file.CreationTime.ToString("g", System.Globalization.CultureInfo.CurrentCulture)], listGroup)
                {
                    Tag = file,
                    Checked = checkedPaths.Contains(file.Path),
                    ToolTipText = file.Path,
                };
                _resultList.Items.Add(item);
            }
        }

        _resultList.EndUpdate();
        _bulkUpdate = false;
        UpdateSelectionSummary();
    }

    private IEnumerable<DuplicateFile> CheckedFiles() =>
        _resultList.CheckedItems.Cast<ListViewItem>().Select(i => (DuplicateFile)i.Tag!);

    private void AutoSelect()
    {
        var rule = (KeepRule)Math.Max(0, _keepBox.SelectedIndex);
        _settings.KeepRule = rule;
        var toRemove = _groups.SelectMany(g => Selection.FilesToRemove(g, rule)).Select(f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);

        _bulkUpdate = true;
        _resultList.BeginUpdate();
        foreach (ListViewItem item in _resultList.Items)
        {
            item.Checked = toRemove.Contains(((DuplicateFile)item.Tag!).Path);
        }

        _resultList.EndUpdate();
        _bulkUpdate = false;
        UpdateSelectionSummary();
    }

    private void SetAllChecked(bool value)
    {
        _bulkUpdate = true;
        _resultList.BeginUpdate();
        foreach (ListViewItem item in _resultList.Items)
        {
            item.Checked = value;
        }

        _resultList.EndUpdate();
        _bulkUpdate = false;
        UpdateSelectionSummary();
    }

    private void UpdateSelectionSummary()
    {
        var selected = CheckedFiles().ToList();
        _selectionLabel.Text = selected.Count == 0
            ? string.Empty
            : Lang.T(
                $"Seçili: {SizeText.Count(selected.Count)} dosya · {SizeText.Format(selected.Sum(f => f.Size))}",
                $"Selected: {SizeText.Count(selected.Count)} files · {SizeText.Format(selected.Sum(f => f.Size))}");
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        bool idle = _cancel is null;
        bool hasResults = _groups.Count > 0;
        _removeFolderButton.Enabled = idle && _folderList.SelectedItems.Count > 0;
        _keepBox.Enabled = idle && hasResults;
        _autoSelectButton.Enabled = idle && hasResults;
        _clearSelectionButton.Enabled = idle && _resultList.CheckedItems.Count > 0;
        _deleteButton.Enabled = idle && _resultList.CheckedItems.Count > 0;
    }

    private void ForFocusedFile(Action<string> action)
    {
        if (_resultList.FocusedItem?.Tag is not DuplicateFile file)
        {
            return;
        }

        try
        {
            action(file.Path);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or System.Runtime.InteropServices.ExternalException)
        {
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // ------------------------------------------------------------------ silme

    private void DeleteSelected()
    {
        var selected = CheckedFiles().ToList();
        if (selected.Count == 0)
        {
            return;
        }

        // Güvenlik: bir grubun bütün kopyaları seçiliyse dosya tamamen kaybolur; izin verme.
        var selectedPaths = selected.Select(f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var losing = Selection.GroupsLosingAllCopies(_groups, selectedPaths);
        if (losing.Count > 0)
        {
            MessageBox.Show(
                this,
                Lang.T(
                    $"{losing.Count} grupta bütün kopyalar seçili. Silerseniz o dosyadan hiç kalmaz.\n\nÖrnek: {losing[0].Files[0].Name}\n\nHer gruptan en az bir dosyanın işaretini kaldırın.",
                    $"All copies are selected in {losing.Count} group(s). Deleting them would leave no copy of that file.\n\nExample: {losing[0].Files[0].Name}\n\nUntick at least one file in each group."),
                Text,
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        string size = SizeText.Format(selected.Sum(f => f.Size));
        var answer = MessageBox.Show(
            this,
            Lang.T(
                $"{SizeText.Count(selected.Count)} dosya ({size}) Geri Dönüşüm Kutusu'na gönderilecek. Gerekirse oradan geri alabilirsiniz.\n\nDevam edilsin mi?",
                $"{SizeText.Count(selected.Count)} files ({size}) will be moved to the Recycle Bin. You can restore them from there if needed.\n\nContinue?"),
            Text,
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes)
        {
            return;
        }

        var removed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();
        UseWaitCursor = true;
        try
        {
            foreach (var file in selected)
            {
                if (FileActions.TrySendToRecycleBin(file.Path, out string? error))
                {
                    removed.Add(file.Path);
                }
                else
                {
                    errors.Add($"{file.Name}: {error}");
                }
            }
        }
        finally
        {
            UseWaitCursor = false;
        }

        // Silinenleri listeden çıkar; tek kopyası kalan gruplar artık kopya değil.
        _groups = _groups
            .Select(g => new DuplicateGroup(g.Hash, g.Size, g.Files.Where(f => !removed.Contains(f.Path)).ToList()))
            .Where(g => g.Files.Count > 1)
            .ToList();
        PopulateResults(keepChecks: true);

        _statusLabel.Text = Lang.T(
            $"{SizeText.Count(removed.Count)} dosya Geri Dönüşüm Kutusu'na gönderildi ({SizeText.Format(selected.Where(f => removed.Contains(f.Path)).Sum(f => f.Size))}).",
            $"{SizeText.Count(removed.Count)} files moved to the Recycle Bin ({SizeText.Format(selected.Where(f => removed.Contains(f.Path)).Sum(f => f.Size))}).");

        if (errors.Count > 0)
        {
            MessageBox.Show(
                this,
                Lang.T("Bazı dosyalar silinemedi:\n\n", "Some files could not be deleted:\n\n") + string.Join("\n", errors.Take(10)),
                Text,
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    // ------------------------------------------------------------------ yardımcılar

    private void SaveSettings()
    {
        _settings.Folders = _folderList.Items.Cast<string>().ToList();
        _settings.IncludeSubfolders = _subfoldersCheck.Checked;
        _settings.SkipHiddenAndSystem = _hiddenCheck.Checked;
        _settings.MinimumSizeKb = (int)_minimumBox.Value;
        _settings.KeepRule = (KeepRule)Math.Max(0, _keepBox.SelectedIndex);
        _settings.Language = Lang.Current;
        _store.Save(_settings);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        ResizeColumns();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (IsHandleCreated)
        {
            ResizeColumns();
        }
    }

    /// <summary>Ad ve Klasör sütunları pencereyle birlikte genişlesin.</summary>
    private void ResizeColumns()
    {
        int size = LogicalToDeviceUnits(90);
        int date = LogicalToDeviceUnits(130);
        int rest = Math.Max(LogicalToDeviceUnits(300), _resultList.ClientSize.Width - size - date - SystemInformation.VerticalScrollBarWidth);
        _nameColumn.Width = (int)(rest * 0.35);
        _folderColumn.Width = rest - _nameColumn.Width;
        _sizeColumn.Width = size;
        _dateColumn.Width = date;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _cancel?.Cancel();
        SaveSettings();
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _headerFont.Dispose();
            _itemMenu.Dispose();
            _appIcon?.Dispose();
            _cancel?.Dispose();
        }
    }

    private static FlowLayoutPanel Flow(params Control[] controls)
    {
        var panel = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = Padding.Empty,
        };
        panel.Controls.AddRange(controls);
        return panel;
    }
}
