using System.Globalization;
using System.Windows.Forms.VisualStyles;
using KopyaBulucu.Core;

namespace KopyaBulucu;

/// <summary>
/// Sonuç listesi. On binlerce dosyada da akıcı kalsın diye satırları kendisi tutar ve yalnızca
/// ekranda görünenleri çizer (sanal liste). İşaretler Windows'un listesinde değil,
/// <see cref="Marked"/> kümesinde tutulur; hepsini işaretlemek bu yüzden anında olur.
/// </summary>
internal sealed class ResultList : ListView
{
    private abstract record Row(DuplicateGroup Group);

    private sealed record HeaderRow(DuplicateGroup Group, int Number) : Row(Group);

    private sealed record FileRow(DuplicateGroup Group, DuplicateFile File) : Row(Group);

    private static readonly Color MarkedBack = Color.FromArgb(255, 236, 236);
    private static readonly Color DeleteColor = Color.FromArgb(196, 43, 28);
    private static readonly Color KeepColor = Color.FromArgb(16, 124, 16);
    private static readonly Color HeaderColor = Color.FromArgb(0, 84, 166);
    private static readonly Color LineColor = Color.FromArgb(214, 222, 235);

    private const TextFormatFlags CellFlags =
        TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

    private readonly ColumnHeader _nameColumn = new();
    private readonly ColumnHeader _statusColumn = new();
    private readonly ColumnHeader _folderColumn = new();
    private readonly ColumnHeader _sizeColumn = new() { TextAlign = HorizontalAlignment.Right };
    private readonly ColumnHeader _dateColumn = new();
    private readonly Font _boldFont;

    private List<Row> _rows = [];
    private IReadOnlyList<string> _roots = [];
    private bool _mouseDownOnCheckBox;
    private Size _glyphSize;
    private int _hoverIndex = -1;
    private bool _scrollToTopPending;

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        _glyphSize = Size.Empty;
        base.OnDpiChangedAfterParent(e);
    }

    public ResultList()
    {
        VirtualMode = true;
        View = View.Details;
        OwnerDraw = true;
        FullRowSelect = true;
        MultiSelect = false;
        HideSelection = false;
        ShowItemToolTips = true;
        DoubleBuffered = true;
        Columns.AddRange([_nameColumn, _statusColumn, _folderColumn, _sizeColumn, _dateColumn]);
        _boldFont = new Font(Font, FontStyle.Bold);
    }

    /// <summary>Geri Dönüşüm Kutusu'na gönderilmek üzere işaretli dosyaların yolları.</summary>
    public HashSet<string> Marked { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>İşaretler değişince.</summary>
    public event EventHandler? MarksChanged;

    /// <summary>Bir dosyaya çift tıklanınca.</summary>
    public event EventHandler<DuplicateFile>? FileActivated;

    public DuplicateFile? FocusedFile =>
        FocusedItem is { Index: var i } && i < _rows.Count && _rows[i] is FileRow row ? row.File : null;

    public void ApplyTexts()
    {
        _nameColumn.Text = Lang.T("Ad", "Name");
        _statusColumn.Text = Lang.T("Durum", "Status");
        _folderColumn.Text = Lang.T("Klasör", "Folder");
        _sizeColumn.Text = Lang.T("Boyut", "Size");
        _dateColumn.Text = Lang.T("Oluşturulma", "Created");
        Invalidate();
    }

    /// <summary>Listeyi yeniden kurar. Artık listede olmayan dosyaların işaretleri kalkar.</summary>
    public void SetGroups(IReadOnlyList<DuplicateGroup> groups, IReadOnlyList<string> roots)
    {
        _roots = roots;
        var rows = new List<Row>(groups.Sum(g => g.Files.Count + 1));
        for (int i = 0; i < groups.Count; i++)
        {
            rows.Add(new HeaderRow(groups[i], i + 1));
            rows.AddRange(groups[i].Files.Select(f => new FileRow(groups[i], f)));
        }

        var present = rows.OfType<FileRow>().Select(r => r.File.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Marked.IntersectWith(present);

        SelectedIndices.Clear();
        _rows = rows;
        _hoverIndex = -1;
        VirtualListSize = rows.Count;
        _scrollToTopPending = true;
        ScrollToTopIfPending();

        Invalidate();
        MarksChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Yeni sonuçlar en baştan gösterilir. Pencere o sırada simge durumundaysa liste görünür olunca kaydırılır;
    /// görünmezken kaydırmak işe yaramıyor.
    /// </summary>
    private void ScrollToTopIfPending()
    {
        if (!_scrollToTopPending || !IsHandleCreated || ClientSize.Height < LogicalToDeviceUnits(60))
        {
            return;
        }

        _scrollToTopPending = false;
        if (_rows.Count > 0)
        {
            EnsureVisible(0);
        }
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        ScrollToTopIfPending();
    }

    public void SetMarks(IEnumerable<string> paths)
    {
        Marked.Clear();
        Marked.UnionWith(paths);
        Invalidate();
        MarksChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Toggle(DuplicateFile file)
    {
        if (!Marked.Remove(file.Path))
        {
            Marked.Add(file.Path);
        }

        Invalidate();
        MarksChanged?.Invoke(this, EventArgs.Empty);
    }

    // ------------------------------------------------------------------ satır metinleri

    private string HeaderText(HeaderRow row)
    {
        var group = row.Group;
        int marked = group.Files.Count(f => Marked.Contains(f.Path));
        string text = Lang.T(
            $"Grup {SizeText.Count(row.Number)} · {group.Files.Count} kopya · her biri {SizeText.Format(group.Size)}",
            $"Group {SizeText.Count(row.Number)} · {group.Files.Count} copies · {SizeText.Format(group.Size)} each");
        if (marked == group.Files.Count)
        {
            text += Lang.T(" · HEPSİ İŞARETLİ, en az birinin işaretini kaldırın", " · ALL MARKED, untick at least one");
        }
        else if (marked > 0)
        {
            text += Lang.T($" · {group.Files.Count - marked} kalacak, {marked} silinecek", $" · {group.Files.Count - marked} kept, {marked} to delete");
        }

        return text;
    }

    private string StatusText(DuplicateFile file) =>
        Marked.Contains(file.Path) ? Lang.T("Silinecek", "Delete") : Lang.T("Kalacak", "Keep");

    private string[] Cells(DuplicateFile file) =>
    [
        file.Name,
        StatusText(file),
        PathDisplay.Folder(file.Folder, _roots),
        SizeText.Format(file.Size),
        file.CreationTime.ToString("g", CultureInfo.CurrentCulture),
    ];

    protected override void OnRetrieveVirtualItem(RetrieveVirtualItemEventArgs e)
    {
        var row = _rows[e.ItemIndex];
        e.Item = row is FileRow file
            ? new ListViewItem(Cells(file.File)) { ToolTipText = file.File.Path }
            : new ListViewItem([HeaderText((HeaderRow)row), string.Empty, string.Empty, string.Empty, string.Empty]);
        base.OnRetrieveVirtualItem(e);
    }

    // ------------------------------------------------------------------ çizim

    protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
    {
        e.DrawDefault = true;
        base.OnDrawColumnHeader(e);
    }

    protected override void OnDrawItem(DrawListViewItemEventArgs e)
    {
        // Ayrıntılar görünümünde Windows her sütunu çizmeden önce o sütunun alanını siler;
        // bu yüzden her şey sütun sütun OnDrawSubItem'da çizilir.
    }

    protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
    {
        if (e.ItemIndex < 0 || e.ItemIndex >= _rows.Count || e.Item is null)
        {
            return;
        }

        var g = e.Graphics;
        var row = e.Item.Bounds;
        int left = row.Left;
        for (int c = 0; c < e.ColumnIndex; c++)
        {
            left += Columns[c].Width;
        }

        var cell = new Rectangle(left, row.Top, Columns[e.ColumnIndex].Width, row.Height);
        bool selected = e.Item.Selected;

        if (_rows[e.ItemIndex] is HeaderRow header)
        {
            DrawHeaderPart(g, row, cell, header, selected);
            return;
        }

        var file = ((FileRow)_rows[e.ItemIndex]).File;
        bool marked = Marked.Contains(file.Path);
        using (var brush = new SolidBrush(selected ? SystemColors.Highlight : marked ? MarkedBack : BackColor))
        {
            g.FillRectangle(brush, cell);
        }

        var textArea = cell;
        if (e.ColumnIndex == 0)
        {
            var box = CheckBoxBounds(cell);
            CheckBoxRenderer.DrawCheckBox(g, box.Location, marked ? CheckBoxState.CheckedNormal : CheckBoxState.UncheckedNormal);
            textArea = Rectangle.FromLTRB(box.Right + LogicalToDeviceUnits(2), cell.Top, cell.Right, cell.Bottom);
        }

        bool status = e.ColumnIndex == 1;
        var color = selected ? SystemColors.HighlightText : status ? (marked ? DeleteColor : KeepColor) : ForeColor;
        var flags = CellFlags | (Columns[e.ColumnIndex].TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left);
        textArea.Inflate(-LogicalToDeviceUnits(4), 0);
        TextRenderer.DrawText(g, Cells(file)[e.ColumnIndex], status ? _boldFont : Font, textArea, color, flags);
    }

    /// <summary>Grup başlığı satırın tamamına yayılır; her sütun kendi payına düşen parçayı çizer.</summary>
    private void DrawHeaderPart(Graphics g, Rectangle row, Rectangle cell, HeaderRow header, bool selected)
    {
        var state = g.Save();
        g.SetClip(cell);
        using (var brush = new SolidBrush(selected ? Color.FromArgb(229, 241, 251) : BackColor))
        {
            g.FillRectangle(brush, cell);
        }

        bool allMarked = header.Group.Files.All(f => Marked.Contains(f.Path));
        string text = HeaderText(header);
        var area = Rectangle.FromLTRB(row.Left + LogicalToDeviceUnits(6), row.Top, Math.Max(row.Right, ClientSize.Width), row.Bottom);
        TextRenderer.DrawText(g, text, _boldFont, area, allMarked ? DeleteColor : HeaderColor, CellFlags);

        int textWidth = TextRenderer.MeasureText(g, text, _boldFont, area.Size, CellFlags).Width;
        int lineX = area.Left + textWidth + LogicalToDeviceUnits(8);
        int lineY = row.Top + row.Height / 2;
        using (var pen = new Pen(LineColor))
        {
            g.DrawLine(pen, lineX, lineY, row.Right - LogicalToDeviceUnits(6), lineY);
        }

        g.Restore(state);
    }

    /// <summary>Fare satırların üzerinde gezinirken Windows yalnızca bir kısmını yeniler; satırın tamamını yenile.</summary>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int index = GetItemAt(e.X, e.Y)?.Index ?? -1;
        if (index != _hoverIndex)
        {
            InvalidateRow(_hoverIndex);
            InvalidateRow(index);
            _hoverIndex = index;
        }
    }

    private void InvalidateRow(int index)
    {
        if (index >= 0 && index < _rows.Count)
        {
            Invalidate(GetItemRect(index));
        }
    }

    private Rectangle CheckBoxBounds(Rectangle firstCell)
    {
        if (_glyphSize.IsEmpty)
        {
            using var g = CreateGraphics();
            _glyphSize = CheckBoxRenderer.GetGlyphSize(g, CheckBoxState.UncheckedNormal);
        }

        var size = _glyphSize;
        int left = firstCell.Left + LogicalToDeviceUnits(6);
        int top = firstCell.Top + (firstCell.Height - size.Height) / 2;
        return new Rectangle(left, top, size.Width, size.Height);
    }

    // ------------------------------------------------------------------ fare ve klavye

    protected override void OnMouseDown(MouseEventArgs e)
    {
        _mouseDownOnCheckBox = false;
        if (e.Button == MouseButtons.Left && GetItemAt(e.X, e.Y) is { } item && _rows[item.Index] is FileRow row)
        {
            var cell = new Rectangle(item.Bounds.Left, item.Bounds.Top, Columns[0].Width, item.Bounds.Height);
            var box = CheckBoxBounds(cell);
            box.Inflate(LogicalToDeviceUnits(4), LogicalToDeviceUnits(2));
            if (box.Contains(e.Location))
            {
                _mouseDownOnCheckBox = true;
                Toggle(row.File);
            }
        }

        base.OnMouseDown(e);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (!_mouseDownOnCheckBox && GetItemAt(e.X, e.Y) is { } item && _rows[item.Index] is FileRow row)
        {
            FileActivated?.Invoke(this, row.File);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space && FocusedFile is { } file)
        {
            Toggle(file);
            e.Handled = true;
            e.SuppressKeyPress = true;
            return;
        }

        base.OnKeyDown(e);
    }

    // ------------------------------------------------------------------ sütunlar

    /// <summary>Ad ve Klasör sütunları pencereyle birlikte genişlesin.</summary>
    public void ResizeColumns()
    {
        int status = LogicalToDeviceUnits(80);
        int size = LogicalToDeviceUnits(80);
        int date = LogicalToDeviceUnits(125);
        int rest = Math.Max(LogicalToDeviceUnits(300), ClientSize.Width - status - size - date - SystemInformation.VerticalScrollBarWidth);
        _nameColumn.Width = (int)(rest * 0.38);
        _statusColumn.Width = status;
        _folderColumn.Width = rest - _nameColumn.Width;
        _sizeColumn.Width = size;
        _dateColumn.Width = date;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _boldFont.Dispose();
        }

        base.Dispose(disposing);
    }
}
