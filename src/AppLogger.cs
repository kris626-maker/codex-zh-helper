using System;
using System.IO;
using System.Text;

namespace DuApiCodexZh
{
    internal static class AppLogger
    {
        private static readonly object SyncLock = new object();

        public static string LogFilePath
        {
            get
            {
                return Path.Combine(BrandConfig.GetDataDirectory(), "launcher.log");
            }
        }

        public static void Write(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }
            try
            {
                lock (SyncLock)
                {
                    string path = LogFilePath;
                    try
                    {
                        FileInfo fi = new FileInfo(path);
                        if (fi.Exists && fi.Length > 2 * 1024 * 1024)
                        {
                            string backup = path + ".old";
                            if (File.Exists(backup))
                            {
                                File.Delete(backup);
                            }
                            File.Move(path, backup);
                        }
                    }
                    catch
                    {
                    }

                    string line = string.Format(
                        "[{0}] {1}{2}",
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"),
                        message,
                        Environment.NewLine);
                    File.AppendAllText(path, line, Encoding.UTF8);
                }
            }
            catch
            {
            }
        }
    }
}
