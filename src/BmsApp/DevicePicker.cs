namespace BmsApp;

public sealed class DevicePicker : Form
{
    private readonly ListView _list = new();
    private readonly CheckBox _showAll = new() { AutoSize = true };
    private readonly Label _hint = new() { Dock = DockStyle.Top, Height = 28, ForeColor = Theme.Muted, Padding = new Padding(10, 8, 0, 0) };
    private readonly Button _refresh = new() { Width = 100, Height = 30 };
    private readonly Button _ok = new() { Width = 100, Height = 30, DialogResult = DialogResult.OK };
    private readonly Button _cancel = new() { Width = 100, Height = 30, DialogResult = DialogResult.Cancel };
    private readonly Func<Task<List<JbdBle.BleDevice>>> _rescan;

    private List<JbdBle.BleDevice> _devices;

    public JbdBle.BleDevice? Selected { get; private set; }

    public DevicePicker(List<JbdBle.BleDevice> devices, Func<Task<List<JbdBle.BleDevice>>> rescan)
    {
        _devices = devices;
        _rescan = rescan;
        Text = Loc.T("picker.title");
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(660, 430);
        Font = new Font("Segoe UI", 9);
        BackColor = Theme.Bg;

        _list.Dock = DockStyle.Fill;
        _list.View = View.Details;
        _list.FullRowSelect = true;
        _list.GridLines = false;
        _list.HideSelection = false;
        _list.Columns.Add(Loc.T("picker.name"), 230);
        _list.Columns.Add(Loc.T("picker.address"), 150);
        _list.Columns.Add(Loc.T("picker.rssi"), 70);
        _list.Columns.Add(Loc.T("picker.type"), 90);
        _list.DoubleClick += (_, _) => Choose();
        _list.SelectedIndexChanged += (_, _) => _ok.Enabled = _list.SelectedItems.Count > 0;

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(10) };
        _ok.Text = Loc.T("picker.choose");
        _cancel.Text = Loc.T("dlg.cancel");
        _refresh.Text = Loc.T("picker.refresh");
        bottom.Controls.Add(_ok);
        bottom.Controls.Add(_cancel);
        bottom.Controls.Add(_refresh);

        var top = new Panel { Dock = DockStyle.Top, Height = 58 };
        _hint.Dock = DockStyle.Top;
        _showAll.Text = Loc.T("picker.showall");
        _showAll.Dock = DockStyle.Top;
        _showAll.Padding = new Padding(10, 2, 0, 0);
        _showAll.CheckedChanged += (_, _) => Fill();
        top.Controls.Add(_showAll);
        top.Controls.Add(_hint);

        Controls.Add(_list);
        Controls.Add(top);
        Controls.Add(bottom);
        AcceptButton = _ok;
        CancelButton = _cancel;

        _ok.Click += (_, _) => Choose();
        _refresh.Click += async (_, _) => await RefreshAsync();

        _showAll.Checked = !devices.Any(d => d.IsJbd);
        Fill();
    }

    private void Fill()
    {
        _list.BeginUpdate();
        _list.Items.Clear();
        var visible = _devices.Where(d => _showAll.Checked || d.IsJbd).ToList();
        foreach (var d in visible)
        {
            var item = new ListViewItem(string.IsNullOrWhiteSpace(d.Name) ? Loc.T("picker.noname") : d.Name);
            item.SubItems.Add(JbdBle.FormatAddress(d.Address));
            item.SubItems.Add($"{d.Rssi} dBm");
            item.SubItems.Add(d.IsJbd ? Loc.T("picker.jbd") : Loc.T("picker.ble"));
            item.Tag = d;
            if (d.IsJbd) item.ForeColor = Theme.Text;
            _list.Items.Add(item);
        }
        _list.EndUpdate();
        if (_list.Items.Count > 0) _list.Items[0].Selected = true;
        int jbd = _devices.Count(d => d.IsJbd);
        _hint.Text = Loc.F("picker.found", _devices.Count, jbd);
        _ok.Enabled = _list.SelectedItems.Count > 0;
    }

    private async Task RefreshAsync()
    {
        _refresh.Enabled = false;
        _hint.Text = Loc.T("picker.scanning");
        try
        {
            _devices = await _rescan();
            Fill();
        }
        catch (Exception ex)
        {
            _hint.Text = Loc.F("raw.status_err", ex.Message);
        }
        finally
        {
            _refresh.Enabled = true;
        }
    }

    private void Choose()
    {
        if (_list.SelectedItems.Count == 0) return;
        if (_list.SelectedItems[0].Tag is not JbdBle.BleDevice dev) return;
        Selected = dev;
        DialogResult = DialogResult.OK;
        Close();
    }
}
