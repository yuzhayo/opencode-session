namespace opencodesessionlauncher;

internal sealed class SessionSummaryEventArgs : EventArgs
{
    public SessionSummaryEventArgs(SessionSummary session)
    {
        Session = session;
    }

    public SessionSummary Session { get; }
}

internal sealed class SessionsDeleteRequestedEventArgs : EventArgs
{
    public SessionsDeleteRequestedEventArgs(IReadOnlyList<SessionSummary> sessions)
    {
        Sessions = sessions;
    }

    public IReadOnlyList<SessionSummary> Sessions { get; }
}

internal sealed class SessionListPanel : UserControl
{
    private const string OpenColumnName = "open-session";
    private const string RenameColumnName = "rename-session";

    private readonly Button _refreshButton;
    private readonly TextBox _searchBox;
    private readonly Button _clearButton;
    private readonly Label _statusLabel;
    private readonly Label _totalCountLabel;
    private readonly DataGridView _sessionTable;
    private readonly ToolStripMenuItem _deleteMenuItem;

    private IReadOnlyList<SessionSummary> _allSessions = [];
    private DateTimeOffset? _snapshotUpdatedAt;
    private bool _isPopulating;
    private bool _isBusy;
    private int _anchorRowIndex = -1;
    private string? _sortColumnName;
    private bool _sortDescending;

    public SessionListPanel(LauncherState state)
    {
        BackColor = LauncherTheme.PanelBackground;

        _refreshButton = CreateRefreshButton();
        _searchBox = CreateSearchBox();
        _clearButton = CreateClearButton();
        _statusLabel = CreateStatusLabel();
        _totalCountLabel = CreateTotalCountLabel();
        _sessionTable = CreateSessionTable();

        _deleteMenuItem = new ToolStripMenuItem
        {
            Name = "DeleteSessionsMenuItem",
            Text = "Delete session permanently"
        };
        _deleteMenuItem.Click += (_, _) => RequestDeleteOfSelected();
        var contextMenu = new ContextMenuStrip();
        contextMenu.Items.Add(_deleteMenuItem);
        LauncherTheme.ApplyDarkMenu(contextMenu);
        _sessionTable.ContextMenuStrip = contextMenu;

        var searchHost = new Panel
        {
            Name = "SearchHost",
            Dock = DockStyle.Left,
            Width = 280,
            Padding = new Padding(0),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = LauncherTheme.RaisedBackground
        };
        searchHost.Controls.Add(_searchBox);
        searchHost.Controls.Add(_clearButton);
        searchHost.Layout += (_, _) => LayoutSearchHost(searchHost);

        var toolbar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 52,
            Padding = new Padding(10, 8, 10, 8),
            BackColor = LauncherTheme.PanelBackground
        };

        toolbar.Controls.Add(_statusLabel);
        toolbar.Controls.Add(searchHost);
        toolbar.Controls.Add(_refreshButton);
        toolbar.Controls.Add(_totalCountLabel);

        Controls.Add(_sessionTable);
        Controls.Add(toolbar);

        _refreshButton.Click += (_, _) => RefreshRequested?.Invoke(this, EventArgs.Empty);
        _searchBox.TextChanged += HandleSearchTextChanged;
        _clearButton.Click += (_, _) => _searchBox.Clear();
        _sessionTable.SelectionChanged += HandleSelectionChanged;
        _sessionTable.CellContentClick += HandleCellContentClick;
        _sessionTable.CellMouseDown += HandleCellMouseDown;
        _sessionTable.ColumnHeaderMouseClick += HandleColumnHeaderMouseClick;
        _sessionTable.KeyDown += HandleTableKeyDown;
        _sessionTable.HandleCreated += (_, _) =>
            WindowsDarkScrollBar.Apply(_sessionTable.Handle);

        ApplyPersistedState(state);
    }

    public event EventHandler? RefreshRequested;

    public event EventHandler<SessionSummaryEventArgs>? SessionSelected;

    public event EventHandler? SessionSelectionCleared;

    public event EventHandler<SessionSummaryEventArgs>? OpenRequested;

    public event EventHandler<SessionSummaryEventArgs>? RenameRequested;

    public event EventHandler<SessionsDeleteRequestedEventArgs>? SessionsDeleteRequested;

    public void SetSessions(
        IReadOnlyList<SessionSummary> sessions,
        string? sessionToReselect,
        DateTimeOffset? snapshotUpdatedAt)
    {
        _allSessions = sessions;
        _snapshotUpdatedAt = snapshotUpdatedAt;
        ApplyFilter(sessionToReselect);
    }

    public void SetStatus(string status)
    {
        _statusLabel.Text = status;
    }

    public void SetBusy(bool isBusy)
    {
        _isBusy = isBusy;
        _refreshButton.Enabled = !isBusy;
        _searchBox.Enabled = !isBusy;
        _clearButton.Enabled = !isBusy && _searchBox.TextLength > 0;
        _sessionTable.Enabled = !isBusy;
        _refreshButton.Text = isBusy ? "Refreshing…" : "Refresh copy";
        Cursor = isBusy ? Cursors.WaitCursor : Cursors.Default;
    }

    private void HandleSearchTextChanged(object? sender, EventArgs e)
    {
        _clearButton.Enabled = !_isBusy && _searchBox.TextLength > 0;
        ApplyFilter();
    }

    private void LayoutSearchHost(Panel host)
    {
        // The host draws the visible box (fixed border) at the same height as
        // the Refresh button; the borderless text box is centred inside it.
        const int leftInset = 8;
        var boxHeight = _searchBox.PreferredHeight;

        _searchBox.Left = leftInset;
        _searchBox.Width = Math.Max(
            40,
            host.ClientSize.Width - leftInset - _clearButton.Width - 1);
        _searchBox.Top = Math.Max(
            0,
            ((host.ClientSize.Height - boxHeight) / 2) + 1);
    }

    public void CaptureState(LauncherState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        state.SortColumn = _sortColumnName;
        state.SortDescending = _sortDescending;

        foreach (DataGridViewColumn column in _sessionTable.Columns)
        {
            if (column.AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill)
            {
                state.FillWeights[column.Name] = column.FillWeight;
            }
            else
            {
                state.ColumnWidths[column.Name] = column.Width;
            }
        }
    }

    private void ApplyPersistedState(LauncherState state)
    {
        foreach (DataGridViewColumn column in _sessionTable.Columns)
        {
            if (column.AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill)
            {
                if (state.FillWeights.TryGetValue(column.Name, out var weight))
                {
                    column.FillWeight = Math.Clamp(weight, 1f, 10_000f);
                }
            }
            else if (state.ColumnWidths.TryGetValue(column.Name, out var width))
            {
                column.Width = Math.Clamp(width, column.MinimumWidth, 10_000);
            }
        }

        _sortColumnName = FindSortableColumn(state.SortColumn)?.Name;
        _sortDescending = _sortColumnName is not null && state.SortDescending;
        UpdateSortGlyphs();
    }

    private DataGridViewColumn? FindSortableColumn(string? columnName)
    {
        if (string.IsNullOrEmpty(columnName))
        {
            return null;
        }

        foreach (DataGridViewColumn column in _sessionTable.Columns)
        {
            if (column.SortMode != DataGridViewColumnSortMode.NotSortable
                && string.Equals(column.Name, columnName, StringComparison.Ordinal))
            {
                return column;
            }
        }

        return null;
    }

    private void UpdateSortGlyphs()
    {
        foreach (DataGridViewColumn column in _sessionTable.Columns)
        {
            if (column.SortMode == DataGridViewColumnSortMode.NotSortable)
            {
                continue;
            }

            column.HeaderCell.SortGlyphDirection =
                string.Equals(column.Name, _sortColumnName, StringComparison.Ordinal)
                    ? (_sortDescending ? SortOrder.Descending : SortOrder.Ascending)
                    : SortOrder.None;
        }
    }

    private void HandleColumnHeaderMouseClick(
        object? sender,
        DataGridViewCellMouseEventArgs e)
    {
        if (e.ColumnIndex < 0)
        {
            return;
        }

        var column = _sessionTable.Columns[e.ColumnIndex];
        if (column.SortMode == DataGridViewColumnSortMode.NotSortable)
        {
            return;
        }

        if (string.Equals(column.Name, _sortColumnName, StringComparison.Ordinal))
        {
            _sortDescending = !_sortDescending;
        }
        else
        {
            _sortColumnName = column.Name;
            _sortDescending = false;
        }

        UpdateSortGlyphs();
        ApplyFilter();
    }

    private IReadOnlyList<SessionSummary> SortSessions(
        IReadOnlyList<SessionSummary> sessions)
    {
        Comparison<SessionSummary>? compareColumn = _sortColumnName switch
        {
            "session-title" => (left, right) =>
                StringComparer.OrdinalIgnoreCase.Compare(left.Title, right.Title),
            "session-id" => (left, right) =>
                StringComparer.OrdinalIgnoreCase.Compare(left.Id, right.Id),
            "session-path" => (left, right) =>
                StringComparer.OrdinalIgnoreCase.Compare(left.Directory, right.Directory),
            "session-date" => (left, right) => Nullable.Compare(left.LastLogAt, right.LastLogAt),
            _ => null
        };

        if (compareColumn is null)
        {
            return sessions;
        }

        var ordered = sessions.ToArray();
        Array.Sort(ordered, (left, right) => CompareSessions(left, right, compareColumn));
        return ordered;
    }

    private int CompareSessions(
        SessionSummary left,
        SessionSummary right,
        Comparison<SessionSummary> compareColumn)
    {
        var result = compareColumn(left, right);
        if (_sortDescending)
        {
            result = -result;
        }

        // A stable ID tiebreak keeps equal values from swapping between rebuilds.
        return result != 0
            ? result
            : string.CompareOrdinal(left.Id, right.Id);
    }

    public void RemoveSessions(
        IReadOnlyList<string> sessionIds,
        string? sessionToKeep)
    {
        var removed = new HashSet<string>(sessionIds, StringComparer.Ordinal);
        _allSessions = _allSessions
            .Where(session => !removed.Contains(session.Id))
            .ToArray();

        // Remove only the deleted rows and leave the rest in place: rebuilding
        // the whole table would reset the grid's scroll position to the top.
        _isPopulating = true;
        try
        {
            _sessionTable.CurrentCell = null;
            _sessionTable.ClearSelection();

            var rowsToRemove = _sessionTable.Rows
                .Cast<DataGridViewRow>()
                .Where(row => row.Tag is SessionSummary session
                    && removed.Contains(session.Id))
                .ToArray();

            foreach (var row in rowsToRemove)
            {
                _sessionTable.Rows.Remove(row);
            }

            _anchorRowIndex = -1;

            if (sessionToKeep is not null && !removed.Contains(sessionToKeep))
            {
                var rowToSelect = _sessionTable.Rows
                    .Cast<DataGridViewRow>()
                    .FirstOrDefault(row => row.Tag is SessionSummary session
                        && string.Equals(
                            session.Id,
                            sessionToKeep,
                            StringComparison.Ordinal));

                if (rowToSelect is not null)
                {
                    rowToSelect.Selected = true;
                    _sessionTable.CurrentCell = rowToSelect.Cells[0];
                }
            }
        }
        finally
        {
            _isPopulating = false;
        }

        UpdateStatus(_sessionTable.Rows.Count);

        if (_sessionTable.CurrentRow?.Tag is SessionSummary selectedSession)
        {
            SessionSelected?.Invoke(
                this,
                new SessionSummaryEventArgs(selectedSession));
        }
        else
        {
            SessionSelectionCleared?.Invoke(this, EventArgs.Empty);
        }
    }

    public void UpdateSessionTitle(string sessionId, string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);

        _allSessions = _allSessions
            .Select(session => string.Equals(
                    session.Id,
                    sessionId,
                    StringComparison.Ordinal)
                ? session with { Title = title }
                : session)
            .ToArray();

        var sortedByTitle = string.Equals(
            _sortColumnName,
            "session-title",
            StringComparison.Ordinal);
        var filterActive = !string.IsNullOrWhiteSpace(_searchBox.Text);

        if (sortedByTitle || filterActive)
        {
            ApplyFilter(sessionId);
            return;
        }

        var titleColumn = _sessionTable.Columns["session-title"];
        if (titleColumn is null)
        {
            return;
        }

        foreach (DataGridViewRow row in _sessionTable.Rows)
        {
            if (row.Tag is SessionSummary session
                && string.Equals(session.Id, sessionId, StringComparison.Ordinal))
            {
                var updated = session with { Title = title };
                row.Tag = updated;
                row.Cells[titleColumn.Index].Value = title;
                row.Cells[titleColumn.Index].ToolTipText =
                    BuildTitleToolTip(updated);
                break;
            }
        }
    }

    private void ApplyFilter(string? preferredSessionId = null)
    {
        preferredSessionId ??=
            (_sessionTable.CurrentRow?.Tag as SessionSummary)?.Id;

        var searchText = _searchBox.Text.Trim();
        var visibleSessions = string.IsNullOrWhiteSpace(searchText)
            ? _allSessions
            : _allSessions
                .Where(session => SessionSearch.Matches(session, searchText))
                .ToArray();

        PopulateTable(visibleSessions, preferredSessionId);
        UpdateStatus(visibleSessions.Count);
    }

    private void PopulateTable(
        IReadOnlyList<SessionSummary> sessions,
        string? sessionToReselect)
    {
        // Sorting and rebuilding change what a stored row index means.
        _anchorRowIndex = -1;

        _isPopulating = true;
        _sessionTable.SuspendLayout();

        DataGridViewRow? rowToSelect = null;
        try
        {
            _sessionTable.Rows.Clear();
            _sessionTable.ClearSelection();

            foreach (var session in SortSessions(sessions))
            {
                var rowIndex = _sessionTable.Rows.Add(
                    session.Title,
                    session.Id,
                    session.Directory,
                    session.LastLogAt?.ToString("yyyy-MM-dd HH:mm") ?? "—",
                    "Rename",
                    "Open");

                var row = _sessionTable.Rows[rowIndex];
                row.Tag = session;
                row.Cells[0].ToolTipText = BuildTitleToolTip(session);

                if (string.Equals(
                        session.Id,
                        sessionToReselect,
                        StringComparison.Ordinal))
                {
                    rowToSelect = row;
                }
            }

            if (rowToSelect is not null)
            {
                _sessionTable.ClearSelection();
                rowToSelect.Selected = true;
                _sessionTable.CurrentCell = rowToSelect.Cells[0];
            }
        }
        finally
        {
            _sessionTable.ResumeLayout();
        }

        if (rowToSelect is null)
        {
            _sessionTable.CurrentCell = null;
            _sessionTable.ClearSelection();

            // The grid re-selects its first row when it receives focus after
            // layout, so the blank state is re-applied once the message loop
            // settles.
            BeginInvoke(() =>
            {
                if (_isPopulating)
                {
                    return;
                }

                _isPopulating = true;
                try
                {
                    _sessionTable.CurrentCell = null;
                    _sessionTable.ClearSelection();
                }
                finally
                {
                    _isPopulating = false;
                }
            });
        }

        _isPopulating = false;

        if (_sessionTable.CurrentRow?.Tag is SessionSummary selectedSession)
        {
            SessionSelected?.Invoke(
                this,
                new SessionSummaryEventArgs(selectedSession));
        }
        else
        {
            SessionSelectionCleared?.Invoke(this, EventArgs.Empty);
        }
    }

    private void UpdateStatus(int visibleSessionCount)
    {
        _totalCountLabel.Text = _allSessions.Count.ToString("N0");

        var updatedText = _snapshotUpdatedAt is null
            ? "snapshot time unavailable"
            : $"snapshot {_snapshotUpdatedAt:yyyy-MM-dd HH:mm:ss}";

        var countText = visibleSessionCount == _allSessions.Count
            ? $"{_allSessions.Count:N0} sessions"
            : $"{visibleSessionCount:N0} of {_allSessions.Count:N0} sessions";

        _statusLabel.Text = $"{countText}  ·  {updatedText}";
    }

    private static string BuildTitleToolTip(SessionSummary session)
    {
        var type = session.IsChildSession
            ? "Child session"
            : "Top-level session";
        var archived = session.IsArchived ? " · Archived" : string.Empty;
        return $"{session.Title}\n{type}{archived}";
    }

    private static Button CreateRefreshButton()
    {
        return new Button
        {
            Name = "RefreshSnapshotButton",
            Dock = DockStyle.Left,
            Width = 118,
            Text = "Refresh copy",
            FlatStyle = FlatStyle.Flat,
            BackColor = LauncherTheme.RaisedBackground,
            ForeColor = LauncherTheme.PrimaryText,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            TabIndex = 0
        };
    }

    private static TextBox CreateSearchBox()
    {
        return new TextBox
        {
            Name = "SessionSearchBox",
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            PlaceholderText = "Search title, ID, or path…",
            BackColor = LauncherTheme.RaisedBackground,
            ForeColor = LauncherTheme.PrimaryText,
            BorderStyle = BorderStyle.None,
            Font = new Font("Segoe UI", 9F),
            TabIndex = 1
        };
    }

    private static Button CreateClearButton()
    {
        var button = new Button
        {
            Name = "ClearSearchButton",
            Text = "✕",
            Dock = DockStyle.Right,
            Width = 28,
            FlatStyle = FlatStyle.Flat,
            BackColor = LauncherTheme.RaisedBackground,
            ForeColor = LauncherTheme.SecondaryText,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            TabStop = false,
            Enabled = false,
            UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = LauncherTheme.Selection;
        return button;
    }

    private static Label CreateStatusLabel()
    {
        return new Label
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14, 2, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = false,
            AutoEllipsis = false,
            ForeColor = LauncherTheme.SecondaryText,
            Font = new Font("Segoe UI", 9F),
            Text = "No snapshot loaded"
        };
    }

    private static Label CreateTotalCountLabel()
    {
        return new Label
        {
            Name = "TotalSessionCountLabel",
            Dock = DockStyle.Right,
            Width = 64,
            TextAlign = ContentAlignment.MiddleRight,
            AutoSize = false,
            ForeColor = LauncherTheme.PrimaryText,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Text = "0"
        };
    }

    private static DataGridView CreateSessionTable()
    {
        var table = new DataGridView
        {
            Name = "SessionTable",
            Dock = DockStyle.Fill,
            BackgroundColor = LauncherTheme.PanelBackground,
            BorderStyle = BorderStyle.None,
            GridColor = LauncherTheme.Border,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AutoGenerateColumns = false,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders,
            MultiSelect = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
            EnableHeadersVisualStyles = false,
            ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText,
            TabIndex = 2
        };

        table.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = LauncherTheme.RaisedBackground,
            ForeColor = LauncherTheme.PrimaryText,
            SelectionBackColor = LauncherTheme.RaisedBackground,
            SelectionForeColor = LauncherTheme.PrimaryText,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Padding = new Padding(5),
            Alignment = DataGridViewContentAlignment.MiddleLeft
        };
        table.ColumnHeadersHeight = 36;
        table.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

        table.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = LauncherTheme.PanelBackground,
            ForeColor = LauncherTheme.PrimaryText,
            SelectionBackColor = LauncherTheme.Selection,
            SelectionForeColor = LauncherTheme.PrimaryText,
            Font = new Font("Segoe UI", 9F),
            Padding = new Padding(5, 3, 5, 3),
            WrapMode = DataGridViewTriState.False
        };
        table.RowTemplate.Height = 36;

        table.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "session-title",
            HeaderText = "Session title",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            SortMode = DataGridViewColumnSortMode.Programmatic,
            FillWeight = 59,
            MinimumWidth = 165,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                WrapMode = DataGridViewTriState.True
            }
        });
        table.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "session-id",
            HeaderText = "Session ID",
            SortMode = DataGridViewColumnSortMode.Programmatic,
            Width = 220,
            MinimumWidth = 160
        });
        table.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "session-path",
            HeaderText = "Session path",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            SortMode = DataGridViewColumnSortMode.Programmatic,
            FillWeight = 41,
            MinimumWidth = 190
        });
        table.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "session-date",
            HeaderText = "Date",
            SortMode = DataGridViewColumnSortMode.Programmatic,
            Width = 132,
            MinimumWidth = 118
        });
        table.Columns.Add(new DataGridViewButtonColumn
        {
            Name = RenameColumnName,
            HeaderText = string.Empty,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            Width = 84,
            MinimumWidth = 84,
            FlatStyle = FlatStyle.Flat,
            UseColumnTextForButtonValue = false,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = LauncherTheme.RaisedBackground,
                ForeColor = LauncherTheme.PrimaryText,
                SelectionBackColor = LauncherTheme.Accent,
                SelectionForeColor = Color.Black,
                Alignment = DataGridViewContentAlignment.MiddleCenter
            }
        });
        table.Columns.Add(new DataGridViewButtonColumn
        {
            Name = OpenColumnName,
            HeaderText = string.Empty,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            Width = 72,
            MinimumWidth = 72,
            FlatStyle = FlatStyle.Flat,
            UseColumnTextForButtonValue = false,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = LauncherTheme.RaisedBackground,
                ForeColor = LauncherTheme.PrimaryText,
                SelectionBackColor = LauncherTheme.Accent,
                SelectionForeColor = Color.Black,
                Alignment = DataGridViewContentAlignment.MiddleCenter
            }
        });

        return table;
    }

    private void HandleSelectionChanged(object? sender, EventArgs e)
    {
        if (!_isPopulating
            && _sessionTable.CurrentRow?.Tag is SessionSummary session)
        {
            SessionSelected?.Invoke(
                this,
                new SessionSummaryEventArgs(session));
        }
    }

    private void HandleCellContentClick(
        object? sender,
        DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0
            || e.ColumnIndex < 0
            || _sessionTable.Rows[e.RowIndex].Tag is not SessionSummary session)
        {
            return;
        }

        var columnName = _sessionTable.Columns[e.ColumnIndex].Name;
        if (string.Equals(columnName, OpenColumnName, StringComparison.Ordinal))
        {
            OpenRequested?.Invoke(
                this,
                new SessionSummaryEventArgs(session));
        }
        else if (string.Equals(columnName, RenameColumnName, StringComparison.Ordinal))
        {
            RenameRequested?.Invoke(
                this,
                new SessionSummaryEventArgs(session));
        }
    }

    private void HandleCellMouseDown(
        object? sender,
        DataGridViewCellMouseEventArgs e)
    {
        if (e.RowIndex < 0)
        {
            return;
        }

        if (e.Button == MouseButtons.Right)
        {
            var rightClickedRow = _sessionTable.Rows[e.RowIndex];
            if (!rightClickedRow.Selected)
            {
                // Explorer rule: right-clicking an unselected row selects only it.
                _sessionTable.ClearSelection();
                rightClickedRow.Selected = true;
                _sessionTable.CurrentCell =
                    rightClickedRow.Cells[Math.Max(e.ColumnIndex, 0)];
            }

            UpdateDeleteMenuItemText();
            return;
        }

        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        if ((ModifierKeys & Keys.Shift) == Keys.Shift && _anchorRowIndex >= 0)
        {
            // DataGridView has no native Shift+click range selection. The grid
            // clears the selection during its own click processing, so the
            // range from the anchor row is applied once that has finished.
            var fromRowIndex = _anchorRowIndex;
            var toRowIndex = e.RowIndex;
            var columnIndex = Math.Max(e.ColumnIndex, 0);
            BeginInvoke(() =>
            {
                SelectRange(fromRowIndex, toRowIndex);
                _sessionTable.CurrentCell =
                    _sessionTable.Rows[toRowIndex].Cells[columnIndex];
            });
        }
        else
        {
            _anchorRowIndex = e.RowIndex;
        }
    }

    private void HandleTableKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Delete && _sessionTable.SelectedRows.Count > 0)
        {
            e.SuppressKeyPress = true;
            RequestDeleteOfSelected();
        }
        else if (e.Control && e.KeyCode == Keys.A)
        {
            e.SuppressKeyPress = true;
            _anchorRowIndex = 0;
            _sessionTable.SelectAll();
        }
    }

    private void SelectRange(int fromRowIndex, int toRowIndex)
    {
        var start = Math.Min(fromRowIndex, toRowIndex);
        var end = Math.Min(
            Math.Max(fromRowIndex, toRowIndex),
            _sessionTable.Rows.Count - 1);

        for (var i = start; i <= end; i++)
        {
            _sessionTable.Rows[i].Selected = true;
        }
    }

    private void UpdateDeleteMenuItemText()
    {
        var count = _sessionTable.SelectedRows.Count;
        _deleteMenuItem.Text = count == 1
            ? "Delete session permanently"
            : $"Delete {count} sessions permanently";
    }

    private void RequestDeleteOfSelected()
    {
        var sessions = _sessionTable.SelectedRows
            .Cast<DataGridViewRow>()
            .Select(row => row.Tag)
            .OfType<SessionSummary>()
            .ToArray();

        if (sessions.Length > 0)
        {
            SessionsDeleteRequested?.Invoke(
                this,
                new SessionsDeleteRequestedEventArgs(sessions));
        }
    }
}
