namespace opencodesessionlauncher;

internal static class LauncherTheme
{
    public static readonly Color WindowBackground = Color.FromArgb(10, 10, 10);
    public static readonly Color PanelBackground = Color.FromArgb(18, 18, 18);
    public static readonly Color RaisedBackground = Color.FromArgb(28, 28, 28);
    public static readonly Color Border = Color.FromArgb(48, 48, 48);
    public static readonly Color PrimaryText = Color.FromArgb(238, 238, 238);
    public static readonly Color SecondaryText = Color.FromArgb(166, 166, 166);
    public static readonly Color Accent = Color.FromArgb(212, 160, 61);
    public static readonly Color Selection = Color.FromArgb(68, 53, 25);
    public static readonly Color Tool = Color.FromArgb(115, 190, 220);
    public static readonly Color Reasoning = Color.FromArgb(145, 145, 145);
    public static readonly Color System = Color.FromArgb(224, 166, 92);

    public static void ApplyDarkMenu(ContextMenuStrip menu)
    {
        menu.BackColor = RaisedBackground;
        menu.ForeColor = PrimaryText;
        menu.Renderer = new DarkMenuRenderer();
    }

    private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer()
            : base(new DarkMenuColors())
        {
        }

        private sealed class DarkMenuColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => RaisedBackground;
            public override Color MenuStripGradientBegin => RaisedBackground;
            public override Color MenuStripGradientEnd => RaisedBackground;
            public override Color ImageMarginGradientBegin => RaisedBackground;
            public override Color ImageMarginGradientMiddle => RaisedBackground;
            public override Color ImageMarginGradientEnd => RaisedBackground;
            public override Color MenuItemSelected => Selection;
            public override Color MenuItemSelectedGradientBegin => Selection;
            public override Color MenuItemSelectedGradientEnd => Selection;
            public override Color MenuItemPressedGradientBegin => Selection;
            public override Color MenuItemPressedGradientEnd => Selection;
            public override Color MenuItemBorder => Border;
            public override Color MenuBorder => Border;
        }
    }
}
