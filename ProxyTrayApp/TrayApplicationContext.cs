using System;
using System.Drawing;
using System.IO;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Extensions.Configuration;

namespace ProxyTrayApp
{
    public class TrayApplicationContext : ApplicationContext
    {
        private readonly NotifyIcon _trayIcon;
        private readonly ProxyManager _proxyManager;

        // ── Menu items we need to update dynamically ──────────────────────────
        private readonly ToolStripMenuItem _mnuStatus;
        private readonly ToolStripMenuItem _mnuAutoMode;
        private readonly ToolStripMenuItem _mnuForceEthernet;
        private readonly ToolStripMenuItem _mnuForceWifi;

        public TrayApplicationContext()
        {
            var config = new ConfigurationBuilder()
       .SetBasePath(AppContext.BaseDirectory)
       .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
       .Build();

            string proxyServer = config["ProxySettings:ProxyServer"] ?? "10.221.564.26:6090";
            string proxyOverride = config["ProxySettings:ProxyOverride"] ?? string.Empty;

            // Load SSID arrays from configuration
            string[] trustedSsids = config.GetSection("ProxySettings:TrustedSsids").Get<string[]>()
                ?? new[] { "SampleWifi1", "SampleWifi2" };
            string[] untrustedSsids = config.GetSection("ProxySettings:UntrustedSsids").Get<string[]>()
                ?? new[] { "SampleWifi3", "SampleWifi4" };

            // ── Build ProxyManager with SSIDs ─────────────────────────────────
            _proxyManager = new ProxyManager(proxyServer, proxyOverride, trustedSsids, untrustedSsids);
            _proxyManager.StateChanged += OnStateChanged;

            // ── Build context menu ────────────────────────────────────────────

            // Status line (read-only, top of menu)
            _mnuStatus = new ToolStripMenuItem("Initialising…")
            {
                Enabled = false,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };

            // Separator
            var sep1 = new ToolStripSeparator();

            // Mode options (radio-style)
            _mnuAutoMode = new ToolStripMenuItem("🔄  Auto (detect network)", null, OnAutoMode)
            {
                CheckOnClick = false
            };
            _mnuForceEthernet = new ToolStripMenuItem("🖧  Force Ethernet / Proxy ON", null, OnForceEthernet)
            {
                CheckOnClick = false
            };
            _mnuForceWifi = new ToolStripMenuItem("📶  Force Wi-Fi / Proxy OFF", null, OnForceWifi)
            {
                CheckOnClick = false
            };

            var sep2 = new ToolStripSeparator();
            var mnuExit = new ToolStripMenuItem("❌  Exit", null, OnExit);

            var contextMenu = new ContextMenuStrip();
            contextMenu.Items.AddRange(new ToolStripItem[]
            {
                _mnuStatus,
                sep1,
                _mnuAutoMode,
                _mnuForceEthernet,
                _mnuForceWifi,
                sep2,
                mnuExit
            });

            // ── Build tray icon ───────────────────────────────────────────────
            _trayIcon = new NotifyIcon
            {
                ContextMenuStrip = contextMenu,
                Visible = true,
                Text = "Proxy Auto Manager"
            };
            _trayIcon.Icon = LoadIcon();

            // Double-click shows a quick balloon summary
            _trayIcon.DoubleClick += (_, _) => ShowBalloon();

            // ── Wire up network-change events ─────────────────────────────────
            NetworkChange.NetworkAddressChanged += (s, e) => _proxyManager.OnNetworkChanged();

            // ── Initial evaluation ────────────────────────────────────────────
            _proxyManager.OnNetworkChanged();
        }

        // ── Event handlers ────────────────────────────────────────────────────

        private void OnAutoMode(object? sender, EventArgs e)
        {
            _proxyManager.SetMode(ProxyMode.Auto);
        }

        private void OnForceEthernet(object? sender, EventArgs e)
        {
            _proxyManager.SetMode(ProxyMode.ForceEthernet);
        }

        private void OnForceWifi(object? sender, EventArgs e)
        {
            _proxyManager.SetMode(ProxyMode.ForceWifi);
        }

        private void OnExit(object? sender, EventArgs e)
        {
            _trayIcon.Visible = false;
            Application.Exit();
        }

        /// <summary>
        /// Called whenever ProxyManager changes state — updates icon and menu text.
        /// Must marshal to the UI thread because network events fire on ThreadPool threads.
        /// </summary>
        private void OnStateChanged(object? sender, EventArgs e)
        {
            // ContextMenuStrip.InvokeRequired works like Control.InvokeRequired
            if (_trayIcon.ContextMenuStrip!.InvokeRequired)
            {
                _trayIcon.ContextMenuStrip.Invoke(new Action(RefreshUi));
            }
            else
            {
                RefreshUi();
            }
        }

        private void RefreshUi()
        {
            bool on = _proxyManager.ProxyCurrentlyEnabled;
            string info = _proxyManager.LastNetworkInfo;

            // Status label
            _mnuStatus.Text = (on ? "✅ Proxy: ON   " : "⛔ Proxy: OFF  ") + info;

            // Tray tooltip
            _trayIcon.Text = on
                ? "Proxy Manager — Proxy ON"
                : "Proxy Manager — Proxy OFF";

            // Swap icon colour so the user can see the state at a glance
            _trayIcon.Icon = on ? LoadColoredIcon(Color.LimeGreen) : LoadColoredIcon(Color.OrangeRed);

            // Radio-style checkmarks on mode items
            _mnuAutoMode.Checked = _proxyManager.CurrentMode == ProxyMode.Auto;
            _mnuForceEthernet.Checked = _proxyManager.CurrentMode == ProxyMode.ForceEthernet;
            _mnuForceWifi.Checked = _proxyManager.CurrentMode == ProxyMode.ForceWifi;
        }

        // ── Balloon helper ────────────────────────────────────────────────────

        private void ShowBalloon()
        {
            _trayIcon.ShowBalloonTip(
                timeout: 3000,
                tipTitle: "Proxy Auto Manager",
                tipText: _proxyManager.LastNetworkInfo,
                tipIcon: _proxyManager.ProxyCurrentlyEnabled
                            ? ToolTipIcon.Info
                            : ToolTipIcon.Warning);
        }

        // ── Icon helpers ──────────────────────────────────────────────────────

        /// <summary>
        /// Tries to load network.ico from the exe directory; falls back to a
        /// generated coloured square so the app always has an icon.
        /// </summary>
        private static Icon LoadIcon()
        {
            string icoPath = Path.Combine(AppContext.BaseDirectory, "network.ico");
            if (File.Exists(icoPath))
            {
                try { return new Icon(icoPath); } catch { /* fall through */ }
            }
            return LoadColoredIcon(Color.DodgerBlue);
        }

        /// <summary>
        /// Generates a tiny 16×16 filled-square icon of the given colour.
        /// Used as fallback AND as the green/red status indicator.
        /// </summary>
        private static Icon LoadColoredIcon(Color color)
        {
            using var bmp = new Bitmap(16, 16);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);

                // Draw a rounded square
                using var brush = new SolidBrush(color);
                g.FillEllipse(brush, 1, 1, 13, 13);

                // Thin dark border
                using var pen = new Pen(Color.FromArgb(80, 0, 0, 0), 1f);
                g.DrawEllipse(pen, 1, 1, 13, 13);
            }

            // Convert Bitmap → Icon
            IntPtr hIcon = bmp.GetHicon();
            return Icon.FromHandle(hIcon);
        }

        // ── Cleanup ───────────────────────────────────────────────────────────

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            base.Dispose(disposing);

        }
    }
}
