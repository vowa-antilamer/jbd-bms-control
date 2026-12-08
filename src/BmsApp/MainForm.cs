using System.Text;
using System.Text.Json;

namespace BmsApp;

public sealed partial class MainForm : Form
{
    private readonly JbdBle _bms = new();
    private readonly Dictionary<string, string> _original = new();
    private readonly bool _auto;
    private readonly AppSettings _settings = AppSettings.Load();
    private bool _filling;

    private readonly Label _lblAddress = new() { AutoSize = true, Margin = new Padding(0, 9, 6, 0), ForeColor = Theme.Muted };
    private readonly Label _lblLang = new() { AutoSize = true, Margin = new Padding(14, 9, 4, 0), ForeColor = Theme.Muted };
    private readonly ComboBox _langCombo = new() { Width = 64, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 4, 0, 0) };
    private readonly TextBox _addr = new() { Width = 160 };
    private readonly Card _cardV = new() { Accent = Theme.Accent };
    private readonly Card _cardA = new() { Accent = Theme.Green };
    private readonly Card _cardSoc = new() { Accent = Theme.Accent };
    private readonly Card _cardCap = new() { Accent = Theme.Amber };
    private readonly Card _cardT = new() { Accent = Theme.Red };
    private readonly CellGrid _cellGrid = new();
    private readonly Label _cellsInfo = new() { Dock = DockStyle.Top, Height = 24, ForeColor = Theme.Muted, Font = new Font("Segoe UI", 9) };
    private readonly DataGridView _grid = new();
    private readonly TextBox _search = new() { Width = 220 };
    private readonly ComboBox _groupFilter = new() { Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _logBox = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Font = new Font("Consolas", 9), BackColor = Color.FromArgb(15, 23, 42), ForeColor = Color.FromArgb(226, 232, 240), BorderStyle = BorderStyle.None };
    private readonly ToolStripStatusLabel _status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripStatusLabel _connStatus = new() { ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleRight };
    private readonly Panel _banner = new() { Dock = DockStyle.Top, Height = 34, BackColor = Color.FromArgb(254, 226, 226), Visible = false, Padding = new Padding(12, 7, 12, 0) };
    private readonly Label _errorLabel = new() { Dock = DockStyle.Fill, ForeColor = Color.FromArgb(153, 27, 27), AutoEllipsis = true };
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10) };

    private Button _btnFind = null!, _btnConnect = null!, _btnDisconnect = null!, _btnRead = null!, _btnWrite = null!, _btnClone = null!, _btnBackup = null!, _btnRestore = null!;
    private Button _btnAddParam = null!, _btnRemoveParam = null!, _btnRaw = null!;
    private Label _filterLabel = null!;
    private Section _cellsSection = null!, _paramsSection = null!, _logSection = null!;
    private TabPage _logPage = null!;
    private readonly ToolTip _tip = new();
    private bool _busy;
    private bool _connected;
    private bool _changingLang;
    private string _connectedAddress = "";
    private int _lastCellCount;
    private string _lastModel = "";

    public MainForm(bool auto = false)
    {
        _auto = auto;
        Loc.Init(_settings.Language);
        if (!string.IsNullOrWhiteSpace(_settings.LastAddress)) _addr.Text = _settings.LastAddress;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1000, 680);
        Size = new Size(1240, 840);
        BackColor = Theme.Bg;
        Font = new Font("Segoe UI", 9);

        Controls.Add(_tabs);
        _banner.Controls.Add(_errorLabel);
        _banner.Click += (_, _) => _banner.Visible = false;
        _errorLabel.Click += (_, _) => _banner.Visible = false;
        Controls.Add(_banner);
        Controls.Add(BuildToolbar());
        var status = new StatusStrip { BackColor = Theme.Card };
        status.Items.Add(_status);
        status.Items.Add(_connStatus);
        Controls.Add(status);

        BuildOverviewTab();
        BuildParamsTab();
        BuildLogTab();

        _cellGrid.SetCells(Array.Empty<int>());
        _cellsInfo.Text = Loc.T("cells.nodata");

        Loc.Changed += ApplyLocalization;
        FormClosing += (_, _) =>
        {
            Loc.Changed -= ApplyLocalization;
            _bms.Dispose();
            _connected = false;
        };
        ApplyLocalization();
        UpdateUiState();

        Shown += async (_, _) =>
        {
            try
            {
                await ScanAsync();
                if (_auto) await ReadAllAsync();
            }
            catch (Exception ex) { ShowError(FriendlyError(ex)); }
        };
    }

    // ---------------- layout ----------------
    private Control BuildToolbar()
    {
        var panel = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Theme.Card, Padding = new Padding(12, 10, 12, 8) };
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
        flow.Controls.Add(_lblAddress);
        _addr.Margin = new Padding(0, 4, 6, 0);
        flow.Controls.Add(_addr);
        _btnFind = MakeButton(() => ScanAsync());
        _btnConnect = MakeButton(() => ConnectAsync());
        _btnDisconnect = MakeButton(() => { Disconnect(); return Task.CompletedTask; });
        _btnRead = MakeButton(() => ReadAllAsync(), primary: true);
        _btnWrite = MakeButton(() => WriteChangesAsync(), primary: true);
        _btnClone = MakeButton(() => CloneAsync());
        _btnBackup = MakeButton(() => { Backup(); return Task.CompletedTask; });
        _btnRestore = MakeButton(() => { Restore(); return Task.CompletedTask; });
        flow.Controls.AddRange(new Control[] { _btnFind, _btnConnect, _btnDisconnect, _btnRead, _btnWrite, _btnClone, _btnBackup, _btnRestore });
        flow.Controls.Add(_lblLang);
        flow.Controls.Add(_langCombo);
        _langCombo.Items.AddRange(Loc.Languages.Select(l => (object)l.ToUpperInvariant()).ToArray());
        _langCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_changingLang) return;
            if (_langCombo.SelectedIndex < 0 || _langCombo.SelectedIndex >= Loc.Languages.Count) return;
            var lang = Loc.Languages[_langCombo.SelectedIndex];
            _settings.Language = lang;
            _settings.Save();
            Loc.SetLanguage(lang);
        };
        panel.Controls.Add(flow);
        return panel;
    }

    private Button MakeButton(Func<Task> action, bool primary = false)
    {
        var b = new Button
        {
            AutoSize = true,
            Height = 32,
            Margin = new Padding(4, 2, 0, 0),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9, primary ? FontStyle.Bold : FontStyle.Regular),
        };
        b.Click += async (_, _) =>
        {
            SetBusy(true, Loc.T("status.ready") + "…");
            try { await action(); }
            catch (Exception ex)
            {
                if (!_bms.IsConnected) _connected = false;
                ShowError(FriendlyError(ex));
            }
            finally { SetBusy(false, Loc.T("status.ready")); }
        };
        return b;
    }

    private void BuildOverviewTab()
    {
        var page = new TabPage { BackColor = Theme.Bg, Padding = new Padding(8) };
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var cards = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, Margin = new Padding(0) };
        for (int i = 0; i < 5; i++) cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        Card[] all = { _cardV, _cardA, _cardSoc, _cardCap, _cardT };
        for (int i = 0; i < all.Length; i++)
        {
            all[i].Dock = DockStyle.Fill;
            all[i].Margin = new Padding(i == 0 ? 0 : 6, 0, i == all.Length - 1 ? 0 : 6, 6);
            cards.Controls.Add(all[i], i, 0);
        }

        _cellsSection = new Section { Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 0) };
        _cellsSection.Controls.Add(_cellGrid);
        _cellsSection.Controls.Add(_cellsInfo);
        _cellGrid.Dock = DockStyle.Fill;

        root.Controls.Add(cards, 0, 0);
        root.Controls.Add(_cellsSection, 0, 1);
        page.Controls.Add(root);
        _tabs.TabPages.Add(page);
    }

    private void BuildParamsTab()
    {
        var page = new TabPage { BackColor = Theme.Bg, Padding = new Padding(8) };
        _paramsSection = new Section { Dock = DockStyle.Fill };

        var filter = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, WrapContents = false };
        _filterLabel = new Label { AutoSize = true, Margin = new Padding(0, 9, 6, 0), ForeColor = Theme.Muted };
        filter.Controls.Add(_filterLabel);
        filter.Controls.Add(_search);
        _search.Margin = new Padding(0, 5, 10, 0);
        filter.Controls.Add(_groupFilter);
        _groupFilter.Margin = new Padding(0, 5, 10, 0);
        _btnAddParam = SmallButton(() => { AddParam(); return Task.CompletedTask; });
        _btnRemoveParam = SmallButton(() => { RemoveParam(); return Task.CompletedTask; });
        _btnRaw = SmallButton(() => { using var d = new RawDialog(_bms); d.ShowDialog(this); return Task.CompletedTask; });
        filter.Controls.Add(_btnAddParam);
        filter.Controls.Add(_btnRemoveParam);
        filter.Controls.Add(_btnRaw);

        _grid.Dock = DockStyle.Fill;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.RowHeadersVisible = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _grid.EditMode = DataGridViewEditMode.EditOnEnter;
        _grid.BackgroundColor = Theme.Card;
        _grid.BorderStyle = BorderStyle.None;
        _grid.GridColor = Theme.Border;
        _grid.EnableHeadersVisualStyles = false;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
        _grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(224, 242, 254);
        _grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
        _grid.RowTemplate.Height = 26;
        for (int i = 0; i < 6; i++) _grid.Columns.Add(new DataGridViewTextBoxColumn());
        _grid.Columns[0].ReadOnly = true; _grid.Columns[0].FillWeight = 14;
        _grid.Columns[1].ReadOnly = true; _grid.Columns[1].FillWeight = 16;
        _grid.Columns[2].ReadOnly = true; _grid.Columns[2].FillWeight = 8;
        _grid.Columns[3].FillWeight = 12;
        _grid.Columns[4].ReadOnly = true; _grid.Columns[4].FillWeight = 6;
        _grid.Columns[5].ReadOnly = true; _grid.Columns[5].FillWeight = 44;
        _grid.CellValueChanged += (_, _) => { if (!_filling) MarkChanged(); };
        _grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_grid.IsCurrentCellDirty) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _search.TextChanged += (_, _) => ApplyFilter();
        _groupFilter.SelectedIndexChanged += (_, _) => ApplyFilter();

        _paramsSection.Controls.Add(_grid);
        _paramsSection.Controls.Add(filter);
        page.Controls.Add(_paramsSection);
        _tabs.TabPages.Add(page);
    }

    private void BuildLogTab()
    {
        _logPage = new TabPage { BackColor = Theme.Bg, Padding = new Padding(8) };
        _logSection = new Section { Dock = DockStyle.Fill, Padding = new Padding(10, 40, 10, 10) };
        _logSection.Controls.Add(_logBox);
        _logPage.Controls.Add(_logSection);
        _tabs.TabPages.Add(_logPage);
    }

    private Button SmallButton(Func<Task> action)
    {
        var b = new Button
        {
            AutoSize = true,
            Height = 28,
            Margin = new Padding(0, 4, 6, 0),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            ForeColor = Theme.Text,
        };
        b.FlatAppearance.BorderColor = Theme.Border;
        b.Click += async (_, _) =>
        {
            try { await action(); }
            catch (Exception ex) { ShowError(FriendlyError(ex)); }
        };
        return b;
    }

    // ---------------- localization ----------------
    private void ApplyLocalization()
    {
        Text = Loc.T("app.title");
        _lblAddress.Text = Loc.T("lbl.address");
        _lblLang.Text = Loc.T("lbl.language");
        _btnFind.Text = Loc.T("btn.find");
        _btnConnect.Text = Loc.T("btn.connect");
        _btnDisconnect.Text = Loc.T("btn.disconnect");
        _btnRead.Text = Loc.T("btn.read");
        _btnWrite.Text = Loc.T("btn.write");
        _btnClone.Text = Loc.T("btn.clone");
        _btnBackup.Text = Loc.T("btn.backup");
        _btnRestore.Text = Loc.T("btn.restore");
        _btnAddParam.Text = Loc.T("btn.addparam");
        _btnRemoveParam.Text = Loc.T("btn.removeparam");
        _btnRaw.Text = Loc.T("btn.raw");
        _filterLabel.Text = Loc.T("filter.label");
        _search.PlaceholderText = Loc.T("filter.search");

        _tabs.TabPages[0].Text = Loc.T("tab.overview");
        _tabs.TabPages[1].Text = Loc.T("tab.params");
        _logPage.Text = Loc.T("tab.log");

        _cardV.Title = Loc.T("card.voltage");
        _cardA.Title = Loc.T("card.current");
        _cardSoc.Title = Loc.T("card.soc");
        _cardCap.Title = Loc.T("card.capacity");
        _cardT.Title = Loc.T("card.temp");
        foreach (var c in new[] { _cardV, _cardA, _cardSoc, _cardCap, _cardT }) c.Invalidate();

        _cellsSection.Title = Loc.T("section.cells");
        _paramsSection.Title = Loc.T("section.params");
        _logSection.Title = Loc.T("section.log");
        _cellsSection.Invalidate();
        _paramsSection.Invalidate();
        _logSection.Invalidate();

        string[] headers = { "grid.group", "grid.param", "grid.reg", "grid.value", "grid.unit", "grid.desc" };
        for (int i = 0; i < headers.Length; i++) _grid.Columns[i].HeaderText = Loc.T(headers[i]);

        if (_grid.Rows.Count == 0)
        {
            _cellsInfo.Text = Loc.T("cells.nodata");
        }

        _changingLang = true;
        _langCombo.SelectedIndex = Math.Max(0, Loc.Languages.ToList().IndexOf(Loc.Lang));
        _changingLang = false;

        FillGroupFilter();
        UpdateUiState();
        if (!_busy) _status.Text = Loc.T("status.ready");
    }

    // ---------------- state ----------------
    private void ShowError(string message)
    {
        Log(Loc.F("log.error", message));
        _errorLabel.Text = message;
        _banner.Visible = true;
        _status.Text = message;
    }

    private static string FriendlyError(Exception ex)
    {
        var m = ex.Message;
        if (ex is TimeoutException || m.Contains("FF00") || m.Contains("no response", StringComparison.OrdinalIgnoreCase)
            || m.Contains("not responding", StringComparison.OrdinalIgnoreCase) || m.Contains("Connection failed", StringComparison.OrdinalIgnoreCase))
            return Loc.T("error.connect");
        return m;
    }

    private void SetBusy(bool busy, string status)
    {
        _busy = busy;
        if (busy) _banner.Visible = false;
        _status.Text = status;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        UpdateUiState();
    }

    private void UpdateUiState()
    {
        if (_btnFind == null) return;
        if (_connected && !_bms.IsConnected) _connected = false;
        bool data = _grid.Rows.Count > 0;
        bool changes = !_filling && data && GetChanges().Count > 0;

        _btnFind.Enabled = !_busy && !_connected;
        _btnConnect.Enabled = !_busy && !_connected;
        _btnDisconnect.Enabled = !_busy && _connected;
        _btnRead.Enabled = !_busy && _connected;
        _btnWrite.Enabled = !_busy && _connected && changes;
        _btnClone.Enabled = !_busy && _connected;
        _btnBackup.Enabled = !_busy && data;
        _btnRestore.Enabled = !_busy && data;
        _addr.Enabled = !_busy && !_connected;

        _tip.SetToolTip(_btnRead, Loc.T(_connected ? "tip.read" : "tip.read.off"));
        _tip.SetToolTip(_btnWrite, Loc.T(!_connected ? "tip.read.off" : changes ? "tip.write" : "tip.write.nochanges"));
        _tip.SetToolTip(_btnFind, Loc.T(_connected ? "tip.find.off" : "tip.find"));
        _tip.SetToolTip(_btnClone, Loc.T("tip.clone"));
        _tip.SetToolTip(_btnBackup, Loc.T(data ? "tip.backup" : "tip.backup.off"));

        StyleButton(_btnFind, primary: false);
        StyleButton(_btnConnect, primary: false);
        StyleButton(_btnDisconnect, primary: false);
        StyleButton(_btnRead, primary: true);
        StyleButton(_btnWrite, primary: true);
        StyleButton(_btnClone, primary: false);
        StyleButton(_btnBackup, primary: false);
        StyleButton(_btnRestore, primary: false);

        _connStatus.Text = Loc.T(_connected ? "status.connected" : "status.disconnected");
        _connStatus.ForeColor = _connected ? Theme.Green : Theme.Muted;
    }

    private static void StyleButton(Button b, bool primary)
    {
        if (b.Enabled)
        {
            b.BackColor = primary ? Theme.Accent : Color.White;
            b.ForeColor = primary ? Color.White : Theme.Text;
            b.FlatAppearance.BorderColor = primary ? Theme.Accent : Theme.Border;
            b.Cursor = Cursors.Hand;
        }
        else
        {
            b.BackColor = Color.FromArgb(226, 232, 240);
            b.ForeColor = Color.FromArgb(148, 163, 184);
            b.FlatAppearance.BorderColor = Color.FromArgb(226, 232, 240);
            b.Cursor = Cursors.Default;
        }
    }

    private void Disconnect()
    {
        _bms.Dispose();
        _connected = false;
        _connectedAddress = "";
        Log(Loc.T("status.disconnected_ok"));
        UpdateUiState();
    }

    private void Log(string text)
    {
        _logBox.AppendText($"{DateTime.Now:HH:mm:ss}  {text}{Environment.NewLine}");
        _status.Text = text;
    }

    private async Task EnsureConnectedAsync()
    {
        var text = _addr.Text.Trim();
        if (_connected && _bms.IsConnected && string.Equals(text, _connectedAddress, StringComparison.OrdinalIgnoreCase)) return;
        if (_bms.IsConnected) _bms.Dispose();
        _connected = false;
        UpdateUiState();
        var address = JbdBle.ParseAddress(text);
        Log(Loc.F("status.connecting", JbdBle.FormatAddress(address)));
        var connectTask = _bms.ConnectAsync(address, attempts: 1, progress: key =>
        {
            if (InvokeRequired) BeginInvoke(new Action(() => Log(Loc.T(key))));
            else Log(Loc.T(key));
        });
        if (await Task.WhenAny(connectTask, Task.Delay(45000)) != connectTask)
        {
            _bms.Dispose();
            UpdateUiState();
            throw new TimeoutException(Loc.T("timeout.connect"));
        }
        await connectTask;
        _connected = true;
        _connectedAddress = text;
        _settings.LastAddress = text;
        _settings.Save();
        UpdateUiState();
        Log(Loc.T("status.connected_ok"));
    }

    // ---------------- actions ----------------
    private async Task ScanAsync()
    {
        Log(Loc.T("status.scanning"));
        var list = await JbdBle.ScanAsync(8000);
        if (list.Count == 0)
        {
            Log(Loc.T("log.nothing"));
        }
        else
        {
            foreach (var d in list) Log($"  {JbdBle.FormatAddress(d.Address)}  {(string.IsNullOrWhiteSpace(d.Name) ? Loc.T("picker.noname") : d.Name)}  {d.Rssi} dBm{(d.IsJbd ? "  [JBD]" : "")}");

            var jbd = list.Where(d => d.IsJbd).ToList();
            if (jbd.Count == 1)
            {
                _addr.Text = JbdBle.FormatAddress(jbd[0].Address);
                Log(Loc.F("log.found_one", _addr.Text, jbd[0].Name));
            }
            else
            {
                using var dlg = new DevicePicker(list, () => JbdBle.ScanAsync(8000));
                if (dlg.ShowDialog(this) == DialogResult.OK && dlg.Selected != null)
                {
                    _addr.Text = JbdBle.FormatAddress(dlg.Selected.Address);
                    Log(Loc.F("log.chosen", _addr.Text, string.IsNullOrWhiteSpace(dlg.Selected.Name) ? Loc.T("picker.noname") : dlg.Selected.Name));
                }
                else Log(Loc.T("log.cancel"));
            }
        }
        UpdateUiState();
        _tabs.SelectedTab = _logPage;
        _logBox.Focus();
    }

    private async Task ConnectAsync()
    {
        if (_connected && _bms.IsConnected) { Log(Loc.T("status.connected_ok")); return; }
        await EnsureConnectedAsync();
        var info = await ReadBasicAsync();
        var cells = await ReadCellsAsync(info.Cells);
        UpdateOverview(info, cells);
        try { _lastModel = await _bms.ReadDeviceNameAsync(); Log(Loc.F("log.model", _lastModel)); } catch { /* not critical */ }
    }

    private async Task ReadAllAsync()
    {
        await EnsureConnectedAsync();
        var info = await ReadBasicAsync();
        var cells = await ReadCellsAsync(info.Cells);
        UpdateOverview(info, cells);
        Log(Loc.F("log.reading", Catalog.Items.Count));
        var values = await ReadParamsAsync();
        _filling = true;
        _original.Clear();
        _grid.Rows.Clear();
        foreach (var p in Catalog.Items)
        {
            values.TryGetValue(p.Name, out var v);
            v ??= "";
            _original[p.Name] = v;
            int idx = _grid.Rows.Add(Catalog.GroupOf(p), p.Name, p.RegText, v, p.Unit, Catalog.DescOf(p));
            _grid.Rows[idx].Tag = p;
            if (v.StartsWith("ERR")) _grid.Rows[idx].DefaultCellStyle.ForeColor = Theme.Red;
        }
        _filling = false;
        ApplyFilter();
        UpdateUiState();
        Log(Loc.F("log.read_done", values.Count));
    }

    private void UpdateOverview(BasicInfo info, int[] cells)
    {
        _cardV.Set(info.Voltage.ToString("0.00"), "V");
        _cardA.Set(info.Current.ToString("+0.00;-0.00"), "A");
        _cardSoc.Set(info.Soc.ToString(), "%");
        _cardCap.Set(info.RemainingAh.ToString("0.00"), "Ah");
        _cardT.Set(info.Temps.Length > 0 ? info.Temps[0].ToString("0.0") : "—", "°C");
        _cellGrid.SetCells(cells);
        _lastCellCount = cells.Length;
        if (cells.Length > 0)
        {
            int spread = cells.Max() - cells.Min();
            string chg = Loc.T((info.Fet & 1) != 0 ? "fet.charge_on" : "fet.charge_off");
            string dsg = Loc.T((info.Fet & 2) != 0 ? "fet.discharge_on" : "fet.discharge_off");
            _cellsInfo.Text = Loc.F("cells.summary", cells.Length, cells.Average() / 1000.0, spread, info.Protection, chg, dsg);
        }
    }

    private void FillGroupFilter()
    {
        string? selected = _groupFilter.SelectedItem?.ToString();
        _groupFilter.Items.Clear();
        _groupFilter.Items.Add(Loc.T("filter.all"));
        foreach (var g in Catalog.Items.Select(p => p.Group).Distinct().OrderBy(g => g))
            _groupFilter.Items.Add(g);
        int idx = 0;
        if (selected != null)
        {
            int found = _groupFilter.Items.IndexOf(selected);
            if (found > 0) idx = found;
        }
        _groupFilter.SelectedIndex = idx;
    }

    private void ApplyFilter()
    {
        string text = _search.Text.Trim();
        string group = _groupFilter.SelectedIndex > 0 ? _groupFilter.SelectedItem?.ToString() ?? "" : "";
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.Tag is not ParamDef p) continue;
            bool okText = text.Length == 0
                || p.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
                || Catalog.DescOf(p).Contains(text, StringComparison.OrdinalIgnoreCase)
                || p.RegText.Contains(text, StringComparison.OrdinalIgnoreCase)
                || Catalog.GroupOf(p).Contains(text, StringComparison.OrdinalIgnoreCase);
            bool okGroup = group.Length == 0 || Catalog.GroupOf(p) == group;
            row.Visible = okText && okGroup;
        }
    }

    private void MarkChanged()
    {
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.Tag is not ParamDef p) continue;
            var cur = row.Cells[3].Value?.ToString() ?? "";
            _original.TryGetValue(p.Name, out var old);
            bool changed = old != null && Catalog.IsChanged(p, old, cur);
            row.DefaultCellStyle.BackColor = changed ? Color.FromArgb(255, 248, 200) : Color.White;
        }
        UpdateUiState();
    }

    private Dictionary<string, string> GetChanges()
    {
        var changes = new Dictionary<string, string>();
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.Tag is not ParamDef p) continue;
            var cur = row.Cells[3].Value?.ToString() ?? "";
            if (cur.StartsWith("ERR")) continue;
            _original.TryGetValue(p.Name, out var old);
            if (old != null && Catalog.IsChanged(p, old, cur)) changes[p.Name] = cur;
        }
        return changes;
    }

    private async Task WriteChangesAsync()
    {
        var changes = GetChanges();
        if (changes.Count == 0) { Log(Loc.T("log.no_changes")); return; }
        var text = new StringBuilder(Loc.T("msg.write_header") + "\n\n");
        foreach (var kv in changes)
        {
            var p = Catalog.ByName(kv.Key);
            text.AppendLine($"{(p == null ? kv.Key : Catalog.DescOf(p))}: {_original[kv.Key]} → {kv.Value} {p?.Unit}");
        }
        if (MessageBox.Show(this, text.ToString(), Loc.T("msg.confirm_title"), MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
            return;

        await EnsureConnectedAsync();
        var info = await ReadBasicAsync();
        if (Math.Abs(info.Current) > 0.5)
        {
            MessageBox.Show(this, Loc.F("msg.write_blocked", info.Current.ToString("+0.00;-0.00")), Loc.T("msg.write_blocked_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Log(Loc.T("log.writing"));
        List<(string Name, string Old, string New)> result;
        try { result = await _bms.WriteParamsAsync(changes, new Progress<string>(Log)); }
        catch (Exception ex) when (IsLinkError(ex))
        {
            await ReconnectAsync();
            result = await _bms.WriteParamsAsync(changes, new Progress<string>(Log));
        }
        foreach (var (name, oldV, newV) in result) Log($"{name}: {oldV} → {newV}");
        Log(Loc.T("log.saved"));
        await ReadAllAsync();
    }


    private async Task CloneAsync()
    {
        using var dlg = new OpenFileDialog { Filter = "JSON|*.json", Title = Loc.T("clone.pick") };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        Dictionary<string, string> backup;
        int backupCells = 0;
        string backupModel = "";
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(dlg.FileName, Encoding.UTF8));
            if (!doc.RootElement.TryGetProperty("parameters", out var pars))
            {
                MessageBox.Show(this, Loc.T("msg.no_params"), Loc.T("msg.error_title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            backup = pars.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString() ?? p.Value.ToString());
            if (doc.RootElement.TryGetProperty("cellCount", out var cc) && cc.TryGetInt32(out int n)) backupCells = n;
            if (doc.RootElement.TryGetProperty("deviceName", out var dn)) backupModel = dn.GetString() ?? "";
        }
        catch (Exception ex)
        {
            ShowError(FriendlyError(ex));
            return;
        }

        var names = backup.Keys.Where(k => Catalog.IsCloneable(k) && Catalog.ByName(k) != null).ToList();
        if (names.Count == 0)
        {
            MessageBox.Show(this, Loc.T("clone.nothing"), Loc.T("msg.error_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        await EnsureConnectedAsync();
        var info = await ReadBasicAsync();
        if (Math.Abs(info.Current) > 0.5)
        {
            MessageBox.Show(this, Loc.F("msg.write_blocked", info.Current.ToString("+0.00;-0.00")), Loc.T("msg.write_blocked_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (backupCells > 0 && backupCells != info.Cells)
        {
            if (MessageBox.Show(this, Loc.F("clone.cell_mismatch", backupCells, info.Cells), Loc.T("msg.confirm_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
        }
        if (!string.IsNullOrWhiteSpace(backupModel))
        {
            string targetModel = "";
            try { targetModel = await _bms.ReadDeviceNameAsync(); } catch { /* ignore */ }
            if (!string.IsNullOrWhiteSpace(targetModel) && !string.Equals(backupModel, targetModel, StringComparison.OrdinalIgnoreCase))
            {
                if (MessageBox.Show(this, Loc.F("clone.model_mismatch", backupModel, targetModel), Loc.T("msg.confirm_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return;
            }
        }
        if (MessageBox.Show(this, Loc.F("clone.confirm", names.Count, _addr.Text), Loc.T("msg.confirm_title"), MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
            return;

        Log(Loc.F("clone.writing", names.Count));
        var dict = names.ToDictionary(n => n, n => backup[n]);
        var result = await _bms.ApplyParamsAsync(dict, new Progress<string>(Log));
        bool ok = result.All(r => r.Status == "OK");
        Log(Loc.T(ok ? "clone.saved" : "clone.notsaved"));
        using var report = new CloneReportDialog(result, ok);
        report.ShowDialog(this);
        UpdateUiState();
    }

    private void AddParam()
    {
        using var dlg = new ParamDialog();
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        Catalog.Add(dlg.Result);
        FillGroupFilter();
        _grid.Rows.Add(dlg.Result.Group, dlg.Result.Name, dlg.Result.RegText, "", dlg.Result.Unit, dlg.Result.Desc);
        _grid.Rows[_grid.Rows.Count - 1].Tag = dlg.Result;
        _original[dlg.Result.Name] = "";
        UpdateUiState();
        Log(Loc.F("log.add_param", dlg.Result.Name, dlg.Result.RegValue));
    }

    private void RemoveParam()
    {
        if (_grid.CurrentRow?.Tag is not ParamDef p) return;
        if (MessageBox.Show(this, Loc.F("msg.delete_text", p.Name), Loc.T("msg.delete_title"), MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        Catalog.Remove(p);
        _grid.Rows.Remove(_grid.CurrentRow);
        _original.Remove(p.Name);
        FillGroupFilter();
        UpdateUiState();
        Log(Loc.F("log.remove_param", p.Name));
    }

    private void Backup()
    {
        using var dlg = new SaveFileDialog { Filter = "JSON|*.json", FileName = $"bms_backup_{DateTime.Now:yyyyMMdd_HHmm}.json" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var values = _grid.Rows.Cast<DataGridViewRow>()
            .Where(r => r.Tag is ParamDef)
            .ToDictionary(r => ((ParamDef)r.Tag!).Name, r => r.Cells[3].Value?.ToString() ?? "");
        var doc = new
        {
            created = DateTime.Now.ToString("s"),
            address = _addr.Text,
            info = _cellsInfo.Text,
            cellCount = _lastCellCount,
            deviceName = _lastModel,
            parameters = values,
            catalog = Catalog.Items,
        };
        File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
        Log(Loc.F("log.backup", dlg.FileName));
    }

    private void Restore()
    {
        using var dlg = new OpenFileDialog { Filter = "JSON|*.json" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        using var doc = JsonDocument.Parse(File.ReadAllText(dlg.FileName, Encoding.UTF8));
        if (!doc.RootElement.TryGetProperty("parameters", out var pars))
        {
            MessageBox.Show(this, Loc.T("msg.no_params"), Loc.T("msg.error_title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        int n = 0;
        foreach (var row in _grid.Rows.Cast<DataGridViewRow>())
        {
            if (row.Tag is not ParamDef p) continue;
            if (pars.TryGetProperty(p.Name, out var v))
            {
                row.Cells[3].Value = v.GetString() ?? v.ToString();
                n++;
            }
        }
        MarkChanged();
        UpdateUiState();
        Log(Loc.F("log.restore", n));
    }
}
