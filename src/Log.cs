using System;
using System.IO;

namespace ListaryWinKey
{
    /// <summary>
    /// Small status log in %LOCALAPPDATA%\ListaryWinKey. Records start/stop and
    /// problems only, never keystrokes.
    /// </summary>
    internal static class Log
    {
        private const long MaxBytes = 256 * 1024;
        private static readonly object Gate = new object();
        private static string path;

        public static string FilePath { get { return path; } }

        public static void Init()
        {
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ListaryWinKey");
                Directory.CreateDirectory(dir);
                path = Path.Combine(dir, "ListaryWinKey.log");

                var info = new FileInfo(path);
                if (info.Exists && info.Length > MaxBytes)
                {
                    string old = Path.Combine(dir, "ListaryWinKey.old.log");
                    File.Delete(old);
                    File.Move(path, old);
                }
            }
            catch (Exception)
            {
                path = null; // logging is best effort
            }
        }

        public static void Write(string message)
        {
            if (path == null)
                return;
            lock (Gate)
            {
                try
                {
                    File.AppendAllText(path,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine);
                }
                catch (Exception)
                {
                }
            }
        }
    }
}
