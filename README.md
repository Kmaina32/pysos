# Matrix for Windows — WinUI 3 migration

This folder contains the new WinUI 3 implementation of Matrix for Windows. The existing WPF release in the parent `NativeCalculator` folder remains the launchable version while the WinUI runtime startup issue is resolved.

## Design direction

Matrix keeps its dark, green-accented identity while using the Windows App SDK and Fluent controls for a more native Windows 11 interface. The typeface is Segoe UI Variable. The main window uses a Windows navigation pane for Overview, Calculator, and embedded Windows utilities. The calculator rearranges at narrow widths, while the overview cards collapse from a row to a vertical stack.

The design uses a restrained palette, Windows standard focus and keyboard behavior, sentence-case labels, and clear status messages. Built-in icon glyphs and native controls keep the interface lightweight and familiar.

## In-app tools

The WinUI shell contains native pages for:

- **Processes:** view running processes and end a selected task. Protected Windows processes are blocked, and ending a task requires confirmation.
- **Performance:** live processor, memory, and system-drive readings.
- **Devices:** query Plug and Play device details through Windows Management Instrumentation.
- **Event log:** review recent Application, System, and Setup events.
- **Services:** inspect services and start, stop, or restart a selected service. Actions require confirmation and respect Windows service stop permissions.
- **System information:** show the Windows version, processor, architecture, memory, device name, and baseboard information.
- **Windows Update:** search Windows Update Agent, select updates, then confirm before downloading and installing them.
- **Preferences:** change the Matrix accent color.

These pages use Windows APIs directly. They do not start external administration utilities. Some operations can still require an administrator account, and Windows may reject actions on protected resources.

## Framework and dependencies

- C# and WinUI 3 via the Microsoft Windows App SDK.
- .NET 8, targeting Windows 10.0.19041.0 or later.
- Windows App SDK 1.8 and Windows SDK 10.0.26100 reference assemblies.
- `System.Management` for WMI, `System.Diagnostics.EventLog` for event history, and `System.ServiceProcess.ServiceController` for service management.
- Unpackaged x64 deployment with both the .NET runtime and Windows App SDK configured for self-contained output.

The output is a folder of app-local files rather than a single executable. This is the deployment mode chosen so the app can run from the user's Desktop project folder without requiring a separate Windows App SDK runtime installation.

## Build

Open a PowerShell prompt in this folder with the .NET 8 SDK available, then run:

```powershell
dotnet restore .\MatrixWinUI.csproj
dotnet publish .\MatrixWinUI.csproj -c Release -r win-x64 --self-contained true -o .\publish
```

Open `MatrixWinUI.csproj` in Visual Studio with the Windows App SDK/WinUI tooling installed to edit and debug the project.

## Current migration status

The source builds successfully with the locally provisioned .NET 8 SDK. The self-contained executable has not yet passed startup verification: this machine reports a XAML initialization failure before the main window appears. The WPF release remains in place in the parent folder and has not been replaced. Resolve and verify that WinUI startup issue before making this project the default launch target.

