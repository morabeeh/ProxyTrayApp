using System;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ProxyTrayApp
{
    public class ProxyManager
    {
        private const int INTERNET_OPTION_SETTINGS_CHANGED = 39;
        private const int INTERNET_OPTION_REFRESH = 37;

        [DllImport("wininet.dll", SetLastError = true)]
        private static extern bool InternetSetOption(
            IntPtr hInternet, int dwOption, IntPtr lpBuffer, int lpdwBufferLength);

        private const string IESettingsKey =
            @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";

        private readonly string _proxyServer;
        private readonly string _proxyOverride;
        private readonly string[] _trustedSsids;
        private readonly string[] _untrustedSsids;

        public bool ProxyCurrentlyEnabled { get; private set; }
        public ProxyMode CurrentMode { get; private set; } = ProxyMode.Auto;
        public string LastNetworkInfo { get; private set; } = "Initialising…";

        public event EventHandler? StateChanged;

        public ProxyManager(string proxyServer, string proxyOverride,
                           string[]? trustedSsids = null,
                           string[]? untrustedSsids = null)
        {
            _proxyServer = proxyServer;
            _proxyOverride = proxyOverride;

            // Use provided SSIDs or fall back to defaults
            _trustedSsids = trustedSsids ?? new[] { "SampleWifi1", "SampleWifi2" };
            _untrustedSsids = untrustedSsids ?? new[] { "SampleWifi3", "SampleWifi4" };
        }

        public void SetMode(ProxyMode mode)
        {
            CurrentMode = mode;
            Apply();
        }

        public void OnNetworkChanged()
        {
            if (CurrentMode == ProxyMode.Auto)
                Apply();
        }

        private void Apply()
        {
            bool enable;
            string reason;

            switch (CurrentMode)
            {
                case ProxyMode.ForceEthernet:
                    enable = true;
                    reason = "Manual — Ethernet/Proxy forced ON";
                    break;

                case ProxyMode.ForceWifi:
                    enable = false;
                    reason = "Manual — Wi-Fi/No-Proxy forced OFF";
                    break;

                default: // Auto
                    (enable, reason) = DetectNetwork();
                    break;
            }

            SetProxy(enable);
            ProxyCurrentlyEnabled = enable;
            LastNetworkInfo = $"{DateTime.Now:HH:mm:ss}  {reason}";
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        private (bool enable, string reason) DetectNetwork()
        {
            bool ethernet = IsEthernetConnected();

            // Check untrusted SSIDs first
            foreach (var ssid in _untrustedSsids)
            {
                if (IsConnectedToSsid(ssid))
                    return (false, $"Untrusted Wi-Fi: {ssid} — proxy OFF");
            }

            if (ethernet)
                return (true, "Ethernet connected — proxy ON");

            foreach (var ssid in _trustedSsids)
            {
                if (IsConnectedToSsid(ssid))
                    return (true, $"Trusted Wi-Fi: {ssid} — proxy ON");
            }

            return (false, "No trusted network — proxy OFF");
        }

        private static bool IsEthernetConnected()
        {
            return NetworkInterface.GetAllNetworkInterfaces().Any(n =>
                n.NetworkInterfaceType == NetworkInterfaceType.Ethernet &&
                n.OperationalStatus == OperationalStatus.Up);
        }

        private static bool IsConnectedToSsid(string targetSsid)
        {
            try
            {
                var psi = new ProcessStartInfo("netsh", "wlan show interfaces")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var process = Process.Start(psi);
                if (process == null) return false;

                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();

                return output.Contains($"SSID                   : {targetSsid}");
            }
            catch
            {
                return false;
            }
        }

        private void SetProxy(bool enable)
        {
            try
            {
                using var reg = Registry.CurrentUser.OpenSubKey(IESettingsKey, writable: true);
                if (reg == null) return;

                if (enable)
                {
                    reg.SetValue("ProxyEnable", 1);
                    reg.SetValue("ProxyServer", _proxyServer);

                    if (!string.IsNullOrWhiteSpace(_proxyOverride))
                        reg.SetValue("ProxyOverride", _proxyOverride);
                }
                else
                {
                    reg.SetValue("ProxyEnable", 0);
                }
            }
            catch (Exception ex)
            {
                LastNetworkInfo = $"Registry error: {ex.Message}";
            }
            finally
            {
                RefreshInternetOptions();
            }
        }

        private static void RefreshInternetOptions()
        {
            InternetSetOption(IntPtr.Zero, INTERNET_OPTION_SETTINGS_CHANGED, IntPtr.Zero, 0);
            InternetSetOption(IntPtr.Zero, INTERNET_OPTION_REFRESH, IntPtr.Zero, 0);
        }
    }
}
