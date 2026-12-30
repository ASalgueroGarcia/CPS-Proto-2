#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Local + LAN HTTP server for Development Builds (and optional Editor testing) exposing the
/// external browser companion panel. Uses <see cref="TcpListener"/> on <see cref="IPAddress.Any"/>
/// so phones/tablets on the same Wi-Fi can connect without requiring Windows administrator rights.
/// Loopback requests (same device) need no PIN; remote devices must provide the session 4-digit PIN.
/// While open, a permanent top banner displays the LAN URL and PIN (F11 hides/shows the banner,
/// F12 closes or reopens the server).
/// </summary>
public sealed class DebugCompanionServer : MonoBehaviour
{
    public const int DefaultPort = 7777;
    private const int PortScanCount = 10;
    private const int MaxHeaderBytes = 16 * 1024;
    private const int MaxBodyBytes = 1024 * 1024;

    private readonly ConcurrentQueue<Action> _mainThread = new ConcurrentQueue<Action>();
    private TcpListener _listener;
    private Thread _worker;
    private volatile bool _running;
    private int _preferredPort = DefaultPort;

    private bool _bannerVisible;
    private string _bannerText = string.Empty;
    private GUIStyle _bannerTitleStyle;
    private GUIStyle _bannerSubStyle;
    private GUIStyle _bannerHintStyle;
    private GUIStyle _bannerButtonStyle;
    private Texture2D _redTex;
    private Texture2D _goldTex;
    private Texture2D _maroonTex;
    private Texture2D _qrTex;
    private byte[] _qrPng;

    public static DebugCompanionServer Instance { get; private set; }
    public DebugCompanionTime TimeControl { get; private set; }
    public DebugCompanionState State { get; private set; }
    public int Port { get; private set; }
    public string Pin { get; private set; } = string.Empty;
    public string LanIp { get; private set; } = string.Empty;
    public string Url => Port > 0 ? $"http://127.0.0.1:{Port}/" : string.Empty;
    public string LanUrl => Port > 0 && !string.IsNullOrEmpty(LanIp) ? $"http://{LanIp}:{Port}/" : Url;
    public string QrUrl => Port > 0 && !string.IsNullOrEmpty(Pin) ? $"{LanUrl}?pin={Pin}" : LanUrl;
    public Texture2D QrTexture => _qrTex;
    public bool IsRunning => _running && _listener != null;
    public bool IsBannerVisible => IsRunning && _bannerVisible;
    public string BannerText => _bannerText;

    /// <summary>Test hook: treats loopback requests as remote so PlayMode tests can verify PIN rejection.</summary>
    public bool RequirePinEvenForLocal { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallListenerInDevelopmentBuild()
    {
#if !UNITY_EDITOR && DEVELOPMENT_BUILD
        if (HasFlag("-no-debug-web")) return;
        EnsureHost(ParsePortArg(DefaultPort));
#endif
    }

    /// <summary>Installs the persistent F12 listener without starting the server yet.</summary>
    public static DebugCompanionServer EnsureHost(int preferredPort = DefaultPort)
    {
        if (Instance == null)
        {
            var host = new GameObject("~ DebugCompanionServer");
            DontDestroyOnLoad(host);
            Instance = host.AddComponent<DebugCompanionServer>();
        }
        Instance._preferredPort = preferredPort;
        return Instance;
    }

    public static DebugCompanionServer StartServer(int preferredPort = DefaultPort)
    {
        DebugCompanionServer host = EnsureHost(preferredPort);
        if (!host.IsRunning) host.BindAndListen(preferredPort);
        return host;
    }

    public static void StopServer()
    {
        if (Instance == null) return;
        Instance.Shutdown();
        Destroy(Instance.gameObject);
        Instance = null;
    }

    /// <summary>Opens the server (if closed), shows the banner, and opens the local browser.</summary>
    public void OpenPanelAndShowBanner(bool openBrowser = true)
    {
        if (!IsRunning) BindAndListen(_preferredPort);
        if (!IsRunning) return;

        ShowBanner();
        if (openBrowser) Application.OpenURL(Url);
    }

    /// <summary>F12: closes the server if running, or starts it and opens the browser if stopped.</summary>
    public void ToggleServer(bool openBrowserOnStart = true)
    {
        if (IsRunning)
        {
            Shutdown();
            Debug.Log("[DebugCompanion] Server closed (press F12 to reopen).");
            return;
        }

        OpenPanelAndShowBanner(openBrowserOnStart);
    }

    /// <summary>F11: hides or shows the top banner while the server is running.</summary>
    public void ToggleBanner()
    {
        if (!IsRunning) return;
        _bannerVisible = !_bannerVisible;
    }

    public void ShowBanner()
    {
        _bannerText = $"Debug Web Panel ON  |  LAN: {LanUrl}  |  PIN: {Pin}";
        _bannerVisible = true;
    }

    public static bool IsAuthorized(bool isLocal, string providedPin, string expectedPin)
    {
        if (isLocal) return true;
        if (string.IsNullOrEmpty(expectedPin) || string.IsNullOrEmpty(providedPin)) return false;
        return string.Equals(providedPin.Trim(), expectedPin, StringComparison.Ordinal);
    }

    public static string GeneratePin()
    {
        byte[] bytes = new byte[4];
        using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
        int value = (int)(BitConverter.ToUInt32(bytes, 0) % 9000u) + 1000;
        return value.ToString();
    }

    private void Awake()
    {
        TimeControl = new DebugCompanionTime();
        State = new DebugCompanionState(TimeControl);
    }

    private void Update()
    {
        DrainMainThread();
        if (IsRunning) State.Tick();

        if (Keyboard.current == null) return;
        // F12 opens/closes the server (off by default); F11 hides or shows the top banner.
        if (Keyboard.current.f12Key.wasPressedThisFrame) ToggleServer(false);
        else if (IsRunning && Keyboard.current.f11Key.wasPressedThisFrame) ToggleBanner();
    }

    private void OnGUI()
    {
        if (!IsBannerVisible) return;
        EnsureBannerStyles();

        const float qrSize = 116f;
        const float pad = 10f;
        float height = qrSize + pad * 2f;
        float width = Mathf.Min(Screen.width - 24f, 640f);
        float x = (Screen.width - width) * 0.5f;
        float y = 12f;

        var outer = new Rect(x, y, width, height);
        GUI.DrawTexture(outer, _redTex);
        GUI.DrawTexture(new Rect(x, y + height - 3f, width, 3f), _goldTex);
        GUI.DrawTexture(new Rect(x, y, width, 2f), _goldTex);

        float textX = x + pad;
        if (_qrTex != null)
        {
            GUI.DrawTexture(new Rect(x + pad, y + pad, qrSize, qrSize), _qrTex, ScaleMode.ScaleToFit, false);
            textX += qrSize + 14f;
        }

        float textW = x + width - textX - pad;
        GUI.Label(new Rect(textX, y + pad, textW, 24f),
            "Debug Web Panel ON  (F12: close  |  F11: hide)", _bannerTitleStyle);
        GUI.Label(new Rect(textX, y + pad + 26f, textW, 22f),
            $"LAN: {LanUrl}    |    PIN: {Pin}", _bannerSubStyle);
        GUI.Label(new Rect(textX, y + pad + 50f, textW, 22f),
            $"PC: {Url} (no PIN)  —  Scan QR with phone to unlock", _bannerHintStyle);

        if (GUI.Button(new Rect(textX, y + pad + 82f, 150f, 28f), "Open in PC browser", _bannerButtonStyle))
            Application.OpenURL(Url);
    }

    private void OnApplicationQuit() => Shutdown();

    private void OnDestroy()
    {
        Shutdown();
        if (_redTex != null) Destroy(_redTex);
        if (_goldTex != null) Destroy(_goldTex);
        if (_maroonTex != null) Destroy(_maroonTex);
        if (Instance == this) Instance = null;
    }

    private void BindAndListen(int preferredPort)
    {
        if (IsRunning) return;
        _preferredPort = preferredPort;

        for (int offset = 0; offset < PortScanCount; offset++)
        {
            int candidate = preferredPort + offset;
            var listener = new TcpListener(IPAddress.Any, candidate);
            try
            {
                listener.Start();
                _listener = listener;
                Port = candidate;
                Pin = GeneratePin();
                LanIp = DetectLanIp();
                State.SetConnectionInfo(LanUrl, Pin);
                RebuildQr();
                _running = true;
                ShowBanner();
                _worker = new Thread(ListenLoop) { IsBackground = true, Name = "DebugCompanionHttp" };
                _worker.Start();
                Debug.Log($"[DebugCompanion] Ready at {Url} (LAN: {LanUrl}, PIN: {Pin} — F12: toggle server, F11: toggle banner)");
                return;
            }
            catch (SocketException)
            {
                try { listener.Stop(); } catch { }
            }
        }

        Debug.LogWarning($"[DebugCompanion] Could not bind a port starting at {preferredPort}.");
    }

    private void RebuildQr()
    {
        if (_qrTex != null) Destroy(_qrTex);
        _qrTex = DebugQrCode.CreateTexture(QrUrl, pixelsPerModule: 4, quietZone: 4);
        _qrPng = _qrTex.EncodeToPNG();
    }

    private void Shutdown()
    {
        _running = false;
        _bannerVisible = false;
        if (_listener != null)
        {
            try { _listener.Stop(); } catch { }
            _listener = null;
        }
        if (_qrTex != null)
        {
            Destroy(_qrTex);
            _qrTex = null;
        }
        _qrPng = null;
        Port = 0;
        Pin = string.Empty;
        State?.ResetSession();
    }

    private void DrainMainThread()
    {
        while (_mainThread.TryDequeue(out Action work))
        {
            try { work(); }
            catch (Exception ex) { Debug.LogException(ex); }
        }
    }

    private void ListenLoop()
    {
        while (_running && _listener != null)
        {
            TcpClient client;
            try { client = _listener.AcceptTcpClient(); }
            catch { break; }

            ThreadPool.QueueUserWorkItem(_ => HandleClient(client));
        }
    }

    private void HandleClient(TcpClient client)
    {
        using (client)
        {
            try
            {
                client.ReceiveTimeout = 5000;
                client.SendTimeout = 5000;

                bool isLocal = false;
                if (client.Client.RemoteEndPoint is IPEndPoint ep)
                    isLocal = !RequirePinEvenForLocal && IsLoopbackAddress(ep.Address);

                using (NetworkStream stream = client.GetStream())
                {
                    if (!TryReadRequest(stream, out string method, out string rawTarget, out Dictionary<string, string> headers, out string body))
                        return;

                    SplitPathAndQuery(rawTarget, out string path, out Dictionary<string, string> query);

                    if (method == "GET" && (path == "/" || path == "/index.html"))
                    {
                        WriteResponse(stream, 200, "OK", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(DebugCompanionUi.Html));
                        return;
                    }

                    headers.TryGetValue("x-debug-pin", out string providedPin);
                    if (string.IsNullOrEmpty(providedPin)) query.TryGetValue("pin", out providedPin);

                    if (!IsAuthorized(isLocal, providedPin, Pin))
                    {
                        WriteResponse(stream, 401, "Unauthorized", "application/json; charset=utf-8",
                            Encoding.UTF8.GetBytes("{\"ok\":false,\"error\":\"pin_required\"}"));
                        return;
                    }

                    if (method == "GET" && path == "/api/state")
                    {
                        string json = RunOnMainThread(() => State.BuildStateJson());
                        WriteResponse(stream, 200, "OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json));
                        return;
                    }

                    if (method == "GET" && path == "/api/icon")
                    {
                        query.TryGetValue("name", out string itemName);
                        byte[] png = RunOnMainThread(() => State.GetItemIconPng(itemName));
                        if (png == null) WriteResponse(stream, 404, "Not Found", "text/plain; charset=utf-8", Array.Empty<byte>());
                        else WriteResponse(stream, 200, "OK", "image/png", png);
                        return;
                    }

                    if (method == "GET" && path == "/api/qr")
                    {
                        byte[] qr = _qrPng;
                        if (qr == null) WriteResponse(stream, 404, "Not Found", "text/plain; charset=utf-8", Array.Empty<byte>());
                        else WriteResponse(stream, 200, "OK", "image/png", qr);
                        return;
                    }

                    if (method == "POST" && path == "/api/action")
                    {
                        string json = RunOnMainThread(() => State.HandleActionJson(body));
                        WriteResponse(stream, 200, "OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json));
                        return;
                    }

                    WriteResponse(stream, 404, "Not Found", "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Not found"));
                }
            }
            catch (Exception ex)
            {
                try
                {
                    if (client.Connected)
                    {
                        WriteResponse(client.GetStream(), 500, "Internal Server Error", "application/json; charset=utf-8",
                            Encoding.UTF8.GetBytes("{\"ok\":false,\"error\":\"" + ex.Message.Replace("\"", "'") + "\"}"));
                    }
                }
                catch { }
            }
        }
    }

    private static bool TryReadRequest(NetworkStream stream, out string method, out string target,
        out Dictionary<string, string> headers, out string body)
    {
        method = target = body = string.Empty;
        headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var buffer = new MemoryStream();
        byte[] chunk = new byte[1024];
        int headerEnd = -1;

        while (headerEnd < 0 && buffer.Length < MaxHeaderBytes)
        {
            int read = stream.Read(chunk, 0, chunk.Length);
            if (read <= 0) return false;
            buffer.Write(chunk, 0, read);
            headerEnd = FindHeaderEnd(buffer.GetBuffer(), (int)buffer.Length);
        }
        if (headerEnd < 0) return false;

        string headerText = Encoding.ASCII.GetString(buffer.GetBuffer(), 0, headerEnd);
        string[] lines = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
        if (lines.Length == 0) return false;

        string[] requestLine = lines[0].Split(' ');
        if (requestLine.Length < 2) return false;
        method = requestLine[0].ToUpperInvariant();
        target = requestLine[1];

        for (int i = 1; i < lines.Length; i++)
        {
            int colon = lines[i].IndexOf(':');
            if (colon <= 0) continue;
            string name = lines[i].Substring(0, colon).Trim().ToLowerInvariant();
            string val = lines[i].Substring(colon + 1).Trim();
            headers[name] = val;
        }

        int contentLength = 0;
        if (headers.TryGetValue("content-length", out string lenStr))
            int.TryParse(lenStr, out contentLength);
        contentLength = Mathf.Clamp(contentLength, 0, MaxBodyBytes);

        int bodyStart = headerEnd + 4;
        int alreadyHave = (int)buffer.Length - bodyStart;
        if (contentLength > 0)
        {
            byte[] bodyBytes = new byte[contentLength];
            int copied = Math.Min(alreadyHave, contentLength);
            if (copied > 0) Array.Copy(buffer.GetBuffer(), bodyStart, bodyBytes, 0, copied);
            int offset = copied;
            while (offset < contentLength)
            {
                int read = stream.Read(bodyBytes, offset, contentLength - offset);
                if (read <= 0) break;
                offset += read;
            }
            body = Encoding.UTF8.GetString(bodyBytes, 0, offset);
        }
        return true;
    }

    private static int FindHeaderEnd(byte[] buf, int length)
    {
        for (int i = 0; i <= length - 4; i++)
        {
            if (buf[i] == '\r' && buf[i + 1] == '\n' && buf[i + 2] == '\r' && buf[i + 3] == '\n')
                return i;
        }
        return -1;
    }

    private static void SplitPathAndQuery(string rawTarget, out string path, out Dictionary<string, string> query)
    {
        query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int q = rawTarget.IndexOf('?');
        path = q >= 0 ? rawTarget.Substring(0, q) : rawTarget;
        if (q < 0 || q + 1 >= rawTarget.Length) return;

        foreach (string pair in rawTarget.Substring(q + 1).Split('&'))
        {
            if (string.IsNullOrEmpty(pair)) continue;
            int eq = pair.IndexOf('=');
            if (eq < 0) query[Uri.UnescapeDataString(pair)] = string.Empty;
            else query[Uri.UnescapeDataString(pair.Substring(0, eq))] = Uri.UnescapeDataString(pair.Substring(eq + 1).Replace('+', ' '));
        }
    }

    private static void WriteResponse(NetworkStream stream, int status, string reason, string contentType, byte[] data)
    {
        string header =
            $"HTTP/1.1 {status} {reason}\r\n" +
            $"Content-Type: {contentType}\r\n" +
            $"Content-Length: {data.Length}\r\n" +
            "Cache-Control: no-store\r\n" +
            "Connection: close\r\n\r\n";
        byte[] headerBytes = Encoding.ASCII.GetBytes(header);
        stream.Write(headerBytes, 0, headerBytes.Length);
        if (data.Length > 0) stream.Write(data, 0, data.Length);
        stream.Flush();
    }

    private T RunOnMainThread<T>(Func<T> func)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _mainThread.Enqueue(() =>
        {
            try { tcs.TrySetResult(func()); }
            catch (Exception ex) { tcs.TrySetException(ex); }
        });
        if (!tcs.Task.Wait(5000)) throw new TimeoutException("Unity main thread did not respond in time.");
        return tcs.Task.Result;
    }

    private static bool IsLoopbackAddress(IPAddress address)
    {
        if (address == null) return false;
        if (IPAddress.IsLoopback(address)) return true;
        return address.IsIPv4MappedToIPv6 && IPAddress.IsLoopback(address.MapToIPv4());
    }

    private static string DetectLanIp()
    {
        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                foreach (UnicastIPAddressInformation addr in ni.GetIPProperties().UnicastAddresses)
                {
                    if (addr.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    string ip = addr.Address.ToString();
                    if (!ip.StartsWith("169.254.", StringComparison.Ordinal)) return ip;
                }
            }
        }
        catch { }
        return "127.0.0.1";
    }

    private void EnsureBannerStyles()
    {
        if (_bannerTitleStyle != null) return;

        _redTex = MakeSolid(new Color(0.72f, 0.09f, 0.11f, 0.96f));
        _goldTex = MakeSolid(new Color(0.78f, 0.61f, 0.27f, 1f));
        _maroonTex = MakeSolid(new Color(0.44f, 0.03f, 0.05f, 1f));
        _bannerTitleStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 15,
            fontStyle = FontStyle.Bold
        };
        _bannerTitleStyle.normal.textColor = new Color(0.94f, 0.89f, 0.78f, 1f);

        _bannerSubStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 14,
            fontStyle = FontStyle.Bold
        };
        _bannerSubStyle.normal.textColor = new Color(0.98f, 0.89f, 0.62f, 1f);

        _bannerHintStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 12
        };
        _bannerHintStyle.normal.textColor = new Color(0.94f, 0.89f, 0.78f, 0.9f);

        _bannerButtonStyle = new GUIStyle(GUI.skin.button)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        _bannerButtonStyle.normal.background = _maroonTex;
        _bannerButtonStyle.hover.background = _goldTex;
        _bannerButtonStyle.normal.textColor = new Color(0.94f, 0.89f, 0.78f, 1f);
        _bannerButtonStyle.hover.textColor = new Color(0.23f, 0.16f, 0.12f, 1f);
    }

    private static Texture2D MakeSolid(Color color)
    {
        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, color);
        tex.Apply();
        return tex;
    }

    private static bool HasFlag(string flag)
    {
        foreach (string arg in Environment.GetCommandLineArgs())
            if (string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static int ParsePortArg(int fallback)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "-debug-port", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(args[i + 1], out int port) && port >= 1024 && port <= 65500)
                return port;
        }
        return fallback;
    }
}
#endif
