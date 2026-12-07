namespace opencodesessionlauncher;

internal sealed class SessionLauncherWindow : Form
{
    private readonly SessionSnapshotService _snapshotService;
    private readonly SessionSnapshotRepository _repository;
    private readonly OpenCodeSessionLauncher _sessionLauncher;
    private readonly SessionDeleteService _deleteService;
    private readonly SessionRenameService _renameService;
    private readonly SessionListPanel _sessionList;
    private readonly ConversationPanel _conversation;
    private readonly SplitContainer _splitView;
    private readonly LauncherStateStore _stateStore;
    private readonly LauncherState _state;

    private CancellationTokenSource? _conversationLoad;
    private SessionSummary? _selectedSession;
    private string? _selectedSessionId;

    public SessionLauncherWindow(
        SessionSnapshotService snapshotService,
        SessionSnapshotRepository repository,
        OpenCodeSessionLauncher sessionLauncher,
        SessionDeleteService deleteService,
        SessionRenameService renameService,
        LauncherStateStore stateStore)
    {
        _snapshotService = snapshotService;
        _repository = repository;
        _sessionLauncher = sessionLauncher;
        _deleteService = deleteService;
        _renameService = renameService;
        _stateStore = stateStore;
        _state = stateStore.Load();

        WindowsDarkScrollBar.EnableProcessDarkMode();

        Text = $"opencode session {GetDisplayVersion()}";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1783, 850);
        MinimumSize = new Size(1000, 600);
        BackColor = LauncherTheme.WindowBackground;
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath)
            ?? SystemIcons.Application;

        _sessionList = new SessionListPanel(_state)
        {
            Dock = DockStyle.Fill
        };
        _conversation = new ConversationPanel
        {
            Dock = DockStyle.Fill
        };

        var splitView = new SplitContainer
        {
            Name = "SessionSplitView",
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            Size = ClientSize,
            SplitterDistance = ClientSize.Width / 2,
            SplitterWidth = 5,
            Panel1MinSize = 450,
            Panel2MinSize = 400,
            BackColor = LauncherTheme.Border
        };
        _splitView = splitView;
        splitView.Panel1.Controls.Add(_sessionList);
        splitView.Panel2.Controls.Add(_conversation);
        Controls.Add(splitView);

        ApplyWindowState(_state);

        _sessionList.RefreshRequested += HandleRefreshRequested;
        _sessionList.SessionSelected += HandleSessionSelected;
        _sessionList.SessionSelectionCleared += HandleSessionSelectionCleared;
        _sessionList.OpenRequested += HandleOpenRequested;
        _sessionList.RenameRequested += HandleRenameRequested;
        _sessionList.SessionsDeleteRequested += HandleSessionsDeleteRequested;
        _conversation.ConversationOpenRequested += HandleConversationOpenRequested;
        Shown += HandleShown;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        WindowsDarkTitleBar.Apply(Handle);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        ApplySplitterDistance(_state);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _sessionList.CaptureState(_state);

        _state.WindowMaximized = WindowState == FormWindowState.Maximized;
        var normalBounds = WindowState == FormWindowState.Normal
            ? Bounds
            : RestoreBounds;
        _state.WindowLeft = normalBounds.Left;
        _state.WindowTop = normalBounds.Top;
        _state.WindowWidth = normalBounds.Width;
        _state.WindowHeight = normalBounds.Height;
        _state.SplitterDistance = _splitView.SplitterDistance;

        _stateStore.Save(_state);
        base.OnFormClosing(e);
    }

    private void ApplyWindowState(LauncherState state)
    {
        // Restore the frame only when a usable saved rectangle still lands on a
        // current screen; otherwise keep the centred default.
        if (state.WindowWidth is int width
            && state.WindowHeight is int height
            && state.WindowLeft is int left
            && state.WindowTop is int top
            && width >= MinimumSize.Width
            && height >= MinimumSize.Height
            && IsVisibleOnAnyScreen(new Rectangle(left, top, width, height)))
        {
            StartPosition = FormStartPosition.Manual;
            Bounds = new Rectangle(left, top, width, height);
        }

        if (state.WindowMaximized)
        {
            WindowState = FormWindowState.Maximized;
        }
    }

    private void ApplySplitterDistance(LauncherState state)
    {
        if (state.SplitterDistance is not int distance)
        {
            return;
        }

        var minimum = _splitView.Panel1MinSize;
        var maximum = _splitView.Width
            - _splitView.Panel2MinSize
            - _splitView.SplitterWidth;
        if (maximum <= minimum)
        {
            return;
        }

        try
        {
            _splitView.SplitterDistance = Math.Clamp(distance, minimum, maximum);
        }
        catch (InvalidOperationException)
        {
            // The splitter cannot be positioned yet; keep the default layout.
        }
        catch (ArgumentOutOfRangeException)
        {
            // Ignore an out-of-range saved value.
        }
    }

    private static bool IsVisibleOnAnyScreen(Rectangle bounds)
    {
        foreach (var screen in Screen.AllScreens)
        {
            if (screen.WorkingArea.IntersectsWith(bounds))
            {
                return true;
            }
        }

        return false;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _conversationLoad?.Cancel();
        _conversationLoad?.Dispose();
        base.OnFormClosed(e);
    }

    private async void HandleShown(object? sender, EventArgs e)
    {
        await LoadSessionsAsync().ConfigureAwait(true);
    }

    private async void HandleRefreshRequested(object? sender, EventArgs e)
    {
        _conversationLoad?.Cancel();
        _sessionList.SetBusy(true);
        _sessionList.SetStatus("Creating a safe copy of the OpenCode database…");
        _conversation.ShowMessage(
            "Refreshing the workspace database copy. The previous copy remains available until validation succeeds.");

        try
        {
            var result = await Task.Run(_snapshotService.Refresh)
                .ConfigureAwait(true);

            _sessionList.SetStatus(
                $"Snapshot ready · {result.SessionCount:N0} sessions · {FormatBytes(result.Bytes)}");

            await LoadSessionsAsync(_selectedSessionId).ConfigureAwait(true);
        }
        catch (Exception error)
        {
            _sessionList.SetStatus("Snapshot refresh failed");
            _conversation.ShowError(error.Message);
            MessageBox.Show(
                this,
                error.Message,
                "Snapshot refresh failed",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            _sessionList.SetBusy(false);
        }
    }

    private void HandleSessionSelected(
        object? sender,
        SessionSummaryEventArgs e)
    {
        // Selecting a row never loads a conversation: it only arms the blank
        // right-pane button. Cancel any load in flight so its result can not
        // overwrite the blank state (the id guard below would also drop it).
        _selectedSession = e.Session;
        _selectedSessionId = e.Session.Id;
        _conversationLoad?.Cancel();
        _conversation.ShowEmptyState(e.Session);
    }

    private void HandleSessionSelectionCleared(object? sender, EventArgs e)
    {
        _selectedSession = null;
        _selectedSessionId = null;
        _conversationLoad?.Cancel();
        _conversation.Clear();
    }

    private async void HandleConversationOpenRequested(
        object? sender,
        EventArgs e)
    {
        if (_selectedSession is not null)
        {
            await LoadConversationAsync(_selectedSession).ConfigureAwait(true);
        }
    }

    private void HandleOpenRequested(
        object? sender,
        SessionSummaryEventArgs e)
    {
        try
        {
            _sessionLauncher.Open(e.Session);
            _sessionList.SetStatus(
                $"Opened {e.Session.Id} in {e.Session.Directory}");
        }
        catch (Exception error)
        {
            MessageBox.Show(
                this,
                error.Message,
                "Could not open session",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private async void HandleRenameRequested(
        object? sender,
        SessionSummaryEventArgs e)
    {
        using var dialog = new SessionRenameDialog(e.Session.Title);
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var newTitle = dialog.NewTitle;
        if (string.Equals(newTitle, e.Session.Title, StringComparison.Ordinal))
        {
            return;
        }

        _sessionList.SetBusy(true);
        _sessionList.SetStatus($"Renaming {e.Session.Id}…");

        try
        {
            var result = await Task.Run(
                    () => _renameService.Rename(e.Session.Id, newTitle))
                .ConfigureAwait(true);

            _sessionList.UpdateSessionTitle(e.Session.Id, newTitle);
            _sessionList.SetStatus(result.SnapshotUpdated
                ? $"Renamed {e.Session.Id}"
                : $"Renamed {e.Session.Id} · refresh the copy to update the workspace snapshot");
        }
        catch (Exception error)
        {
            _sessionList.SetStatus("Rename failed");
            MessageBox.Show(
                this,
                error.Message,
                "Rename failed",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            _sessionList.SetBusy(false);
        }
    }

    private async void HandleSessionsDeleteRequested(
        object? sender,
        SessionsDeleteRequestedEventArgs e)
    {
        var ids = e.Sessions.Select(session => session.Id).ToArray();

        long messageCount = -1;
        try
        {
            messageCount = await Task.Run(() => _repository.CountMessages(ids))
                .ConfigureAwait(true);
        }
        catch (Exception)
        {
            // The confirm dialog still works without the exact message count.
        }

        var title = e.Sessions.Count == 1
            ? "Delete session permanently?"
            : $"Delete {e.Sessions.Count} sessions permanently?";

        var examples = string.Join(
            Environment.NewLine,
            e.Sessions
                .Take(5)
                .Select(session => $"• {session.Title} ({session.Id})"));
        if (e.Sessions.Count > 5)
        {
            examples += $"{Environment.NewLine}• …and {e.Sessions.Count - 5} more";
        }

        var countText = messageCount >= 0
            ? $"{e.Sessions.Count:N0} session(s) and {messageCount:N0} message(s)"
            : $"{e.Sessions.Count:N0} session(s) and their messages";

        var message =
            $"This permanently deletes {countText} from the OpenCode database and the workspace copy."
            + Environment.NewLine + Environment.NewLine
            + examples
            + Environment.NewLine + Environment.NewLine
            + "They are also removed from OpenCode itself and cannot be recovered. "
            + "Do not delete a session you are actively using in OpenCode.";

        if (MessageBox.Show(
                this,
                message,
                title,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            return;
        }

        _sessionList.SetBusy(true);
        _sessionList.SetStatus($"Deleting {e.Sessions.Count:N0} session(s)…");

        try
        {
            var result = await Task.Run(() => _deleteService.Delete(ids))
                .ConfigureAwait(true);

            var sessionToKeep =
                _selectedSessionId is not null
                && !ids.Contains(_selectedSessionId, StringComparer.Ordinal)
                    ? _selectedSessionId
                    : null;

            _sessionList.RemoveSessions(ids, sessionToKeep);
            _sessionList.SetStatus(
                $"Deleted {result.SessionsRemoved:N0} session(s) · {result.MessagesRemoved:N0} message(s)");
        }
        catch (Exception error)
        {
            _sessionList.SetStatus("Delete failed");
            MessageBox.Show(
                this,
                error.Message,
                "Delete failed",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            _sessionList.SetBusy(false);
        }
    }

    private async Task LoadSessionsAsync(string? sessionToReselect = null)
    {
        if (!_repository.SnapshotExists)
        {
            _sessionList.SetStatus("No workspace copy · click Refresh copy");
            _conversation.ShowMessage(
                "No copied database exists yet. Click “Refresh copy” or run refresh-opencode-snapshot.bat.");
            return;
        }

        try
        {
            var sessions = await Task.Run(() => _repository.GetSessions())
                .ConfigureAwait(true);

            _sessionList.SetSessions(
                sessions,
                sessionToReselect,
                _repository.SnapshotUpdatedAt);
        }
        catch (Exception error)
        {
            _sessionList.SetStatus("Could not read the workspace copy");
            _conversation.ShowError(error.Message);
        }
    }

    private async Task LoadConversationAsync(SessionSummary session)
    {
        _selectedSessionId = session.Id;

        _conversationLoad?.Cancel();
        _conversationLoad?.Dispose();
        _conversationLoad = new CancellationTokenSource();
        var cancellationToken = _conversationLoad.Token;

        _conversation.ShowLoading(session);

        try
        {
            var entries = await Task.Run(
                    () => _repository.GetConversation(
                        session.Id,
                        cancellationToken),
                    cancellationToken)
                .ConfigureAwait(true);

            if (!cancellationToken.IsCancellationRequested
                && string.Equals(
                    _selectedSessionId,
                    session.Id,
                    StringComparison.Ordinal))
            {
                _conversation.ShowConversation(session, entries);
            }
        }
        catch (OperationCanceledException)
        {
            // A newer row selection owns the conversation panel now.
        }
        catch (Exception error)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                _conversation.ShowError(error.Message);
            }
        }
    }

    private static string GetDisplayVersion()
    {
        // ProductVersion carries the informational version ("1.3+<commit>");
        // show only the semantic part in the title bar.
        var version = Application.ProductVersion;
        var metadataIndex = version.IndexOf('+');
        return metadataIndex >= 0 ? version[..metadataIndex] : version;
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var value = (double)bytes;
        var unitIndex = 0;

        while (value >= 1024 && unitIndex < units.Length - 1)
        {
            value /= 1024;
            unitIndex++;
        }

        return $"{value:0.##} {units[unitIndex]}";
    }
}
