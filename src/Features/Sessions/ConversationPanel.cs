namespace opencodesessionlauncher;

internal sealed class ConversationPanel : UserControl
{
    private readonly Label _sessionHeader;
    private readonly CheckBox _hideToolsToggle;
    private readonly CheckBox _hideReasoningToggle;
    private readonly CheckBox _hideSystemToggle;
    private readonly RichTextBox _conversationView;
    private readonly Font _boldConversationFont;
    private readonly ToolTip _titleToolTip;

    private SessionSummary? _currentSession;
    private IReadOnlyList<ConversationEntry> _currentEntries = [];

    public ConversationPanel()
    {
        BackColor = LauncherTheme.WindowBackground;

        _sessionHeader = CreateSessionHeader();
        _hideToolsToggle = CreateFilterToggle(
            "HideToolsToggle",
            "Hide tools");
        _hideReasoningToggle = CreateFilterToggle(
            "HideReasoningToggle",
            "Hide reasoning");
        _hideSystemToggle = CreateFilterToggle(
            "HideSystemToggle",
            "Hide system");

        _conversationView = new RichTextBox
        {
            Name = "ConversationView",
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = LauncherTheme.WindowBackground,
            ForeColor = LauncherTheme.PrimaryText,
            Font = new Font("Consolas", 10F),
            DetectUrls = false,
            HideSelection = false,
            WordWrap = true,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            TabStop = true
        };
        _boldConversationFont = new Font(
            _conversationView.Font,
            FontStyle.Bold);
        _titleToolTip = new ToolTip();

        var toolbar = CreateToolbar();

        Controls.Add(_conversationView);
        Controls.Add(toolbar);

        _hideToolsToggle.CheckedChanged += HandleFilterChanged;
        _hideReasoningToggle.CheckedChanged += HandleFilterChanged;
        _hideSystemToggle.CheckedChanged += HandleFilterChanged;

        UpdateToggleStyle(_hideToolsToggle);
        UpdateToggleStyle(_hideReasoningToggle);
        UpdateToggleStyle(_hideSystemToggle);

        Clear();
    }

    public void Clear()
    {
        _currentSession = null;
        _currentEntries = [];
        _sessionHeader.Text = string.Empty;
        _titleToolTip.SetToolTip(_sessionHeader, null);
        _conversationView.Clear();
    }

    public void ShowLoading(SessionSummary session)
    {
        _currentSession = session;
        _currentEntries = [];
        SetSessionHeader(session);
        RenderMessage("Loading conversation from the workspace copy…");
    }

    public void ShowConversation(
        SessionSummary session,
        IReadOnlyList<ConversationEntry> entries)
    {
        _currentSession = session;
        _currentEntries = entries;
        SetSessionHeader(session);
        RenderConversation();
    }

    public void ShowError(string message)
    {
        _currentSession = null;
        _currentEntries = [];
        _sessionHeader.Text = "Conversation";
        _titleToolTip.SetToolTip(_sessionHeader, null);
        RenderMessage(message, Color.IndianRed);
    }

    public void ShowMessage(
        string message,
        Color? color = null)
    {
        _currentSession = null;
        _currentEntries = [];
        _sessionHeader.Text = "Conversation";
        _titleToolTip.SetToolTip(_sessionHeader, null);
        RenderMessage(
            message,
            color ?? LauncherTheme.SecondaryText);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleToolTip.Dispose();
            _boldConversationFont.Dispose();
        }

        base.Dispose(disposing);
    }

    private TableLayoutPanel CreateToolbar()
    {
        var toolbar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 48,
            Padding = new Padding(8, 7, 8, 7),
            BackColor = LauncherTheme.PanelBackground,
            ColumnCount = 4,
            RowCount = 1
        };
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 94F));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120F));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 102F));
        toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        toolbar.Controls.Add(_sessionHeader, 0, 0);
        toolbar.Controls.Add(_hideToolsToggle, 1, 0);
        toolbar.Controls.Add(_hideReasoningToggle, 2, 0);
        toolbar.Controls.Add(_hideSystemToggle, 3, 0);
        return toolbar;
    }

    private void HandleFilterChanged(object? sender, EventArgs e)
    {
        if (sender is CheckBox toggle)
        {
            UpdateToggleStyle(toggle);
        }

        if (_currentSession is not null)
        {
            RenderConversation();
        }
    }

    private void RenderConversation()
    {
        _conversationView.Clear();

        var visibleEntries = _currentEntries
            .Where(IsVisible)
            .ToArray();

        if (visibleEntries.Length == 0)
        {
            var message = _currentEntries.Count == 0
                ? "This session has no conversation messages in the current snapshot."
                : "No conversation messages match the current visibility filters.";

            AppendText(
                message,
                LauncherTheme.SecondaryText,
                FontStyle.Regular);
            return;
        }

        foreach (var entry in visibleEntries)
        {
            var (label, color) = DescribeKind(entry.Kind);
            AppendText(
                $"{entry.CreatedAt:yyyy-MM-dd HH:mm:ss}  {label}\n",
                color,
                FontStyle.Bold);
            AppendText(
                entry.Text + "\n\n",
                EntryTextColor(entry.Kind),
                FontStyle.Regular);
        }

        _conversationView.SelectionStart = 0;
        _conversationView.SelectionLength = 0;
        _conversationView.ScrollToCaret();
    }

    private bool IsVisible(ConversationEntry entry)
    {
        return entry.Kind switch
        {
            ConversationEntryKind.Tool => !_hideToolsToggle.Checked,
            ConversationEntryKind.Reasoning => !_hideReasoningToggle.Checked,
            ConversationEntryKind.System => !_hideSystemToggle.Checked,
            _ => true
        };
    }

    private void SetSessionHeader(SessionSummary session)
    {
        var title = $"{session.Title}  ·  {session.Id}";
        _sessionHeader.Text = title;
        _titleToolTip.SetToolTip(_sessionHeader, title);
    }

    private void RenderMessage(
        string message,
        Color? color = null)
    {
        _conversationView.Clear();
        AppendText(
            message,
            color ?? LauncherTheme.SecondaryText,
            FontStyle.Regular);
    }

    private void AppendText(
        string text,
        Color color,
        FontStyle style)
    {
        _conversationView.SelectionStart = _conversationView.TextLength;
        _conversationView.SelectionLength = 0;
        _conversationView.SelectionColor = color;
        _conversationView.SelectionFont = style.HasFlag(FontStyle.Bold)
            ? _boldConversationFont
            : _conversationView.Font;
        _conversationView.AppendText(text);
    }

    private static Label CreateSessionHeader()
    {
        return new Label
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(6, 0, 8, 0),
            Margin = Padding.Empty,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            BackColor = LauncherTheme.PanelBackground,
            ForeColor = LauncherTheme.PrimaryText,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            Text = "Conversation"
        };
    }

    private static CheckBox CreateFilterToggle(
        string name,
        string text)
    {
        var toggle = new CheckBox
        {
            Name = name,
            Dock = DockStyle.Fill,
            Margin = new Padding(4, 0, 0, 0),
            Appearance = Appearance.Button,
            AutoCheck = true,
            Checked = true,
            Text = text,
            TextAlign = ContentAlignment.MiddleCenter,
            FlatStyle = FlatStyle.Flat,
            BackColor = LauncherTheme.RaisedBackground,
            ForeColor = LauncherTheme.PrimaryText,
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        toggle.FlatAppearance.BorderColor = LauncherTheme.Border;
        toggle.FlatAppearance.CheckedBackColor = LauncherTheme.Accent;
        toggle.FlatAppearance.MouseOverBackColor = LauncherTheme.Selection;
        return toggle;
    }

    private static void UpdateToggleStyle(CheckBox toggle)
    {
        toggle.BackColor = toggle.Checked
            ? LauncherTheme.Accent
            : LauncherTheme.RaisedBackground;
        toggle.ForeColor = toggle.Checked
            ? Color.Black
            : LauncherTheme.PrimaryText;
    }

    private static (string Label, Color Color) DescribeKind(
        ConversationEntryKind kind)
    {
        return kind switch
        {
            ConversationEntryKind.User => ("USER", LauncherTheme.Accent),
            ConversationEntryKind.Assistant => ("ASSISTANT", Color.White),
            ConversationEntryKind.Reasoning => ("REASONING", LauncherTheme.Reasoning),
            ConversationEntryKind.Tool => ("TOOL", LauncherTheme.Tool),
            _ => ("SYSTEM", LauncherTheme.System)
        };
    }

    private static Color EntryTextColor(ConversationEntryKind kind)
    {
        return kind switch
        {
            ConversationEntryKind.Reasoning => LauncherTheme.Reasoning,
            ConversationEntryKind.System => LauncherTheme.SecondaryText,
            _ => LauncherTheme.PrimaryText
        };
    }
}
