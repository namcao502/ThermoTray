using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace TempOverlay;

internal sealed class StyledDropDown : Control
{
    private const int ChevronColumnWidth = 28;
    private const int TextPadding = 12;
    private const int ItemHeight = 28;
    private const int MaxVisibleItems = 8;

    private readonly List<string> _items = new();
    private string? _selectedItem;
    private bool _hovered;
    private bool _popupOpen;
    private bool _suppressNextOpen;
    private ToolStripDropDown? _popup;
    private ListBox? _popupList;

    internal event EventHandler? SelectedItemChanged;

    internal StyledDropDown()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint,
            true);

        TabStop = true;
        Cursor = Cursors.Hand;
        BackColor = SettingsLayout.Input;
        ForeColor = SettingsLayout.Text;
    }

    internal IReadOnlyList<string> Items => _items;

    internal void AddItem(string text) => _items.Add(text);

    internal string? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (_selectedItem == value) return;
            _selectedItem = value;
            Invalidate();
            SelectedItemChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var bg = _popupOpen ? SettingsLayout.InputHover
               : _hovered ? SettingsLayout.InputHover
               : SettingsLayout.Input;
        var borderColor = _popupOpen || Focused ? SettingsLayout.Accent : SettingsLayout.Border;

        using var bgBrush = new SolidBrush(bg);
        using var borderPen = new Pen(borderColor);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        g.FillRectangle(bgBrush, rect);
        g.DrawRectangle(borderPen, rect);

        var textRect = new Rectangle(
            TextPadding,
            0,
            Math.Max(0, Width - TextPadding - ChevronColumnWidth),
            Height);
        TextRenderer.DrawText(
            g,
            _selectedItem ?? string.Empty,
            Font,
            textRect,
            SettingsLayout.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        DrawChevron(
            g,
            new Rectangle(Width - ChevronColumnWidth, 0, ChevronColumnWidth, Height),
            SettingsLayout.Muted,
            pointingUp: _popupOpen);
    }

    private static void DrawChevron(Graphics g, Rectangle bounds, Color color, bool pointingUp)
    {
        int cx = bounds.X + bounds.Width / 2;
        int cy = bounds.Y + bounds.Height / 2;
        const int halfWidth = 4;
        const int halfHeight = 2;

        using var pen = new Pen(color, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        if (pointingUp)
        {
            g.DrawLine(pen, cx - halfWidth, cy + halfHeight, cx, cy - halfHeight);
            g.DrawLine(pen, cx, cy - halfHeight, cx + halfWidth, cy + halfHeight);
        }
        else
        {
            g.DrawLine(pen, cx - halfWidth, cy - halfHeight, cx, cy + halfHeight);
            g.DrawLine(pen, cx, cy + halfHeight, cx + halfWidth, cy - halfHeight);
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;

        Focus();

        if (_suppressNextOpen)
        {
            _suppressNextOpen = false;
            return;
        }

        if (_popupOpen)
            ClosePopup();
        else
            OpenPopup();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Space or Keys.Enter or Keys.Down or Keys.F4)
        {
            if (!_popupOpen) OpenPopup();
            e.SuppressKeyPress = true;
        }
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Down or Keys.Up or Keys.Enter or Keys.Space || base.IsInputKey(keyData);

    private void OpenPopup()
    {
        if (_items.Count == 0) return;

        _popupList = new ListBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = SettingsLayout.Input,
            ForeColor = SettingsLayout.Text,
            Font = Font,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = ItemHeight,
            IntegralHeight = false,
            Width = Math.Max(Width - 2, 0),
        };

        foreach (var item in _items)
            _popupList.Items.Add(item);

        if (_selectedItem != null)
            _popupList.SelectedItem = _selectedItem;
        else if (_popupList.Items.Count > 0)
            _popupList.SelectedIndex = 0;

        int visibleItems = Math.Min(_items.Count, MaxVisibleItems);
        _popupList.Height = visibleItems * ItemHeight;

        _popupList.DrawItem += PopupList_DrawItem;
        _popupList.MouseMove += PopupList_MouseMove;
        _popupList.MouseClick += PopupList_MouseClick;
        _popupList.KeyDown += PopupList_KeyDown;

        var host = new ToolStripControlHost(_popupList)
        {
            AutoSize = false,
            Padding = Padding.Empty,
            Margin = Padding.Empty,
            Size = _popupList.Size,
        };

        _popup = new ToolStripDropDown
        {
            AutoSize = false,
            Padding = new Padding(1),
            Margin = Padding.Empty,
            BackColor = SettingsLayout.Border,
            DropShadowEnabled = true,
            Renderer = new BorderlessRenderer(),
            Size = new Size(Width, _popupList.Height + 2),
        };
        _popup.Items.Add(host);

        _popup.Closing += Popup_Closing;
        _popup.Closed += Popup_Closed;

        _popupOpen = true;
        Invalidate();
        _popup.Show(this, new Point(0, Height));

        _popupList.Focus();
    }

    private void PopupList_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || _popupList == null) return;

        var text = _popupList.Items[e.Index].ToString() ?? string.Empty;
        var selected = (e.State & DrawItemState.Selected) != 0;
        var current = string.Equals(text, _selectedItem, StringComparison.Ordinal);

        Color bg;
        if (selected) bg = SettingsLayout.Accent;
        else if (current) bg = SettingsLayout.InputHover;
        else bg = SettingsLayout.Input;

        using var bgBrush = new SolidBrush(bg);
        e.Graphics.FillRectangle(bgBrush, e.Bounds);

        var textColor = selected ? Color.White : SettingsLayout.Text;
        var textRect = new Rectangle(
            e.Bounds.X + TextPadding,
            e.Bounds.Y,
            Math.Max(0, e.Bounds.Width - TextPadding - 4),
            e.Bounds.Height);

        TextRenderer.DrawText(
            e.Graphics,
            text,
            Font,
            textRect,
            textColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private void PopupList_MouseMove(object? sender, MouseEventArgs e)
    {
        if (_popupList == null) return;
        var index = _popupList.IndexFromPoint(e.Location);
        if (index >= 0 && index != _popupList.SelectedIndex)
            _popupList.SelectedIndex = index;
    }

    private void PopupList_MouseClick(object? sender, MouseEventArgs e)
    {
        if (_popupList?.SelectedItem is string text)
            SelectedItem = text;
        ClosePopup();
    }

    private void PopupList_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter && _popupList?.SelectedItem is string text)
        {
            SelectedItem = text;
            ClosePopup();
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
        else if (e.KeyCode == Keys.Escape)
        {
            ClosePopup();
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
    }

    private void Popup_Closing(object? sender, ToolStripDropDownClosingEventArgs e)
    {
        if (e.CloseReason != ToolStripDropDownCloseReason.AppFocusChange) return;

        var screenPoint = Cursor.Position;
        var localPoint = PointToClient(screenPoint);
        if (ClientRectangle.Contains(localPoint))
            _suppressNextOpen = true;
    }

    private void Popup_Closed(object? sender, ToolStripDropDownClosedEventArgs e)
    {
        _popupOpen = false;
        Invalidate();
    }

    private void ClosePopup()
    {
        if (_popup == null) return;
        _popup.Close();
        DisposePopup();
    }

    private void DisposePopup()
    {
        if (_popupList != null)
        {
            _popupList.DrawItem -= PopupList_DrawItem;
            _popupList.MouseMove -= PopupList_MouseMove;
            _popupList.MouseClick -= PopupList_MouseClick;
            _popupList.KeyDown -= PopupList_KeyDown;
            _popupList.Dispose();
            _popupList = null;
        }

        if (_popup != null)
        {
            _popup.Closing -= Popup_Closing;
            _popup.Closed -= Popup_Closed;
            _popup.Dispose();
            _popup = null;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            DisposePopup();
        base.Dispose(disposing);
    }

    private sealed class BorderlessRenderer : ToolStripRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using var brush = new SolidBrush(e.ToolStrip.BackColor);
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
        }
    }
}
