namespace opencodesessionlauncher;

/// <summary>
/// Right-pane owner. Shows exactly one of: blank CTA, loading message, error or
/// informational message, or the bubble transcript. It decides <em>how</em> a
/// conversation renders; the window decides <em>when</em> one loads.
/// </summary>
internal sealed class ConversationPanel : UserControl
{
    private const string LoadingMessage = "Loading conversation …";

    private readonly Label _sessionHeader;
    private readonly CheckBox _hideToolsToggle;
    private readonly CheckBox _hideReasoningToggle;
    private readonly CheckBox _hideSystemToggle;
    private readonly ConversationTranscriptView _transcript;
    private readonly ConversationEmptyState _emptyState;
    private readonly Label _statusLabel;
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

        _transcript = new ConversationTranscriptView
        {
            Name = "ConversationTranscript",
            Dock = DockStyle.Fill
        };
        _emptyState = new ConversationEmptyState
        {
            Name = "ConversationEmptyState",
            Dock = DockStyle.Fill
        };
        _statusLabel = CreateStatusLabel();
        _titleToolTip = new ToolTip();

        var toolbar = CreateToolbar();

        Controls.Add(_transcript);
        Controls.Add(_emptyState);
        Controls.Add(_statusLabel);
        Controls.Add(toolbar);

        _hideToolsToggle.CheckedChanged += HandleFilterChanged;
        _hideReasoningToggle.CheckedChanged += HandleFilterChanged;
        _hideSystemToggle.CheckedChanged += HandleFilterChanged;
        _emptyState.OpenRequested += (_, _) =>
            ConversationOpenRequested?.Invoke(this, EventArgs.Empty);

        UpdateToggleStyle(_hideToolsToggle);
        UpdateToggleStyle(_hideReasoningToggle);
        UpdateToggleStyle(_hideSystemToggle);

        Clear();
    }

    /// <summary>Raised when the blank-state button asks to open the selection.</summary>
    public event EventHandler? ConversationOpenRequested;

    public void Clear()
    {
        _currentSession = null;
        _currentEntries = [];
        ShowEmptyState(null);
    }

    public void ShowEmptyState(SessionSummary? session)
    {
        if (session is null)
        {
            _sessionHeader.Text = string.Empty;
            _titleToolTip.SetToolTip(_sessionHeader, null);
        }
        else
        {
            SetSessionHeader(session);
        }

        _emptyState.SetOpenEnabled(session is not null);
        ShowState(_emptyState);
    }

    public void ShowLoading(SessionSummary session)
    {
        _currentSession = session;
        _currentEntries = [];
        SetSessionHeader(session);
        ShowStatusMessage(LoadingMessage, LauncherTheme.SecondaryText);
    }

    public void ShowConversation(
        SessionSummary session,
        IReadOnlyList<ConversationEntry> entries)
    {
        _currentSession = session;
        _currentEntries = entries;
        SetSessionHeader(session);
        RenderTranscript();
    }

    public void ShowError(string message)
    {
        _currentSession = null;
        _currentEntries = [];
        _sessionHeader.Text = "Conversation";
        _titleToolTip.SetToolTip(_sessionHeader, null);
        ShowStatusMessage(message, Color.IndianRed);
    }

    public void ShowMessage(
        string message,
        Color? color = null)
    {
        _currentSession = null;
        _currentEntries = [];
        _sessionHeader.Text = "Conversation";
        _titleToolTip.SetToolTip(_sessionHeader, null);
        ShowStatusMessage(message, color ?? LauncherTheme.SecondaryText);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleToolTip.Dispose();
        }

        base.Dispose(disposing);
    }

    private void RenderTranscript()
    {
        var visibleEntries = _currentEntries
            .Where(IsVisible)
            .ToArray();

        if (visibleEntries.Length == 0)
        {
            // Keep the filter toggles live here: a session whose only messages
            // are tools/reasoning/system can be revealed by unchecking a toggle.
            var message = _currentEntries.Count == 0
                ? "This session has no conversation messages in the current snapshot."
                : "No conversation messages match the current visibility filters.";

            _statusLabel.ForeColor = LauncherTheme.SecondaryText;
            _statusLabel.Text = message;
            _transcript.Visible = false;
            _emptyState.Visible = false;
            _statusLabel.Visible = true;
            _statusLabel.BringToFront();
            return;
        }

        _transcript.SetEntries(visibleEntries);
        ShowState(_transcript);
        _transcript.OpenAtBottom();
    }

    private void ShowState(Control activeState)
    {
        _transcript.Visible = ReferenceEquals(activeState, _transcript);
        _emptyState.Visible = ReferenceEquals(activeState, _emptyState);
        _statusLabel.Visible = ReferenceEquals(activeState, _statusLabel);
        activeState.BringToFront();
    }

    private void ShowStatusMessage(string message, Color color)
    {
        _statusLabel.ForeColor = color;
        _statusLabel.Text = message;
        ShowState(_statusLabel);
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

    private void HandleFilterChanged(object? sender, EventArgs e)
    {
        if (sender is CheckBox toggle)
        {
            UpdateToggleStyle(toggle);
        }

        if (_currentEntries.Count > 0)
        {
            RenderTranscript();
        }
    }

    private void SetSessionHeader(SessionSummary session)
    {
        var title = $"{session.Title}  ·  {session.Id}";
        _sessionHeader.Text = title;
        _titleToolTip.SetToolTip(_sessionHeader, title);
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

    private static Label CreateStatusLabel()
    {
        return new Label
        {
            Name = "ConversationStatusLabel",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            AutoSize = false,
            ForeColor = LauncherTheme.SecondaryText,
            BackColor = LauncherTheme.WindowBackground,
            Font = new Font("Segoe UI", 10F),
            Padding = new Padding(24)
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
}
