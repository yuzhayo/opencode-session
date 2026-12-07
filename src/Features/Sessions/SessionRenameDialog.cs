namespace opencodesessionlauncher;

internal sealed class SessionRenameDialog : Form
{
    private const int MaximumTitleLength = 200;

    private readonly TextBox _titleBox;

    public SessionRenameDialog(string currentTitle)
    {
        Text = "Rename session";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        BackColor = LauncherTheme.WindowBackground;
        ForeColor = LauncherTheme.PrimaryText;
        Font = new Font("Segoe UI", 9F);
        ClientSize = new Size(430, 150);

        var label = new Label
        {
            Text = "New session title",
            AutoSize = false,
            Left = 16,
            Top = 16,
            Width = 398,
            Height = 20,
            ForeColor = LauncherTheme.SecondaryText
        };

        _titleBox = new TextBox
        {
            Left = 16,
            Top = 40,
            Width = 398,
            MaxLength = MaximumTitleLength,
            Text = currentTitle,
            BackColor = LauncherTheme.RaisedBackground,
            ForeColor = LauncherTheme.PrimaryText,
            BorderStyle = BorderStyle.FixedSingle
        };

        var okButton = new Button
        {
            Text = "Rename",
            Left = 246,
            Top = 106,
            Width = 80,
            Height = 30,
            FlatStyle = FlatStyle.Flat,
            BackColor = LauncherTheme.RaisedBackground,
            ForeColor = LauncherTheme.PrimaryText
        };
        okButton.FlatAppearance.BorderColor = LauncherTheme.Border;
        okButton.Click += (_, _) => Confirm();

        var cancelButton = new Button
        {
            Text = "Cancel",
            Left = 334,
            Top = 106,
            Width = 80,
            Height = 30,
            FlatStyle = FlatStyle.Flat,
            BackColor = LauncherTheme.RaisedBackground,
            ForeColor = LauncherTheme.SecondaryText,
            DialogResult = DialogResult.Cancel
        };
        cancelButton.FlatAppearance.BorderColor = LauncherTheme.Border;

        AcceptButton = okButton;
        CancelButton = cancelButton;

        Controls.Add(label);
        Controls.Add(_titleBox);
        Controls.Add(okButton);
        Controls.Add(cancelButton);
    }

    public string NewTitle => _titleBox.Text.Trim();

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        WindowsDarkTitleBar.Apply(Handle);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _titleBox.Focus();
        _titleBox.SelectAll();
    }

    private void Confirm()
    {
        if (_titleBox.Text.Trim().Length == 0)
        {
            MessageBox.Show(
                this,
                "Enter a session title.",
                "Rename session",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            _titleBox.Focus();
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}
