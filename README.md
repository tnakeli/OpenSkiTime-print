# OpenSkiTime MT1 Print

A standalone Windows x64 utility for printing the USB memory listing from an ALGE MT1. Works offline. English and Finnish are built in.

[Download MT1 Print for Windows x64](https://github.com/tnakeli/OpenSkiTime-print/releases) · [Report a problem](https://github.com/tnakeli/OpenSkiTime-print/issues)

## Using MT1 Print

1. Extract the ZIP and open MT1Print.exe. The app includes the .NET runtime.
2. Connect the MT1 with a USB data cable. Close any other program using the same port.
3. Refresh the list, select the MT1 COM port and click Receive.
4. Select Send Mem on the MT1. Wait until the transfer has ended, then click Stop receiving. Check the first and last times and the number of lines before printing.
5. Click Print and select a Windows printer or Microsoft Print to PDF.

The program only listens (38400, 8N1). It sends no commands and does not clear the device. All nonblank lines are shown in arrival order, including repeated times, diagnostics and any live impulses received during the transfer. The line count is not an impulse count. A partial last line can also appear. Unplugging the device or stopping early may leave an incomplete list.

Save keeps the original bytes. Open file accepts raw ALGE ASCII listings up to 1 MiB. Non-printable bytes in a line appear as hexadecimal escapes. Data stays in memory unless you save or print it.

[ALGE MT1 manual, section 3.1.5.2](https://alge-timing.com/downloads/userGuides/MT1-BE.pdf)

## Development

Use Windows, PowerShell 7.3+ and the .NET 10 SDK. Run `dotnet run --project tests` for offline checks or `./publish.ps1` to test and build a portable unsigned `artifacts/app/MT1Print.exe`.

## Maintainer release

1. Update `Version` in MT1Print.csproj and push the commit to master. Create and push a matching lightweight tag, for example `git tag v0.1.0` and `git push origin v0.1.0`.
2. Wait for the Windows workflow on that tag to pass. Within seven days run `./release.ps1` from the same clean checkout with GitHub CLI authenticated. Use `-VerifyOnly` to download and check the build without signing or publishing.
3. Enter the current SimplySign code at the masked prompt. The script signs the verified Actions executable locally, checks the certificate and timestamp, then publishes a ZIP and SHA-256 checksum to GitHub Releases. It reads the account email from `CERTUM_EMAIL` or the maintainer's OpenSkiTime environment. No signing credentials are required in this repository.

The icon and serial defaults come from [OpenSkiTime](https://github.com/tnakeli/OpenSkiTime) (MIT).
