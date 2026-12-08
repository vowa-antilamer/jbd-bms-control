using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BmsApp;

public sealed class ParamDef
{
    public string Name { get; set; } = "";
    public string Reg { get; set; } = "0x00";
    public string Kind { get; set; } = "u16";
    public double Scale { get; set; } = 1;
    public string Unit { get; set; } = "";
    public string Group { get; set; } = "Прочее";
    public string Desc { get; set; } = "";

    [JsonIgnore] public ushort RegValue => Convert.ToUInt16(Reg.Replace("0x", ""), 16);
    [JsonIgnore] public string RegText => $"0x{RegValue:X2}";
}

public static class Catalog
{
    private static string FilePath => Path.Combine(AppContext.BaseDirectory, "params.json");

    public static List<ParamDef> Items { get; private set; } = new();
    public static string? LoadError { get; private set; }

    static Catalog() => Load();

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var list = JsonSerializer.Deserialize<List<ParamDef>>(File.ReadAllText(FilePath));
                if (list is { Count: > 0 })
                {
                    Items = list;
                    LoadError = null;
                    return;
                }
            }
            Items = Defaults();
            LoadError = null;
        }
        catch (Exception ex)
        {
            Items = Defaults();
            LoadError = ex.Message;
        }
    }

    public static void Save()
    {
        try
        {
            File.WriteAllText(FilePath,
                JsonSerializer.Serialize(Items, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* каталог только для чтения — не критично */ }
    }

    public static ParamDef? ByName(string name) => Items.FirstOrDefault(p => p.Name == name);
    public static ParamDef? ByReg(ushort reg) => Items.FirstOrDefault(p => p.RegValue == reg);

    public static void Add(ParamDef def)
    {
        Items.RemoveAll(p => p.Name.Equals(def.Name, StringComparison.OrdinalIgnoreCase));
        Items.Add(def);
        Items = Items.OrderBy(p => p.RegValue).ToList();
        Save();
    }

    public static void Remove(ParamDef def)
    {
        Items.Remove(def);
        Save();
    }

    public static void ResetDefaults()
    {
        Items = Defaults();
        Save();
    }

    private static ParamDef P(string name, int reg, string kind, double scale, string unit, string group, string desc) =>
        new() { Name = name, Reg = $"0x{reg:X2}", Kind = kind, Scale = scale, Unit = unit, Group = group, Desc = desc };

    private static List<ParamDef> Defaults() => new()
    {
        P("design_cap", 0x10, "u16", 100, "Ah", "group.capacity", "p.design_cap"),
        P("cycle_cap", 0x11, "u16", 100, "Ah", "group.capacity", "p.cycle_cap"),
        P("cap_100", 0x12, "u16", 1000, "V", "group.capacity", "p.cap_100"),
        P("cap_0", 0x13, "u16", 1000, "V", "group.capacity", "p.cap_0"),
        P("dsg_rate", 0x14, "u16", 10, "%", "group.capacity", "p.dsg_rate"),
        P("mfg_date", 0x15, "date", 1, "", "group.ident", "p.mfg_date"),
        P("serial_num", 0x16, "u16", 1, "", "group.ident", "p.serial_num"),
        P("cycle_cnt", 0x17, "u16", 1, "", "group.capacity", "p.cycle_cnt"),
        P("chgot", 0x18, "temp", 10, "°C", "group.temp", "p.chgot"),
        P("chgot_rel", 0x19, "temp", 10, "°C", "group.temp", "p.chgot_rel"),
        P("chgut", 0x1A, "temp", 10, "°C", "group.temp", "p.chgut"),
        P("chgut_rel", 0x1B, "temp", 10, "°C", "group.temp", "p.chgut_rel"),
        P("dsgot", 0x1C, "temp", 10, "°C", "group.temp", "p.dsgot"),
        P("dsgot_rel", 0x1D, "temp", 10, "°C", "group.temp", "p.dsgot_rel"),
        P("dsgut", 0x1E, "temp", 10, "°C", "group.temp", "p.dsgut"),
        P("dsgut_rel", 0x1F, "temp", 10, "°C", "group.temp", "p.dsgut_rel"),
        P("povp", 0x20, "u16", 100, "V", "group.pack", "p.povp"),
        P("povp_rel", 0x21, "u16", 100, "V", "group.pack", "p.povp_rel"),
        P("puvp", 0x22, "u16", 100, "V", "group.pack", "p.puvp"),
        P("puvp_rel", 0x23, "u16", 100, "V", "group.pack", "p.puvp_rel"),
        P("covp", 0x24, "u16", 1000, "V", "group.cell", "p.covp"),
        P("covp_rel", 0x25, "u16", 1000, "V", "group.cell", "p.covp_rel"),
        P("cuvp", 0x26, "u16", 1000, "V", "group.cell", "p.cuvp"),
        P("cuvp_rel", 0x27, "u16", 1000, "V", "group.cell", "p.cuvp_rel"),
        P("chgoc", 0x28, "s16", 100, "A", "group.current", "p.chgoc"),
        P("dsgoc", 0x29, "s16", 100, "A", "group.current", "p.dsgoc"),
        P("bal_start", 0x2A, "s16", 1000, "V", "group.balance", "p.bal_start"),
        P("bal_window", 0x2B, "u16", 1000, "V", "group.balance", "p.bal_window"),
        P("shunt_res", 0x2C, "u16", 10, "mOhm", "group.hardware", "p.shunt_res"),
        P("func_config", 0x2D, "u16", 1, "", "group.hardware", "p.func_config"),
        P("ntc_config", 0x2E, "u16", 1, "", "group.hardware", "p.ntc_config"),
        P("cell_cnt", 0x2F, "u16", 1, "", "group.hardware", "p.cell_cnt"),
        P("fet_ctrl", 0x30, "u16", 1, "", "group.hardware", "p.fet_ctrl"),
        P("led_timer", 0x31, "u16", 1, "s", "group.hardware", "p.led_timer"),
        P("cap_80", 0x32, "u16", 1000, "V", "group.capacity", "p.cap_80"),
        P("cap_60", 0x33, "u16", 1000, "V", "group.capacity", "p.cap_60"),
        P("cap_40", 0x34, "u16", 1000, "V", "group.capacity", "p.cap_40"),
        P("cap_20", 0x35, "u16", 1000, "V", "group.capacity", "p.cap_20"),
        P("covp_high", 0x36, "u16", 1000, "V", "group.hardware", "p.covp_high"),
        P("cuvp_high", 0x37, "u16", 1000, "V", "group.hardware", "p.cuvp_high"),
        P("mfg_name", 0xA0, "str", 1, "", "group.ident", "p.mfg_name"),
        P("device_name", 0xA1, "str", 1, "", "group.ident", "p.device_name"),
        P("barcode", 0xA2, "str", 1, "", "group.ident", "p.barcode"),
    };


    public static readonly string[] CloneWhitelist =
    {
        "covp", "covp_rel", "cuvp", "cuvp_rel",
        "povp", "povp_rel", "puvp", "puvp_rel",
        "chgoc", "dsgoc",
        "chgot", "chgot_rel", "chgut", "chgut_rel",
        "dsgot", "dsgot_rel", "dsgut", "dsgut_rel",
        "bal_start", "bal_window",
        "design_cap",
        "cap_100", "cap_80", "cap_60", "cap_40", "cap_20", "cap_0",
        "dsg_rate",
    };

    public static bool IsCloneable(string name) => CloneWhitelist.Contains(name);

    public static string GroupOf(ParamDef p) =>
        p.Group.StartsWith("group.", StringComparison.Ordinal) ? Loc.T(p.Group) : p.Group;

    public static string DescOf(ParamDef p) =>
        p.Desc.StartsWith("p.", StringComparison.Ordinal) ? Loc.T(p.Desc) : p.Desc;

    public static string Decode(ParamDef p, byte[] data)
    {
        if (p.Kind == "str")
        {
            int n = data.Length > 0 ? data[0] : 0;
            return System.Text.Encoding.ASCII.GetString(data, 1, Math.Min(n, Math.Max(0, data.Length - 1))).TrimEnd('\0');
        }
        int raw = data.Length >= 2 ? (data[0] << 8 | data[1]) : 0;
        if (p.Kind == "s16" && raw >= 0x8000) raw -= 0x10000;
        if (p.Kind == "date")
        {
            int y = 2000 + ((raw >> 9) & 0x7F);
            int m = (raw >> 5) & 0x0F;
            int d = raw & 0x1F;
            return $"{y:0000}-{m:00}-{d:00}";
        }
        if (p.Kind == "temp") return ((raw - 2731) / 10.0).ToString("0.0", CultureInfo.InvariantCulture);
        if (p.Scale != 1) return (raw / p.Scale).ToString("0.###", CultureInfo.InvariantCulture);
        return raw.ToString(CultureInfo.InvariantCulture);
    }

    public static byte[] Encode(ParamDef p, string value)
    {
        if (p.Kind == "str")
        {
            var b = System.Text.Encoding.ASCII.GetBytes(value);
            var res = new byte[b.Length + 1];
            res[0] = (byte)Math.Min(255, b.Length);
            Array.Copy(b, 0, res, 1, b.Length);
            return res;
        }
        if (p.Kind == "date")
        {
            var parts = value.Split('-');
            int y = int.Parse(parts[0]), m = int.Parse(parts[1]), d = int.Parse(parts[2]);
            int raw = ((y - 2000) << 9) | (m << 5) | d;
            return new[] { (byte)(raw >> 8), (byte)raw };
        }
        double v = double.Parse(value.Replace(',', '.'), CultureInfo.InvariantCulture);
        int r = p.Kind == "temp" ? (int)Math.Round(v * 10 + 2731) : (int)Math.Round(v * p.Scale);
        r &= 0xFFFF;
        return new[] { (byte)(r >> 8), (byte)r };
    }

    public static bool IsChanged(ParamDef p, string a, string b)
    {
        if (p.Kind is "str" or "date") return !string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
        return double.TryParse(a.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var x)
            && double.TryParse(b.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var y)
            ? Math.Abs(x - y) > 1e-9
            : !string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
