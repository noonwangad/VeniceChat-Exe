using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace VeniceChat
{
    public sealed class LocalHttpServer : IDisposable
    {
        private readonly HttpListener _listener;
        private readonly int          _port;
        private readonly string       _htmlContent;
        private Thread?               _thread;
        private volatile bool         _running;

        public LocalHttpServer(int port)
        {
            _port        = port;
            _htmlContent = LoadEmbeddedHtml();
            _listener = new HttpListener();
            _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        }

        public void Start()
        {
            _listener.Start();
            _running = true;
            _thread = new Thread(ServeLoop) { IsBackground = true, Name = "VeniceHttpServer" };
            _thread.Start();
        }

        public void Stop()
        {
            _running = false;
            try { _listener.Stop(); } catch { }
        }

        public void Dispose() => Stop();

        private void ServeLoop()
        {
            while (_running)
            {
                HttpListenerContext? ctx = null;
                try { ctx = _listener.GetContext(); }
                catch (HttpListenerException) { break; }
                catch (ObjectDisposedException) { break; }
                catch { continue; }
                ThreadPool.QueueUserWorkItem(_ => HandleRequest(ctx!));
            }
        }

        private void HandleRequest(HttpListenerContext ctx)
        {
            try
            {
                var req  = ctx.Request;
                var resp = ctx.Response;
                var path = req.Url?.AbsolutePath ?? "/";

                resp.AddHeader("Access-Control-Allow-Origin",  "*");
                resp.AddHeader("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
                resp.AddHeader("Access-Control-Allow-Headers", "Content-Type, Authorization, X-Requested-With");

                if (req.HttpMethod.Equals("OPTIONS", StringComparison.OrdinalIgnoreCase))
                { resp.StatusCode = 204; resp.Close(); return; }

                if (path == "/health")
                { WriteText(resp, 200, "application/json", $"{{\"status\":\"ok\",\"port\":{_port}}}"); return; }

                if (path == "/favicon.ico" || path == "/favicon.svg")
                {
                    var svg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 32 32'>" +
                              "<circle cx='16' cy='16' r='14' fill='#7c3aed'/>" +
                              "<text x='50%' y='55%' font-size='16' text-anchor='middle' dominant-baseline='middle' fill='white'>&#x1F3AD;</text></svg>";
                    WriteText(resp, 200, "image/svg+xml", svg);
                    return;
                }

                WriteText(resp, 200, "text/html; charset=utf-8", _htmlContent);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Server] Request error: {ex.Message}");
                try { ctx.Response.StatusCode = 500; ctx.Response.Close(); } catch { }
            }
        }

        private static void WriteText(HttpListenerResponse resp, int statusCode, string contentType, string body)
        {
            var bytes = Encoding.UTF8.GetBytes(body);
            resp.StatusCode       = statusCode;
            resp.ContentType      = contentType;
            resp.ContentLength64  = bytes.Length;
            resp.Headers["Cache-Control"] = "no-store";
            resp.OutputStream.Write(bytes, 0, bytes.Length);
            resp.OutputStream.Close();
        }

        private static string LoadEmbeddedHtml()
        {
            var asm = Assembly.GetExecutingAssembly();
            var resourceNames = asm.GetManifestResourceNames();
            string? name = null;
            foreach (var rn in resourceNames)
            {
                if (rn.EndsWith("venice-gui.html", StringComparison.OrdinalIgnoreCase) ||
                    rn.EndsWith("venice_gui.html", StringComparison.OrdinalIgnoreCase))
                { name = rn; break; }
            }
            if (name == null)
                return $"<html><body style='background:#13131f;color:#e0e0f0;font-family:monospace;padding:40px'>" +
                       $"<h2 style='color:#ef4444'>Embedded resource not found</h2>" +
                       $"<p>Available: {string.Join(", ", resourceNames)}</p></body></html>";
            using var stream = asm.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        public static int FindFreePort()
        {
            using var sock = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            sock.Start();
            int port = ((IPEndPoint)sock.LocalEndpoint).Port;
            sock.Stop();
            return port;
        }
    }
}
