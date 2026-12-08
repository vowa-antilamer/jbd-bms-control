namespace BmsApp;

public sealed class CloneReportDialog : Form
{
    public CloneReportDialog(IReadOnlyList<JbdBle.ParamApplyResult> items, bool saved)
    {
        Text = Loc.T("clone.report");
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(760, 480);
        Font = new Font("Segoe UI", 9);
        BackColor = Theme.Bg;

        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            ReadOnly = true,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Theme.Card,
            BorderStyle = BorderStyle.None,
            GridColor = Theme.Border,
            EnableHeadersVisualStyles = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        };
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Loc.T("clone.col.param"), FillWeight = 28 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Loc.T("clone.col.backup"), FillWeight = 22 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Loc.T("clone.col.actual"), FillWeight = 22 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Loc.T("clone.col.status"), FillWeight = 28 });
        foreach (var r in items)
        {
            int i = grid.Rows.Add(r.Name, r.Backup, r.Actual, r.Status);
            var color = r.Status == "OK" ? Theme.Green : r.Status == "MISMATCH" ? Theme.Amber : Theme.Red;
            grid.Rows[i].Cells[3].Style.ForeColor = color;
        }

        var top = new Label
        {
            Dock = DockStyle.Top,
            Height = 32,
            Padding = new Padding(12, 9, 0, 0),
            ForeColor = saved ? Theme.Green : Theme.Red,
            Text = Loc.T(saved ? "clone.saved" : "clone.notsaved"),
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
        };
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(10) };
        var close = new Button { Text = Loc.T("dlg.close"), Width = 100, Height = 30, DialogResult = DialogResult.OK };
        bottom.Controls.Add(close);

        Controls.Add(grid);
        Controls.Add(top);
        Controls.Add(bottom);
        AcceptButton = close;
    }
}
