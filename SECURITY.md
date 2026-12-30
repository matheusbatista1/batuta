# Security

## Supported versions

Only the latest release gets fixes. If you are on an older version, update first: the newest `Batuta.exe` is always on the [releases page](https://github.com/matheusbatista1/batuta/releases/latest).

## What Batuta does on your computer

Knowing this helps you judge a report, and helps you trust the app:

- It presses keys in the game window you chose, and listens for its own global shortcuts.
- It reads and writes text files in `%AppData%\Batuta` and the files you import or export.
- It opens links in your browser when you click one.
- It has no network access, no telemetry, no account and no auto-update. It asks for no administrator rights.

## Reporting a vulnerability

Please do not open a public issue for a security problem. Report it privately through GitHub: on the repository page, go to **Security**, then **Report a vulnerability** ([direct link](https://github.com/matheusbatista1/batuta/security/advisories/new)).

Say what you found, how to reproduce it and which version you used. Reports are answered in that same private thread.

## Download only from here

The only official download is the `Batuta.exe` attached to the releases of this repository. Every release lists the SHA-256 of the file, and the file is built by the `Release` workflow from the tagged commit. A copy from anywhere else may have been changed. To check yours, run this in PowerShell and compare the result with the release notes:

```powershell
Get-FileHash .\Batuta.exe -Algorithm SHA256
```
