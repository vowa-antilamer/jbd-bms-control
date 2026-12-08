# Changelog

## 1.1.0 — 2026-12-08

- Clone mode: apply a JSON backup to another BMS with a safe whitelist and read-back verification.
- Report with per-parameter OK / MISMATCH / ERROR status; the batch is saved only when everything matches.
- Cell-count and model checks before writing.
- CLI: `--clone backup.json --addr ...` for automation.

## 1.0.0 — 2026-12-08

First public release.

- Windows WinForms app for JBD / Jiabaida BMS over Bluetooth LE.
- Live pack data, adaptive cell grid with min/max highlighting.
- Read all EEPROM parameters, edit and write with confirmation and read-back.
- Backup and restore to JSON.
- Custom parameters via UI or `params.json`; raw register read/write.
- RU/EN localization with drop-in JSON language files.
- Connection state machine: step logging, per-step timeouts, inline errors, buttons enabled only when the action is possible.
- Automatic reconnect and retry after a lost link.
