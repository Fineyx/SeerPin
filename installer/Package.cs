using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace SeerPin.Installer
{
    // WScript.Shell converts the shortcut target through the system ANSI code page,
    // so it rejects 巅峰阵容钉.exe on non-Chinese Windows. The shell link object keeps
    // Unicode paths intact and works without an interactive desktop.
    [ComImport,Guid("00021401-0000-0000-C000-000000000046")]
    internal class ShellLink { }

    [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellLinkW
    {
        void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder file,int length,IntPtr data,uint flags);
        void GetIDList(out IntPtr list);
        void SetIDList(IntPtr list);
        void GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder name,int length);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder folder,int length);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
        void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder args,int length);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey(out short key);
        void SetHotkey(short key);
        void GetShowCmd(out int command);
        void SetShowCmd(int command);
        void GetIconLocation([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder file,int length,out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string file,int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path,uint reserved);
        void Resolve(IntPtr window,uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }

    // Only these three fixed filenames can be changed. The user profile lives elsewhere.
    internal sealed class Package
    {
        internal const string Title="巅峰阵容钉", Version="1.3.2";
        internal const string App=Title+".exe", Helper="SeerPin.Uninstall.exe";
        private const string Receipt="SeerPin.receipt";
        private const string Key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\SeerPin";
        internal readonly string Root;
        private readonly string[] owned;
        internal string AppPath { get { return owned[0]; } }
        internal string UninstallPath { get { return owned[1]; } }
        internal bool Installed { get { return File.Exists(owned[2]); } }

        private static string UserFolder(Environment.SpecialFolder id)
        {
            string path=Environment.GetFolderPath(id,Environment.SpecialFolderOption.DoNotVerify);
            if(String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path))
                throw new IOException("无法定位当前用户的系统目录。");
            return path;
        }
        internal static Package ForUser()
        {
            return new Package(Path.Combine(UserFolder(Environment.SpecialFolder.LocalApplicationData),
                "Programs","SeerPin"));
        }
        internal static Package At(string folder)
        {
            return new Package(folder);
        }
        // Setup and uninstall both follow the recorded install location, so a
        // custom folder keeps working for upgrades and removal.
        internal static Package Current()
        {
            string folder=RegistryLocation();
            string message;
            if(folder.Length>0 && Acceptable(folder,out message)) return new Package(folder);
            return ForUser();
        }
        internal static string RegistryLocation()
        {
            try
            {
                using(RegistryKey item=Registry.CurrentUser.OpenSubKey(Key))
                {
                    string folder=item==null ? null : item.GetValue("InstallLocation") as string;
                    return folder ?? "";
                }
            }
            catch(Exception) { return ""; }
        }
        // A folder typed or picked in the installer. Reject places that Windows,
        // a link or an unrelated file already owns.
        internal static bool Acceptable(string folder,out string message)
        {
            message="";
            try
            {
                if(String.IsNullOrWhiteSpace(folder)) { message="请选择安装位置。"; return false; }
                string chosen=folder.Trim();
                if(!Path.IsPathRooted(chosen)) { message="请输入完整的安装路径。"; return false; }
                string full=Path.GetFullPath(chosen);
                string parent=Path.GetDirectoryName(full);
                if(String.IsNullOrEmpty(parent) || full.Length<=3)
                {
                    message="不能直接安装到磁盘根目录，请选择一个文件夹。";
                    return false;
                }
                string windows=UserFolder(Environment.SpecialFolder.Windows).TrimEnd('\\','/');
                if(full.Length>=windows.Length &&
                   String.Compare(full,0,windows,0,windows.Length,StringComparison.OrdinalIgnoreCase)==0 &&
                   (full.Length==windows.Length || full[windows.Length]=='\\'))
                {
                    message="不能安装到 Windows 系统目录。";
                    return false;
                }
                if(File.Exists(full)) { message="所选位置是一个文件，请选择文件夹。"; return false; }
                if(Directory.Exists(full) && (File.GetAttributes(full)&FileAttributes.ReparsePoint)!=0)
                {
                    message="所选目录是链接或快捷方式，请选择实际文件夹。";
                    return false;
                }
                return true;
            }
            catch(Exception) { message="路径格式无效，请重新选择。"; return false; }
        }
        private static string DesktopLink { get { return Path.Combine(UserFolder(Environment.SpecialFolder.DesktopDirectory),Title+".lnk"); } }
        internal bool HasDesktopLink { get { return File.Exists(DesktopLink); } }
        private Package(string folder)
        {
            Root=Path.GetFullPath(folder);
            owned=new[]{Path.Combine(Root,App),Path.Combine(Root,Helper),Path.Combine(Root,Receipt)};
        }

        private static string Hash(byte[] bytes)
        {
            using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
        }

        private static byte[] Stamp(byte[] main,byte[] helper)
        {
            return Encoding.ASCII.GetBytes("SeerPin/1\n"+Hash(main)+"\n"+Hash(helper));
        }

        private static void CheckPath(string path)
        {
            FileAttributes attr;
            try { attr=File.GetAttributes(path); }
            catch(FileNotFoundException) { return; }
            catch(DirectoryNotFoundException) { return; }
            if((attr & FileAttributes.ReparsePoint)!=0) throw new IOException("检测到链接路径，未修改任何链接文件。");
        }

        private byte[][] Snapshot()
        {
            CheckPath(Root);
            byte[][] data=new byte[3][];
            for(int i=0;i<data.Length;i++)
            {
                CheckPath(owned[i]);
                if(!File.Exists(owned[i])) continue;
                if(new FileInfo(owned[i]).Length > (i==2 ? 512 : (64*1024*1024)))
                    throw new IOException("安装目录中有无法确认归属的文件，请核对后重试。");
                data[i]=File.ReadAllBytes(owned[i]);
            }
            if(data[0]==null && data[1]==null && data[2]==null) return data;
            string[] stamp=data[2]==null ? new string[0] : Encoding.ASCII.GetString(data[2]).Split('\n');
            if(stamp.Length!=3 || stamp[0]!="SeerPin/1" ||
                (data[0]!=null && stamp[1]!=Hash(data[0])) || (data[1]!=null && stamp[2]!=Hash(data[1])))
                throw new IOException("安装目录中有同名文件或文件已被修改。为保留这些文件，操作已停止。");
            return data;
        }

        private static void WriteOne(string path,byte[] content)
        {
            CheckPath(path);
            if(content==null) { File.Delete(path); return; }
            string temp=Path.Combine(Path.GetDirectoryName(path),Guid.NewGuid().ToString("N")+".tmp");
            try
            {
                using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    file.Write(content,0,content.Length);
                if(File.Exists(path)) File.Replace(temp,path,null);
                else File.Move(temp,path);
            }
            finally { if(File.Exists(temp)) File.Delete(temp); }
        }

        // A failed update restores the previous binaries before leaving this method.
        private void Apply(byte[] main,byte[] helper,Action integrate)
        {
            bool installing=main!=null;
            var old=Snapshot();
            if(!installing && old[2]==null) throw new IOException("未找到本用户的有效安装记录。");
            if(installing) Directory.CreateDirectory(Root);
            byte[][] next=installing ? new[]{main,helper,Stamp(main,helper)} : new byte[3][];
            int changed=0;
            try
            {
                for(;changed<owned.Length;changed++) WriteOne(owned[changed],next[changed]);
                if(integrate!=null) integrate();
            }
            catch
            {
                for(int i=changed-1;i>=0;i--) WriteOne(owned[i],old[i]);
                throw;
            }
            if(!installing)
            {
                // Non-recursive delete succeeds only if no unrelated content is present.
                try { Directory.Delete(Root,false); }
                catch(IOException) {}
                catch(UnauthorizedAccessException) {}
            }
        }

        private void Shortcut(string path,bool create)
        {
            CheckPath(path);
            if(!create && !File.Exists(path)) return;
            if(create) Directory.CreateDirectory(Path.GetDirectoryName(path));
            string step="创建快捷方式对象";
            object linkObject=null;
            try
            {
                IShellLinkW link=(IShellLinkW)new ShellLink();
                linkObject=link;
                if(File.Exists(path))
                {
                    step="读取已有快捷方式";
                    ((IPersistFile)link).Load(path,0);
                    string existing=LinkTarget(link);
                    bool ours=String.Equals(Path.GetFileName(existing),App,StringComparison.OrdinalIgnoreCase);
                    if(!create)
                    {
                        // Remove links that point at this app wherever it used to live.
                        if(String.Equals(existing,AppPath,StringComparison.OrdinalIgnoreCase) || ours) File.Delete(path);
                        return;
                    }
                    if(String.Equals(existing,AppPath,StringComparison.OrdinalIgnoreCase)) return;
                    // Leave unrelated shortcuts alone; retarget a link that follows an older copy.
                    if(!ours) return;
                }
                step="设置快捷方式目标";
                link.SetPath(AppPath);
                step="设置快捷方式工作目录";
                link.SetWorkingDirectory(Root);
                step="设置快捷方式图标";
                link.SetIconLocation(AppPath,0);
                step="设置快捷方式说明";
                link.SetDescription("赛尔号巅峰之战 BP 阵容悬浮窗");
                step="保存快捷方式";
                ((IPersistFile)link).Save(path,false);
            }
            catch(Exception e)
            {
                throw new IOException("快捷方式操作失败（"+step+"）："+e.Message,e);
            }
            finally
            {
                if(linkObject!=null) Marshal.FinalReleaseComObject(linkObject);
            }
        }
        private static string LinkTarget(IShellLinkW link)
        {
            var target=new StringBuilder(1024);
            link.GetPath(target,target.Capacity,IntPtr.Zero,4);
            return target.ToString();
        }
        private static string LinkTarget(string path)
        {
            object linkObject=null;
            try
            {
                IShellLinkW link=(IShellLinkW)new ShellLink();
                linkObject=link;
                ((IPersistFile)link).Load(path,0);
                return LinkTarget(link);
            }
            finally
            {
                if(linkObject!=null) Marshal.FinalReleaseComObject(linkObject);
            }
        }

        private void Register(bool install,bool desktop)
        {
            string startLink=Path.Combine(UserFolder(Environment.SpecialFolder.Programs),Title+".lnk");
            string deskLink=DesktopLink;
            CheckPath(startLink);
            CheckPath(deskLink);
            byte[] previousStart=File.Exists(startLink) ? File.ReadAllBytes(startLink) : null;
            byte[] previousDesk=File.Exists(deskLink) ? File.ReadAllBytes(deskLink) : null;
            try
            {
                Shortcut(startLink,install);
                Shortcut(deskLink,install && desktop);
                if(install)
                {
                    using(RegistryKey item=Registry.CurrentUser.CreateSubKey(Key))
                    {
                        item.SetValue("InstallLocation",Root);
                        item.SetValue("DisplayName",Title);
                        item.SetValue("DisplayVersion",Version);
                        item.SetValue("DisplayIcon",AppPath+",0");
                        item.SetValue("Publisher","SeerPin");
                        item.SetValue("UninstallString","\""+UninstallPath+"\"");
                        item.SetValue("EstimatedSize",(int)((new FileInfo(AppPath).Length+new FileInfo(UninstallPath).Length+1023)/1024));
                        item.SetValue("NoModify",1);
                        item.SetValue("NoRepair",1);
                    }
                }
                else Registry.CurrentUser.DeleteSubKey(Key,false);
            }
            catch
            {
                if(previousStart==null) Shortcut(startLink,false);
                else if(!File.Exists(startLink)) WriteOne(startLink,previousStart);
                if(previousDesk==null) Shortcut(deskLink,false);
                else if(!File.Exists(deskLink)) WriteOne(deskLink,previousDesk);
                throw;
            }
        }

        // Used when the installer moves an existing copy to a new folder: the
        // old owned files are verified against their receipt, then removed.
        internal void RemoveFiles()
        {
            var old=Snapshot();
            for(int i=0;i<owned.Length;i++)
            {
                if(!File.Exists(owned[i])) continue;
                try { using(File.Open(owned[i],FileMode.Open,FileAccess.ReadWrite,FileShare.None)) {} }
                catch(IOException) { throw new IOException("旧位置的文件正在使用，未能移除："+owned[i]); }
                catch(UnauthorizedAccessException) { throw new IOException("旧位置的文件未能移除："+owned[i]); }
            }
            for(int i=owned.Length-1;i>=0;i--)
            {
                CheckPath(owned[i]);
                if(File.Exists(owned[i])) File.Delete(owned[i]);
            }
            // Non-recursive delete succeeds only if no unrelated content is present.
            try { Directory.Delete(Root,false); }
            catch(IOException) {}
            catch(UnauthorizedAccessException) {}
        }

#if UNINSTALL
        internal void Remove()
        {
            Apply(null,null,delegate { Register(false,false); });
        }
#else
        private static byte[] ReadResource(string id)
        {
            using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream(id))
            using(var buffer=new MemoryStream())
            {
                if(source==null) throw new InvalidDataException("安装包不完整。");
                source.CopyTo(buffer);
                return buffer.ToArray();
            }
        }
        private static byte[][] Payload()
        {
            byte[] main=ReadResource("app.bin"),helper=ReadResource("remove.bin");
            if(main.Length<2 || main[0]!=77 || main[1]!=90 || helper.Length<2 || helper[0]!=77 || helper[1]!=90 ||
                Encoding.ASCII.GetString(ReadResource("hashes.txt"))!=Hash(main)+"\n"+Hash(helper))
                throw new InvalidDataException("安装包校验失败，请重新下载。");
            return new[]{main,helper};
        }
        internal void Install(bool desktop)
        {
            byte[][] payload=Payload();
            Apply(payload[0],payload[1],delegate { Register(true,desktop); });
        }

        // No user shortcuts, registry or profile access. All files live in a fresh temporary directory.
        internal static int Check(string log)
        {
            var folder=Path.Combine(Path.GetTempPath(),"SeerPinCheck-"+Guid.NewGuid().ToString("N"));
            var p=new Package(folder);
            string unrelated=Path.Combine(folder,"keep.txt");
            string link=Path.Combine(folder,"test.lnk");
            try
            {
                string reason;
                if(Acceptable("relative",out reason)) return 21;
                if(Acceptable(Path.GetPathRoot(folder),out reason)) return 22;
                if(Acceptable(UserFolder(Environment.SpecialFolder.Windows),out reason) ||
                   Acceptable(Path.Combine(UserFolder(Environment.SpecialFolder.Windows),"SeerPin"),out reason)) return 23;
                if(!Acceptable(folder,out reason)) return 24;
                byte[][] files=Payload();
                p.Apply(new byte[]{1},new byte[]{2},null);
                File.WriteAllText(unrelated,"unchanged");
                p.Apply(files[0],files[1],null);
                if(Hash(File.ReadAllBytes(p.AppPath))!=Hash(files[0]) ||
                   Hash(File.ReadAllBytes(p.UninstallPath))!=Hash(files[1])) return 11;
                p.Shortcut(link,true);
                if(!File.Exists(link)) return 18;
                try { p.Apply(new byte[]{3},new byte[]{4},delegate { throw new ApplicationException(); }); return 12; }
                catch(ApplicationException) { }
                if(Hash(File.ReadAllBytes(p.AppPath))!=Hash(files[0])) return 13;
                p.Apply(null,null,delegate { p.Shortcut(link,false); });
                if(File.Exists(link)) return 19;
                if(File.Exists(p.AppPath) || File.Exists(p.UninstallPath) || p.Installed ||
                    File.ReadAllText(unrelated)!="unchanged") return 14;
                File.WriteAllText(p.AppPath,"other");
                try { p.Apply(files[0],files[1],null); return 15; }
                catch(IOException) {}
                if(File.ReadAllText(p.AppPath)!="other") return 16;

                // Relocating: the new folder takes over the shortcut and the old owned files are removed.
                string previous=Path.Combine(Path.GetTempPath(),"SeerPinCheck-"+Guid.NewGuid().ToString("N"));
                string second=Path.Combine(Path.GetTempPath(),"SeerPinCheck-"+Guid.NewGuid().ToString("N"));
                var oldCopy=new Package(previous);
                var newCopy=new Package(second);
                try
                {
                    oldCopy.Apply(files[0],files[1],null);
                    oldCopy.Shortcut(link,true);
                    newCopy.Apply(files[0],files[1],null);
                    newCopy.Shortcut(link,true);
                    if(!String.Equals(LinkTarget(link),newCopy.AppPath,StringComparison.OrdinalIgnoreCase)) return 25;
                    oldCopy.RemoveFiles();
                    if(File.Exists(oldCopy.AppPath) || File.Exists(oldCopy.UninstallPath) || oldCopy.Installed) return 26;
                    if(Directory.Exists(oldCopy.Root)) return 27;
                    if(!File.Exists(newCopy.AppPath) || !File.Exists(newCopy.UninstallPath)) return 28;
                }
                finally
                {
                    foreach(string path in oldCopy.owned) if(File.Exists(path)) File.Delete(path);
                    foreach(string path in newCopy.owned) if(File.Exists(path)) File.Delete(path);
                    if(File.Exists(link)) File.Delete(link);
                    if(Directory.Exists(previous)) Directory.Delete(previous,true);
                    if(Directory.Exists(second)) Directory.Delete(second,true);
                }
                return 0;
            }
            catch(Exception e)
            {
                // The installer is a GUI binary, so CI needs a file to read the reason.
                if(log.Length>0)
                {
                    try { File.WriteAllText(log,e.ToString()); } catch { }
                }
                return 17;
            }
            finally
            {
                foreach(string path in p.owned) if(File.Exists(path)) File.Delete(path);
                if(File.Exists(link)) File.Delete(link);
                if(File.Exists(unrelated)) File.Delete(unrelated);
                if(Directory.Exists(folder)) Directory.Delete(folder,false);
            }
        }
#endif
    }
}
