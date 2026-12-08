using System.Collections.Concurrent;
using System.Globalization;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Storage.Streams;

namespace BmsApp;

public sealed class BasicInfo
{
    public double Voltage { get; init; }
    public double Current { get; init; }
    public double RemainingAh { get; init; }
    public double FullAh { get; init; }
    public int Cycles { get; init; }
    public ushort Protection { get; init; }
    public int Soc { get; init; }
    public int Fet { get; init; }
    public int Cells { get; init; }
    public double[] Temps { get; init; } = Array.Empty<double>();
}

public sealed class JbdBle : IDisposable
{
    public static readonly Guid ServiceUuid = new("0000ff00-0000-1000-8000-00805f9b34fb");
    public static readonly Guid NotifyUuid = new("0000ff01-0000-1000-8000-00805f9b34fb");
    public static readonly Guid WriteUuid = new("0000ff02-0000-1000-8000-00805f9b34fb");

    private BluetoothLEDevice? _device;
    private GattCharacteristic? _notify;
    private GattCharacteristic? _write;
    private ulong _address;

    private readonly List<byte> _buf = new();
    private readonly ConcurrentQueue<byte[]> _frames = new();
    private readonly SemaphoreSlim _frameReady = new(0);
    private readonly object _sync = new();

    public bool IsConnected => _device?.ConnectionStatus == BluetoothConnectionStatus.Connected && _write != null;

    // ---------- scanning ----------
    public sealed record BleDevice(ulong Address, string Name, int Rssi, bool IsJbd);

    public static async Task<List<BleDevice>> ScanAsync(int ms = 8000)
    {
        var found = new ConcurrentDictionary<ulong, (string Name, int Rssi, bool IsJbd)>();
        var watcher = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Active };
        watcher.Received += (_, e) =>
        {
            var name = e.Advertisement.LocalName ?? "";
            bool isJbd = e.Advertisement.ServiceUuids.Contains(ServiceUuid)
                         || name.Contains("bigbrother", StringComparison.OrdinalIgnoreCase)
                         || name.Contains("jbd", StringComparison.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(name) || isJbd)
                found[e.BluetoothAddress] = (name, e.RawSignalStrengthInDBm, isJbd);
        };
        watcher.Start();
        await Task.Delay(ms);
        watcher.Stop();
        return found.Select(kv => new BleDevice(kv.Key, kv.Value.Name, kv.Value.Rssi, kv.Value.IsJbd))
                    .OrderByDescending(d => d.IsJbd).ThenByDescending(d => d.Rssi).ToList();
    }

    public static ulong ParseAddress(string mac)
    {
        var hex = mac.Replace(":", "").Replace("-", "").Trim();
        if (hex.Length != 12) throw new FormatException("Expected MAC address AA:BB:CC:DD:EE:FF");
        return ulong.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
    }

    public static string FormatAddress(ulong a) =>
        string.Join(":", Enumerable.Range(0, 6).Select(i => ((a >> (8 * (5 - i))) & 0xFF).ToString("X2")));

    // ---------- connection ----------
    private static async Task<T> WithTimeout<T>(Windows.Foundation.IAsyncOperation<T> op, int ms, string what)
    {
        var task = op.AsTask();
        if (await Task.WhenAny(task, Task.Delay(ms)) != task)
            throw new TimeoutException($"{what}: no response in {ms} ms");
        return await task;
    }

    public async Task ConnectAsync(ulong address, int attempts = 1, Action<string>? progress = null)
    {
        _address = address;
        Exception? last = null;
        for (int i = 0; i < attempts; i++)
        {
            try
            {
                Dispose();
                progress?.Invoke("connect.device");
                _device = await WithTimeout(BluetoothLEDevice.FromBluetoothAddressAsync(address), 7000, "device discovery")
                          ?? throw new InvalidOperationException("BMS not found by address");

                progress?.Invoke("connect.services");
                var svcRes = await WithTimeout(_device.GetGattServicesForUuidAsync(ServiceUuid, BluetoothCacheMode.Uncached), 8000, "services");
                var service = svcRes.Services.FirstOrDefault();
                if (service == null)
                {
                    var all = await WithTimeout(_device.GetGattServicesAsync(BluetoothCacheMode.Uncached), 8000, "services (all)");
                    service = all.Services.FirstOrDefault(s => s.Uuid == ServiceUuid);
                }
                if (service == null) throw new InvalidOperationException("Service FF00 not found");

                progress?.Invoke("connect.chars");
                var nRes = await WithTimeout(service.GetCharacteristicsForUuidAsync(NotifyUuid, BluetoothCacheMode.Uncached), 5000, "FF01");
                var wRes = await WithTimeout(service.GetCharacteristicsForUuidAsync(WriteUuid, BluetoothCacheMode.Uncached), 5000, "FF02");
                _notify = nRes.Characteristics.FirstOrDefault() ?? throw new InvalidOperationException("FF01 not found");
                _write = wRes.Characteristics.FirstOrDefault() ?? throw new InvalidOperationException("FF02 not found");

                _notify.ValueChanged += OnValueChanged;
                progress?.Invoke("connect.notify");
                var cccd = await WithTimeout(_notify.WriteClientCharacteristicConfigurationDescriptorAsync(
                    GattClientCharacteristicConfigurationDescriptorValue.Notify), 5000, "notifications");
                if (cccd != GattCommunicationStatus.Success)
                    throw new InvalidOperationException("Cannot enable FF01 notifications");

                progress?.Invoke("connect.check");
                await ReadRawAsync(0x03, timeoutMs: 5000, retries: 1, expectedReg: 0x03);
                return;
            }
            catch (Exception ex)
            {
                last = ex;
                Dispose();
                if (i < attempts - 1) await Task.Delay(800);
            }
        }
        throw new InvalidOperationException($"Connection failed: {last?.Message}", last);
    }

    private void OnValueChanged(GattCharacteristic sender, GattValueChangedEventArgs args)
    {
        var buffer = args.CharacteristicValue;
        var bytes = new byte[buffer.Length];
        using var reader = DataReader.FromBuffer(buffer);
        reader.ReadBytes(bytes);
        lock (_sync)
        {
            _buf.AddRange(bytes);
            while (true)
            {
                int start = _buf.IndexOf(0xDD);
                if (start < 0) { _buf.Clear(); break; }
                if (start > 0) _buf.RemoveRange(0, start);
                if (_buf.Count < 7) break;
                int len = _buf[3];
                int total = 7 + len;
                if (_buf.Count < total) break;
                var frame = _buf.GetRange(0, total).ToArray();
                _buf.RemoveRange(0, total);
                _frames.Enqueue(frame);
                _frameReady.Release();
            }
        }
    }

    // ---------- protocol ----------
    private static byte[] Frame(byte command, byte reg, byte[] data)
    {
        var payload = new List<byte> { command, reg, (byte)data.Length };
        payload.AddRange(data);
        int sum = payload.Skip(1).Sum(b => b);
        int chk = (0x10000 - sum) & 0xFFFF;
        var frame = new List<byte> { 0xDD };
        frame.AddRange(payload);
        frame.Add((byte)(chk >> 8));
        frame.Add((byte)chk);
        frame.Add(0x77);
        return frame.ToArray();
    }

    private async Task<byte[]> RequestAsync(byte[] payload, byte expectedReg, int timeoutMs = 5000, int retries = 2)
    {
        Exception? last = null;
        for (int attempt = 0; attempt <= retries; attempt++)
        {
            if (_write == null) throw new InvalidOperationException("Нет соединения");

            // выбросить запоздавшие кадры от предыдущих запросов
            await Task.Delay(15);
            while (_frameReady.Wait(0)) _frames.TryDequeue(out _);

            using var writer = new DataWriter();
            writer.WriteBytes(payload);
            var status = await _write.WriteValueAsync(writer.DetachBuffer(), GattWriteOption.WriteWithoutResponse);
            if (status != GattCommunicationStatus.Success) throw new InvalidOperationException($"Ошибка записи BLE: {status}");

            long deadline = Environment.TickCount64 + timeoutMs;
            while (true)
            {
                int remaining = (int)(deadline - Environment.TickCount64);
                if (remaining <= 0) { last = new TimeoutException("BMS не ответила"); break; }
                if (!await _frameReady.WaitAsync(remaining)) { last = new TimeoutException("BMS не ответила"); break; }
                if (!_frames.TryDequeue(out var frame)) continue;
                if (frame.Length < 4 || frame[1] != expectedReg) continue;
                int len = frame[3];
                if (frame.Length < 7 + len) continue;
                var data = new byte[len];
                Array.Copy(frame, 4, data, 0, len);
                return new[] { frame[1], frame[2] }.Concat(data).ToArray();
            }
        }
        throw new TimeoutException(last?.Message ?? "Нет ответа BMS");
    }

    private async Task<byte[]> ReadRawAsync(ushort reg, int timeoutMs = 5000, int retries = 2, byte? expectedReg = null)
    {
        var r = await RequestAsync(Frame(0xA5, (byte)reg, Array.Empty<byte>()), expectedReg ?? (byte)reg, timeoutMs, retries);
        if (r[1] != 0) throw new InvalidOperationException($"Регистр 0x{reg:X2}: код 0x{r[1]:X2}");
        return r.Skip(2).ToArray();
    }

    private async Task WriteRawAsync(ushort reg, byte[] data)
    {
        var r = await RequestAsync(Frame(0x5A, (byte)reg, data), (byte)reg);
        if (r[1] != 0) throw new InvalidOperationException($"Запись 0x{reg:X2}: код 0x{r[1]:X2}");
    }

    // ---------- public API ----------
    public async Task<BasicInfo> ReadBasicAsync()
    {
        var d = await ReadRawAsync(0x03);
        int i16(int off) => d[off] << 8 | d[off + 1];
        int s16(int off) { int v = i16(off); return v >= 0x8000 ? v - 0x10000 : v; }
        int ntc = d[22];
        var temps = new double[ntc];
        for (int i = 0; i < ntc; i++) temps[i] = (i16(23 + 2 * i) - 2731) / 10.0;
        return new BasicInfo
        {
            Voltage = i16(0) / 100.0,
            Current = s16(2) / 100.0,
            RemainingAh = i16(4) / 100.0,
            FullAh = i16(6) / 100.0,
            Cycles = i16(8),
            Protection = (ushort)i16(16),
            Soc = d[19],
            Fet = d[20],
            Cells = d[21],
            Temps = temps,
        };
    }

    public async Task<int[]> ReadCellsAsync(int count)
    {
        var d = await ReadRawAsync(0x04);
        var cells = new int[Math.Min(count, d.Length / 2)];
        for (int i = 0; i < cells.Length; i++) cells[i] = d[2 * i] << 8 | d[2 * i + 1];
        return cells;
    }

    public async Task<Dictionary<string, string>> ReadParamsAsync(IProgress<string>? log = null)
    {
        var result = new Dictionary<string, string>();
        await EnterFactoryAsync();
        try
        {
            foreach (var p in Catalog.Items)
            {
                try { result[p.Name] = Catalog.Decode(p, await ReadRawAsync(p.RegValue)); }
                catch (Exception)
                {
                    try
                    {
                        await ReconnectAsync();
                        await EnterFactoryAsync();
                        result[p.Name] = Catalog.Decode(p, await ReadRawAsync(p.RegValue));
                    }
                    catch (Exception ex2) { result[p.Name] = "ERR: " + ex2.Message; }
                }
                log?.Report(p.Name);
            }
        }
        finally
        {
            try { await ExitFactoryAsync(save: false); } catch { /* ignore */ }
        }
        return result;
    }

    private async Task ReconnectAsync()
    {
        if (_address == 0) throw new InvalidOperationException("Нет адреса для переподключения");
        await ConnectAsync(_address);
    }

    public async Task<List<(string Name, string Old, string New)>> WriteParamsAsync(
        IReadOnlyDictionary<string, string> changes, IProgress<string>? log = null)
    {
        var done = new List<(string, string, string)>();
        await EnterFactoryAsync();
        try
        {
            foreach (var kv in changes)
            {
                var p = Catalog.ByName(kv.Key) ?? throw new InvalidOperationException($"Неизвестный параметр {kv.Key}");
                var oldRaw = await ReadRawAsync(p.RegValue);
                var oldVal = Catalog.Decode(p, oldRaw);
                await WriteRawAsync(p.RegValue, Catalog.Encode(p, kv.Value));
                var newVal = Catalog.Decode(p, await ReadRawAsync(p.RegValue));
                done.Add((p.Name, oldVal, newVal));
                log?.Report($"{p.Name}: {oldVal} -> {newVal}");
            }
            await ExitFactoryAsync(save: true);
        }
        catch
        {
            try { await ExitFactoryAsync(save: false); } catch { /* ignore */ }
            throw;
        }
        return done;
    }

    public async Task EnterFactoryAsync()
    {
        try { await WriteRawAsync(0x06, new byte[] { 0x06 }.Concat("000000"u8.ToArray()).ToArray()); }
        catch { /* пароль не требуется */ }
        await WriteRawAsync(0x00, new byte[] { 0x56, 0x78 });
    }

    public Task ExitFactoryAsync(bool save) =>
        WriteRawAsync(0x01, save ? new byte[] { 0x28, 0x28 } : new byte[] { 0x00, 0x00 });


    public async Task<string> ReadDeviceNameAsync()
    {
        var d = await ReadRawAsync(0x05);
        int n = d.Length > 0 ? d[0] : 0;
        return System.Text.Encoding.ASCII.GetString(d, 1, Math.Min(n, Math.Max(0, d.Length - 1))).TrimEnd('\0');
    }

    public async Task<byte[]> ReadRawRegisterAsync(byte reg, bool factory = true)
    {
        if (factory) await EnterFactoryAsync();
        try { return await ReadRawAsync(reg); }
        finally
        {
            if (factory) { try { await ExitFactoryAsync(false); } catch { /* ignore */ } }
        }
    }

    public async Task WriteRawRegisterAsync(byte reg, byte[] data, bool save = true)
    {
        await EnterFactoryAsync();
        try
        {
            await WriteRawAsync(reg, data);
            await ExitFactoryAsync(save);
        }
        catch
        {
            try { await ExitFactoryAsync(false); } catch { /* ignore */ }
            throw;
        }
    }


    public sealed record ParamApplyResult(string Name, string Backup, string Actual, string Status);

    public async Task<List<ParamApplyResult>> ApplyParamsAsync(
        IReadOnlyDictionary<string, string> values, IProgress<string>? log = null)
    {
        var results = new List<ParamApplyResult>();
        bool allOk = true;
        await EnterFactoryAsync();
        try
        {
            foreach (var kv in values)
            {
                var p = Catalog.ByName(kv.Key);
                if (p == null)
                {
                    results.Add(new ParamApplyResult(kv.Key, kv.Value, "", "SKIP"));
                    continue;
                }
                try
                {
                    await WriteRawAsync(p.RegValue, Catalog.Encode(p, kv.Value));
                    var actual = Catalog.Decode(p, await ReadRawAsync(p.RegValue));
                    bool ok = !Catalog.IsChanged(p, kv.Value, actual);
                    results.Add(new ParamApplyResult(p.Name, kv.Value, actual, ok ? "OK" : "MISMATCH"));
                    if (!ok) allOk = false;
                }
                catch (Exception ex)
                {
                    results.Add(new ParamApplyResult(p.Name, kv.Value, "", "ERROR: " + ex.Message));
                    allOk = false;
                }
                var last = results[^1];
                log?.Report($"{last.Name}: {last.Backup} -> {last.Actual} {last.Status}");
            }
            await ExitFactoryAsync(save: allOk);
        }
        catch
        {
            try { await ExitFactoryAsync(save: false); } catch { /* ignore */ }
            throw;
        }
        return results;
    }

    public void Dispose()
    {
        try
        {
            if (_notify != null) _notify.ValueChanged -= OnValueChanged;
            _device?.Dispose();
        }
        catch { /* ignore */ }
        _device = null;
        _notify = null;
        _write = null;
    }
}
