using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.ExceptionServices;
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
            foreach (var pair in TaomPins.Modules.SelectMany(module => FilesOf(gameDir, module))) found[pair.Key] = pair.Value;

            var known = Known(paths);
            var wrong = new List<TaomFile>();
            var unknown = new List<TaomFile>();
            foreach (var file in build.Files)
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

        /// <summary>
        /// The files under a module's folder, by their path as TAOM's list has it. The folder may be a link, as TAOM's launcher
        /// can make it; links inside it are passed over.
        /// </summary>
        public static IEnumerable<KeyValuePair<string, FileInfo>> FilesOf(string gameDir, string module)
        {
            var folder = new DirectoryInfo(ModuleInstaller.ModuleFolder(gameDir, module));
            int start = folder.FullName.TrimEnd('\\').Length + 1;
            return FileManifest.Under(folder).Select(file =>
                new KeyValuePair<string, FileInfo>("Modules/" + module + "/" + file.FullName.Substring(start).Replace('\\', '/'), file));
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

        /// <summary>Every file is as TAOM's makers have it, with these versions of its modules.</summary>
        public static void RememberComplete(SetupPaths paths, string versions)
        {
            var known = Known(paths);
            if (known.Complete == versions) return;
            known.Complete = versions;
            Remember(paths, known);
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

        /// <summary>In that folder: which build the half files are for, and whether files of another one may still be in TAOM's folders.</summary>
        private const string NoteName = "build.txt";
        private const string Others = "others";

        private const int Workers = 6;
        private const int AddressesAtOnce = 60;
        private const int Attempts = 10;

        /// <summary>The addresses are good for 15 minutes.</summary>
        private static readonly TimeSpan AddressAge = TimeSpan.FromMinutes(10);

        /// <summary>How long a line that has worked may be gone before setup gives up: a router starting again, or a night's work on the line.</summary>
        private static readonly TimeSpan Patience = TimeSpan.FromHours(3);

        private readonly string _gameDir;
        private readonly string _parts;
        private readonly TaomBuild _build;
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
        private long _lastArrival;
        private int _shown = -1;
        private DateTime _remembered = DateTime.UtcNow;
        private volatile Exception _failure;
        private volatile bool _waiting;

        private TaomDownload(string gameDir, TaomBuild build, long bytes, SetupPaths paths)
        {
            _gameDir = gameDir;
            _parts = PartsFolder(gameDir);
            _build = build;
            _bytes = bytes;
            _paths = paths;
            _known = TaomFiles.Known(paths);
        }

        public static string PartsFolder(string gameDir) => Path.Combine(gameDir, "Modules", PartsFolderName);

        /// <summary>An earlier run started to download TAOM and didn't finish.</summary>
        public static bool IsUnfinished(string gameDir) => Directory.Exists(PartsFolder(gameDir));

        /// <summary>The half file's name: one for each path and content.</summary>
        private static string PartName(TaomFile file) =>
            FileManifest.Sha256(Encoding.UTF8.GetBytes(file.Path)).Substring(0, 16) + "-" + file.Sha256.Substring(0, 16) + ".part";

        /// <summary>What these files will take on the drive, and how much of them earlier runs already got.</summary>
        public static long RoomFor(string gameDir, IEnumerable<TaomFile> files, out long arrived)
        {
            string parts = PartsFolder(gameDir);
            var all = files.Select(f => new FileToGet(f.Size, Math.Min(f.Size, Length(Path.Combine(parts, PartName(f)))), Length(TaomFiles.PathOf(gameDir, f)))).ToList();
            arrived = all.Sum(f => f.Arrived);
            return DownloadRoom.Needed(all, Workers);
        }

        private static long Length(string path)
        {
            var file = new FileInfo(path);
            return file.Exists ? file.Length : 0;
        }

        /// <summary>
        /// Gets what is missing of TAOM. Returns false, with the reason on the screen, when it couldn't; what did arrive stays.
        /// </summary>
        public static bool Run(SetupState state, Options options, SetupPaths paths)
        {
            var files = state.TaomDifferences;
            Ui.Status("FIX", ConsoleColor.Cyan, "Getting TAOM " + state.TaomNewest + " from its makers...");
            var download = new TaomDownload(state.GameDir, state.TaomBuild, files.Sum(f => f.Size), paths);
            try
            {
                using (Platform.KeepGoing())
                {
                    bool others = download.Begin(files, TaomPins.Modules.Any(id =>
                        Directory.Exists(ModuleInstaller.ModuleFolder(state.GameDir, id)) && state.Taom[id]?.Version != state.TaomNewest));
                    // The game would go on using what it built from the old sources.
                    if (state.Taom[TaomPins.MainId] != null && files.Any(f => f.IsShaderSource)) BuiltShaders.Clear(options);
                    download.Get(files.Where(f => !f.IsModuleFile));
                    if (others) download.RemoveLeftovers();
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
            catch (Exception ex)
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

        /// <summary>
        /// Writes down which build this is, removes half files nobody needs any more, and says whether files of another build
        /// may be in TAOM's folders: because another version is there, or an earlier run got files of a build that has been
        /// replaced since, or it was bringing another version up to date when it was closed.
        /// </summary>
        private bool Begin(List<TaomFile> files, bool otherVersion)
        {
            string note = Path.Combine(_parts, NoteName);
            bool others = otherVersion;
            if (Directory.Exists(_parts))
            {
                string[] earlier = File.Exists(note) ? File.ReadAllLines(note) : new string[0];
                others = earlier.Length < 2 || earlier[0] != _build.Fingerprint || earlier[1] == Others;
            }
            Directory.CreateDirectory(_parts);
            File.WriteAllLines(note, new[] { _build.Fingerprint, others ? Others : "no " + Others });
            var wanted = new HashSet<string>(files.Select(PartName).Concat(new[] { NoteName }), StringComparer.OrdinalIgnoreCase);
            foreach (var file in Directory.GetFiles(_parts).Where(f => !wanted.Contains(Path.GetFileName(f)))) FolderOps.TryDelete(file);
            return others;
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
            if (_failure != null) ExceptionDispatchInfo.Capture(_failure).Throw();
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
            string part = Path.Combine(_parts, PartName(file));
            long counted = 0, best = 0;
            int tries = 0, failures = 0, wrong = 0;
            while (true)
            {
                Exception problem;
                bool offline = false;
                try
                {
                    if (Receive(file, part, ref counted))
                    {
                        Place(file, part);
                        _waiting = false;
                        return;
                    }
                    FolderOps.TryDelete(part);
                    wrong++;
                    problem = new InvalidDataException(file.Path + " arrived " + wrong + " times with another checksum than its makers give for it.");
                    if (wrong == 4) throw problem;
                }
                catch (WebException ex)
                {
                    using (var answer = ex.Response as HttpWebResponse)
                    {
                        offline = answer == null;
                        // An address that ran out, or a file that isn't there any more: ask again.
                        if (answer != null && (int)answer.StatusCode >= 400 && (int)answer.StatusCode < 500) ForgetAddress(file);
                        if (answer?.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable) FolderOps.TryDelete(part);
                    }
                    problem = ex;
                }
                catch (Exception ex) when (ex is IOException io && !IsFull(io) || ex is UnauthorizedAccessException || ex is FormatException)
                {
                    problem = ex; // a virus scanner may hold the file, or the answer was garbled
                }

                // A line that drops again and again still gets there as long as each try brings something.
                if (counted > best + 1024 * 1024) tries = failures = 0;
                best = Math.Max(best, counted);
                if (_failure != null) throw problem;
                if (!(offline && MayComeBack()))
                {
                    if (++failures >= Attempts) throw problem;
                    // The server answers, but not with this file: maybe its makers have published another build meanwhile.
                    if (failures == 2 && !offline) CheckTheListIsTheSame();
                }
                Ui.Log(file.Path + ", try " + ++tries + ": " + problem.Message);
                _waiting = tries > 2;
                for (int i = 0; i < Math.Min(60, 1 << Math.Min(tries, 6)) * 4 && _failure == null; i++) Thread.Sleep(250);
            }
        }

        /// <summary>Something arrived in this run, and not long ago: a line that has worked may well come back.</summary>
        private bool MayComeBack()
        {
            long last = Interlocked.Read(ref _lastArrival);
            return last != 0 && DateTime.UtcNow.Ticks - last < Patience.Ticks;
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
                    using (var response = TaomServer.Open(AddressOf(file), counted))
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
                        while (counted < file.Size && (read = FromTheLine(input, buffer, (int)Math.Min(buffer.Length, file.Size - counted))) > 0)
                        {
                            Interlocked.Exchange(ref _lastArrival, DateTime.UtcNow.Ticks);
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

        /// <summary>A line that breaks while the file arrives is told apart from trouble with the file on the drive.</summary>
        private static int FromTheLine(Stream input, byte[] buffer, int most)
        {
            try
            {
                return input.Read(buffer, 0, most);
            }
            catch (IOException ex)
            {
                throw new WebException(ex.Message, ex, WebExceptionStatus.ReceiveFailure, null);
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
                TaomServer.Forget();
                TaomServer.Build();
                if (TaomServer.Fingerprint != null && TaomServer.Fingerprint != _build.Fingerprint) throw new BuildChangedException();
            }
        }

        /// <summary>
        /// Removes what another build left in TAOM's folders and this one doesn't have, as TAOM's launcher does: the game would
        /// go on loading it. What setup doesn't know as TAOM's may be the player's own, such as a translation, so that goes to
        /// the Recycle Bin. Files directly in a module's folder stay, such as the logs TAOM writes, and so does everything of
        /// somebody who makes mods there (AssetSources).
        /// </summary>
        private void RemoveLeftovers()
        {
            var listed = new HashSet<string>(_build.Files.Select(f => f.Path), StringComparer.OrdinalIgnoreCase);
            int removed = 0, recycled = 0;
            foreach (var module in TaomPins.Modules)
            {
                if (Directory.Exists(Path.Combine(ModuleInstaller.ModuleFolder(_gameDir, module), "AssetSources"))) continue;
                foreach (var pair in TaomFiles.FilesOf(_gameDir, module).ToList())
                {
                    if (listed.Contains(pair.Key) || pair.Key.Split('/').Length < 4) continue;
                    bool known = _known.ChecksumOf(pair.Key, pair.Value.Length, pair.Value.LastWriteTimeUtc) != null;
                    bool bin = !known && Platform.Recycle(pair.Value.FullName);
                    Ui.Log("Not in this build: " + pair.Key + (bin ? ", now in the Recycle Bin" : string.Empty));
                    if (bin) recycled++;
                    else if (FolderOps.TryDelete(pair.Value.FullName)) removed++;
                    _known.Remove(pair.Key);
                }
            }
            if (removed + recycled == 0) return;
            Ui.EndProgress();
            if (removed > 0) Ui.Detail("Removed " + removed + " file(s) of another TAOM that this one doesn't have.");
            if (recycled > 0) Ui.Detail("Moved " + recycled + " other file(s) in TAOM's folders that this TAOM doesn't have to the Recycle Bin.");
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
