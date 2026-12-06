namespace opencodesessionlauncher;

/// <summary>
/// Scrollable, bottom-anchored stack of conversation bubbles. Owns the bubble
/// controls and their layout; <see cref="ConversationPanel"/> owns the states.
/// </summary>
internal sealed class ConversationTranscriptView : FlowLayoutPanel
{
    private const double MaximumBubbleWidthRatio = 0.72;
    private const int MinimumBubbleWidth = 200;
    private const int BubbleVerticalSpacing = 8;

    private readonly List<ConversationBubble> _bubbles = [];
    private readonly Panel _bottomSpacer;
    private int _lastLayoutWidth = -1;

    public ConversationTranscriptView()
    {
        FlowDirection = FlowDirection.TopDown;
        WrapContents = false;
        AutoScroll = true;
        DoubleBuffered = true;
        BackColor = LauncherTheme.WindowBackground;
        Padding = new Padding(14, 14, 14, 14);

        // A trailing spacer keeps a gap below the newest bubble: AutoScroll does
        // not count the panel's own bottom padding in the scroll extent, so
        // without it the last bubble sits flush with (and looks cut by) the edge.
        _bottomSpacer = new Panel
        {
            Name = "ConversationBottomSpacer",
            Width = 1,
            Height = 16,
            Margin = new Padding(0),
            BackColor = LauncherTheme.WindowBackground
        };

        HandleCreated += (_, _) => WindowsDarkScrollBar.Apply(Handle);
    }

    public void SetEntries(IReadOnlyList<ConversationEntry> entries)
    {
        SuspendLayout();
        try
        {
            Controls.Clear();
            foreach (var bubble in _bubbles)
            {
                bubble.Dispose();
            }

            _bubbles.Clear();

            foreach (var entry in entries)
            {
                var bubble = CreateBubble(entry);
                _bubbles.Add(bubble);
                Controls.Add(bubble);
            }

            Controls.Add(_bottomSpacer);

            _lastLayoutWidth = -1;
            LayoutBubbles();
        }
        finally
        {
            ResumeLayout(true);
        }
    }

    /// <summary>Scrolls to the newest message, once now and once after layout.</summary>
    public void OpenAtBottom()
    {
        if (_bubbles.Count == 0 || !IsHandleCreated)
        {
            return;
        }

        ScrollToBottom();
        BeginInvoke(ScrollToBottomDeferred);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutBubbles();
    }

    private void ScrollToBottomDeferred()
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        ScrollToBottom();
        BeginInvoke(() =>
        {
            if (!IsDisposed && IsHandleCreated)
            {
                ScrollToBottom();
            }
        });
    }

    private void ScrollToBottom()
    {
        if (!IsHandleCreated || _bubbles.Count == 0)
        {
            return;
        }

        // Force layout first so the scroll range reflects the freshly built
        // bubbles; otherwise the maximum is stale and the view stops short of
        // the spacer, which would leave the last bubble clipped at the edge.
        PerformLayout();
        AutoScrollPosition = new Point(0, VerticalScroll.Maximum);
    }

    private void LayoutBubbles()
    {
        if (_bubbles.Count == 0)
        {
            return;
        }

        // Reserve the vertical scrollbar width so a right-aligned bubble can
        // never push the content past the client edge and spawn a horizontal bar.
        var availableWidth = Math.Max(
            MinimumBubbleWidth,
            ClientSize.Width - Padding.Horizontal - SystemInformation.VerticalScrollBarWidth);

        if (availableWidth == _lastLayoutWidth)
        {
            return;
        }

        _lastLayoutWidth = availableWidth;

        var maximumBubbleWidth = Math.Clamp(
            (int)(availableWidth * MaximumBubbleWidthRatio),
            MinimumBubbleWidth,
            availableWidth);

        SuspendLayout();
        try
        {
            foreach (var bubble in _bubbles)
            {
                bubble.ApplyMaximumWidth(maximumBubbleWidth);

                var leftMargin = bubble.AlignRight
                    ? Math.Max(0, availableWidth - bubble.Width)
                    : 0;
                bubble.Margin = new Padding(leftMargin, 0, 0, BubbleVerticalSpacing);
            }
        }
        finally
        {
            ResumeLayout(true);
        }
    }

    private static ConversationBubble CreateBubble(ConversationEntry entry)
    {
        var headerText = $"{KindLabel(entry.Kind)}  ·  {entry.CreatedAt:yyyy-MM-dd HH:mm:ss}";
        var bubble = new ConversationBubble();
        bubble.Configure(
            entry.Kind,
            headerText,
            entry.Text,
            MinimumBubbleWidth,
            alignRight: entry.Kind == ConversationEntryKind.User);
        return bubble;
    }

    private static string KindLabel(ConversationEntryKind kind)
    {
        return kind switch
        {
            ConversationEntryKind.User => "USER",
            ConversationEntryKind.Assistant => "ASSISTANT",
            ConversationEntryKind.Reasoning => "REASONING",
            ConversationEntryKind.Tool => "TOOL",
            _ => "SYSTEM"
        };
    }
}
