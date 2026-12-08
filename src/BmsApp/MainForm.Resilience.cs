namespace BmsApp;

public sealed partial class MainForm
{
    private static bool IsLinkError(Exception ex) =>
        ex is TimeoutException ||
        ex.Message.Contains("disposed", StringComparison.OrdinalIgnoreCase) ||
        ex.Message.Contains("0x800710D9", StringComparison.OrdinalIgnoreCase) ||
        ex.Message.Contains("not connected", StringComparison.OrdinalIgnoreCase) ||
        ex.Message.Contains("Unreachable", StringComparison.OrdinalIgnoreCase);

    private async Task ReconnectAsync()
    {
        var text = _addr.Text.Trim();
        _bms.Dispose();
        _connected = false;
        UpdateUiState();
        Log(Loc.T("log.reconnect"));
        await _bms.ConnectAsync(JbdBle.ParseAddress(text), attempts: 1);
        _connected = true;
        _connectedAddress = text;
        UpdateUiState();
        Log(Loc.T("log.reconnected"));
    }

    private async Task<BasicInfo> ReadBasicAsync()
    {
        try { return await _bms.ReadBasicAsync(); }
        catch (Exception ex) when (IsLinkError(ex))
        {
            await ReconnectAsync();
            return await _bms.ReadBasicAsync();
        }
    }

    private async Task<int[]> ReadCellsAsync(int count)
    {
        try { return await _bms.ReadCellsAsync(count); }
        catch (Exception ex) when (IsLinkError(ex))
        {
            await ReconnectAsync();
            return await _bms.ReadCellsAsync(count);
        }
    }

    private async Task<Dictionary<string, string>> ReadParamsAsync()
    {
        try { return await _bms.ReadParamsAsync(); }
        catch (Exception ex) when (IsLinkError(ex))
        {
            await ReconnectAsync();
            return await _bms.ReadParamsAsync();
        }
    }
}
