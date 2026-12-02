using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SCOToolBox
{
    /// <summary>
    /// Drop-in dark theme for the WinForms UI. It walks a form's control tree
    /// and re-colors the controls it recognizes (buttons, textboxes, list
    /// boxes/views, tab pages, group boxes, tool strips, etc.), and also
    /// asks Windows to draw the title bar/border in dark mode on Windows 10+.
    ///
    /// USAGE:
    ///   In each form's constructor, right after InitializeComponent():
    ///
    ///       public frmMain()
    ///       {
    ///           InitializeComponent();
    ///           DarkTheme.Apply(this);
    ///       }
    ///
    ///   Do the same in frmCode's and frmAbout's constructors.
    ///   That's it - no designer changes required.
    ///
    /// TOGGLING:
    ///   If you want a Dark/Light switch instead of always-on dark mode,
    ///   see the "Enabled" flag and ToggleAndReapply() at the bottom -
    ///   call that from a menu item / checkbox instead of Apply() directly.
    /// </summary>
    public static class DarkTheme
    {
        // ---- Palette -------------------------------------------------
        public static readonly Color FormBack = Color.FromArgb(32, 32, 32);
        public static readonly Color PanelBack = Color.FromArgb(37, 37, 38);
        public static readonly Color ControlBack = Color.FromArgb(51, 51, 55);
        public static readonly Color ControlBackLight = Color.FromArgb(62, 62, 66);
        public static readonly Color BorderColor = Color.FromArgb(80, 80, 83);
        public static readonly Color TextColor = Color.FromArgb(235, 235, 235);
        public static readonly Color DisabledText = Color.FromArgb(140, 140, 140);
        public static readonly Color AccentColor = Color.FromArgb(0, 122, 204);
        public static readonly Color AccentHover = Color.FromArgb(28, 151, 234);

        public static bool Enabled { get; private set; }

        /// <summary>Apply the dark theme to a form and everything inside it.</summary>
        public static void Apply(Form form)
        {
            Enabled = true;
            ApplyCore(form);
        }

        /// <summary>Re-apply theme to a form that was already dark, e.g. after adding controls at runtime.</summary>
        public static void Refresh(Form form)
        {
            if (Enabled) ApplyCore(form);
        }

        /// <summary>Flip Enabled and re-theme (or revert - see ResetToSystemColors) a form. Wire this to a menu item if you want a toggle.</summary>
        public static void ToggleAndReapply(Form form)
        {
            if (Enabled)
            {
                Enabled = false;
                ResetToSystemColors(form);
            }
            else
            {
                Apply(form);
            }
        }

        private static void ApplyCore(Form form)
        {
            form.BackColor = FormBack;
            form.ForeColor = TextColor;

            StyleContainer(form.Controls);

            if (form.IsHandleCreated)
                TryUseImmersiveDarkMode(form.Handle);
            else
                form.HandleCreated += (s, e) => TryUseImmersiveDarkMode(form.Handle);
        }

        private static void StyleContainer(Control.ControlCollection controls)
        {
            foreach (Control control in controls)
            {
                StyleControl(control);

                if (control.Controls != null && control.Controls.Count > 0)
                    StyleContainer(control.Controls);
            }
        }

        private static void StyleControl(Control control)
        {
            if (control is Button)
            {
                Button btn = (Button)control;
                btn.BackColor = ControlBack;
                btn.ForeColor = TextColor;
                btn.FlatStyle = FlatStyle.Flat;
                btn.FlatAppearance.BorderColor = BorderColor;
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.MouseOverBackColor = ControlBackLight;
                btn.FlatAppearance.MouseDownBackColor = AccentColor;
                btn.UseVisualStyleBackColor = false;
            }
            else if (control is TextBoxBase) // TextBox, RichTextBox
            {
                control.BackColor = ControlBack;
                control.ForeColor = TextColor;
                if (control is TextBox) ((TextBox)control).BorderStyle = BorderStyle.FixedSingle;
                if (control is RichTextBox) ((RichTextBox)control).BorderStyle = BorderStyle.FixedSingle;
            }
            else if (control is ListBox)
            {
                ListBox lst = (ListBox)control;
                lst.BackColor = ControlBack;
                lst.ForeColor = TextColor;
                lst.BorderStyle = BorderStyle.FixedSingle;
            }
            else if (control is CheckedListBox)
            {
                CheckedListBox clb = (CheckedListBox)control;
                clb.BackColor = ControlBack;
                clb.ForeColor = TextColor;
                clb.BorderStyle = BorderStyle.FixedSingle;
            }
            else if (control is ListView)
            {
                ListView lv = (ListView)control;
                lv.BackColor = ControlBack;
                lv.ForeColor = TextColor;
                lv.BorderStyle = BorderStyle.FixedSingle;
                lv.OwnerDraw = true;
                lv.DrawColumnHeader -= ListView_DrawColumnHeader;
                lv.DrawColumnHeader += ListView_DrawColumnHeader;
                lv.DrawItem -= ListView_DrawItem;
                lv.DrawItem += ListView_DrawItem;
                lv.DrawSubItem -= ListView_DrawSubItem;
                lv.DrawSubItem += ListView_DrawSubItem;
            }
            else if (control is ComboBox)
            {
                ComboBox cmb = (ComboBox)control;
                cmb.BackColor = ControlBack;
                cmb.ForeColor = TextColor;
                cmb.FlatStyle = FlatStyle.Flat;
            }
            else if (control is CheckBox)
            {
                control.ForeColor = control.Enabled ? TextColor : DisabledText;
                ((CheckBox)control).FlatStyle = FlatStyle.Flat;
            }
            else if (control is RadioButton)
            {
                control.ForeColor = control.Enabled ? TextColor : DisabledText;
                ((RadioButton)control).FlatStyle = FlatStyle.Flat;
            }
            else if (control is GroupBox)
            {
                control.ForeColor = TextColor;
                control.BackColor = FormBack;
            }
            else if (control is TabControl)
            {
                TabControl tc = (TabControl)control;
                tc.BackColor = FormBack;
                tc.DrawMode = TabDrawMode.OwnerDrawFixed;
                tc.DrawItem -= TabControl_DrawItem;
                tc.DrawItem += TabControl_DrawItem;
            }
            else if (control is TabPage)
            {
                control.BackColor = PanelBack;
                control.ForeColor = TextColor;
            }
            else if (control is ToolStrip) // also covers MenuStrip, StatusStrip
            {
                ToolStrip ts = (ToolStrip)control;
                ts.BackColor = PanelBack;
                ts.ForeColor = TextColor;
                ts.Renderer = new DarkToolStripRenderer();
                StyleToolStripItems(ts.Items);
            }
            else if (control is Panel)
            {
                // Leave panels that carry a designer BackgroundImage (e.g. the
                // header banner) alone so the artwork isn't tinted; only
                // recolor plain panels.
                if (((Panel)control).BackgroundImage == null)
                    control.BackColor = FormBack;
                control.ForeColor = TextColor;
            }
            else if (control is Label)
            {
                control.ForeColor = control.Enabled ? TextColor : DisabledText;
            }
            else if (control is ProgressBar)
            {
                // Standard ProgressBar ignores BackColor/ForeColor under visual
                // styles. Leave as-is; a custom owner-drawn bar would be needed
                // for a fully dark progress bar.
            }
            else if (control is PictureBox)
            {
                control.BackColor = FormBack;
            }
            else
            {
                // Fallback for anything else (Panel-like third-party controls, etc.)
                control.BackColor = FormBack;
                control.ForeColor = TextColor;
            }
        }

        private static void StyleToolStripItems(ToolStripItemCollection items)
        {
            foreach (ToolStripItem item in items)
            {
                item.ForeColor = TextColor;

                if (item is ToolStripComboBox)
                {
                    ComboBox cmb = ((ToolStripComboBox)item).ComboBox;
                    if (cmb != null)
                    {
                        cmb.BackColor = ControlBack;
                        cmb.ForeColor = TextColor;
                        cmb.FlatStyle = FlatStyle.Flat;
                    }
                }
                else if (item is ToolStripDropDownItem)
                {
                    ToolStripDropDownItem dd = (ToolStripDropDownItem)item;
                    dd.DropDown.BackColor = PanelBack;
                    dd.DropDown.ForeColor = TextColor;
                    if (dd.DropDown is ToolStripDropDownMenu)
                        ((ToolStripDropDownMenu)dd.DropDown).Renderer = new DarkToolStripRenderer();
                    StyleToolStripItems(dd.DropDownItems);
                }
            }
        }

        // ---- Owner-draw handlers for controls that ignore BackColor -----

        private static void TabControl_DrawItem(object sender, DrawItemEventArgs e)
        {
            TabControl tc = (TabControl)sender;
            TabPage page = tc.TabPages[e.Index];
            Rectangle rect = tc.GetTabRect(e.Index);
            bool selected = e.Index == tc.SelectedIndex;

            using (SolidBrush back = new SolidBrush(selected ? ControlBackLight : PanelBack))
                e.Graphics.FillRectangle(back, rect);

            TextRenderer.DrawText(e.Graphics, page.Text, tc.Font, rect, TextColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private static void ListView_DrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            using (SolidBrush back = new SolidBrush(ControlBackLight))
                e.Graphics.FillRectangle(back, e.Bounds);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, e.Font, e.Bounds, TextColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.LeftAndRightPadding);
        }

        private static void ListView_DrawItem(object sender, DrawListViewItemEventArgs e)
        {
            // Details view draws via DrawSubItem; this covers other views.
            e.DrawDefault = true;
        }

        private static void ListView_DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            bool selected = e.Item.Selected;
            Color back = selected ? AccentColor : ControlBack;
            using (SolidBrush b = new SolidBrush(back))
                e.Graphics.FillRectangle(b, e.Bounds);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, e.Item.Font, e.Bounds, TextColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.LeftAndRightPadding);
        }

        // ---- Windows 10/11 dark title bar --------------------------------

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;      // Win10 20H1+ / Win11
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19;  // Win10 pre-20H1

        private static void TryUseImmersiveDarkMode(IntPtr handle)
        {
            if (handle == IntPtr.Zero) return;
            if (Environment.OSVersion.Version.Major < 10) return; // no-op below Win10

            int useDark = Enabled ? 1 : 0;
            int hr = DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
            if (hr != 0)
                DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref useDark, sizeof(int));
        }

        // ---- Optional: revert a form to default system colors -----------

        private static void ResetToSystemColors(Form form)
        {
            form.BackColor = SystemColors.Control;
            form.ForeColor = SystemColors.ControlText;
            ResetContainer(form.Controls);
            if (form.IsHandleCreated) TryUseImmersiveDarkMode(form.Handle);
        }

        private static void ResetContainer(Control.ControlCollection controls)
        {
            foreach (Control control in controls)
            {
                control.BackColor = SystemColors.Control;
                control.ForeColor = SystemColors.ControlText;

                if (control is Button) ((Button)control).FlatStyle = FlatStyle.System;
                if (control is CheckBox) ((CheckBox)control).FlatStyle = FlatStyle.System;
                if (control is RadioButton) ((RadioButton)control).FlatStyle = FlatStyle.System;
                if (control is ListView) ((ListView)control).OwnerDraw = false;
                if (control is TabControl) ((TabControl)control).DrawMode = TabDrawMode.Normal;
                if (control is ToolStrip) ((ToolStrip)control).Renderer = new ToolStripProfessionalRenderer();

                if (control.Controls != null && control.Controls.Count > 0)
                    ResetContainer(control.Controls);
            }
        }
    }

    /// <summary>Custom renderer so MenuStrip/ToolStrip/StatusStrip actually look dark (default renderer ignores BackColor for gradients/borders).</summary>
    public class DarkToolStripRenderer : ToolStripProfessionalRenderer
    {
        public DarkToolStripRenderer() : base(new DarkColorTable()) { }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = DarkTheme.TextColor;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = DarkTheme.TextColor;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (Pen pen = new Pen(DarkTheme.BorderColor))
                e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }
    }

    public class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripGradientBegin { get { return DarkTheme.PanelBack; } }
        public override Color ToolStripGradientMiddle { get { return DarkTheme.PanelBack; } }
        public override Color ToolStripGradientEnd { get { return DarkTheme.PanelBack; } }
        public override Color ImageMarginGradientBegin { get { return DarkTheme.PanelBack; } }
        public override Color ImageMarginGradientMiddle { get { return DarkTheme.PanelBack; } }
        public override Color ImageMarginGradientEnd { get { return DarkTheme.PanelBack; } }
        public override Color MenuBorder { get { return DarkTheme.BorderColor; } }
        public override Color MenuItemBorder { get { return DarkTheme.AccentColor; } }
        public override Color MenuItemSelected { get { return DarkTheme.ControlBackLight; } }
        public override Color MenuItemSelectedGradientBegin { get { return DarkTheme.ControlBackLight; } }
        public override Color MenuItemSelectedGradientEnd { get { return DarkTheme.ControlBackLight; } }
        public override Color MenuItemPressedGradientBegin { get { return DarkTheme.AccentColor; } }
        public override Color MenuItemPressedGradientEnd { get { return DarkTheme.AccentColor; } }
        public override Color ButtonSelectedHighlight { get { return DarkTheme.ControlBackLight; } }
        public override Color ButtonSelectedBorder { get { return DarkTheme.AccentColor; } }
        public override Color ButtonPressedGradientBegin { get { return DarkTheme.AccentColor; } }
        public override Color ButtonPressedGradientEnd { get { return DarkTheme.AccentColor; } }
        public override Color ButtonCheckedGradientBegin { get { return DarkTheme.ControlBackLight; } }
        public override Color ButtonCheckedGradientEnd { get { return DarkTheme.ControlBackLight; } }
        public override Color SeparatorDark { get { return DarkTheme.BorderColor; } }
        public override Color SeparatorLight { get { return DarkTheme.BorderColor; } }
    }
}
