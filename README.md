# Matrix IP Search Tool — WPF .NET 8

## Real ONVIF + UPnP Device Discovery

The `DeviceScanService` in `Services/OnvifDiscoveryService.cs` performs **genuine network
discovery** using two industry-standard protocols — no mock data, no SDK dependency.

---

### How Discovery Works

#### Phase 1 — Multicast Probes (parallel, one task per NIC)

| Protocol | Multicast address | Port | Message |
|---|---|---|---|
| **ONVIF WS-Discovery** | 239.255.255.250 | 3702 | SOAP `Probe` with `dn:NetworkVideoTransmitter` type |
| **UPnP / SSDP** | 239.255.255.250 | 1900 | `M-SEARCH * HTTP/1.1` |

- Every active IPv4 NIC sends both probes concurrently.
- WS-Discovery sends the probe **twice** (pass 2 adds `<Scopes/>`) — matching the
  behaviour of the reference `cDeviceDiscovery` code.
- The socket listens for replies for `ListenTimeoutMs` (default 5 s).
- All discovered endpoints are de-duplicated by IP address in a `ConcurrentDictionary`.

#### Phase 2 — ONVIF Device Service Enrichment (concurrent, max 10 parallel)

For each discovered endpoint, three ONVIF SOAP calls are made to its device service URL
(`http://<ip>:<port>/onvif/device_service`):

| SOAP call | Data obtained |
|---|---|
| `GetDeviceInformation` | Manufacturer, Model, FirmwareVersion, SerialNumber |
| `GetNetworkInterfaces` | MAC address, SubnetMask, DHCP on/off |
| `GetNetworkDefaultGateway` | Gateway IP |
| `GetCapabilities` | Presence of Receiver service → NVR detection |

Devices that respond to multicast but reject SOAP calls are marked `Uninitialized`
(no credentials / factory default).

---

### Configuring the Scan

`DeviceScanService.Settings` accepts a `SearchSettings` object:

```csharp
scanService.Settings = new SearchSettings
{
    ListenTimeoutMs = 8000,  // wait longer for slow cameras
    UseDoubleProbe  = true,  // send Probe twice (recommended)
    MulticastTtl    = 2,     // stay on local subnet
    Username        = "admin",
    Password        = ""
};
```

These are exposed in the **Search Settings** flyout (⚙ toolbar button).

---

### Building & Running

Requirements: Visual Studio 2022 17.8+ or .NET 8 SDK.

```
dotnet restore
dotnet build
dotnet run
```

No NuGet packages beyond `Microsoft.Extensions.DependencyInjection` and
`Microsoft.Xaml.Behaviors.Wpf` are required. The ONVIF discovery is implemented
entirely with `System.Net.Sockets`, `System.Net.Http`, and `System.Xml.Linq`.

---

### Architecture

```
Services/
  OnvifDiscoveryService.cs   ← DeviceScanService + helpers (765 lines)
  Interfaces/IServices.cs    ← IDeviceScanService with onDeviceFound callback
  StubServices.cs            ← Password / Network / Firmware stubs (replace with real SDK)
```

`IDeviceScanService.ScanAsync` accepts an optional `Action<DeviceInfo> onDeviceFound`
callback that fires on the background thread each time a device is confirmed online.
`MainViewModel` marshals these to the UI thread via `Dispatcher.InvokeAsync` so devices
appear in the DataGrid **as they are found** rather than all at once.
