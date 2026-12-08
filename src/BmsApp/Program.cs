using System.Text;

namespace BmsApp;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Contains("--clone"))
            return Task.Run(() => CloneCli(args)).GetAwaiter().GetResult();
        if (args.Contains("--selftest"))
            return Task.Run(() => SelfTest(args)).GetAwaiter().GetResult();

        Application.ThreadException += (_, e) => WriteCrash(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => WriteCrash(e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => { WriteCrash(e.Exception); e.SetObserved(); };
        try
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm(args.Contains("--auto")));
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "crash.txt"), ex.ToString());
            return 1;
        }
        return 0;
    }

    private static void WriteCrash(Exception? ex)
    {
        try { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "crash.txt"), ex?.ToString() ?? "unknown"); }
        catch { }
    }


    private static async Task<int> CloneCli(string[] args)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "clone_report.txt");
        try
        {
            int ci = Array.IndexOf(args, "--clone");
            int ai = Array.IndexOf(args, "--addr");
            if (ci < 0 || ci + 1 >= args.Length || ai < 0 || ai + 1 >= args.Length)
                throw new ArgumentException("usage: --clone backup.json --addr AA:BB:CC:DD:EE:FF");
            string file = args[ci + 1], mac = args[ai + 1];

            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file, System.Text.Encoding.UTF8));
            if (!doc.RootElement.TryGetProperty("parameters", out var pars))
                throw new InvalidOperationException("no parameters in backup");
            var backup = pars.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString() ?? p.Value.ToString());
            var names = backup.Keys.Where(k => Catalog.IsCloneable(k) && Catalog.ByName(k) != null).ToList();
            if (names.Count == 0) throw new InvalidOperationException("no cloneable parameters");

            using var bms = new JbdBle();
            await bms.ConnectAsync(JbdBle.ParseAddress(mac));
            var info = await bms.ReadBasicAsync();
            if (Math.Abs(info.Current) > 0.5) throw new InvalidOperationException($"current {info.Current:F2} A, stop charge/load");

            var result = await bms.ApplyParamsAsync(names.ToDictionary(n => n, n => backup[n]));
            var lines = result.Select(r => $"{r.Name};{r.Backup};{r.Actual};{r.Status}").ToList();
            bool ok = result.All(r => r.Status == "OK");
            lines.Insert(0, $"target={mac};cells={info.Cells};ok={ok}");
            File.WriteAllText(path, string.Join(Environment.NewLine, lines));
            return ok ? 0 : 2;
        }
        catch (Exception ex)
        {
            File.WriteAllText(path, "FAIL: " + ex);
            return 1;
        }
    }

    private static async Task<int> SelfTest(string[] args)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "selftest.txt");
        void W(string s) => File.AppendAllText(path, $"{DateTime.Now:HH:mm:ss.fff}  {s}{Environment.NewLine}");

        File.WriteAllText(path, "selftest start" + Environment.NewLine);
        try
        {
            int i = Array.IndexOf(args, "--addr");
            string mac = i >= 0 && i + 1 < args.Length ? args[i + 1] : "";
            if (string.IsNullOrWhiteSpace(mac)) throw new ArgumentException("pass --addr AA:BB:CC:DD:EE:FF");
            var address = JbdBle.ParseAddress(mac);
            using var bms = new JbdBle();

            W("connect " + mac);
            var connect = bms.ConnectAsync(address);
            if (await Task.WhenAny(connect, Task.Delay(60000)) != connect) { W("TIMEOUT connect"); return 2; }
            await connect;
            W("connected");

            var info = await bms.ReadBasicAsync();
            W($"info: {info.Voltage:F2} V {info.Current:+0.00;-0.00} A SOC {info.Soc}% cells {info.Cells} prot 0x{info.Protection:X4} temp {string.Join(",", info.Temps)}");
            var cells = await bms.ReadCellsAsync(info.Cells);
            W("cells: " + string.Join(" ", cells));

            var pars = await bms.ReadParamsAsync(new Progress<string>(p => { }));
            W($"params: {pars.Count}");
            foreach (var kv in pars) W($"  {kv.Key}={kv.Value}");
            if (args.Contains("--write-test"))
            {
                var cur = pars["led_timer"];
                var res = await bms.WriteParamsAsync(new Dictionary<string, string> { ["led_timer"] = cur });
                W("write-test: " + string.Join(", ", res.Select(r => $"{r.Name} {r.Old} -> {r.New}")));
            }
            W("OK");
            return 0;
        }
        catch (Exception ex)
        {
            W("FAIL: " + ex);
            return 1;
        }
    }
}


