using System.Text;

namespace BmsApp;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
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


