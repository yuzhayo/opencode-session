using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text;

namespace opencodesessionlauncher;

/// <summary>
/// One conversation message drawn as a rounded chat bubble. Owner-drawn so the
/// dark theme applies without a native text control per message.
/// </summary>
internal sealed class ConversationBubble : Control
{
    private const int CornerRadius = 10;
    private const int HorizontalPadding = 12;
    private const int VerticalPadding = 9;
    private const int HeaderBodyGap = 5;

    // A single token longer than this is broken for display only, so JSON/code
    // bodies cannot overflow the bubble horizontally.
    private const int MaximumTokenRun = 60;

    private const TextFormatFlags HeaderFlags =
        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

    private const TextFormatFlags BodyFlags =
        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;

    private readonly ContextMenuStrip _menu;
    private readonly Font _headerFont;
    private readonly Font _bodyFont;

    private ConversationEntryKind _kind = ConversationEntryKind.Assistant;
    private string _headerText = string.Empty;
    private string _rawBodyText = string.Empty;
    private string _displayBodyText = string.Empty;
    private int _headerLineHeight;

    public ConversationBubble()
    {
        SetStyle(
            ControlStyles.UserPaint
                | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.Selectable,
            true);

        TabStop = false;
        BackColor = LauncherTheme.WindowBackground;

        _headerFont = new Font("Segoe UI", 8F, FontStyle.Bold);
        _bodyFont = new Font("Consolas", 9.5F);

        _menu = new ContextMenuStrip();
        var copyItem = new ToolStripMenuItem
        {
            Name = "CopyMessageTextMenuItem",
            Text = "Copy message text"
        };
        copyItem.Click += (_, _) => CopyBodyText();
        _menu.Items.Add(copyItem);
        LauncherTheme.ApplyDarkMenu(_menu);
        ContextMenuStrip = _menu;
    }

    /// <summary>True when the bubble hugs the right edge (user messages).</summary>
    public bool AlignRight { get; private set; }

    public void Configure(
        ConversationEntryKind kind,
        string headerText,
        string bodyText,
        int maximumWidth,
        bool alignRight)
    {
        _kind = kind;
        _headerText = headerText;
        _rawBodyText = bodyText;
        _displayBodyText = BreakLongTokens(bodyText, MaximumTokenRun);
        AlignRight = alignRight;

        // Expose the message to assistive tools; owner-drawn text is otherwise
        // invisible to accessibility and to UI automation.
        AccessibleRole = AccessibleRole.StaticText;
        AccessibleName = headerText;
        Text = headerText;

        ApplyMaximumWidth(maximumWidth);
    }

    /// <summary>
    /// Re-wraps the bubble for a new viewport width without rebuilding content.
    /// </summary>
    public void ApplyMaximumWidth(int maximumWidth)
    {
        var availableBodyWidth = Math.Max(60, maximumWidth - (HorizontalPadding * 2));

        var headerSize = TextRenderer.MeasureText(
            _headerText,
            _headerFont,
            new Size(int.MaxValue, int.MaxValue),
            HeaderFlags);
        _headerLineHeight = headerSize.Height;

        var naturalBody = TextRenderer.MeasureText(
            _displayBodyText,
            _bodyFont,
            new Size(int.MaxValue, int.MaxValue),
            HeaderFlags);

        var contentWidth = Math.Clamp(
            Math.Max(naturalBody.Width, headerSize.Width),
            60,
            availableBodyWidth);

        var bodyHeight = TextRenderer.MeasureText(
            _displayBodyText,
            _bodyFont,
            new Size(contentWidth, int.MaxValue),
            BodyFlags).Height;

        Size = new Size(
            contentWidth + (HorizontalPadding * 2),
            (VerticalPadding * 2) + _headerLineHeight + HeaderBodyGap + bodyHeight);

        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var (background, border, headerColor) = BubbleColors(_kind);
        var bounds = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));

        using var path = CreateRoundedPath(bounds, CornerRadius);
        using (var backgroundBrush = new SolidBrush(background))
        {
            graphics.FillPath(backgroundBrush, path);
        }

        using (var borderPen = new Pen(border))
        {
            graphics.DrawPath(borderPen, path);
        }

        var headerRect = new Rectangle(
            HorizontalPadding,
            VerticalPadding,
            Math.Max(1, Width - (HorizontalPadding * 2)),
            _headerLineHeight);
        TextRenderer.DrawText(
            graphics,
            _headerText,
            _headerFont,
            headerRect,
            headerColor,
            HeaderFlags);

        var bodyTop = VerticalPadding + _headerLineHeight + HeaderBodyGap;
        var bodyRect = new Rectangle(
            HorizontalPadding,
            bodyTop,
            Math.Max(1, Width - (HorizontalPadding * 2)),
            Math.Max(1, Height - bodyTop - VerticalPadding));
        TextRenderer.DrawText(
            graphics,
            _displayBodyText,
            _bodyFont,
            bodyRect,
            LauncherTheme.PrimaryText,
            BodyFlags);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _headerFont.Dispose();
            _bodyFont.Dispose();
            _menu.Dispose();
        }

        base.Dispose(disposing);
    }

    private void CopyBodyText()
    {
        if (_rawBodyText.Length == 0)
        {
            return;
        }

        try
        {
            Clipboard.SetText(_rawBodyText);
        }
        catch (ExternalException)
        {
            // The clipboard can be locked by another process; copying is best
            // effort and must never throw out of the bubble.
        }
    }

    private static (Color Background, Color Border, Color Header) BubbleColors(
        ConversationEntryKind kind)
    {
        return kind switch
        {
            ConversationEntryKind.User => (
                LauncherTheme.BubbleUserBackground,
                LauncherTheme.BubbleUserBorder,
                LauncherTheme.Accent),
            ConversationEntryKind.Assistant => (
                LauncherTheme.BubbleAssistantBackground,
                LauncherTheme.BubbleAssistantBorder,
                Color.White),
            ConversationEntryKind.Tool => (
                LauncherTheme.BubbleToolBackground,
                LauncherTheme.BubbleToolBorder,
                LauncherTheme.Tool),
            ConversationEntryKind.Reasoning => (
                LauncherTheme.BubbleReasoningBackground,
                LauncherTheme.BubbleReasoningBorder,
                LauncherTheme.Reasoning),
            _ => (
                LauncherTheme.BubbleSystemBackground,
                LauncherTheme.BubbleSystemBorder,
                LauncherTheme.System)
        };
    }

    private static string BreakLongTokens(string text, int maximumRun)
    {
        if (string.IsNullOrEmpty(text)
            || !HasLongToken(text, maximumRun))
        {
            return text;
        }

        var builder = new StringBuilder(text.Length + (text.Length / 8));
        var run = 0;

        foreach (var character in text)
        {
            if (char.IsWhiteSpace(character))
            {
                run = 0;
                builder.Append(character);
                continue;
            }

            if (run >= maximumRun)
            {
                builder.Append('\n');
                run = 0;
            }

            builder.Append(character);
            run++;
        }

        return builder.ToString();
    }

    private static bool HasLongToken(string text, int maximumRun)
    {
        var run = 0;

        foreach (var character in text)
        {
            run = char.IsWhiteSpace(character) ? 0 : run + 1;
            if (run > maximumRun)
            {
                return true;
            }
        }

        return false;
    }

    private static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        var diameter = radius * 2;

        if (diameter > bounds.Width)
        {
            diameter = bounds.Width;
        }

        if (diameter > bounds.Height)
        {
            diameter = bounds.Height;
        }

        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}
