using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using ScarcityAndSteel.Setup.Core;

namespace ScarcityAndSteel.Setup
{
    /// <summary>How setup talks to the servers it downloads from.</summary>
    internal static class Web
    {
        /// <summary>What setup calls itself there. It says nothing about the player or the PC.</summary>
        public static string Agent => "coop-setup/" + Program.Version;

        public static void Prepare()
        {
            // .NET 4.7+ uses Windows' TLS defaults; only an old explicit setting could leave TLS 1.2 out.
            if (ServicePointManager.SecurityProtocol != SecurityProtocolType.SystemDefault &&
                (ServicePointManager.SecurityProtocol & SecurityProtocolType.Tls12) == 0)
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }

            // .NET Framework opens two connections to a server at most unless it is told otherwise.
            ServicePointManager.DefaultConnectionLimit = Math.Max(ServicePointManager.DefaultConnectionLimit, 16);
            ServicePointManager.Expect100Continue = false;
        }
    }

    /// <summary>
    /// The public server of TAOM's makers: the list of files of their newest public build, and an address to download each from.
    /// It is the server their own launcher asks, and the public build needs no sign-in there (DECISIONS ME12). Setup sends it
    /// nothing but the names of files. When it is away, or answers differently one day, there is no list, and setup offers
    /// TAOM's launcher instead.
    /// </summary>
    internal static class TaomServer
    {
        private const string PublicBuild = "https://api.taommod.com/api/releases/public";
        private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
        private const int Tries = 4;

        /// <summary>Another address, on this PC only, for the scripted tests; "none" stands for a server that is away.</summary>
        private static string _address = PublicBuild;

        private static TaomBuild _build;
        private static string _version;
        private static bool _asked;

        public static void UseForTests(string address)
        {
            if (address != "none" && !new Uri(address).IsLoopback) throw new ArgumentException("--taom-server is for tests on this PC only.");
            _address = address.TrimEnd('/');
        }

        /// <summary>The newest public build, or null. Once there is an answer it stays, until <see cref="Forget"/>.</summary>
        public static TaomBuild Build()
        {
            if (_asked) return _build;
            _build = null;
            _version = null;
            if (_address == "none") return null;
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    var build = TaomBuild.Parse(Ask("/manifest.json", null));
                    Ui.Log("TAOM's public build " + build.Id + ": " + build.Files.Count + " files, " + build.Bytes + " bytes, fingerprint " + build.Fingerprint);
                    _version = build.Fingerprint == TaomPins.BuildFingerprint ? TaomPins.Version : VersionOf(build);
                    if (ModuleFiles.CompareVersions(_version, TaomPins.Version) < 0) Ui.Log("Version " + _version + " is older than " + TaomPins.Version + ", so setup doesn't use it.");
                    else if (_version != null) _build = build;
                    _asked = true;
                    return _build;
                }
                catch (Exception ex) when (ex is WebException || ex is IOException || ex is FormatException)
                {
                    Ui.Log("TAOM's file list couldn't be had, try " + attempt + ": " + Program.Describe(ex));
                    if (attempt == Tries || !MayPass(ex)) return null;
                }
                Thread.Sleep(500 << attempt);
            }
        }

        /// <summary>A busy server, an address that ran out or a line that broke. A PC that is offline, or a server that is gone, hears so at once.</summary>
        private static bool MayPass(Exception ex)
        {
            if (!(ex is WebException web)) return ex is IOException;
            using (var answer = web.Response as HttpWebResponse)
            {
                if (answer != null) return (int)answer.StatusCode >= 500 || answer.StatusCode == HttpStatusCode.Forbidden || (int)answer.StatusCode == 429;
            }
            return web.Status == WebExceptionStatus.ConnectionClosed || web.Status == WebExceptionStatus.KeepAliveFailure ||
                   web.Status == WebExceptionStatus.ReceiveFailure || web.Status == WebExceptionStatus.SendFailure;
        }

        /// <summary>The version of the build that <see cref="Build"/> gave last.</summary>
        public static string Version => _build == null ? null : _version;

        public static void Forget() => _asked = false;

        /// <summary>Download addresses for these files.</summary>
        public static Dictionary<string, string> Addresses(IEnumerable<TaomFile> files)
        {
            var addresses = TaomBuild.ParseAddresses(Ask("/download-urls", TaomBuild.AskForAddresses(files)));
            foreach (var pair in addresses)
            {
                if (!Uri.TryCreate(pair.Value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps && !uri.IsLoopback)
                    throw new FormatException("TAOM's server gave an address without encryption for " + pair.Key + ".");
            }
            return addresses;
        }

        public static HttpWebRequest Request(string address)
        {
            Web.Prepare();
            var request = (HttpWebRequest)WebRequest.Create(address);
            request.UserAgent = Web.Agent;
            request.Timeout = request.ReadWriteTimeout = (int)Patience.TotalMilliseconds;
            return request;
        }

        private static byte[] Ask(string what, byte[] question)
        {
            var request = Request(_address + what);
            if (question != null)
            {
                request.Method = "POST";
                request.ContentType = "application/json";
                request.ContentLength = question.Length;
                using (var body = request.GetRequestStream()) body.Write(question, 0, question.Length);
            }
            using (var response = request.GetResponse())
            using (var input = response.GetResponseStream())
            using (var answer = new MemoryStream())
            {
                input.CopyTo(answer);
                return answer.ToArray();
            }
        }

        /// <summary>The version in the build's own SubModule.xml, which the list doesn't say.</summary>
        private static string VersionOf(TaomBuild build)
        {
            var file = build.Files.FirstOrDefault(f => f.IsModuleFile && f.Module == TaomPins.MainId);
            if (file == null || !Addresses(new[] { file }).TryGetValue(file.Path, out string address)) return null;
            using (var response = Request(address).GetResponse())
            using (var input = response.GetResponseStream())
            using (var text = new MemoryStream())
            {
                input.CopyTo(text);
                byte[] bytes = text.ToArray();
                return FileManifest.Sha256(bytes) == file.Sha256 ? ModuleFiles.ParseSubModule(Encoding.UTF8.GetString(bytes))?.Version : null;
            }
        }
    }
}
