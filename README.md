# Network Analyzer

A WPF desktop utility for inspecting local network interfaces and checking a host from a Windows workstation.

## Features

- Refresh the interface list and inspect adapter details.
- Resolve a hostname through DNS and inspect its address type.
- Check reachability with ping and revisit previously entered URLs.

## Run on Windows

Open `NetworkAnalyzerApp.slnx` in Visual Studio with support for the solution format, the .NET desktop workload and .NET Framework 4.7.2 targeting pack. Restore NuGet packages, including Newtonsoft.Json, then run NetworkAnalyzerApp.

For a first check, select a local adapter and try `http://localhost`. DNS resolution and ping measure different things. A failed ping alone does not establish that a web service is unavailable.

## Source guide

[Window layout](NetworkAnalyzerApp/MainWindow.xaml) · [Interface discovery, DNS, ping and history](NetworkAnalyzerApp/MainWindow.xaml.cs) · [Dependencies](NetworkAnalyzerApp/packages.config)

Учебная утилита для просмотра сетевых интерфейсов и диагностики подключения на Windows.
