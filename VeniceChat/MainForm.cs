using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace VeniceChat
{
    public class MainForm : Form
    {
        private WebView2    _webView   = null!;
        private Panel       _loadPanel = null!;
        private Label       _loadLabel = null!;
        private ProgressBar _loadBar   = null!;
        private LocalHttpServer? _server;
        private int              _port;

        private static readonly string UserDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "VeniceChat", "WebView2");

        public MainForm()
        {
            BuildUI();
            Load += async (_, _) => await StartAsync();
        }

        private void BuildUI()
        {
            Text          = "Venice Chat";
            Size          = new Size(1440, 900);
            MinimumSize   = new Size(800, 600);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor     = Color.FromArgb(19, 19, 31);
            Icon          = CreatePurpleIcon();

            _loadPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(19, 19, 31) };
            _loadLabel = new Label
            {
                Text      = "Starting Venice Chat...",
                ForeColor = Color.FromArgb(157, 111, 248),
                Font      = new Font("Segoe UI", 16, FontStyle.Regular),
                AutoSize  = true
            };
            _loadLabel.Location = new Point((ClientSize.Width - 300) / 2, (ClientSize.Height - 60) / 2);
            _loadBar = new ProgressBar { Style = ProgressBarStyle.Marquee, Width = 300, Height = 6, MarqueeAnimationSpeed = 30 };
            _loadBar.Location = new Point((ClientSize.Width - 300) / 2, _loadLabel.Bottom + 16);
            _loadPanel.Controls.Add(_loadLabel);
            _loadPanel.Controls.Add(_loadBar);
            _loadPanel.Resize += (_, _) =>
            {
                _loadLabel.Location = new Point((_loadPanel.Width - _loadLabel.Width) / 2, (_loadPanel.Height - 60) / 2);
                _loadBar.Location   = new Point((_loadPanel.Width - 300) / 2, _loadLabel.Bottom + 16);
            };

            _webView = new WebView2 { Dock = DockStyle.Fill, Visible = false };
            Controls.Add(_webView);
            Controls.Add(_loadPanel);

            var ctx = new ContextMenuStrip();
            ctx.Items.Add("Open in Browser", null, (_, _) => OpenInBrowser());
            ctx.Items.Add("Reload", null, (_, _) => _webView.Reload());
            ctx.Items.Add(new ToolStripSeparator());
            ctx.Items.Add("About Venice Chat", null, (_, _) =>
                MessageBox.Show("Venice Chat v1.0\nSelf-contained AI chat GUI\npowered by Featherless.ai",
                    "About", MessageBoxButtons.OK, MessageBoxIcon.Information));
            _webView.ContextMenuStrip = ctx;
        }

        private async Task StartAsync()
        {
            _port  = LocalHttpServer.FindFreePort();
            _server = new LocalHttpServer(_port);
            _server.Start();

            Directory.CreateDirectory(UserDataDir);
            var env = await CoreWebView2Environment.CreateAsync(
                browserExecutableFolder: null,
                userDataFolder: UserDataDir,
                options: new CoreWebView2EnvironmentOptions
                {
                    AdditionalBrowserArguments =
                        "--disable-web-security " +
                        "--allow-running-insecure-content " +
                        "--autoplay-policy=no-user-gesture-required"
                });

            await _webView.EnsureCoreWebView2Async(env);
            HookBridge();
            _webView.CoreWebView2.Navigate($"http://127.0.0.1:{_port}/");
            _webView.CoreWebView2.DOMContentLoaded += (_, _) =>
            {
                BeginInvoke(() =>
                {
                    _loadPanel.Visible = false;
                    _webView.Visible   = true;
                    _webView.BringToFront();
                });
            };
        }

        private void HookBridge()
        {
            _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            _webView.CoreWebView2.Settings.AreDevToolsEnabled = true;
            _webView.CoreWebView2.WebMessageReceived += OnWebMessage;
            _webView.CoreWebView2.AddHostObjectToScript("veniceHost", new VeniceHostObject(this));
        }

        private void OnWebMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                var raw = e.WebMessageAsString;
                if (raw.Contains("\"INSERT_CODE\"") || raw.Contains("\"INSERT_TEXT\""))
                {
                    var json  = System.Text.Json.JsonDocument.Parse(raw).RootElement;
                    var field = json.TryGetProperty("code", out var c) ? c :
                                json.TryGetProperty("text", out var t) ? t : default;
                    var content = field.ValueKind != System.Text.Json.JsonValueKind.Undefined
                        ? field.GetString() ?? string.Empty : string.Empty;
                    if (!string.IsNullOrEmpty(content))
                    {
                        Clipboard.SetText(content);
                        _ = _webView.CoreWebView2.ExecuteScriptAsync(
                            "window.veniceEditorCallback && window.veniceEditorCallback(" +
                            "{ action:'INSERT_CODE', success:true, detail:'Copied to clipboard' });");
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Bridge] {ex.Message}");
            }
        }

        private void OpenInBrowser()
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName        = $"http://127.0.0.1:{_port}/",
                UseShellExecute = true
            });
        }

        private static Icon CreatePurpleIcon()
        {
            using var bmp   = new Bitmap(32, 32);
            using var g     = Graphics.FromImage(bmp);
            g.Clear(Color.FromArgb(19, 19, 31));
            using var brush = new SolidBrush(Color.FromArgb(124, 58, 237));
            g.FillEllipse(brush, 4, 4, 24, 24);
            return Icon.FromHandle(bmp.GetHicon());
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _server?.Stop();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _server?.Stop(); _webView.Dispose(); _loadPanel.Dispose(); }
            base.Dispose(disposing);
        }
    }

    [System.Runtime.InteropServices.ClassInterface(System.Runtime.InteropServices.ClassInterfaceType.AutoDual)]
    [System.Runtime.InteropServices.ComVisible(true)]
    public class VeniceHostObject
    {
        private readonly MainForm _form;
        public VeniceHostObject(MainForm form) => _form = form;
        public void CopyToClipboard(string text) => _form.BeginInvoke(() => Clipboard.SetText(text));
        public string GetVersion() => "1.0.0";
        public void OpenUrl(string url) =>
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = url, UseShellExecute = true });
    }
}
