using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ScarcityAndSteel.Setup.Core;

namespace ScarcityAndSteel.Setup
{
    /// <summary>Compares the TAOM in the game's folder with the list of its makers, every file by its checksum.</summary>
    internal static class TaomFiles
    {
        private const int Readers = 3;

        /// <summary>Less than this is read too fast to say anything about it.</summary>
        private const long WorthShowing = 500L * 1000 * 1000;

        public static string PathOf(string gameDir, TaomFile file) => Path.Combine(gameDir, file.Path.Replace('/', '\\'));

        /// <summary>
        /// The files that are missing or not as the list has them. A shader cache that the game has written on is as it should
        /// be; it comes anew with the other files of another build.
        /// </summary>
        public static List<TaomFile> Differences(TaomBuild build, string gameDir, SetupPaths paths)
        {
            var found = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
            var wrong = Compare(build, gameDir, paths, found);
            return wrong.All(f => f.IsShaderCache && found.ContainsKey(f.Path)) ? new List<TaomFile>() : wrong;
        }

        private static List<TaomFile> Compare(TaomBuild build, string gameDir, SetupPaths paths, Dictionary<string, FileInfo> found)
        {
            var skipped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var listed = new HashSet<string>(build.Files.Select(f => f.Path), StringComparer.OrdinalIgnoreCase);
            foreach (var module in build.Modules)
            {
                bool others = false;
                foreach (var pair in FilesOf(gameDir, module))
                {
                    found[pair.Key] = pair.Value;
                    others |= !listed.Contains(pair.Key);
                }
                // TAOM brings empty stand-ins for four libraries that it has built in. Where the library itself is, it stays.
                if (others && module.StartsWith("Bannerlord.", StringComparison.OrdinalIgnoreCase)) skipped.Add(module);
            }

            var known = Known(paths);
            var wrong = new List<TaomFile>();
            var unknown = new List<TaomFile>();
            foreach (var file in build.Files.Where(f => !skipped.Contains(f.Module)))
            {
                if (!found.TryGetValue(file.Path, out var info) || info.Length != file.Size)
                {
                    wrong.Add(file);
                    continue;
                }
                string sha256 = known.ChecksumOf(file.Path, info.Length, info.LastWriteTimeUtc);
                if (sha256 == null) unknown.Add(file);
                else if (sha256 != file.Sha256) wrong.Add(file);
            }
            if (unknown.Count == 0) return wrong;

            var read = ReadAll(unknown.Select(f => found[f.Path]).ToList());
            for (int i = 0; i < unknown.Count; i++)
            {
                var file = unknown[i];
                if (read[i] != null) known.Set(file.Path, found[file.Path].Length, found[file.Path].LastWriteTimeUtc, read[i]);
                if (read[i] != file.Sha256) wrong.Add(file);
            }
            Remember(paths, known);
            return wrong;
        }

        /// <summary>The files under a module's folder, by their path as TAOM's list has it; also when the folder is a link, as TAOM's launcher can make it.</summary>
        public static IEnumerable<KeyValuePair<string, FileInfo>> FilesOf(string gameDir, string module)
        {
            var folder = new DirectoryInfo(ModuleInstaller.ModuleFolder(gameDir, module));
            if (!folder.Exists) yield break;
            int start = folder.FullName.TrimEnd('\\').Length + 1;
            foreach (var file in folder.EnumerateFiles("*", SearchOption.AllDirectories))
                yield return new KeyValuePair<string, FileInfo>("Modules/" + module + "/" + file.FullName.Substring(start).Replace('\\', '/'), file);
        }

        /// <summary>The checksums of these files, null for one that can't be read. The first time that is all of TAOM, which takes a minute or a few.</summary>
        private static string[] ReadAll(List<FileInfo> files)
        {
            long all = files.Sum(f => f.Length), done = 0;
            var sums = new string[files.Count];
            var work = Task.Run(() => Parallel.For(0, files.Count, new ParallelOptions { MaxDegreeOfParallelism = Readers }, i =>
            {
                try
                {
                    sums[i] = Checksum(files[i].FullName, count => Interlocked.Add(ref done, count));
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    Ui.Log("Reading " + files[i].FullName + " failed: " + ex.Message);
                }
            }));
            int shown = -1;
            if (all > WorthShowing) Ui.Detail("Reading TAOM once, to compare it with its makers' checksums. The next time that is done in a moment.");
            while (!work.Wait(250))
            {
                if (all <= WorthShowing) continue;
                int percent = (int)(Interlocked.Read(ref done) * 100 / all);
                if (Ui.Progress(percent + "% of " + TaomDownload.Size(all), percent / 10 != shown)) shown = percent / 10;
            }
            Ui.EndProgress();
            return sums;
        }

        private static string Checksum(string path, Action<int> count)
        {
            using (var sha = new SHA256Cng())
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan))
            {
                var buffer = new byte[1024 * 1024];
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    sha.TransformBlock(buffer, 0, read, null, 0);
                    count(read);
                }
                sha.TransformFinalBlock(buffer, 0, 0);
                return FileManifest.ToHex(sha.Hash);
            }
        }

        public static KnownFiles Known(SetupPaths paths)
        {
            try
            {
                return KnownFiles.Parse(File.Exists(paths.KnownTaom) ? File.ReadAllText(paths.KnownTaom) : null);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Ui.Log("Reading " + paths.KnownTaom + " failed: " + ex.Message);
                return new KnownFiles();
            }
        }

        public static void Remember(SetupPaths paths, KnownFiles known)
        {
            try
            {
                Directory.CreateDirectory(paths.DataDir);
                File.WriteAllText(paths.KnownTaom, known.Format());
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Ui.Log("Writing " + paths.KnownTaom + " failed: " + ex.Message); // the next start reads the files again
            }
        }
    }

    /// <summary>
    /// The shaders the game has built itself (ProgramData), beside the ones it brings. It builds again whatever is missing.
    /// </summary>
    internal static class BuiltShaders
    {
        /// <summary>What the game does itself when the list of modules changes, unless it was told to keep them.</summary>
        public static void Clear(Options options)
        {
            string folder = Path.Combine(options.ProgramData ?? Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Mount and Blade II Bannerlord", "Shaders", "CoreShaders", "D3D11");
            if (!Directory.Exists(folder) || FolderOps.IsLink(folder)) return;
            int kept = 0;
            foreach (string file in Directory.GetFiles(folder))
            {
                if (!FolderOps.TryDelete(file)) kept++;
            }
            Ui.Detail(kept == 0
                ? "TAOM's own shaders have changed, so the game will build its shaders anew."
                : "TAOM's own shaders have changed, but " + kept + " file(s) the game built from the old ones couldn't be deleted in " + folder + ".");
        }
    }

    /// <summary>
    /// Downloads TAOM from its makers into the game's folder: a few files at a time, each compared with their checksum for it
    /// before it takes its place. What is there already stays, and half a file goes on where it stopped, so a run that was
    /// closed or lost its connection costs nothing. The SubModule.xml of each module comes last: until then the game doesn't
    /// see a module, and the setup knows that TAOM isn't complete.
    /// </summary>
    internal sealed class TaomDownload
    {
        /// <summary>For the half files, next to the modules: on the same drive, so a whole one moves to its place in one step. While it exists, TAOM isn't complete.</summary>
        private const string PartsFolderName = ".sns-setup-taom";

        private const int Workers = 6;
        private const int AddressesAtOnce = 60;
        private const int Attempts = 10;

        /// <summary>The addresses are good for 15 minutes.</summary>
        private static readonly TimeSpan AddressAge = TimeSpan.FromMinutes(10);

        private readonly string _gameDir;
        private readonly string _parts;
        private readonly SetupPaths _paths;
        private readonly KnownFiles _known;
        private readonly object _gate = new object();
        private readonly object _addressGate = new object();
        private readonly Dictionary<string, KeyValuePair<string, DateTime>> _addresses = new Dictionary<string, KeyValuePair<string, DateTime>>(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<KeyValuePair<DateTime, long>> _pace = new Queue<KeyValuePair<DateTime, long>>();
        private readonly long _bytes;
        private List<TaomFile> _queue = new List<TaomFile>();
        private int _next;
        private long _received;
        private int _shown = -1;
        private DateTime _remembered = DateTime.UtcNow;
        private volatile Exception _failure;
        private volatile bool _waiting;

        private TaomDownload(string gameDir, long bytes, SetupPaths paths)
        {
            _gameDir = gameDir;
            _parts = PartsFolder(gameDir);
            _bytes = bytes;
            _paths = paths;
            _known = TaomFiles.Known(paths);
        }

        public static string PartsFolder(string gameDir) => Path.Combine(gameDir, "Modules", PartsFolderName);

        /// <summary>An earlier run started to download TAOM and didn't finish.</summary>
        public static bool IsUnfinished(string gameDir) => Directory.Exists(PartsFolder(gameDir));

        /// <summary>
        /// Gets these files of the build. Returns false, with the reason on the screen, when it couldn't; what did arrive stays.
        /// </summary>
        public static bool Run(string gameDir, TaomBuild build, List<TaomFile> files, SetupPaths paths)
        {
            bool update = build.Modules.Any(m => File.Exists(Path.Combine(ModuleInstaller.ModuleFolder(gameDir, m), "SubModule.xml")));
            var download = new TaomDownload(gameDir, files.Sum(f => f.Size), paths);
            try
            {
                using (Platform.StayAwake())
                {
                    Directory.CreateDirectory(download._parts);
                    download.Get(files.Where(f => !f.IsModuleFile));
                    if (update) RemoveLeftovers(gameDir, build);
                    download.Get(files.Where(f => f.IsModuleFile));
                }
                if (!FolderOps.TryDelete(download._parts)) throw new IOException("Windows doesn't let go of " + download._parts + ".");
                Ui.EndProgress();
                Ui.Detail("All " + files.Count + " files arrived and match their makers' checksums.");
                return true;
            }
            catch (BuildChangedException)
            {
                Ui.EndProgress();
                Ui.Detail("TAOM's makers have just published another build, so setup looks again what to get.");
                TaomServer.Forget();
                return true;
            }
            catch (Exception ex) when (ex is WebException || ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is FormatException)
            {
                Ui.EndProgress();
                Ui.Error("The download of TAOM stopped: " + Program.Describe(ex));
                Ui.Log(ex.ToString());
                Ui.Detail("What has arrived stays. Run setup again, and it goes on from there.");
                return false;
            }
            finally
            {
                download.Remember();
            }
        }

        /// <summary>The list changed while setup was downloading.</summary>
        private sealed class BuildChangedException : Exception
        {
        }

        private void Get(IEnumerable<TaomFile> files)
        {
            // Big and small files in turns: the small ones wait for the server, the big ones fill the line meanwhile.
            var bySize = files.OrderBy(f => f.Size).ToList();
            var queue = new List<TaomFile>(bySize.Count);
            for (int low = 0, high = bySize.Count - 1; low <= high; low++, high--)
            {
                queue.Add(bySize[high]);
                if (low < high) queue.Add(bySize[low]);
            }
            lock (_gate)
            {
                _queue = queue;
                _next = 0;
            }

            var workers = Enumerable.Range(0, Math.Min(Workers, queue.Count)).Select(_ => new Thread(Work) { IsBackground = true }).ToList();
            foreach (var worker in workers) worker.Start();
            while (workers.Any(w => w.IsAlive))
            {
                Show();
                // Somebody may close the window: then the next run needn't read what has arrived by now.
                if ((DateTime.UtcNow - _remembered).TotalSeconds > 60) Remember();
                Thread.Sleep(250);
            }
            if (_failure != null) throw _failure;
        }

        private void Remember()
        {
            lock (_known) TaomFiles.Remember(_paths, _known);
            _remembered = DateTime.UtcNow;
        }

        private void Work()
        {
            while (_failure == null)
            {
                TaomFile file;
                lock (_gate)
                {
                    if (_next >= _queue.Count) return;
                    file = _queue[_next++];
                }
                try
                {
                    Get(file);
                }
                catch (Exception ex)
                {
                    lock (_gate)
                    {
                        if (_failure == null) _failure = ex;
                    }
                    return;
                }
            }
        }

        private void Get(TaomFile file)
        {
            string part = Path.Combine(_parts, FileManifest.Sha256(Encoding.UTF8.GetBytes(file.Path)).Substring(0, 16) + "-" + file.Sha256.Substring(0, 16) + ".part");
            long counted = 0, best = 0;
            int failures = 0, wrong = 0;
            while (true)
            {
                Exception problem;
                try
                {
                    if (Receive(file, part, ref counted))
                    {
                        Place(file, part);
                        _waiting = false;
                        return;
                    }
                    File.Delete(part);
                    wrong++;
                    if (wrong == 2) CheckTheListIsTheSame();
                    problem = new InvalidDataException(file.Path + " arrived " + wrong + " times with another checksum than its makers give for it.");
                    if (wrong == 4) throw problem;
                }
                catch (WebException ex)
                {
                    var answer = ex.Response as HttpWebResponse;
                    // An address that ran out, or a file that isn't there any more: ask again.
                    if (answer != null && (int)answer.StatusCode >= 400 && (int)answer.StatusCode < 500) ForgetAddress(file);
                    if (answer?.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable) File.Delete(part);
                    answer?.Dispose();
                    problem = ex;
                }
                catch (IOException ex) when (!IsFull(ex))
                {
                    problem = ex;
                }

                // A line that drops again and again still gets there as long as each try brings something.
                if (counted > best + 1024 * 1024) failures = 0;
                best = Math.Max(best, counted);
                if (++failures >= Attempts || _failure != null) throw problem;
                Ui.Log(file.Path + ", try " + failures + ": " + problem.Message);
                _waiting = failures > 2;
                for (int i = 0; i < Math.Min(60, 1 << failures) * 4 && _failure == null; i++) Thread.Sleep(250);
            }
        }

        /// <summary>The drive is full: trying again doesn't help.</summary>
        private static bool IsFull(IOException ex) => (ex.HResult & 0xFFFF) == 112 || (ex.HResult & 0xFFFF) == 39;

        /// <summary>Gets the file, or what is missing of it, and says whether it is what the list has.</summary>
        private bool Receive(TaomFile file, string part, ref long counted)
        {
            Count(-counted);
            counted = 0;
            using (var sha = new SHA256Cng())
            using (var output = new FileStream(part, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read))
            {
                var buffer = new byte[128 * 1024];
                if (output.Length > file.Size) output.SetLength(0);
                int read;
                while ((read = output.Read(buffer, 0, buffer.Length)) > 0)
                {
                    sha.TransformBlock(buffer, 0, read, null, 0);
                    counted += read;
                }
                Count(counted);
                if (counted < file.Size)
                {
                    var request = TaomServer.Request(AddressOf(file));
                    if (counted > 0) request.AddRange(counted);
                    using (var response = (HttpWebResponse)request.GetResponse())
                    using (var input = response.GetResponseStream())
                    {
                        if (counted > 0 && response.StatusCode != HttpStatusCode.PartialContent)
                        {
                            // The server starts from the beginning, so the file does too.
                            output.SetLength(0);
                            sha.Initialize();
                            Count(-counted);
                            counted = 0;
                        }
                        while (counted < file.Size && (read = input.Read(buffer, 0, (int)Math.Min(buffer.Length, file.Size - counted))) > 0)
                        {
                            if (_failure != null) throw new IOException("Stopped.");
                            output.Write(buffer, 0, read);
                            sha.TransformBlock(buffer, 0, read, null, 0);
                            counted += read;
                            Count(read);
                        }
                    }
                    if (counted < file.Size) throw new IOException("The connection ended in the middle of " + file.Path + ".");
                }
                sha.TransformFinalBlock(buffer, 0, 0);
                return FileManifest.ToHex(sha.Hash) == file.Sha256;
            }
        }

        private void Place(TaomFile file, string part)
        {
            string target = TaomFiles.PathOf(_gameDir, file);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    if (File.Exists(target))
                    {
                        File.SetAttributes(target, FileAttributes.Normal);
                        File.Delete(target);
                    }
                    File.Move(part, target);
                    lock (_known) _known.Set(file.Path, file.Size, File.GetLastWriteTimeUtc(target), file.Sha256);
                    return;
                }
                catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) && attempt < 5)
                {
                    Thread.Sleep(1000); // a virus scanner may hold it for a moment
                }
            }
        }

        private string AddressOf(TaomFile file)
        {
            lock (_addressGate)
            {
                if (_addresses.TryGetValue(file.Path, out var known) && DateTime.UtcNow - known.Value < AddressAge) return known.Key;
                var ask = new List<TaomFile> { file };
                lock (_gate) ask.AddRange(_queue.Skip(_next).Take(AddressesAtOnce - 1));
                var now = DateTime.UtcNow;
                foreach (var pair in TaomServer.Addresses(ask)) _addresses[pair.Key] = new KeyValuePair<string, DateTime>(pair.Value, now);
                return _addresses.TryGetValue(file.Path, out known) && known.Value == now
                    ? known.Key
                    : throw new IOException("TAOM's server has no address for " + file.Path + ".");
            }
        }

        private void ForgetAddress(TaomFile file)
        {
            lock (_addressGate) _addresses.Remove(file.Path);
        }

        private void CheckTheListIsTheSame()
        {
            lock (_addressGate)
            {
                string before = TaomServer.Build()?.Fingerprint;
                TaomServer.Forget();
                string now = TaomServer.Build()?.Fingerprint;
                if (now != null && now != before) throw new BuildChangedException();
            }
        }

        /// <summary>
        /// Removes what an earlier build left in TAOM's folders and this one doesn't have, as TAOM's launcher does: the game would
        /// go on loading it. Files directly in a module's folder stay, such as the logs TAOM writes, and so does everything of
        /// somebody who makes mods there (AssetSources).
        /// </summary>
        private static void RemoveLeftovers(string gameDir, TaomBuild build)
        {
            var listed = new HashSet<string>(build.Files.Select(f => f.Path), StringComparer.OrdinalIgnoreCase);
            int removed = 0;
            foreach (var module in TaomPins.Modules)
            {
                if (Directory.Exists(Path.Combine(ModuleInstaller.ModuleFolder(gameDir, module), "AssetSources"))) continue;
                foreach (var pair in TaomFiles.FilesOf(gameDir, module).ToList())
                {
                    if (listed.Contains(pair.Key) || pair.Key.Split('/').Length < 4) continue;
                    Ui.Log("Not in this build any more: " + pair.Key);
                    if (FolderOps.TryDelete(pair.Value.FullName)) removed++;
                }
            }
            if (removed > 0)
            {
                Ui.EndProgress();
                Ui.Detail("Removed " + removed + " file(s) of the earlier TAOM that this one doesn't have.");
            }
        }

        private void Count(long bytes) => Interlocked.Add(ref _received, bytes);

        /// <summary>"38 % of 26.3 GB, 44 MB a second, about 6 minutes left", on one line that stays in place.</summary>
        private void Show()
        {
            long received = Interlocked.Read(ref _received);
            int percent = _bytes == 0 ? 100 : (int)(received * 100 / _bytes);
            var now = DateTime.UtcNow;
            _pace.Enqueue(new KeyValuePair<DateTime, long>(now, received));
            while ((now - _pace.Peek().Key).TotalSeconds > 20) _pace.Dequeue();
            double seconds = (now - _pace.Peek().Key).TotalSeconds;
            double speed = seconds < 2 ? 0 : Math.Max(0, received - _pace.Peek().Value) / seconds;
            string text = percent + "% of " + Size(_bytes);
            if (_waiting && speed == 0) text += ", no connection, trying again";
            else if (speed > 0) text += ", " + (speed / 1e6).ToString("0.0", CultureInfo.InvariantCulture) + " MB a second, " + Left((_bytes - received) / speed);
            if (Ui.Progress(text, percent / 10 != _shown)) _shown = percent / 10;
        }

        private static string Left(double seconds)
        {
            if (seconds < 90) return "about a minute left";
            if (seconds < 90 * 60) return "about " + Math.Round(seconds / 60) + " minutes left";
            return "about " + Math.Round(seconds / 3600, 1).ToString(CultureInfo.InvariantCulture) + " hours left";
        }

        public static string Size(long bytes) => bytes >= 1e9
            ? (bytes / 1e9).ToString("0.0", CultureInfo.InvariantCulture) + " GB"
            : Math.Max(1, Math.Round(bytes / 1e6)).ToString(CultureInfo.InvariantCulture) + " MB";
    }
}
