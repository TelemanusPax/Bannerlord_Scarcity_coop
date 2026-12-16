using System;
using System.IO;
using System.Text;

namespace ScarcityAndSteel.Setup
{
    /// <summary>Console output, prompts and the setup's log file (everything shown is logged too).</summary>
    internal static class Ui
    {
        private static StreamWriter _log;

        /// <summary>The threads of the download write into the log too.</summary>
        private static readonly object LogGate = new object();

        public static bool Interactive { get; set; }

        public static string LogPath { get; private set; }

        public static void OpenLog(string folder, string fileName)
        {
            try
            {
                Directory.CreateDirectory(folder);
                LogPath = Path.Combine(folder, fileName);
                if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 1024 * 1024)
                {
                    string previous = Path.ChangeExtension(LogPath, ".prev.log");
                    if (File.Exists(previous)) File.Delete(previous);
                    File.Move(LogPath, previous);
                }
                var stream = new FileStream(LogPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                _log = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
                _log.WriteLine();
                _log.WriteLine("==== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ====");
            }
            catch (Exception)
            {
                _log = null; // the setup works without its log
                LogPath = null;
            }
        }

        public static void CloseLog()
        {
            lock (LogGate)
            {
                _log?.Dispose();
                _log = null;
            }
        }

        public static void Log(string text)
        {
            lock (LogGate)
            {
                try
                {
                    _log?.WriteLine(DateTime.Now.ToString("HH:mm:ss") + " " + text);
                }
                catch (IOException)
                {
                    _log = null; // a full drive, say; setup works without its log
                }
            }
        }

        public static void Line(string text = "")
        {
            Console.WriteLine(Fit(text));
            if (text.Length > 0) Log(text);
        }

        /// <summary>A status line: "  OK    text", with the label coloured.</summary>
        public static void Status(string label, ConsoleColor color, string text)
        {
            Console.Write("  ");
            var previous = Console.ForegroundColor;
            Console.ForegroundColor = color;
            Console.Write(label.PadRight(6));
            Console.ForegroundColor = previous;
            Console.WriteLine(Fit(text, 8));
            Log("  " + label.PadRight(6) + text);
        }

        /// <summary>Indented text under a status line or a step, wrapped to the window.</summary>
        public static void Detail(string text, int indent = 8)
        {
            foreach (var line in Wrap(text, indent)) Console.WriteLine(line);
            Log(new string(' ', indent) + text);
        }

        public static void Steps(string[] steps)
        {
            for (int i = 0; i < steps.Length; i++)
            {
                string prefix = "  " + (i + 1) + ". ";
                var lines = Wrap(steps[i], prefix.Length);
                lines[0] = prefix + lines[0].TrimStart();
                foreach (var line in lines) Console.WriteLine(line);
                Log(prefix + steps[i]);
            }
        }

        public static void Notes(System.Collections.Generic.IEnumerable<string> notes)
        {
            foreach (var note in notes)
            {
                var lines = Wrap(note, 4);
                lines[0] = "  - " + lines[0].TrimStart();
                foreach (var line in lines) Console.WriteLine(line);
                Log("  - " + note);
            }
        }

        private static int _progress;

        /// <summary>
        /// Progress on one line that is written over each time. Into a file or another program only the steps go, each on a
        /// line of its own. Returns whether it was written there.
        /// </summary>
        public static bool Progress(string text, bool step)
        {
            if (step) Log("        " + text);
            if (Console.IsOutputRedirected)
            {
                if (step) Console.WriteLine("        " + text);
                return step;
            }
            string line = "        " + text;
            if (line.Length > Width()) line = line.Substring(0, Width());
            Console.Write("\r" + line.PadRight(_progress));
            _progress = line.Length;
            return step;
        }

        /// <summary>Leaves the progress line, if there is one, for what is written next.</summary>
        public static void EndProgress()
        {
            if (_progress > 0) Console.WriteLine();
            _progress = 0;
        }

        public static void Error(string text)
        {
            var previous = Console.ForegroundColor;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine(Fit(text));
            Console.ForegroundColor = previous;
            Log("ERROR " + text);
        }

        /// <summary>Asks a yes/no question; without a console to answer, returns the default.</summary>
        public static bool Confirm(string question, bool defaultYes)
        {
            if (!Interactive) return defaultYes;
            Console.Write(Fit(question + (defaultYes ? " [Y/n]" : " [y/N]")) + " ");
            string answer = (Console.ReadLine() ?? string.Empty).Trim();
            Log(question + " -> " + (answer.Length == 0 ? "(default)" : answer));
            if (answer.Length == 0) return defaultYes;
            return answer.StartsWith("y", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Reads a line, or null without a console.</summary>
        public static string Ask(string question)
        {
            if (!Interactive) return null;
            Console.Write(Fit(question) + " ");
            string answer = Console.ReadLine();
            Log(question + " -> " + answer);
            return answer;
        }

        public static void WaitForEnter(string text)
        {
            if (!Interactive) return;
            Console.Write(Fit(text));
            Console.ReadLine();
        }

        /// <summary>Waits up to the given time and says whether Enter was pressed meanwhile.</summary>
        public static bool EnterPressed(TimeSpan wait)
        {
            var until = DateTime.UtcNow + wait;
            while (true)
            {
                while (Console.KeyAvailable)
                {
                    if (Console.ReadKey(true).Key == ConsoleKey.Enter) return true;
                }
                if (DateTime.UtcNow >= until) return false;
                System.Threading.Thread.Sleep(200);
            }
        }

        /// <summary>
        /// The text as it is when it fits the window, else broken between words, where the window would cut one in two.
        /// What goes to a file or another program stays one line. <paramref name="indent"/>: how far the line is already.
        /// </summary>
        private static string Fit(string text, int indent = 0)
        {
            if (Console.IsOutputRedirected || indent + text.Length <= Width()) return text;
            string words = text.TrimStart(' ');
            return string.Join(Environment.NewLine, Wrap(words, indent + text.Length - words.Length)).Substring(indent);
        }

        private static int Width()
        {
            try
            {
                return Math.Max(60, Console.WindowWidth - 1);
            }
            catch (Exception)
            {
                return 100;
            }
        }

        private static string[] Wrap(string text, int indent)
        {
            int width = Width();
            var lines = new System.Collections.Generic.List<string>();
            var current = new StringBuilder(new string(' ', indent));
            foreach (var word in text.Split(' '))
            {
                if (current.Length > indent && current.Length + 1 + word.Length > width)
                {
                    lines.Add(current.ToString());
                    current = new StringBuilder(new string(' ', indent));
                }
                if (current.Length > indent) current.Append(' ');
                current.Append(word);
            }
            lines.Add(current.ToString());
            return lines.ToArray();
        }
    }
}
