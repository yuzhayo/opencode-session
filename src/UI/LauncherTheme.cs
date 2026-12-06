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

    // Conversation bubble surfaces, one pair per message kind so tools,
    // reasoning and system rows read differently from user/assistant chat.
    public static readonly Color BubbleUserBackground = Color.FromArgb(38, 70, 58);
    public static readonly Color BubbleUserBorder = Color.FromArgb(62, 102, 86);
    public static readonly Color BubbleAssistantBackground = Color.FromArgb(33, 33, 33);
    public static readonly Color BubbleAssistantBorder = Color.FromArgb(52, 52, 52);
    public static readonly Color BubbleToolBackground = Color.FromArgb(22, 38, 46);
    public static readonly Color BubbleToolBorder = Color.FromArgb(38, 68, 82);
    public static readonly Color BubbleReasoningBackground = Color.FromArgb(30, 30, 30);
    public static readonly Color BubbleReasoningBorder = Color.FromArgb(46, 46, 46);
    public static readonly Color BubbleSystemBackground = Color.FromArgb(46, 37, 22);
    public static readonly Color BubbleSystemBorder = Color.FromArgb(80, 63, 36);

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
