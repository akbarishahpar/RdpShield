# RdpShield

RdpShield is a lightweight Windows security tool designed to protect your server from unauthorized Remote Desktop Protocol (RDP) access attempts. It monitors login attempts, logs suspicious activity, and provides easy-to-use scripts for installation and management.

---

## Features

- Real-time protection against unauthorized RDP access
- Audit records for remote RDP login attempts, including timestamp, source IP, outcome, and a MAC address only when available from the local ARP cache
- ML.NET time-series detection of unusual failed-login rates per source IP
- Explicit, reversible machine policy commands to block RDP clipboard, drive, printer, and supported Plug and Play device redirection
- Uses a simple database for persistent tracking
- Includes batch scripts for installation, startup, stopping, and uninstallation
- Integrates with NSSM for Windows service management
- Easy deployment with a GUI installer (Inno Setup)

---

## Requirements

- Windows 10 or later (64-bit recommended)
- Administrative privileges to install and run
- .NET runtime (if applicable, depending on your executable)

---

## Installation

1. Run the installer executable (`RdpShieldInstaller_x64.exe`) as Administrator.
2. The installer will copy all files to `C:\Program Files\RdpShield` by default.
3. The `Install.bat` script will run automatically during installation to configure the service.
4. The `Start.bat` script will be executed to start protection.

---

## Usage

- To manually start RdpShield, run `Start.bat`.
- To stop the service, run `Stop.bat`.
- To uninstall, run the uninstaller from Control Panel or execute `Uninstall.bat`.

### RDP redirection policy

The policy is **not applied automatically**. From an elevated command prompt, run `RdpShield.exe --apply-rdp-redirection-block` to save the current values and block clipboard, drive, printer, and supported Plug and Play device redirection for inbound RDP sessions. Run `RdpShield.exe --restore-rdp-redirection-policy` to restore the saved values. These commands require administrator rights and modify machine-wide Windows policy; existing RDP sessions may need to reconnect before policy changes take effect. Keep local or out-of-band administrator access available in case a policy change disrupts remote administration.

### Login anomaly detection

Login events are stored individually in the `LoginAttempts` collection in `Jail.db`; audit entries are retained until the database is removed, with no automatic retention policy. The existing suspect counters remain for firewall blocking. The ML.NET IID spike detector analyzes per-minute failed-login counts for each source IP and logs an anomaly alert without automatically blocking that IP. Detection begins after 30 minutes of monitoring to establish an initial time-series history (`PValueHistoryLength` and `Confidence` are configurable in `appsettings.json`). A fresh install or restart therefore has a warm-up period, and the detector can miss patterns that do not appear as rate spikes. The model uses login timestamps, source IP, and success/failure outcome; MAC is retained only as audit metadata. No commands, keystrokes, screens, or session contents are collected.

---

## File Overview

| File             | Description                               |
|------------------|-------------------------------------------|
| `RdpShield.exe`  | Main executable                           |
| `appsettings.json` | Configuration file                       |
| `Jail.db` & `Jail-log.db` | Database files for logging          |
| `logs.txt`       | Runtime log file                          |
| `Install.bat`    | Script to install and configure service  |
| `Start.bat`      | Script to start the service               |
| `Stop.bat`       | Script to stop the service                |
| `Uninstall.bat`  | Script to uninstall the service and clean up |
| `nssm.exe`       | NSSM executable to manage service         |

---

## Contributing

Contributions and feedback are welcome! Please open issues or submit pull requests on the GitHub repository.

---

## License

This project is licensed under the MIT License. See the [LICENSE](LICENSE) file for details.

---

## Contact

For questions or support, please open an issue on GitHub or contact the maintainer.

---

*Thank you for using RdpShield!*
