using System.Runtime.InteropServices;

namespace Plus49DEHilfe;

internal sealed class GermanCharactersForm : Form
{
    private const string CharacterColumnName = "Char";
    private const string ClipboardBusyMessage = "Clipboard busy. Try again.";

    private readonly DataGridView _characterGrid;
    private readonly Label _statusLabel;
    private readonly System.Windows.Forms.Timer _statusTimer;
    private bool _layoutInitialized;

    public GermanCharactersForm(Icon applicationIcon)
    {
        Text = "Plus49DEHilfe: German Character Reference";
        Icon = applicationIcon;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        Padding = new Padding(8);

        _characterGrid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
            MultiSelect = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            ClipboardCopyMode = DataGridViewClipboardCopyMode.Disable,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            ScrollBars = ScrollBars.None
        };

        _characterGrid.Columns.Add(CharacterColumnName, "Char");
        _characterGrid.Columns.Add("Name", "Name");
        _characterGrid.Columns.Add("CodeCombo", "Code Combo");
        _characterGrid.Rows.Add("Ä", "A-Umlaut", "ALT + 0196");
        _characterGrid.Rows.Add("ä", "a-umlaut", "ALT + 0228");
        _characterGrid.Rows.Add("Ö", "O-Umlaut", "ALT + 0214");
        _characterGrid.Rows.Add("ö", "o-umlaut", "ALT + 0246");
        _characterGrid.Rows.Add("Ü", "U-Umlaut", "ALT + 0220");
        _characterGrid.Rows.Add("ü", "u-umlaut", "ALT + 0252");
        _characterGrid.Rows.Add("ß", "Sharp S / Eszett", "ALT + 0223");

        _characterGrid.CellMouseDown += OnCellMouseDown;
        _characterGrid.KeyDown += OnGridKeyDown;

        _statusLabel = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Bottom,
            Padding = new Padding(4),
            Text = string.Empty,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _statusTimer = new System.Windows.Forms.Timer { Interval = 2000 };
        _statusTimer.Tick += (_, _) =>
        {
            _statusTimer.Stop();
            _statusLabel.Text = string.Empty;
        };

        Controls.Add(_characterGrid);
        Controls.Add(_statusLabel);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        RecalculateMinimumSize();
        _layoutInitialized = true;
        CenterToScreen();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (_layoutInitialized && IsHandleCreated)
        {
            BeginInvoke((Action)RecalculateMinimumSize);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _statusTimer.Dispose();
        }

        base.Dispose(disposing);
    }

    private void RecalculateMinimumSize()
    {
        PerformLayout();
        _characterGrid.AutoResizeColumnHeadersHeight();
        _characterGrid.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.AllCells);
        _characterGrid.AutoResizeRows(DataGridViewAutoSizeRowsMode.AllCells);
        _characterGrid.PerformLayout();

        var gridBorderWidth = GetGridBorderSize();
        var preferredGridSize = _characterGrid.GetPreferredSize(Size.Empty);
        var contentGridWidth = _characterGrid.Columns.Cast<DataGridViewColumn>().Sum(column => column.Width)
            + _characterGrid.Padding.Horizontal
            + gridBorderWidth.Width;
        var contentGridHeight = _characterGrid.ColumnHeadersHeight
            + _characterGrid.Rows.Cast<DataGridViewRow>().Sum(row => row.Height)
            + _characterGrid.Padding.Vertical
            + gridBorderWidth.Height;

        var statusFontSize = TextRenderer.MeasureText(
            ClipboardBusyMessage,
            _statusLabel.Font,
            Size.Empty,
            TextFormatFlags.NoPadding);
        var statusHeight = Math.Max(
            _statusLabel.GetPreferredSize(Size.Empty).Height,
            statusFontSize.Height + _statusLabel.Padding.Vertical);
        var statusWidth = statusFontSize.Width + _statusLabel.Padding.Horizontal;
        _statusLabel.MinimumSize = new Size(0, statusHeight);

        var minimumClientWidth = Padding.Horizontal + Math.Max(statusWidth, Math.Max(preferredGridSize.Width, contentGridWidth));
        var minimumClientHeight = Padding.Vertical
            + Math.Max(preferredGridSize.Height, contentGridHeight)
            + statusHeight;

        ClientSize = new Size(minimumClientWidth, minimumClientHeight);
        MinimumSize = Size;
    }

    private Size GetGridBorderSize() => _characterGrid.BorderStyle switch
    {
        BorderStyle.None => Size.Empty,
        BorderStyle.Fixed3D => new Size(SystemInformation.Border3DSize.Width * 2, SystemInformation.Border3DSize.Height * 2),
        _ => new Size(SystemInformation.BorderSize.Width * 2, SystemInformation.BorderSize.Height * 2)
    };

    private void OnCellMouseDown(object? sender, DataGridViewCellMouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right || e.RowIndex < 0 || e.ColumnIndex < 0)
        {
            return;
        }

        SelectRow(e.RowIndex);
        CopyCharacter(_characterGrid.Rows[e.RowIndex]);
    }

    private void OnGridKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.C)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            CopySelectedCharacter();
        }
    }

    private void SelectRow(int rowIndex)
    {
        _characterGrid.ClearSelection();
        var row = _characterGrid.Rows[rowIndex];
        row.Selected = true;
        _characterGrid.CurrentCell = row.Cells[CharacterColumnName];
    }

    private void CopySelectedCharacter()
    {
        if (_characterGrid.SelectedRows.Count == 0)
        {
            return;
        }

        CopyCharacter(_characterGrid.SelectedRows[0]);
    }

    private void CopyCharacter(DataGridViewRow row)
    {
        if (row.Cells[CharacterColumnName].Value is not string character || character.Length == 0)
        {
            return;
        }

        try
        {
            Clipboard.SetText(character);
            ShowStatus($"Copied: {character}");
        }
        catch (ExternalException exception)
        {
            AppLogger.TryLogException("Copying a reference character to the clipboard", exception);
            ShowStatus(ClipboardBusyMessage);
        }
    }

    private void ShowStatus(string message)
    {
        _statusLabel.Text = message;
        _statusTimer.Stop();
        _statusTimer.Start();
    }
}
