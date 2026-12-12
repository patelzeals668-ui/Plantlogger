# Deployment

## Publish

Build the frontend before publishing so the desktop project can include its static files:

```powershell
cd frontend
npm ci
npm run build
cd ..
dotnet publish backend/PlantLogger.Desktop/PlantLogger.Desktop.csproj -c Release -r win-x64 --self-contained true
```

The desktop host serves bundled files from its `wwwroot` output through the `plantlogger.local` WebView2 virtual host. The user does not need Node.js or a running Vite server. A self-contained .NET publish does not include SQL Server or WebView2 Runtime.

## Installer

`installer/PlantLogger.iss` is the Inno Setup source. Install Inno Setup 6, publish the application first, then open and compile the script. It packages the publish directory and checks for WebView2 Runtime; it does not install SQL Server Express or configure the PLC. No installer executable is included or claimed as validated.

## Operational deployment

Run the app under a Windows account that has SQL Server access and a stable local profile (DPAPI credentials are scoped to that user). Grant SQL permissions using least privilege. Ensure the Windows firewall and plant network policy allow only necessary outbound TCP traffic to the PLC and SQL Server.

Logging stops when the desktop application exits. Use the application start-up options and Windows logon policy if an operator session is expected to keep it running; version 1.0 is not a Windows service or unattended collector.
