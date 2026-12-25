using System;
using System.IO;

namespace SeerPin
{
    // Opt-in diagnostic log for real-battle death detection. Disabled by default;
    // the menu toggle writes to %LOCALAPPDATA%\SeerPin\trace.log so a failed
    // match can be diagnosed without guessing from a screenshot.
    internal static class Trace
    {
        private static readonly object Gate=new object();
        private static string path;
        internal static bool Enabled { get { return path!=null; } }
        internal static string Path { get { return path; } }
        internal static string DefaultPath
        {
            get
            {
                return System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SeerPin","trace.log");
            }
        }
        internal static void Set(bool on)
        {
            lock(Gate)
            {
                if(!on) { path=null; return; }
                path=DefaultPath;
                try
                {
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                    Write("--- trace enabled "+DateTime.Now.ToString("HH:mm:ss")+" ---");
                }
                catch { path=null; }
            }
        }
        internal static void Write(string line)
        {
            string target;
            lock(Gate) { target=path; }
            if(target==null) return;
            try
            {
                lock(Gate)
                {
                    if(File.Exists(target) && new FileInfo(target).Length>262144) File.Delete(target);
                    File.AppendAllText(target,line+Environment.NewLine);
                }
            }
            catch { }
        }
    }
}
