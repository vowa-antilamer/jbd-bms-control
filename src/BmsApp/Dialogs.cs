using System.Globalization;

namespace BmsApp;

public class ParamDialog : Form
{
    private readonly TextBox _name = new();
    private readonly TextBox _reg = new() { Text = "0x00" };
    private readonly ComboBox _kind = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _scale = new() { Text = "1" };
    private readonly TextBox _unit = new();
    private readonly TextBox _group = new();
    private readonly TextBox _desc = new();

    public ParamDef Result { get; private set; } = new();

    public ParamDialog(ParamDef? existing = null)
    {
        Text = Loc.T(existing == null ? "dlg.add.title" : "dlg.edit.title");
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(520, 360);
        Font = new Font("Segoe UI", 9);

        _kind.Items.AddRange(new object[] { "u16", "s16", "temp", "date", "str" });
        _group.Text = Loc.T("group.other");
        _kind.SelectedIndex = 0;

        if (existing != null)
        {
            _name.Text = existing.Name;
            _reg.Text = existing.Reg;
            _kind.SelectedItem = existing.Kind;
            _scale.Text = existing.Scale.ToString(CultureInfo.InvariantCulture);
            _unit.Text = existing.Unit;
            _group.Text = existing.Group;
            _desc.Text = existing.Desc;
        }

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(14) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Add(table, Loc.T("dlg.field.name"), _name);
        Add(table, Loc.T("dlg.field.reg"), _reg);
        Add(table, Loc.T("dlg.field.kind"), _kind);
        Add(table, Loc.T("dlg.field.scale"), _scale);
        Add(table, Loc.T("dlg.field.unit"), _unit);
        Add(table, Loc.T("dlg.field.group"), _group);
        Add(table, Loc.T("dlg.field.desc"), _desc);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 44, Padding = new Padding(10) };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Width = 90, Height = 30 };
        var cancel = new Button { Text = Loc.T("dlg.cancel"), DialogResult = DialogResult.Cancel, Width = 90, Height = 30 };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);

        Controls.Add(table);
        Controls.Add(buttons);
        AcceptButton = ok;
        CancelButton = cancel;
        ok.Click += (_, _) => { if (!ValidateInput()) { DialogResult = DialogResult.None; } };
    }

    private static void Add(TableLayoutPanel t, string label, Control field)
    {
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Theme.Muted }, 0, t.RowCount - 1);
        field.Dock = DockStyle.Fill;
        t.Controls.Add(field, 1, t.RowCount - 1);
    }

    private bool ValidateInput()
    {
        var name = _name.Text.Trim();
        if (string.IsNullOrWhiteSpace(name) || !name.All(c => char.IsLetterOrDigit(c) || c == '_'))
        {
            MessageBox.Show(this, Loc.T("dlg.err.name"), Loc.T("msg.error_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        if (!TryParseReg(_reg.Text, out ushort reg))
        {
            MessageBox.Show(this, Loc.T("dlg.err.reg"), Loc.T("msg.error_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        if (!double.TryParse(_scale.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double scale) || scale <= 0)
        {
            MessageBox.Show(this, Loc.T("dlg.err.scale"), Loc.T("msg.error_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        Result = new ParamDef
        {
            Name = name,
            Reg = $"0x{reg:X2}",
            Kind = _kind.SelectedItem?.ToString() ?? "u16",
            Scale = scale,
            Unit = _unit.Text.Trim(),
            Group = string.IsNullOrWhiteSpace(_group.Text) ? Loc.T("group.other") : _group.Text.Trim(),
            Desc = _desc.Text.Trim(),
        };
        return true;
    }

    public static bool TryParseReg(string text, out ushort reg)
    {
        reg = 0;
        text = text.Trim().Replace("0x", "").Replace("0X", "");
        return ushort.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out reg);
    }
}

public class RawDialog : Form
{
    private readonly JbdBle _bms;
    private readonly TextBox _reg = new() { Text = "0x24", Width = 80 };
    private readonly Label _out = new() { AutoSize = false, Dock = DockStyle.Fill, Font = new Font("Consolas", 9), Text = "—" };
    private readonly TextBox _hex = new() { Width = 220, Font = new Font("Consolas", 9) };
    private readonly Label _status = new() { Dock = DockStyle.Bottom, Height = 24, ForeColor = Theme.Muted };

    public RawDialog(JbdBle bms)
    {
        _bms = bms;
        Text = Loc.T("raw.title");
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(460, 300);
        Font = new Font("Segoe UI", 9);

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(10) };
        top.Controls.Add(new Label { Text = Loc.T("raw.reg"), AutoSize = true, Margin = new Padding(0, 9, 4, 0) });
        top.Controls.Add(_reg);
        var read = new Button { Text = Loc.T("raw.read"), Height = 28, Width = 90 };
        top.Controls.Add(read);

        var writePanel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(10) };
        writePanel.Controls.Add(new Label { Text = Loc.T("raw.data"), AutoSize = true, Margin = new Padding(0, 9, 4, 0) });
        writePanel.Controls.Add(_hex);
        var write = new Button { Text = Loc.T("raw.write"), Height = 28, Width = 90 };
        writePanel.Controls.Add(write);

        Controls.Add(_out);
        Controls.Add(writePanel);
        Controls.Add(_status);
        Controls.Add(top);

        read.Click += async (_, _) => await ReadAsync();
        write.Click += async (_, _) => await WriteAsync();
    }

    private async Task ReadAsync()
    {
        try
        {
            if (!ParamDialog.TryParseReg(_reg.Text, out ushort reg)) { _status.Text = Loc.T("raw.badreg"); return; }
            var data = await _bms.ReadRawRegisterAsync((byte)reg);
            string hex = string.Join(" ", data.Select(b => b.ToString("X2")));
            int word = data.Length >= 2 ? (data[0] << 8 | data[1]) : 0;
            _out.Text = $"0x{reg:X2}  len={data.Length}\r\nhex: {hex}\r\nu16: {word}   s16: {(word >= 0x8000 ? word - 0x10000 : word)}";
            _status.Text = "OK";
        }
        catch (Exception ex) { _status.Text = Loc.F("raw.status_err", ex.Message); }
    }

    private async Task WriteAsync()
    {
        try
        {
            if (!ParamDialog.TryParseReg(_reg.Text, out ushort reg)) { _status.Text = Loc.T("raw.badreg"); return; }
            var hex = _hex.Text.Replace("0x", "").Replace(",", " ").Replace("-", " ");
            var parts = hex.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var bytes = parts.Select(p => Convert.ToByte(p, 16)).ToArray();
            if (bytes.Length == 0) { _status.Text = Loc.T("raw.empty"); return; }
            if (MessageBox.Show(this, Loc.F("raw.confirm", bytes.Length, reg), Loc.T("msg.confirm_title"), MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            await _bms.WriteRawRegisterAsync((byte)reg, bytes, save: true);
            _status.Text = Loc.T("raw.written");
        }
        catch (Exception ex) { _status.Text = Loc.F("raw.status_err", ex.Message); }
    }
}
