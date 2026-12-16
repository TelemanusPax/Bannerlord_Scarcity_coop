using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

/// <summary>
/// Stands in for the server of TAOM's makers in test-setup-middle-earth.ps1: a file list, addresses for files, and the files,
/// all made up, on this PC only. It can lose connections, be busy, let addresses run out, send broken files and publish a new
/// build in the middle. C# 5, as Windows PowerShell's Add-Type compiles it.
/// </summary>
public sealed class TaomTestServer : IDisposable
{
    private readonly HttpListener _listener = new HttpListener();
    private readonly object _gate = new object();
    private Dictionary<string, byte[]> _files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _corrupt = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    private string _id = "none";
    private int _switchAfter = -1;
    private string _switchTo;
    private string _switchWithout;
    private int _ticket;
    private int _expiredBefore;

    public readonly string Address;

    /// <summary>So many answers break off after that many bytes.</summary>
    public long DropAfter;
    public int Drops;

    /// <summary>So many requests of any kind are answered with 503.</summary>
    public int BusyAtFirst;

    /// <summary>So many requests for files are answered with 503 (not for a SubModule.xml, which setup reads for a build's version).</summary>
    public int Busy;

    /// <summary>So many addresses turn out to have run out (403).</summary>
    public int Expire;

    public int Requests;
    public int Resumed;
    public long Sent;

    public TaomTestServer()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        Address = "http://localhost:" + port;
        _listener.Prefixes.Add(Address + "/");
        _listener.Start();
        new Thread(Listen) { IsBackground = true }.Start();
    }

    public void Clear(string id)
    {
        lock (_gate) { _files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase); _id = id; _corrupt.Clear(); }
    }

    public void Add(string path, byte[] content) { lock (_gate) _files[path] = content; }

    /// <summary>A big file whose content follows from the seed.</summary>
    public void AddMade(string path, int size, string seed)
    {
        var content = new byte[size];
        new Random(seed.Aggregate(17, (h, c) => h * 31 + c)).NextBytes(content);
        Add(path, content);
    }

    /// <summary>The file arrives with a wrong byte that many times.</summary>
    public void Corrupt(string path, int times) { lock (_gate) _corrupt[path] = times; }

    /// <summary>
    /// After that many files another build is published: every file that is asked for from then on has other content, and
    /// those whose path has the given text in it are gone.
    /// </summary>
    public void SwitchAfter(int files, string id, string without) { lock (_gate) { _switchAfter = files; _switchTo = id; _switchWithout = without; } }

    /// <summary>The files of the build that the game's folder doesn't have, or has otherwise.</summary>
    public string[] Differences(string game)
    {
        lock (_gate)
        {
            return _files.Where(f =>
            {
                string path = Path.Combine(game, f.Key.Replace('/', '\\'));
                return !File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(f.Value);
            }).Select(f => f.Key).ToArray();
        }
    }

    /// <summary>The files in the folders of these modules that the build doesn't have, but for those directly in a module's folder.</summary>
    public string[] Extras(string game, string[] modules)
    {
        lock (_gate)
        {
            int start = game.TrimEnd('\\').Length + 1;
            return modules.Select(m => Path.Combine(game, "Modules", m)).Where(Directory.Exists)
                .SelectMany(f => Directory.GetFiles(f, "*", SearchOption.AllDirectories)).Select(f => f.Substring(start).Replace('\\', '/'))
                .Where(f => f.Split('/').Length > 3 && !_files.ContainsKey(f)).ToArray();
        }
    }

    public void Dispose() { _listener.Close(); }

    private void Listen()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try { context = _listener.GetContext(); }
            catch (Exception) { return; }
            ThreadPool.QueueUserWorkItem(delegate { try { Answer(context); } catch (Exception) { try { context.Response.Abort(); } catch (Exception) { } } });
        }
    }

    private void Answer(HttpListenerContext context)
    {
        Interlocked.Increment(ref Requests);
        string path = context.Request.Url.AbsolutePath;
        bool busy;
        lock (_gate) { busy = BusyAtFirst > 0; if (busy) BusyAtFirst--; }
        if (busy) { context.Response.StatusCode = 503; context.Response.Close(); return; }
        if (path == "/manifest.json") { Text(context, List()); return; }
        if (path == "/download-urls")
        {
            string body;
            using (var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8)) body = reader.ReadToEnd();
            var answers = new List<string>();
            foreach (Match match in Regex.Matches(body.Replace("\\/", "/"), "\"(Modules/[^\"]+)\""))
            {
                string file = match.Groups[1].Value;
                lock (_gate)
                {
                    if (!_files.ContainsKey(file)) continue;
                    answers.Add("{\"filePath\":\"" + file + "\",\"url\":\"" + Address + "/files/" + Uri.EscapeDataString(file) + "?ticket=" + (++_ticket) + "\",\"expiresAt\":\"\"}");
                }
            }
            Text(context, "{\"urls\":[" + string.Join(",", answers) + "]}");
            return;
        }
        if (!path.StartsWith("/files/")) { context.Response.StatusCode = 404; context.Response.Close(); return; }
        SendFile(context, Uri.UnescapeDataString(path.Substring("/files/".Length)));
    }

    private void SendFile(HttpListenerContext context, string file)
    {
        byte[] content;
        bool drop = false;
        int ticket = int.Parse(context.Request.QueryString["ticket"]);
        lock (_gate)
        {
            bool version = file.EndsWith("/SubModule.xml", StringComparison.OrdinalIgnoreCase);
            if (Busy > 0 && !version) { Busy--; context.Response.StatusCode = 503; context.Response.Close(); return; }
            if (Expire > 0 && !version) { Expire--; _expiredBefore = Math.Max(_expiredBefore, ticket); }
            if (ticket <= _expiredBefore) { context.Response.StatusCode = 403; context.Response.Close(); return; }
            if (_switchAfter == 0)
            {
                _id = _switchTo;
                _files = _files.Where(f => !f.Key.Contains(_switchWithout)).ToDictionary(f => f.Key, f => f.Key.EndsWith("SubModule.xml") || f.Value.Length == 0 ? f.Value : f.Value.Select(b => (byte)(b ^ 1)).ToArray(), StringComparer.OrdinalIgnoreCase);
            }
            if (_switchAfter >= 0) _switchAfter--;
            if (!_files.TryGetValue(file, out content)) { context.Response.StatusCode = 404; context.Response.Close(); return; }
            int times;
            if (_corrupt.TryGetValue(file, out times) && times > 0)
            {
                _corrupt[file] = times - 1;
                content = (byte[])content.Clone();
                content[content.Length / 2] ^= 1;
            }
        }

        long start = 0;
        string range = context.Request.Headers["Range"];
        if (range != null)
        {
            start = long.Parse(Regex.Match(range, "bytes=(\\d+)-").Groups[1].Value);
            Interlocked.Increment(ref Resumed);
            context.Response.StatusCode = 206;
            context.Response.Headers["Content-Range"] = "bytes " + start + "-" + (content.Length - 1) + "/" + content.Length;
        }
        long length = content.Length - start;
        lock (_gate) { if (Drops > 0 && length > DropAfter) { Drops--; drop = true; } }
        context.Response.ContentLength64 = length;
        int send = (int)(drop ? DropAfter : length);
        context.Response.OutputStream.Write(content, (int)start, send);
        Interlocked.Add(ref Sent, send);
        if (drop) { context.Response.OutputStream.Flush(); context.Response.Abort(); } else context.Response.Close();
    }

    private string List()
    {
        lock (_gate)
        {
            using (var sha = SHA256.Create())
            {
                return "{\"version\":\"" + _id + "\",\"files\":[" + string.Join(",", _files.Select(f =>
                    "{\"path\":\"" + f.Key + "\",\"size\":" + f.Value.Length + ",\"sha256\":\"" +
                    string.Concat(sha.ComputeHash(f.Value).Select(b => b.ToString("x2"))) + "\",\"delta\":null}")) + "]}";
            }
        }
    }

    private static void Text(HttpListenerContext context, string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        context.Response.ContentType = "application/json";
        context.Response.ContentLength64 = bytes.Length;
        context.Response.OutputStream.Write(bytes, 0, bytes.Length);
        context.Response.Close();
    }
}
