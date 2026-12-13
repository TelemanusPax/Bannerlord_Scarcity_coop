using System;
using System.Collections.Generic;
using System.Text;

namespace ScarcityAndSteel.CrashReport
{
    /// <summary>Console output in the setup's style: status lines with a coloured label, and text wrapped to the window.</summary>
    internal static class Ui
    {
        public static void Line(string text = "") => Console.WriteLine(text);

        public static void Ok(string text) => Status("OK", ConsoleColor.Green, text);

        public static void None(string text) => Status("--", ConsoleColor.DarkGray, text);

        public static void Note(string text) => Status("NOTE", ConsoleColor.Yellow, text);

        public static void Error(string text) => Status("ERROR", ConsoleColor.Red, text);

        /// <summary>Text wrapped to the window, every line indented.</summary>
        public static void Text(string text, int indent = 2)
        {
            foreach (var line in Wrap(text, indent)) Console.WriteLine(line);
        }

        private static void Status(string label, ConsoleColor color, string text)
        {
            Console.Write("  ");
            var previous = Console.ForegroundColor;
            Console.ForegroundColor = color;
            Console.Write(label.PadRight(6));
            Console.ForegroundColor = previous;
            var lines = Wrap(text, 8);
            Console.WriteLine(lines[0].TrimStart());
            for (int i = 1; i < lines.Count; i++) Console.WriteLine(lines[i]);
        }

        private static List<string> Wrap(string text, int indent)
        {
            int width;
            try
            {
                width = Math.Max(40, Console.WindowWidth - 1);
            }
            catch (Exception)
            {
                width = 100; // no console window (output redirected)
            }

            var lines = new List<string>();
            var current = new StringBuilder();
            current.Append(' ', indent);
            foreach (var word in text.Split(' '))
            {
                if (current.Length > indent && current.Length + 1 + word.Length > width)
                {
                    lines.Add(current.ToString());
                    current.Clear();
                    current.Append(' ', indent);
                }

                if (current.Length > indent) current.Append(' ');
                current.Append(word);
            }

            lines.Add(current.ToString());
            return lines;
        }
    }
}
