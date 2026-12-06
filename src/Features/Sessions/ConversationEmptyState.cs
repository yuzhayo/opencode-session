namespace opencodesessionlauncher;

/// <summary>
/// Blank right-pane state: a centred call-to-action that opens the selected
/// session's conversation. The button is disabled until a row is selected.
/// </summary>
internal sealed class ConversationEmptyState : UserControl
{
    private readonly Button _openButton;
    private readonly Label _hint;

    public ConversationEmptyState()
    {
        BackColor = LauncherTheme.WindowBackground;

        _openButton = new Button
        {
            Name = "OpenConversationButton",
            Text = "OPEN CONVERSATION",
            AutoSize = false,
            Size = new Size(240, 46),
            FlatStyle = FlatStyle.Flat,
            BackColor = LauncherTheme.RaisedBackground,
            ForeColor = LauncherTheme.SecondaryText,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 0, 16),
            Enabled = false,
            UseVisualStyleBackColor = false,
            TabStop = true
        };
        _openButton.FlatAppearance.BorderColor = LauncherTheme.Border;
        _openButton.FlatAppearance.BorderSize = 1;
        _openButton.FlatAppearance.MouseOverBackColor = LauncherTheme.Selection;
        _openButton.Click += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);

        _hint = new Label
        {
            Name = "OpenConversationHint",
            Text = "Select a session to open its conversation.",
            AutoSize = true,
            ForeColor = LauncherTheme.SecondaryText,
            Font = new Font("Segoe UI", 9F)
        };

        var stack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Anchor = AnchorStyles.None,
            BackColor = LauncherTheme.WindowBackground
        };
        stack.Controls.Add(_openButton);
        stack.Controls.Add(_hint);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = LauncherTheme.WindowBackground
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        layout.Controls.Add(stack, 0, 1);

        Controls.Add(layout);
    }

    public event EventHandler? OpenRequested;

    public void SetOpenEnabled(bool enabled)
    {
        _openButton.Enabled = enabled;
        _openButton.BackColor = enabled
            ? LauncherTheme.Accent
            : LauncherTheme.RaisedBackground;
        _openButton.ForeColor = enabled
            ? Color.Black
            : LauncherTheme.SecondaryText;
        _hint.Text = enabled
            ? "Open the selected session's conversation."
            : "Select a session to open its conversation.";
    }
}
