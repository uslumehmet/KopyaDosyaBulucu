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
    private readonly CheckBox _programCheck;
    private readonly ToolTip _toolTip = new() { AutoPopDelay = 20000 };
    private readonly Label _minimumLabel;
    private readonly NumericUpDown _minimumBox;
    private readonly Button _scanButton;
    private readonly Button _stopButton;
    private readonly ProgressBar _progressBar;
    private readonly Label _statusLabel;
    private readonly ResultList _resultList;
    private readonly Label _hintLabel;
    private readonly Label _keepLabel;
    private readonly ComboBox _keepBox;
    private readonly Label _keepSuffixLabel;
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
        _programCheck = new CheckBox { AutoSize = true, Checked = _settings.SkipProgramFiles, Margin = new Padding(3, 6, 12, 0) };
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
        var protectRow = Flow(_programCheck);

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
        _resultList = new ResultList { Dock = DockStyle.Fill };
        _resultList.MarksChanged += (_, _) => UpdateSelectionSummary();
        _resultList.FileActivated += (_, file) => Try(() => FileActions.ShowInExplorer(file.Path));

        _openItem = new ToolStripMenuItem(string.Empty, null, (_, _) => ForFocusedFile(FileActions.Open));
        _showItem = new ToolStripMenuItem(string.Empty, null, (_, _) => ForFocusedFile(FileActions.ShowInExplorer));
        _copyPathItem = new ToolStripMenuItem(string.Empty, null, (_, _) => ForFocusedFile(Clipboard.SetText));
        _itemMenu = new ContextMenuStrip();
        _itemMenu.Items.AddRange([_showItem, _openItem, _copyPathItem]);
        _itemMenu.Opening += (_, e) => e.Cancel = _resultList.FocusedFile is null;
        _resultList.ContextMenuStrip = _itemMenu;

        // --- Alt çubuk ---
        _hintLabel = new Label { AutoSize = true, ForeColor = SystemColors.GrayText, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 3, 0) };
        _selectionLabel = new Label { AutoSize = true, Font = _headerFont, Anchor = AnchorStyles.Right, Margin = new Padding(12, 6, 3, 0) };
        var hintRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = Padding.Empty };
        hintRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        hintRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        hintRow.Controls.Add(_hintLabel, 0, 0);
        hintRow.Controls.Add(_selectionLabel, 1, 0);

        // "Her gruptan [en eski dosyayı] koru, [Kalanları işaretle]" bir cümle gibi okunur.
        _keepLabel = new Label { AutoSize = true, Margin = new Padding(3, 9, 0, 0) };
        _keepBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 235, Margin = new Padding(4, 5, 4, 0) };
        _keepSuffixLabel = new Label { AutoSize = true, Margin = new Padding(0, 9, 6, 0) };
        _autoSelectButton = new Button { AutoSize = true, MinimumSize = new Size(0, 30) };
        _autoSelectButton.Click += (_, _) => AutoSelect();
        _clearSelectionButton = new Button { AutoSize = true, MinimumSize = new Size(0, 30), Margin = new Padding(8, 3, 3, 3) };
        _clearSelectionButton.Click += (_, _) => _resultList.SetMarks([]);
        _deleteButton = new Button { AutoSize = true, MinimumSize = new Size(0, 30), Anchor = AnchorStyles.Right, Font = _headerFont };
        _deleteButton.Click += async (_, _) => await DeleteMarkedAsync();

        var bottomRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 4, 0, 0) };
        bottomRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottomRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottomRow.Controls.Add(Flow(_keepLabel, _keepBox, _keepSuffixLabel, _autoSelectButton, _clearSelectionButton), 0, 0);
        bottomRow.Controls.Add(_deleteButton, 1, 0);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(headerRow, 0, 0);
        root.Controls.Add(folderRow, 0, 1);
        root.Controls.Add(optionsRow, 0, 2);
        root.Controls.Add(protectRow, 0, 3);
        root.Controls.Add(scanRow, 0, 4);
        root.Controls.Add(_resultList, 0, 5);
        root.Controls.Add(hintRow, 0, 6);
        root.Controls.Add(bottomRow, 0, 7);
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
        _programCheck.Text = Lang.T(
            "Program, proje ve sanal makine dosyalarını atla (önerilir: bunlar aynı olsa da silinirse program bozulur)",
            "Skip program, project and virtual machine files (recommended: deleting them breaks the program even if they are identical)");
        _toolTip.SetToolTip(_programCheck,
            Lang.T("Şu klasörlere girilmez: ", "These folders are skipped: ")
            + string.Join(", ", ProtectedPaths.ProgramFolderNames)
            + Lang.T(", sürücü kökündeki Windows ve Program Files.", ", Windows and Program Files at the drive root.")
            + Lang.T("\nŞu dosyalar atlanır: ", "\nThese files are skipped: ")
            + string.Join(" ", ProtectedPaths.VirtualMachineExtensions));
        _minimumLabel.Text = Lang.T("Şundan küçükleri atla:", "Skip files smaller than:");
        _scanButton.Text = Lang.T("Tara", "Scan");
        _stopButton.Text = Lang.T("Durdur", "Stop");
        _resultList.ApplyTexts();
        _showItem.Text = Lang.T("Klasörde göster", "Show in folder");
        _openItem.Text = Lang.T("Aç", "Open");
        _copyPathItem.Text = Lang.T("Yolu kopyala", "Copy path");
        _hintLabel.Text = Lang.T(
            "İşaretli dosyalar Geri Dönüşüm Kutusu'na gönderilir, işaretsizler yerinde kalır. İşaretlemek için kutucuğa tıklayın ya da boşluk tuşuna basın.",
            "Marked files go to the Recycle Bin, unmarked ones stay where they are. Click the box or press Space to mark a file.");
        _keepLabel.Text = Lang.T("Her gruptan", "Keep");
        _keepSuffixLabel.Text = Lang.T("koru,", "in each group,");
        _autoSelectButton.Text = Lang.T("Kalanları işaretle", "Mark the rest");
        _clearSelectionButton.Text = Lang.T("İşaretleri kaldır", "Clear marks");
        _deleteButton.Text = Lang.T("İşaretlileri Geri Dönüşüm Kutusu'na gönder", "Move marked files to Recycle Bin");

        int keep = _keepBox.SelectedIndex >= 0 ? _keepBox.SelectedIndex : (int)_settings.KeepRule;
        _keepBox.Items.Clear();
        _keepBox.Items.AddRange([
            Lang.T("en eski dosyayı (asıl dosya)", "the oldest file (the original)"),
            Lang.T("en yeni dosyayı", "the newest file"),
            Lang.T("klasör yolu en kısa olanı", "the one with the shortest path"),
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
        _resultList.SetMarks([]);
        _resultList.SetGroups(_groups, _scannedRoots);
        _statusLabel.Text = Lang.T("Dosyalar listeleniyor...", "Listing files...");

        try
        {
            var result = await Task.Run(() => DuplicateScanner.Scan(options, progress, token), token);
            _lastResult = result;
            _groups = result.Groups.ToList();
            _resultList.SetGroups(_groups, _scannedRoots);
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
        _programCheck.Enabled = !scanning;
        _minimumBox.Enabled = !scanning;
        _progressBar.Style = ProgressBarStyle.Continuous;
        _progressBar.Value = 0;
        _progressBar.Visible = scanning;
        UpdateButtons();
    }

    // ------------------------------------------------------------------ sonuç listesi

    private List<DuplicateFile> MarkedFiles() =>
        _groups.SelectMany(g => g.Files).Where(f => _resultList.Marked.Contains(f.Path)).ToList();

    private void AutoSelect()
    {
        var rule = (KeepRule)Math.Max(0, _keepBox.SelectedIndex);
        _settings.KeepRule = rule;
        _resultList.SetMarks(_groups.SelectMany(g => Selection.FilesToRemove(g, rule)).Select(f => f.Path));
    }

    private void UpdateSelectionSummary()
    {
        var marked = MarkedFiles();
        _selectionLabel.Text = marked.Count == 0
            ? string.Empty
            : Lang.T(
                $"İşaretli: {SizeText.Count(marked.Count)} dosya · {SizeText.Format(marked.Sum(f => f.Size))}",
                $"Marked: {SizeText.Count(marked.Count)} files · {SizeText.Format(marked.Sum(f => f.Size))}");
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        bool idle = _cancel is null;
        bool hasResults = _groups.Count > 0;
        bool hasMarks = _resultList.Marked.Count > 0;
        _removeFolderButton.Enabled = idle && _folderList.SelectedItems.Count > 0;
        _keepBox.Enabled = idle && hasResults;
        _autoSelectButton.Enabled = idle && hasResults;
        _clearSelectionButton.Enabled = idle && hasMarks;
        _deleteButton.Enabled = idle && hasMarks;
        _resultList.Enabled = idle || !hasResults;
    }

    private void ForFocusedFile(Action<string> action)
    {
        if (_resultList.FocusedFile is { } file)
        {
            Try(() => action(file.Path));
        }
    }

    private void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or System.Runtime.InteropServices.ExternalException)
        {
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // ------------------------------------------------------------------ silme

    private async Task DeleteMarkedAsync()
    {
        var marked = MarkedFiles();
        if (marked.Count == 0)
        {
            return;
        }

        // Güvenlik: bir grubun bütün kopyaları işaretliyse dosya tamamen kaybolur; izin verme.
        var markedPaths = _resultList.Marked.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var losing = Selection.GroupsLosingAllCopies(_groups, markedPaths);
        if (losing.Count > 0)
        {
            MessageBox.Show(
                this,
                Lang.T(
                    $"{losing.Count} grupta bütün kopyalar işaretli. Silerseniz o dosyadan hiç kalmaz.\n\nÖrnek: {losing[0].Files[0].Name}\n\nHer gruptan en az bir dosyanın işaretini kaldırın.",
                    $"All copies are marked in {losing.Count} group(s). Deleting them would leave no copy of that file.\n\nExample: {losing[0].Files[0].Name}\n\nUntick at least one file in each group."),
                Text,
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        string size = SizeText.Format(marked.Sum(f => f.Size));
        var answer = MessageBox.Show(
            this,
            Lang.T(
                $"{SizeText.Count(marked.Count)} dosya ({size}) Geri Dönüşüm Kutusu'na gönderilecek. Gerekirse oradan geri alabilirsiniz.\n\n"
                + "Her dosya, göndermeden hemen önce grubunda kalacak kopyayla bayt bayt yeniden karşılaştırılır. Birebir aynı değilse silinmez.\n\nDevam edilsin mi?",
                $"{SizeText.Count(marked.Count)} files ({size}) will be moved to the Recycle Bin. You can restore them from there if needed.\n\n"
                + "Right before moving, each file is compared byte by byte with the copy that stays in its group. If it is not identical, it is not deleted.\n\nContinue?"),
            Text,
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes)
        {
            return;
        }

        _cancel = new CancellationTokenSource();
        var token = _cancel.Token;
        var groups = _groups.ToList();
        SetScanning(true);
        _progressBar.Maximum = marked.Count;
        var progress = new Progress<int>(done =>
        {
            _progressBar.Value = Math.Min(done, _progressBar.Maximum);
            _statusLabel.Text = Lang.T(
                $"Karşılaştırılıp gönderiliyor: {SizeText.Count(done)} / {SizeText.Count(marked.Count)}",
                $"Verifying and moving: {SizeText.Count(done)} / {SizeText.Count(marked.Count)}");
        });

        RemovalResult result;
        try
        {
            result = await Task.Run(() => SafeRemover.Remove(groups, markedPaths, FileActions.SendToRecycleBin, progress, token));
        }
        finally
        {
            _cancel.Dispose();
            _cancel = null;
            SetScanning(false);
        }

        // Gönderilenler ve artık aynı olmayanlar listeden çıkar; tek kopyası kalan gruplar artık kopya değil.
        var gone = result.Removed.Concat(result.Changed).Select(f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _groups = _groups
            .Select(g => new DuplicateGroup(g.Hash, g.Size, g.Files.Where(f => !gone.Contains(f.Path)).ToList()))
            .Where(g => g.Files.Count > 1)
            .ToList();
        _resultList.SetGroups(_groups, _scannedRoots);

        string text = Lang.T(
            $"{SizeText.Count(result.Removed.Count)} dosya Geri Dönüşüm Kutusu'na gönderildi ({SizeText.Format(result.Removed.Sum(f => f.Size))}).",
            $"{SizeText.Count(result.Removed.Count)} files moved to the Recycle Bin ({SizeText.Format(result.Removed.Sum(f => f.Size))}).");
        if (result.Changed.Count > 0)
        {
            text += Lang.T(
                $" {SizeText.Count(result.Changed.Count)} dosya taramadan sonra değiştiği için silinmedi.",
                $" {SizeText.Count(result.Changed.Count)} files changed since the scan and were not deleted.");
        }

        if (result.Cancelled)
        {
            text += Lang.T(" Durduruldu.", " Stopped.");
        }

        _statusLabel.Text = text;

        if (result.Failed.Count > 0)
        {
            MessageBox.Show(
                this,
                Lang.T("Bazı dosyalar gönderilemedi:\n\n", "Some files could not be moved:\n\n")
                    + string.Join("\n", result.Failed.Take(10).Select(f => $"{f.File.Name}: {f.Error}")),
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
        _settings.SkipProgramFiles = _programCheck.Checked;
        _settings.MinimumSizeKb = (int)_minimumBox.Value;
        _settings.KeepRule = (KeepRule)Math.Max(0, _keepBox.SelectedIndex);
        _settings.Language = Lang.Current;
        _store.Save(_settings);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        _resultList.ResizeColumns();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (IsHandleCreated)
        {
            _resultList.ResizeColumns();
        }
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
            _toolTip.Dispose();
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
