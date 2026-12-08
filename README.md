# JBD BMS Control

A Windows desktop app for reading and configuring **JBD / Jiabaida (Xiaoxiang) BMS** over Bluetooth LE — directly from a PC, no phone app and no UART adapter.

Most JBD tools are Android-only, or need a USB-UART cable. This one talks to the BMS over the standard BLE GATT service (`FF00`) and exposes the full EEPROM settings table: protection thresholds, currents, temperatures, balancing, capacity and the SOC voltage table.

![Overview](screenshots/overview.png)

*UI shown in Russian; the language selector switches to English instantly.*

## Features

- **Live data** — pack voltage, current, state of charge, remaining capacity, temperature, MOSFET state.
- **Adaptive cell view** — a card per cell with voltage, deviation and a bar; min/max are highlighted. Works for 4 to 32+ cells: the grid adds columns and scrolls.
- **Read all parameters** — protection thresholds, delays, currents, temperatures, balancing, capacity, SOC table, device info.
- **Write changes safely** — only modified rows are written, with a confirmation dialog, a current check (no writing under load) and a read-back afterwards.
- **Backup / restore** — save the whole table to JSON and load it back later.
- **Custom parameters** — add any register through the UI or edit `params.json`; unknown registers can be read/written with the raw register tool.
- **RU / EN localization** — language files are plain JSON; add a new language by dropping a file into `lang/`.
- **Predictable connection** — connection steps are logged, every step has a timeout, errors are shown inline without blocking the window.
- **Fool-proof buttons** — nothing that needs a connection is clickable until you are connected; Write stays disabled until something actually changed.

![Parameters](screenshots/parameters.png)

*Parameter table with groups, search and editable values.*


## Downloads

Two builds are published for every release:

| Build | Contents | Size | Needs .NET |
|---|---|---|---|
| `JBD-BMS-Control-*-win-x64-framework.zip` | `BmsControl.exe` + `lang/` — 3 files | ~6.5 MB | **.NET 8 Desktop Runtime** |
| `JBD-BMS-Control-*-win-x64.zip` | portable folder | ~76 MB | nothing, runtime is bundled |

The framework build is a single executable. Install the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) once, unpack the zip and run `BmsControl.exe`. The self-contained build is for machines where installing .NET is not possible.

## Requirements

**To run a prebuilt release**

- Windows 10 version 2004 (build 19041) or newer, x64.
- A Bluetooth LE adapter.
- Framework build: the .NET 8 Desktop Runtime installed (one-time, ~55 MB download).
- Self-contained build: nothing else, the runtime is bundled.

**To build from source**

- .NET 8 SDK.
- Windows 10/11 SDK projection (restored automatically by NuGet).

## Quick start

1. Download the latest `JBD-BMS-Control-*-win-x64.zip` from [Releases](../../releases) and unpack it.
2. Power on the battery. Make sure no phone app or other Bluetooth client is connected to the BMS — the module accepts one connection at a time.
3. Run `BmsControl.exe`.
4. Press **Find**, pick your BMS (it is detected by the `FF00` service), then **Connect**.
5. Press **Read** to load the parameters.
6. Edit values in the **Parameters** tab and press **Write changes**.

The last used device address is remembered in `settings.json` next to the executable.


## Cloning a configuration to other units

1. Take a backup from the reference BMS: **Backup…**.
2. Connect to the target BMS and press **Clone…**.
3. Pick the JSON, confirm the cell-count/model prompt and apply.

Only the safe subset is written: cell and pack protection/release thresholds, charge/discharge currents, temperature limits, balancing, nominal capacity and the SOC voltage table. Every value is read back and shown in a report.

Deliberately **not** copied: serial number, manufacture date, barcode, device name, cycle count, shunt resistance, cell count, NTC/function config, FET/LED settings and all calibration registers — those are per-board.

The report marks each value `OK`, `MISMATCH` or `ERROR`. The batch is saved only if everything matches; otherwise nothing is saved, so you can fix the cause and retry. Cell count and model are compared before writing.

About 30–60 seconds per unit. The BMS accepts one connection at a time; keep the battery at rest.

For automation there is a CLI path:

```bat
BmsControl.exe --clone backup.json --addr AA:BB:CC:DD:EE:FF
```

It writes `clone_report.txt` and returns exit code `0` when all values matched.

## Safety

This app writes real protection thresholds to a real battery. Please read this before changing anything.

- **Back up first.** Press **Backup…** and keep the JSON. **Restore…** puts the values back.
- **Write at rest.** The app refuses to write when current is above 0.5 A, but do not write while charging or riding anyway.
- **Saving clears protection counters.** The save command (`0x2828`) also zeroes the BMS event counters (`0xAA`), the same as the phone app.
- **Know your cells.** Defaults here are for a 13S Li-ion pack. LiFePO4, LTO and different series counts need different thresholds.
- **No warranty.** Incorrect settings can damage cells or equipment. Use at your own risk.

## Supported hardware

The app speaks the standard JBD BLE protocol:

- service `0000ff00-0000-1000-8000-00805f9b34fb`
- notify `FF01`, write `FF02`
- frames `DD ... 77` with the usual JBD checksum

Tested on **JBD SP14S004P14S20A** (13S Li-ion, 10.5 Ah). Other JBD/Xiaoxiang boards should work for the common register map; boards with a different register layout can be handled by adding parameters or using the raw register tool.

## Build from source

```bat
git clone https://github.com/<owner>/jbd-bms-control.git
cd jbd-bms-control
dotnet publish src\BmsApp\BmsApp.csproj -c Release -r win-x64 --self-contained true -o dist
```

The app is a WinForms project targeting `net8.0-windows10.0.19041.0`; WinRT BLE APIs come from the Windows SDK projection restored by NuGet.

For a smaller framework-dependent build, drop `--self-contained true` and install the .NET 8 Desktop Runtime.

## Localization

All UI strings live in `lang/*.json` next to the executable:

```json
{
  "btn.find": "Find",
  "btn.connect": "Connect"
}
```

Copy `lang/en.json` to `lang/de.json`, translate the values, restart the app — `DE` appears in the language selector automatically. Placeholders `{0}`, `{1}` must be kept. Numbers and dates follow the selected language's culture.

## Troubleshooting

**“The BMS is not responding”** — the BLE module is busy. Close the phone app, a home-automation gateway or any other Bluetooth client that may be connected to the battery, then press Connect again. If it still fails, power-cycle the BMS (off/on) and retry.

**“Service FF00 not found”** — same cause: the BMS accepted the link but another central device holds the GATT session.

**Find shows nothing** — check that Bluetooth is enabled, the BMS is powered and advertising, and the PC is within range. Use “Show all BLE devices” in the picker to see everything nearby.

**Reading takes a long time** — reading ~40 EEPROM registers over BLE takes 10–60 seconds depending on the adapter and connection interval. The window stays responsive; watch the Log tab.

## Project layout

```
src/BmsApp/          C# WinForms sources
  JbdBle.cs          BLE transport and JBD protocol
  MainForm*.cs       UI and connection state
  Params.cs          parameter catalog, units, JSON persistence
  lang/              localization files
screenshots/         README images
docs/PROTOCOL.md     protocol notes
```

## License

MIT — see [LICENSE](LICENSE).

This is an independent project and is not affiliated with JBD / Jiabaida.
