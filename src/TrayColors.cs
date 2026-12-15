using System.Drawing;
using System.Windows.Forms;

namespace Deskmark
{
    // The notification area menu is a WinForms control, outside the WPF resource tree.
    sealed class TrayColors : ProfessionalColorTable
    {
        readonly Color card, selected, line, accent, text;

        public TrayColors(Theme theme)
        {
            card=ColorTranslator.FromHtml(theme.Card);
            selected=ColorTranslator.FromHtml(theme.Selected);
            line=ColorTranslator.FromHtml(theme.Line);
            accent=ColorTranslator.FromHtml(theme.Accent);
            text=ColorTranslator.FromHtml(theme.Body);
        }

        public void Apply(ContextMenuStrip menu)
        {
            menu.Renderer=new ToolStripProfessionalRenderer(this) { RoundedEdges=false };
            menu.ForeColor=text;
            menu.BackColor=card;
            foreach(ToolStripItem item in menu.Items) item.ForeColor=text;
        }

        public override Color ToolStripDropDownBackground { get { return card; } }
        public override Color ImageMarginGradientBegin { get { return card; } }
        public override Color ImageMarginGradientMiddle { get { return card; } }
        public override Color ImageMarginGradientEnd { get { return card; } }
        public override Color MenuItemSelected { get { return selected; } }
        public override Color MenuItemBorder { get { return selected; } }
        public override Color MenuBorder { get { return line; } }
        public override Color SeparatorDark { get { return line; } }
        public override Color SeparatorLight { get { return card; } }
        public override Color CheckBackground { get { return accent; } }
        public override Color CheckSelectedBackground { get { return accent; } }
        public override Color CheckPressedBackground { get { return accent; } }
    }
}
