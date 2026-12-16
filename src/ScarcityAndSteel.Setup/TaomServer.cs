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

        /// <summary>The list has about 1 MB. An answer without end mustn't fill the memory.</summary>
        private const int LargestAnswer = 64 * 1024 * 1024;

        /// <summary>Another address, on this PC only, for the scripted tests; "none" stands for a server that is away.</summary>
        private static string _address = PublicBuild;
        private static bool _test;

        private static TaomBuild _build;
        private static bool _asked;

        public static void UseForTests(string address)
        {
            if (address != "none" && !new Uri(address).IsLoopback) throw new ArgumentException("--taom-server is for tests on this PC only.");
            _address = address.TrimEnd('/');
            _test = true;
        }

        /// <summary>The version of the newest public build; null without an answer.</summary>
        public static string Version { get; private set; }

        /// <summary>The checksum of its list, whether setup can use the build or not.</summary>
        public static string Fingerprint { get; private set; }

        /// <summary>The newest public build when this setup can't play it: "v2.1.0, which is made for Bannerlord v1.6.0".</summary>
        public static string Unfit { get; private set; }

        /// <summary>The newest public build if this setup can play it, or null. Once there is an answer it stays, until <see cref="Forget"/>.</summary>
        public static TaomBuild Build()
        {
            if (_asked) return _build;
            _build = null;
            Version = Fingerprint = Unfit = null;
            if (_address == "none") return null;
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    Judge(TaomBuild.Parse(Ask("/manifest.json", null)));
                    _asked = true;
                    return _build;
                }
                catch (Exception ex)
                {
                    // Whatever is wrong with the answer, there is still TAOM's launcher.
                    Ui.Log("TAOM's file list couldn't be had, try " + attempt + ": " + Program.Describe(ex));
                    if (attempt == Tries || !MayPass(ex)) return null;
                }
                Thread.Sleep(500 << attempt);
            }
        }

        /// <summary>Takes the build if it is the one this setup was made for, or a later one it can play.</summary>
        private static void Judge(TaomBuild build)
        {
            Ui.Log("TAOM's public build " + build.Id + ": " + build.Files.Count + " files, " + build.Bytes + " bytes, fingerprint " + build.Fingerprint);
            var main = build.Fingerprint == TaomPins.BuildFingerprint ? null : MainModule(build);
            string why = main == null ? null : build.WhyNot(main);
            Version = main == null ? TaomPins.Version : main.Version;
            Fingerprint = build.Fingerprint;
            if (ModuleFiles.CompareVersions(Version, TaomPins.Version) < 0) Ui.Log("Version " + Version + " is older than " + TaomPins.Version + ", so setup doesn't use it.");
            else if (why != null) Ui.Log("This setup can't play it: " + (Unfit = Version + ", " + why));
            else _build = build;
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

        public static void Forget() => _asked = false;

        /// <summary>Download addresses for these files.</summary>
        public static Dictionary<string, string> Addresses(IEnumerable<TaomFile> files)
        {
            var addresses = TaomBuild.ParseAddresses(Ask("/download-urls", TaomBuild.AskForAddresses(files)));
            foreach (var pair in addresses)
            {
                if (!Uri.TryCreate(pair.Value, UriKind.Absolute, out var uri) || !IsSafe(uri))
                    throw new FormatException("TAOM's server gave an address without encryption for " + pair.Key + ".");
            }
            return addresses;
        }

        /// <summary>Encrypted. Only a scripted test's server, on this PC, may do without.</summary>
        private static bool IsSafe(Uri address) =>
            address.Scheme == Uri.UriSchemeHttps || _test && address.Scheme == Uri.UriSchemeHttp && address.IsLoopback;

        /// <summary>Asks for a file, from this byte on.</summary>
        public static HttpWebResponse Open(string address, long from)
        {
            var request = Request(address);
            if (from > 0) request.AddRange(from);
            return Answer(request);
        }

        private static HttpWebRequest Request(string address)
        {
            Web.Prepare();
            var request = (HttpWebRequest)WebRequest.Create(address);
            request.UserAgent = Web.Agent;
            request.Timeout = request.ReadWriteTimeout = (int)Patience.TotalMilliseconds;
            return request;
        }

        /// <summary>The answer, if it doesn't come from somewhere without encryption that the server sent setup on to.</summary>
        private static HttpWebResponse Answer(HttpWebRequest request)
        {
            var response = (HttpWebResponse)request.GetResponse();
            if (IsSafe(response.ResponseUri)) return response;
            response.Dispose();
            throw new FormatException(request.RequestUri.Host + " sent setup on to an address without encryption.");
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
            using (var response = Answer(request)) return ReadAll(response);
        }

        private static byte[] ReadAll(HttpWebResponse response)
        {
            using (var input = response.GetResponseStream())
            using (var answer = new MemoryStream())
            {
                var buffer = new byte[81920];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (answer.Length + read > LargestAnswer) throw new FormatException("TAOM's server answered with more than setup takes.");
                    answer.Write(buffer, 0, read);
                }
                return answer.ToArray();
            }
        }

        /// <summary>The build's own SubModule.xml, for what the list doesn't say: its version, and the Bannerlord it is made for.</summary>
        private static ModuleInfo MainModule(TaomBuild build)
        {
            var file = build.Files.FirstOrDefault(f => f.IsModuleFile && f.Module.Equals(TaomPins.MainId, StringComparison.OrdinalIgnoreCase))
                       ?? throw new FormatException("TAOM's file list has no module " + TaomPins.MainId + ".");
            if (!Addresses(new[] { file }).TryGetValue(file.Path, out string address)) throw new IOException("TAOM's server has no address for " + file.Path + ".");
            using (var response = Open(address, 0))
            {
                byte[] bytes = ReadAll(response);
                if (FileManifest.Sha256(bytes) != file.Sha256) throw new IOException(file.Path + " arrived with another checksum than its makers give for it.");
                var module = ModuleFiles.ParseSubModule(Encoding.UTF8.GetString(bytes));
                return string.IsNullOrEmpty(module?.Version) ? throw new FormatException(file.Path + " has no version.") : module;
            }
        }
    }
}
