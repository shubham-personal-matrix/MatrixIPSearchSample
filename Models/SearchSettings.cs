namespace MatrixIPSearchTool.Models
{
    /// <summary>
    /// Controls how the ONVIF/UPnP multicast discovery scan runs.
    /// These are passed to DeviceScanService; most map to socket options.
    /// </summary>
    public class SearchSettings
    {
        // ── Scope ──────────────────────────────────────────────────────────
        /// <summary>
        /// Scan the local subnet(s) the machine is connected to (default).
        /// Sends WS-Discovery probes out of every active NIC.
        /// </summary>
        public bool ScanCurrentSegment { get; set; } = true;

        // ── ONVIF probe timing ──────────────────────────────────────────────
        /// <summary>
        /// How long (ms) each NIC's socket listens for probe replies.
        /// Larger = slower scan but finds slow cameras. Default 5 s.
        /// </summary>
        public int ListenTimeoutMs { get; set; } = 5000;

        /// <summary>
        /// Send the WS-Discovery probe twice (second pass includes &lt;Scopes/&gt;).
        /// Matches the reference implementation's LoopForOnvifProbe=2 behaviour.
        /// Disable to halve scan time at the cost of missing some devices.
        /// </summary>
        public bool UseDoubleProbe { get; set; } = true;

        // ── Credentials used for ONVIF Device Service calls ─────────────────
        public string Username { get; set; } = "admin";
        public string Password { get; set; } = string.Empty;

        // ── Multicast TTL ───────────────────────────────────────────────────
        /// <summary>
        /// IP TTL for outgoing multicast packets. 1 = local subnet only.
        /// Increase only if devices are behind a managed switch with IGMP routing.
        /// </summary>
        public int MulticastTtl { get; set; } = 2;
    }
}
