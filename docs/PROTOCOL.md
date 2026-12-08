# JBD BLE protocol notes

Short notes on what the app sends over Bluetooth LE. Based on the public JBD / Xiaoxiang register map and on traffic observed from an official phone app.

## Transport

| Item | Value |
|---|---|
| Service | `0000ff00-0000-1000-8000-00805f9b34fb` |
| Notify (BMS → host) | `0000ff01-…` |
| Write (host → BMS) | `0000ff02-…` |

The BMS is a GATT server; the app writes a request to `FF02` and receives the answer as one or more notifications on `FF01`. Large answers (basic info) may arrive split across several notifications, so the client reassembles frames before parsing.

## Frame format

```
DD <cmd> <reg> <len> <data...> <sum_hi> <sum_lo> 77
```

- `DD` — start byte, `77` — end byte.
- Checksum is `0x10000 - sum(reg + len + data)`; the command byte is **not** included.
  Example read of basic info: `DD A5 03 00 FF FD 77`.
- Response frames use `DD <reg> <status> <len> <data…> <sum> 77`, where `status = 0x00` means OK and `0x80`/`0x81` means denied/error.

## Commands used

| Command | Meaning |
|---|---|
| `0xA5` | read register |
| `0x5A` | write register |
| `0x03` | basic info (voltage, current, capacity, SOC, FETs, cell count, temperatures) |
| `0x04` | cell voltages |
| `0x05` | device name |

## EEPROM settings

Settings are only accessible in **factory mode**:

1. Write `0x56 0x78` to register `0x00`.
2. Read/write registers with `0xA5`/`0x5A`.
3. Exit with `0x00 0x00` (no save) or `0x28 0x28` (save; also clears the event counters at `0xAA`).

If a BLE password is set, it is written to register `0x06` first (default `000000`).

Common registers (full list in `src/BmsApp/Params.cs`):

| Register | Meaning | Unit |
|---|---|---|
| `0x10` | nominal capacity | 10 mAh |
| `0x18…0x1F` | charge/discharge temperature limits | 0.1 K |
| `0x20/0x21` | pack overvoltage / release | 10 mV |
| `0x22/0x23` | pack undervoltage / release | 10 mV |
| `0x24/0x25` | cell overvoltage / release | 1 mV |
| `0x26/0x27` | cell undervoltage / release | 1 mV |
| `0x28/0x29` | charge / discharge overcurrent | 10 mA |
| `0x2A/0x2B` | balancing start / window | 1 mV |
| `0x2D/0x2E` | function / NTC config bits | — |
| `0x2F` | cell count | — |
| `0xAA` | protection event counters | — |

## Practical notes

- A BMS accepts **one** BLE connection. If a phone app or a gateway holds it, service discovery returns no `FF00` — this is the usual cause of “Service FF00 not found”.
- Register reads are matched by register number; late answers from a previous request are discarded so values cannot shift by one row.
- Values are read back after every write and compared; the UI shows the actual stored value.
