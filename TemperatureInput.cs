namespace TempOverlay;

internal sealed class TemperatureInput : UserControl
{
    private static readonly Color CBg = Color.FromArgb(18, 18, 18);
    private static readonly Color CBorder = Color.FromArgb(58, 58, 58);
    private static readonly Color CAccent = Color.FromArgb(0, 120, 255);
    private static readonly Color CText = Color.FromArgb(236, 236, 236);
    private static readonly Color CMuted = Color.FromArgb(160, 160, 160);
    private static readonly Color CInput = Color.FromArgb(38, 38, 38);
    private static readonly Color CInputHover = Color.FromArgb(52, 52, 52);

    private readonly Font _valueFont = AppFonts.UiText(11f, FontStyle.Bold);
    private readonly Font _unitFont = AppFonts.UiText(8.5f, FontStyle.Bold);
    private readonly Font _buttonFont = AppFonts.UiText(11f, FontStyle.Bold);
    private readonly TextBox _textBox;
    private readonly Label _unitLabel;
    private readonly Button _decrementButton;
    private readonly Button _incrementButton;

    private int _minimum;
    private int _maximum = 150;
    private int _value;

    public event EventHandler? ValueChanged;

    public TemperatureInput()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint,
            true);

        Size = new Size(184, 34);
        MinimumSize = new Size(160, 34);
        BackColor = CBg;
        TabStop = true;

        _textBox = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = CInput,
            ForeColor = CText,
            Font = _valueFont,
            TextAlign = HorizontalAlignment.Center,
            MaxLength = 3,
        };
        _textBox.KeyPress += (_, e) =>
        {
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
                e.Handled = true;
        };
        _textBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                CommitText();
                e.SuppressKeyPress = true;
            }
        };
        _textBox.Leave += (_, _) => CommitText();

        _unitLabel = new Label
        {
            Text = "C",
            BackColor = CInput,
            ForeColor = CMuted,
            Font = _unitFont,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleCenter,
            UseCompatibleTextRendering = false,
        };

        _decrementButton = IconButton("-");
        _decrementButton.TabStop = false;
        _decrementButton.Click += (_, _) => Value--;

        _incrementButton = IconButton("+");
        _incrementButton.TabStop = false;
        _incrementButton.Click += (_, _) => Value++;

        Controls.AddRange([_textBox, _unitLabel, _decrementButton, _incrementButton]);
        RefreshText();
        LayoutChildren();
    }

    public int Minimum
    {
        get => _minimum;
        set
        {
            _minimum = Math.Min(value, _maximum);
            Value = _value;
        }
    }

    public int Maximum
    {
        get => _maximum;
        set
        {
            _maximum = Math.Max(value, _minimum);
            Value = _value;
        }
    }

    public int Value
    {
        get => _value;
        set
        {
            var next = Math.Clamp(value, _minimum, _maximum);
            if (_value == next)
            {
                RefreshText();
                return;
            }

            _value = next;
            RefreshText();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    internal void CommitText()
    {
        if (int.TryParse(_textBox.Text, out var parsed))
            Value = parsed;
        else
            RefreshText();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        LayoutChildren();
        Invalidate();
    }

    protected override void OnEnter(EventArgs e)
    {
        base.OnEnter(e);
        _textBox.Focus();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        using var inputBrush = new SolidBrush(CInput);
        using var borderPen = new Pen(CBorder);

        e.Graphics.Clear(BackColor);

        var valueRect = ValueBounds;
        e.Graphics.FillRectangle(inputBrush, valueRect);
        e.Graphics.DrawRectangle(borderPen, valueRect.X, valueRect.Y, valueRect.Width - 1, valueRect.Height - 1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _valueFont.Dispose();
            _unitFont.Dispose();
            _buttonFont.Dispose();
        }

        base.Dispose(disposing);
    }

    private void LayoutChildren()
    {
        if (_textBox == null || _unitLabel == null || _decrementButton == null || _incrementButton == null)
            return;

        var valueRect = ValueBounds;
        var buttonSize = Height;
        var buttonGap = 6;

        _textBox.Bounds = new Rectangle(valueRect.X + 10, valueRect.Y + 8, valueRect.Width - 42, 18);
        _unitLabel.Bounds = new Rectangle(valueRect.Right - 32, valueRect.Y + 1, 26, valueRect.Height - 2);
        _decrementButton.Bounds = new Rectangle(valueRect.Right + buttonGap, 0, buttonSize, Height);
        _incrementButton.Bounds = new Rectangle(valueRect.Right + buttonGap + buttonSize + 4, 0, buttonSize, Height);
    }

    private Rectangle ValueBounds
    {
        get
        {
            var buttonArea = (Height * 2) + 10;
            return new Rectangle(0, 0, Math.Max(80, Width - buttonArea), Height);
        }
    }

    private Button IconButton(string text)
    {
        var button = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            Font = _buttonFont,
            ForeColor = CText,
            BackColor = CInput,
            Cursor = Cursors.Hand,
            TextAlign = ContentAlignment.MiddleCenter,
            UseCompatibleTextRendering = false,
        };
        button.FlatAppearance.BorderColor = CBorder;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.MouseOverBackColor = CInputHover;
        button.FlatAppearance.MouseDownBackColor = CAccent;
        return button;
    }

    private void RefreshText()
    {
        var nextText = _value.ToString();
        if (_textBox.Text == nextText)
            return;

        _textBox.Text = nextText;
    }
}
