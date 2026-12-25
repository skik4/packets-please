using System;
using System.IO;
using System.Text;

namespace PacketsPlease.Core
{
    /// <summary>The log in data\log.txt. At most two files of one megabyte are kept.</summary>
    static class Log
    {
        const long Limit = 1 << 20;
        static readonly object Gate = new object();
        public static string File { get; private set; }

        public static void Open(string file)
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File = file;
            }
        }

        /// <summary>Nothing is logged after this: the folder is being deleted.</summary>
        public static void Close()
        {
            lock (Gate) File = null;
        }

        public static void Write(string text)
        {
            lock (Gate)
            {
                if (File == null) return;
                try
                {
                    var info = new FileInfo(File);
                    if (info.Exists && info.Length > Limit)
                    {
                        System.IO.File.Delete(File + ".old");
                        System.IO.File.Move(File, File + ".old");
                    }
                    System.IO.File.AppendAllText(File, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss  ") + text + "\r\n", Encoding.UTF8);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
