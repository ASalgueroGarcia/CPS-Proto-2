#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Local HTTP server for Development Builds (and optional Editor testing) exposing the external
/// browser companion panel on http://127.0.0.1:7777/. All Unity API calls run on the main thread.
/// </summary>
public sealed class DebugCompanionServer : MonoBehaviour
{
    public const int DefaultPort = 7777;
    private const int PortScanCount = 10;

    private readonly ConcurrentQueue<Action> _mainThread = new ConcurrentQueue<Action>();
    private HttpListener _listener;
    private Thread _worker;
    private volatile bool _running;

    public static DebugCompanionServer Instance { get; private set; }
    public DebugCompanionTime TimeControl { get; private set; }
    public DebugCompanionState State { get; private set; }
    public int Port { get; private set; }
    public string Url => Port > 0 ? $"http://127.0.0.1:{Port}/" : string.Empty;
    public bool IsRunning => _running && _listener != null && _listener.IsListening;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoStartInDevelopmentBuild()
    {
#if !UNITY_EDITOR && DEVELOPMENT_BUILD
        if (HasFlag("-no-debug-web")) return;
        StartServer(ParsePortArg(DefaultPort));
#endif
    }

    public static DebugCompanionServer StartServer(int preferredPort = DefaultPort)
    {
        if (Instance != null && Instance.IsRunning) return Instance;

        if (Instance == null)
        {
            var host = new GameObject("~ DebugCompanionServer");
            DontDestroyOnLoad(host);
            Instance = host.AddComponent<DebugCompanionServer>();
        }

        Instance.BindAndListen(preferredPort);
        return Instance;
    }

    public static void StopServer()
    {
        if (Instance == null) return;
        Instance.Shutdown();
        Destroy(Instance.gameObject);
        Instance = null;
    }

    private void Awake()
    {
        TimeControl = new DebugCompanionTime();
        State = new DebugCompanionState(TimeControl);
    }

    private void Update()
    {
        DrainMainThread();
        State.Tick();

        // F12 opens the companion panel in the default browser during a Development Build.
        if (IsRunning && Keyboard.current != null && Keyboard.current.f12Key.wasPressedThisFrame)
            Application.OpenURL(Url);
    }

    private void OnApplicationQuit() => Shutdown();

    private void OnDestroy()
    {
        Shutdown();
        if (Instance == this) Instance = null;
    }

    private void BindAndListen(int preferredPort)
    {
        if (IsRunning) return;

        for (int offset = 0; offset < PortScanCount; offset++)
        {
            int candidate = preferredPort + offset;
            var listener = new HttpListener();
            listener.Prefixes.Add($"http://127.0.0.1:{candidate}/");
            try
            {
                listener.Start();
                _listener = listener;
                Port = candidate;
                _running = true;
                _worker = new Thread(ListenLoop) { IsBackground = true, Name = "DebugCompanionHttp" };
                _worker.Start();
                Debug.Log($"[DebugCompanion] External panel ready at {Url} (press F12 to open)");
                return;
            }
            catch (HttpListenerException)
            {
                try { listener.Close(); } catch { }
            }
        }

        Debug.LogWarning($"[DebugCompanion] Could not bind a local port starting at {preferredPort}.");
    }

    private void Shutdown()
    {
        _running = false;
        if (_listener != null)
        {
            try { _listener.Stop(); } catch { }
            try { _listener.Close(); } catch { }
            _listener = null;
        }
        Port = 0;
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
        while (_running && _listener != null && _listener.IsListening)
        {
            HttpListenerContext ctx;
            try { ctx = _listener.GetContext(); }
            catch { break; }

            ThreadPool.QueueUserWorkItem(_ => HandleContext(ctx));
        }
    }

    private void HandleContext(HttpListenerContext ctx)
    {
        try
        {
            string path = ctx.Request.Url != null ? ctx.Request.Url.AbsolutePath : "/";
            string method = ctx.Request.HttpMethod;

            if (method == "GET" && (path == "/" || path == "/index.html"))
            {
                WriteBytes(ctx.Response, 200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(DebugCompanionUi.Html));
                return;
            }

            if (method == "GET" && path == "/api/state")
            {
                string json = RunOnMainThread(() => State.BuildStateJson());
                WriteBytes(ctx.Response, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json));
                return;
            }

            if (method == "GET" && path == "/api/icon")
            {
                string itemName = ctx.Request.QueryString["name"];
                byte[] png = RunOnMainThread(() => State.GetItemIconPng(itemName));
                if (png == null) WriteBytes(ctx.Response, 404, "text/plain; charset=utf-8", Array.Empty<byte>());
                else WriteBytes(ctx.Response, 200, "image/png", png);
                return;
            }

            if (method == "POST" && path == "/api/action")
            {
                string body;
                using (var reader = new StreamReader(ctx.Request.InputStream, ctx.Request.ContentEncoding ?? Encoding.UTF8))
                    body = reader.ReadToEnd();
                string json = RunOnMainThread(() => State.HandleActionJson(body));
                WriteBytes(ctx.Response, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json));
                return;
            }

            WriteBytes(ctx.Response, 404, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Not found"));
        }
        catch (Exception ex)
        {
            try
            {
                WriteBytes(ctx.Response, 500, "application/json; charset=utf-8",
                    Encoding.UTF8.GetBytes("{\"ok\":false,\"error\":\"" + ex.Message.Replace("\"", "'") + "\"}"));
            }
            catch { }
        }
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

    private static void WriteBytes(HttpListenerResponse response, int status, string contentType, byte[] data)
    {
        response.StatusCode = status;
        response.ContentType = contentType;
        response.Headers["Cache-Control"] = "no-store";
        response.ContentLength64 = data.Length;
        using (Stream output = response.OutputStream)
        {
            if (data.Length > 0) output.Write(data, 0, data.Length);
        }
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
