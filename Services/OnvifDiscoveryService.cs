using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using MatrixIPSearchTool.Models;
using MatrixIPSearchTool.Services.Interfaces;

namespace MatrixIPSearchTool.Services
{
    // ──────────────────────────────────────────────────────────────────────────
    //  Constants shared by both discovery protocols
    // ──────────────────────────────────────────────────────────────────────────
    internal static class DiscoveryConstants
    {
        // WS-Discovery (ONVIF)
        public const string OnvifMulticastIP   = "239.255.255.250";
        public const int    OnvifMulticastPort = 3702;

        // UPnP / SSDP
        public const string SsdpMulticastIP   = "239.255.255.250";
        public const int    SsdpMulticastPort = 1900;

        // How long to listen for probe replies on each NIC
        public const int ListenTimeoutMs = 5000;

        // SOAP namespaces
        public const string NsSoap12 = "http://www.w3.org/2003/05/soap-envelope";
        public const string NsWsaDisco = "http://schemas.xmlsoap.org/ws/2005/04/discovery";
        public const string NsWsa   = "http://schemas.xmlsoap.org/ws/2004/08/addressing";
        public const string NsOnvifDevice = "http://www.onvif.org/ver10/device/wsdl";
        public const string NsOnvifMedia  = "http://www.onvif.org/ver10/media/wsdl";

        // Default ports used when device doesn't advertise one
        public const int DefaultHttpPort = 80;
        public const int DefaultSdkPort  = 37777;
    }

    // ──────────────────────────────────────────────────────────────────────────
    //  Raw discovered endpoint before enrichment
    // ──────────────────────────────────────────────────────────────────────────
    internal class DiscoveredEndpoint
    {
        public string  IpAddress   { get; set; } = string.Empty;
        public int     HttpPort    { get; set; } = DiscoveryConstants.DefaultHttpPort;
        public string  XAddrsUrl   { get; set; } = string.Empty;  // ONVIF device service URL
        public string  MacAddress  { get; set; } = string.Empty;
        public string  BrandName   { get; set; } = string.Empty;
        public string  ModelName   { get; set; } = string.Empty;
        public bool    OnvifSupport { get; set; }
        public bool    UpnpSupport  { get; set; }
    }

    // ──────────────────────────────────────────────────────────────────────────
    //  Main Device Scan Service  (implements IDeviceScanService)
    // ──────────────────────────────────────────────────────────────────────────
    public class DeviceScanService : IDeviceScanService
    {
        public bool IsScanning { get; private set; }

        /// <summary>
        /// Assign before calling ScanAsync to override default probe settings.
        /// If null, defaults from DiscoveryConstants are used.
        /// </summary>
        public MatrixIPSearchTool.Models.SearchSettings? Settings { get; set; }

        private int ListenTimeout  => Settings?.ListenTimeoutMs ?? DiscoveryConstants.ListenTimeoutMs;
        private bool UseDoubleProbe => Settings?.UseDoubleProbe ?? true;
        private int MulticastTtl   => Settings?.MulticastTtl ?? 2;

        public async Task<IReadOnlyList<DeviceInfo>> ScanAsync(CancellationToken cancellationToken, System.Action<DeviceInfo>? onDeviceFound = null)
        {
            IsScanning = true;
            try
            {
                // Phase 1 – multicast probes on every NIC
                var endpoints = await RunMulticastDiscoveryAsync(cancellationToken);

                // Phase 2 – enrich each discovered endpoint via its ONVIF Device Service
                var deviceInfos = await EnrichEndpointsAsync(endpoints, cancellationToken, onDeviceFound);

                return deviceInfos;
            }
            finally
            {
                IsScanning = false;
            }
        }

        // ── Phase 1: Multicast ────────────────────────────────────────────────

        private async Task<List<DiscoveredEndpoint>> RunMulticastDiscoveryAsync(CancellationToken ct)
        {
            // Thread-safe bag; multiple NIC listeners write concurrently
            var bag = new ConcurrentDictionary<string, DiscoveredEndpoint>(
                StringComparer.OrdinalIgnoreCase);

            var nics = GetLocalIPv4Addresses();
            if (nics.Count == 0)
                nics.Add(IPAddress.Any.ToString()); // fallback

            // Run ONVIF + UPnP probes on each NIC concurrently
            var tasks = nics.SelectMany(nic => new[]
            {
                SendOnvifProbeAsync(nic, bag, ct),
                SendSsdpProbeAsync(nic, bag, ct)
            }).ToArray();

            await Task.WhenAll(tasks);

            return bag.Values.ToList();
        }

        // ── ONVIF WS-Discovery ────────────────────────────────────────────────

        private async Task SendOnvifProbeAsync(
            string localIp,
            ConcurrentDictionary<string, DiscoveredEndpoint> bag,
            CancellationToken ct)
        {
            // Send the probe twice — first without <Scopes/>, second with — matching reference code
            for (int pass = 0; pass < 2; pass++)
            {
                string probe = BuildWsDiscoveryProbe(includeScopes: pass == 1);
                byte[] probeBytes = Encoding.UTF8.GetBytes(probe);

                try
                {
                    using var socket = CreateUdpSocket(localIp, DiscoveryConstants.OnvifMulticastPort);
                    if (socket == null) return;

                    var remoteEp = new IPEndPoint(
                        IPAddress.Parse(DiscoveryConstants.OnvifMulticastIP),
                        DiscoveryConstants.OnvifMulticastPort);

                    socket.SendTo(probeBytes, SocketFlags.None, remoteEp);

                    var deadline = DateTime.UtcNow.AddMilliseconds(DiscoveryConstants.ListenTimeoutMs);
                    var recvBuf = new byte[65535];

                    while (DateTime.UtcNow < deadline && !ct.IsCancellationRequested)
                    {
                        socket.ReceiveTimeout = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
                        try
                        {
                            int received = socket.Receive(recvBuf);
                            string response = Encoding.UTF8.GetString(recvBuf, 0, received);
                            ParseOnvifProbeMatch(response, bag);
                        }
                        catch (SocketException ex) when (ex.SocketErrorCode == SocketError.TimedOut)
                        {
                            break; // Timeout means no more replies in this window
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[ONVIF probe] {localIp}: {ex.Message}");
                }
            }
        }

        private static string BuildWsDiscoveryProbe(bool includeScopes)
        {
            string messageId = Guid.NewGuid().ToString();
            string scopes = includeScopes ? "<d:Scopes/>" : string.Empty;

            return
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
                "<s:Envelope " +
                    "xmlns:s=\"http://www.w3.org/2003/05/soap-envelope\" " +
                    "xmlns:a=\"http://schemas.xmlsoap.org/ws/2004/08/addressing\" " +
                    "xmlns:d=\"http://schemas.xmlsoap.org/ws/2005/04/discovery\" " +
                    "xmlns:dn=\"http://www.onvif.org/ver10/network/wsdl\">" +
                  "<s:Header>" +
                    "<a:Action s:mustUnderstand=\"1\">http://schemas.xmlsoap.org/ws/2005/04/discovery/Probe</a:Action>" +
                    $"<a:MessageID>uuid:{messageId}</a:MessageID>" +
                    "<a:ReplyTo>" +
                      "<a:Address>http://schemas.xmlsoap.org/ws/2004/08/addressing/role/anonymous</a:Address>" +
                    "</a:ReplyTo>" +
                    "<a:To s:mustUnderstand=\"1\">urn:schemas-xmlsoap-org:ws:2005:04:discovery</a:To>" +
                  "</s:Header>" +
                  "<s:Body>" +
                    "<d:Probe>" +
                      "<d:Types>dn:NetworkVideoTransmitter</d:Types>" +
                      scopes +
                    "</d:Probe>" +
                  "</s:Body>" +
                "</s:Envelope>";
        }

        private static void ParseOnvifProbeMatch(
            string xml,
            ConcurrentDictionary<string, DiscoveredEndpoint> bag)
        {
            try
            {
                var doc = XDocument.Parse(xml.Trim());
                XNamespace soapNs = DiscoveryConstants.NsSoap12;
                XNamespace discoNs = DiscoveryConstants.NsWsaDisco;

                var probeMatches = doc
                    .Descendants(soapNs + "Body")
                    .Elements(discoNs + "ProbeMatches")
                    .Elements(discoNs + "ProbeMatch");

                foreach (var match in probeMatches)
                {
                    string? xAddrs = match.Element(discoNs + "XAddrs")?.Value?.Trim();
                    if (string.IsNullOrEmpty(xAddrs)) continue;

                    // XAddrs may have multiple space-separated URLs; pick the best IPv4 one
                    string? bestUrl = PickBestXAddr(xAddrs.Split(' '));
                    if (bestUrl == null) continue;

                    string? ip = ExtractIpFromUrl(bestUrl);
                    if (string.IsNullOrEmpty(ip)) continue;

                    var ep = bag.GetOrAdd(ip, _ => new DiscoveredEndpoint
                    {
                        IpAddress    = ip,
                        XAddrsUrl    = bestUrl,
                        HttpPort     = ExtractPortFromUrl(bestUrl),
                        OnvifSupport = true,
                        BrandName    = "ONVIF",
                        ModelName    = "ONVIF Device"
                    });
                    ep.OnvifSupport = true;
                    if (string.IsNullOrEmpty(ep.XAddrsUrl)) ep.XAddrsUrl = bestUrl;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ParseOnvifProbeMatch] {ex.Message}");
            }
        }

        // ── UPnP / SSDP ───────────────────────────────────────────────────────

        private async Task SendSsdpProbeAsync(
            string localIp,
            ConcurrentDictionary<string, DiscoveredEndpoint> bag,
            CancellationToken ct)
        {
            string ssdpRequest =
                "M-SEARCH * HTTP/1.1\r\n" +
                $"HOST: {DiscoveryConstants.SsdpMulticastIP}:{DiscoveryConstants.SsdpMulticastPort}\r\n" +
                "ST: upnp:rootdevice\r\n" +
                "MAN: \"ssdp:discover\"\r\n" +
                "MX: 3\r\n\r\n";

            byte[] reqBytes = Encoding.UTF8.GetBytes(ssdpRequest);

            try
            {
                using var socket = CreateUdpSocket(localIp, 0); // ephemeral local port
                if (socket == null) return;

                var remoteEp = new IPEndPoint(
                    IPAddress.Parse(DiscoveryConstants.SsdpMulticastIP),
                    DiscoveryConstants.SsdpMulticastPort);

                socket.SendTo(reqBytes, SocketFlags.None, remoteEp);

                var deadline = DateTime.UtcNow.AddMilliseconds(DiscoveryConstants.ListenTimeoutMs);
                var recvBuf = new byte[65535];

                while (DateTime.UtcNow < deadline && !ct.IsCancellationRequested)
                {
                    socket.ReceiveTimeout = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
                    try
                    {
                        int received = socket.Receive(recvBuf);
                        string response = Encoding.UTF8.GetString(recvBuf, 0, received);
                        string? locationUrl = ParseSsdpLocation(response);
                        if (locationUrl != null)
                            await FetchUpnpDescriptionAsync(locationUrl, bag, ct);
                    }
                    catch (SocketException ex) when (ex.SocketErrorCode == SocketError.TimedOut)
                    {
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[SSDP probe] {localIp}: {ex.Message}");
            }
        }

        private static string? ParseSsdpLocation(string ssdpResponse)
        {
            foreach (var line in ssdpResponse.Split('\n'))
            {
                if (line.StartsWith("LOCATION:", StringComparison.OrdinalIgnoreCase))
                    return line.Substring(9).Trim();
            }
            return null;
        }

        private static async Task FetchUpnpDescriptionAsync(
            string locationUrl,
            ConcurrentDictionary<string, DiscoveredEndpoint> bag,
            CancellationToken ct)
        {
            try
            {
                using var http = new System.Net.Http.HttpClient();
                http.Timeout = TimeSpan.FromSeconds(5);
                string xml = await http.GetStringAsync(locationUrl, ct);
                ParseUpnpDescription(xml, locationUrl, bag);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[UPnP fetch] {locationUrl}: {ex.Message}");
            }
        }

        private static readonly string[] ValidUpnpDeviceTypes =
        {
            "urn:schemas-upnp-org:device:Basic",
            "urn:schemas-upnp-org:device:DigitalSecurityCamera",
            "urn:schemas-upnp-org:device:EmbeddedNetDevice",
            "urn:schemas-upnp-org:device:tvdevice",
            "urn:schemas-upnp-org:device:ology"
        };

        private static void ParseUpnpDescription(
            string xml,
            string locationUrl,
            ConcurrentDictionary<string, DiscoveredEndpoint> bag)
        {
            try
            {
                var doc = XDocument.Parse(xml.Trim());
                XNamespace ns = "urn:schemas-upnp-org:device-1-0";

                var deviceEl = doc.Descendants(ns + "device").FirstOrDefault();
                if (deviceEl == null) return;

                string deviceType = deviceEl.Element(ns + "deviceType")?.Value ?? string.Empty;
                bool isKnownType = ValidUpnpDeviceTypes.Any(t =>
                    deviceType.StartsWith(t, StringComparison.OrdinalIgnoreCase));
                if (!isKnownType) return;

                string presentationUrl = deviceEl.Element(ns + "presentationURL")?.Value
                    ?? locationUrl;

                string? ip = ExtractIpFromUrl(presentationUrl);
                if (string.IsNullOrEmpty(ip)) ip = ExtractIpFromUrl(locationUrl);
                if (string.IsNullOrEmpty(ip)) return;

                string brand = deviceEl.Element(ns + "manufacturer")?.Value ?? string.Empty;
                string model = deviceEl.Element(ns + "modelNumber")?.Value
                            ?? deviceEl.Element(ns + "modelName")?.Value
                            ?? string.Empty;

                var ep = bag.GetOrAdd(ip, _ => new DiscoveredEndpoint
                {
                    IpAddress  = ip,
                    HttpPort   = ExtractPortFromUrl(presentationUrl),
                    BrandName  = brand,
                    ModelName  = model,
                    UpnpSupport = true
                });

                // UPnP enriches brand/model even if ONVIF already found the device
                ep.UpnpSupport = true;
                if (string.IsNullOrEmpty(ep.BrandName) || ep.BrandName == "ONVIF")
                    ep.BrandName = brand;
                if (string.IsNullOrEmpty(ep.ModelName) || ep.ModelName == "ONVIF Device")
                    ep.ModelName = model;
                if (ep.HttpPort == DiscoveryConstants.DefaultHttpPort)
                    ep.HttpPort = ExtractPortFromUrl(presentationUrl);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ParseUpnpDescription] {ex.Message}");
            }
        }

        // ── Phase 2: ONVIF Device Service enrichment ──────────────────────────

        private static async Task<List<DeviceInfo>> EnrichEndpointsAsync(
            List<DiscoveredEndpoint> endpoints,
            CancellationToken ct,
            System.Action<DeviceInfo>? onDeviceFound = null)
        {
            // Enrich all concurrently (bounded concurrency so we don't hammer the network)
            var semaphore = new SemaphoreSlim(10);
            var results = new ConcurrentBag<DeviceInfo>();

            var tasks = endpoints.Select(async ep =>
            {
                await semaphore.WaitAsync(ct);
                try
                {
                    var info = await FetchOnvifDeviceInfoAsync(ep, ct);
                    results.Add(info);
                    if (info.Status == DeviceStatus.Online)
                        onDeviceFound?.Invoke(info);
                }
                finally
                {
                    semaphore.Release();
                }
            });

            await Task.WhenAll(tasks);
            return results.OrderBy(d => ParseIpForSort(d.IpAddress)).ToList();
        }

        private static async Task<DeviceInfo> FetchOnvifDeviceInfoAsync(
            DiscoveredEndpoint ep,
            CancellationToken ct)
        {
            // Build a baseline DeviceInfo from what we already have
            var info = new DeviceInfo
            {
                IpAddress    = ep.IpAddress,
                HttpPort     = ep.HttpPort,
                BrandName    = ep.BrandName,
                Model        = ep.ModelName,
                Name         = $"{ep.BrandName} {ep.ModelName}".Trim(),
                Status       = DeviceStatus.Online,
                Type         = DeviceType.Camera,   // refined below if possible
                IsDhcp       = false,
                SubnetMask   = "255.255.255.0"
            };

            // If we have no ONVIF XAddrs URL, build a best-guess one
            string deviceServiceUrl = ep.XAddrsUrl;
            if (string.IsNullOrEmpty(deviceServiceUrl))
                deviceServiceUrl = $"http://{ep.IpAddress}:{ep.HttpPort}/onvif/device_service";

            try
            {
                // GetDeviceInformation  (no auth required on most cameras for this call)
                string getDevInfoSoap = BuildGetDeviceInformationSoap();
                string devInfoResp = await PostSoapAsync(deviceServiceUrl, getDevInfoSoap,
                    "http://www.onvif.org/ver10/device/wsdl/GetDeviceInformation", ct);

                if (!string.IsNullOrEmpty(devInfoResp))
                    ApplyDeviceInformation(devInfoResp, info);

                // GetNetworkInterfaces  (to get MAC address)
                string getNetSoap = BuildGetNetworkInterfacesSoap();
                string netResp = await PostSoapAsync(deviceServiceUrl, getNetSoap,
                    "http://www.onvif.org/ver10/device/wsdl/GetNetworkInterfaces", ct);

                if (!string.IsNullOrEmpty(netResp))
                    ApplyNetworkInterfaces(netResp, info);

                // GetNetworkDefaultGateway
                string getGwSoap = BuildGetNetworkDefaultGatewaySoap();
                string gwResp = await PostSoapAsync(deviceServiceUrl, getGwSoap,
                    "http://www.onvif.org/ver10/device/wsdl/GetNetworkDefaultGateway", ct);

                if (!string.IsNullOrEmpty(gwResp))
                    ApplyGateway(gwResp, info);

                // Determine device type from capabilities (Media vs NVR)
                string getCapSoap = BuildGetCapabilitiesSoap();
                string capResp = await PostSoapAsync(deviceServiceUrl, getCapSoap,
                    "http://www.onvif.org/ver10/device/wsdl/GetCapabilities", ct);

                if (!string.IsNullOrEmpty(capResp))
                    ApplyCapabilities(capResp, info);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[EnrichDevice] {ep.IpAddress}: {ex.Message}");
                // Device was found via multicast but ONVIF calls failed → Uninitialized/no-auth
                info.Status = DeviceStatus.Uninitialized;
            }

            return info;
        }

        // ── SOAP request builders ─────────────────────────────────────────────

        private static string BuildGetDeviceInformationSoap() =>
            WrapInSoapEnvelope(
                "<tds:GetDeviceInformation xmlns:tds=\"http://www.onvif.org/ver10/device/wsdl\"/>");

        private static string BuildGetNetworkInterfacesSoap() =>
            WrapInSoapEnvelope(
                "<tds:GetNetworkInterfaces xmlns:tds=\"http://www.onvif.org/ver10/device/wsdl\"/>");

        private static string BuildGetNetworkDefaultGatewaySoap() =>
            WrapInSoapEnvelope(
                "<tds:GetNetworkDefaultGateway xmlns:tds=\"http://www.onvif.org/ver10/device/wsdl\"/>");

        private static string BuildGetCapabilitiesSoap() =>
            WrapInSoapEnvelope(
                "<tds:GetCapabilities xmlns:tds=\"http://www.onvif.org/ver10/device/wsdl\">" +
                "  <tds:Category>All</tds:Category>" +
                "</tds:GetCapabilities>");

        private static string WrapInSoapEnvelope(string body) =>
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
            "<s:Envelope " +
            "  xmlns:s=\"http://www.w3.org/2003/05/soap-envelope\" " +
            "  xmlns:a=\"http://www.w3.org/2005/08/addressing\">" +
            "<s:Header/>" +
            $"<s:Body>{body}</s:Body>" +
            "</s:Envelope>";

        // ── SOAP HTTP post ────────────────────────────────────────────────────

        // Reuse a single HttpClient per service lifetime for connection pooling
        private static readonly System.Net.Http.HttpClient _http = new()
        {
            Timeout = TimeSpan.FromSeconds(6)
        };

        private static async Task<string> PostSoapAsync(
            string url,
            string soapBody,
            string soapAction,
            CancellationToken ct)
        {
            try
            {
                var content = new System.Net.Http.StringContent(
                    soapBody, Encoding.UTF8, "application/soap+xml");

                content.Headers.TryAddWithoutValidation("SOAPAction", $"\"{soapAction}\"");

                var response = await _http.PostAsync(url, content, ct);
                if (!response.IsSuccessStatusCode) return string.Empty;
                return await response.Content.ReadAsStringAsync(ct);
            }
            catch
            {
                return string.Empty;
            }
        }

        // ── SOAP response parsers ─────────────────────────────────────────────

        private static void ApplyDeviceInformation(string xml, DeviceInfo info)
        {
            try
            {
                var doc = XDocument.Parse(xml.Trim());
                XNamespace tds = "http://www.onvif.org/ver10/device/wsdl";
                XNamespace tt  = "http://www.onvif.org/ver10/schema";

                var resp = doc.Descendants(tds + "GetDeviceInformationResponse").FirstOrDefault()
                        ?? doc.Descendants("GetDeviceInformationResponse").FirstOrDefault();
                if (resp == null) return;

                string Get(string local) =>
                    resp.Elements().FirstOrDefault(e => e.Name.LocalName == local)?.Value
                    ?? string.Empty;

                string mfr      = Get("Manufacturer");
                string model    = Get("Model");
                string firmware = Get("FirmwareVersion");
                string serial   = Get("SerialNumber");

                if (!string.IsNullOrEmpty(mfr))      info.BrandName        = mfr;
                if (!string.IsNullOrEmpty(model))     info.Model            = model;
                if (!string.IsNullOrEmpty(firmware))  info.FirmwareVersion  = firmware;
                if (!string.IsNullOrEmpty(serial))    info.SerialNumber     = serial;

                // Build friendly name
                info.Name = string.IsNullOrWhiteSpace(info.Name) || info.Name.StartsWith("ONVIF")
                    ? $"{mfr} {model}".Trim()
                    : info.Name;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApplyDeviceInfo] {ex.Message}");
            }
        }

        private static void ApplyNetworkInterfaces(string xml, DeviceInfo info)
        {
            try
            {
                var doc = XDocument.Parse(xml.Trim());

                // Find IPv4 address and MAC across any namespace
                foreach (var el in doc.Descendants())
                {
                    if (el.Name.LocalName == "HwAddress" && string.IsNullOrEmpty(info.MacAddress))
                        info.MacAddress = el.Value.Trim();

                    if (el.Name.LocalName == "Address" && string.IsNullOrEmpty(info.SubnetMask))
                    {
                        // Sibling PrefixLength → convert to subnet mask
                        string? prefixStr = el.Parent?.Elements()
                            .FirstOrDefault(e => e.Name.LocalName == "PrefixLength")?.Value;
                        if (int.TryParse(prefixStr, out int prefix))
                            info.SubnetMask = PrefixLengthToSubnetMask(prefix);
                    }

                    if (el.Name.LocalName == "DHCP")
                    {
                        bool.TryParse(el.Value.Trim(), out bool dhcp);
                        info.IsDhcp = dhcp;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApplyNetworkInterfaces] {ex.Message}");
            }
        }

        private static void ApplyGateway(string xml, DeviceInfo info)
        {
            try
            {
                var doc = XDocument.Parse(xml.Trim());
                var gw = doc.Descendants()
                    .FirstOrDefault(e => e.Name.LocalName == "IPv4Address");
                if (gw != null) info.Gateway = gw.Value.Trim();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApplyGateway] {ex.Message}");
            }
        }

        private static void ApplyCapabilities(string xml, DeviceInfo info)
        {
            try
            {
                var doc = XDocument.Parse(xml.Trim());
                // If the capabilities contain a Receiver section, it's likely an NVR
                bool hasReceiver = doc.Descendants()
                    .Any(e => e.Name.LocalName == "Receiver");
                if (hasReceiver) info.Type = DeviceType.NVR;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApplyCapabilities] {ex.Message}");
            }
        }

        // ── Socket factory ────────────────────────────────────────────────────

        private static Socket? CreateUdpSocket(string localIp, int localPort)
        {
            try
            {
                var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReceiveTimeout,
                    DiscoveryConstants.ListenTimeoutMs);

                var localEp = new IPEndPoint(IPAddress.Parse(localIp), localPort);
                socket.Bind(localEp);

                // Join the multicast group so we receive replies
                socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.AddMembership,
                    new MulticastOption(
                        IPAddress.Parse(DiscoveryConstants.OnvifMulticastIP),
                        IPAddress.Parse(localIp)));

                socket.SetSocketOption(SocketOptionLevel.IP,
                    SocketOptionName.MulticastTimeToLive, 2);
                socket.SetSocketOption(SocketOptionLevel.IP,
                    SocketOptionName.MulticastLoopback, false);

                return socket;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CreateUdpSocket] {localIp}: {ex.Message}");
                return null;
            }
        }

        // ── Network helpers ───────────────────────────────────────────────────

        private static List<string> GetLocalIPv4Addresses()
        {
            var result = new List<string>();
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                    foreach (var addr in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        // Skip link-local (169.254.x.x)
                        if (IsLinkLocal(addr.Address)) continue;
                        result.Add(addr.Address.ToString());
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[GetLocalIPv4] {ex.Message}");
            }
            return result;
        }

        private static bool IsLinkLocal(IPAddress ip)
        {
            byte[] b = ip.GetAddressBytes();
            return b[0] == 169 && b[1] == 254;
        }

        // Pick the best XAddr URL: prefer IPv4, prefer non-link-local
        private static string? PickBestXAddr(string[] urls)
        {
            // First: IPv4 non-link-local
            foreach (var u in urls)
            {
                string? ip = ExtractIpFromUrl(u);
                if (ip == null) continue;
                if (!IPAddress.TryParse(ip, out var parsed)) continue;
                if (parsed.AddressFamily == AddressFamily.InterNetwork && !IsLinkLocal(parsed))
                    return u;
            }
            // Fallback: any IPv4
            foreach (var u in urls)
            {
                string? ip = ExtractIpFromUrl(u);
                if (ip == null) continue;
                if (IPAddress.TryParse(ip, out var parsed) &&
                    parsed.AddressFamily == AddressFamily.InterNetwork)
                    return u;
            }
            return urls.FirstOrDefault();
        }

        private static string? ExtractIpFromUrl(string url)
        {
            try
            {
                if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
                    return uri.Host.Trim('[', ']');
            }
            catch { /* ignore */ }
            // Fallback regex for IPv4
            var m = Regex.Match(url, @"(\d{1,3}\.){3}\d{1,3}");
            return m.Success ? m.Value : null;
        }

        private static int ExtractPortFromUrl(string url)
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Port > 0)
                return uri.Port;
            return DiscoveryConstants.DefaultHttpPort;
        }

        private static string PrefixLengthToSubnetMask(int prefix)
        {
            if (prefix < 0 || prefix > 32) return "255.255.255.0";
            uint mask = prefix == 0 ? 0 : 0xFFFFFFFF << (32 - prefix);
            return $"{(mask >> 24) & 0xFF}.{(mask >> 16) & 0xFF}.{(mask >> 8) & 0xFF}.{mask & 0xFF}";
        }

        private static long ParseIpForSort(string ip)
        {
            if (!IPAddress.TryParse(ip, out var parsed)) return 0;
            byte[] b = parsed.GetAddressBytes();
            return (long)b[0] << 24 | (long)b[1] << 16 | (long)b[2] << 8 | b[3];
        }
    }
}
