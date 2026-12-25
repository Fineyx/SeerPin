using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyProduct("SeerPin")]
[assembly: AssemblyVersion("1.3.3.0")]
[assembly: AssemblyFileVersion("1.3.3.0")]
#if UNINSTALL
[assembly: AssemblyTitle("卸载巅峰阵容钉")]
#else
[assembly: AssemblyTitle("安装巅峰阵容钉")]
#endif

namespace SeerPin.Installer
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
#if !UNINSTALL
            if(args.Length>=1 && args[0]=="--self-check") return Package.Check(args.Length>1 ? args[1] : "");
#endif
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                Package package=Package.Current();
#if UNINSTALL
                // A running image cannot delete its own installed file. Run the confirmation
                // dialog from TEMP instead. No shell script, elevation or scheduled task.
                if(String.Equals(Application.ExecutablePath,package.UninstallPath,StringComparison.OrdinalIgnoreCase))
                {
                    string copy=Path.Combine(Path.GetTempPath(),"SeerPin-Uninstall-"+Guid.NewGuid().ToString("N")+".exe");
                    File.Copy(Application.ExecutablePath,copy,false);
                    try
                    {
                        File.SetAttributes(copy,FileAttributes.Temporary);
                        using(var child=Process.Start(new ProcessStartInfo(copy){UseShellExecute=false,
                            WorkingDirectory=Path.GetTempPath()})) {}
                    }
                    catch { File.Delete(copy); throw; }
                    return 0;
                }
#endif
                bool first;
                using(var mutex=new Mutex(true,@"Local\SeerPinSetup_9832D95C",out first))
                {
                    if(!first)
                    {
                        MessageBox.Show("已有安装或卸载窗口，请先完成上次操作。",Package.Title);
                        return 1;
                    }
                    using(var dialog=new SetupWindow(package)) Application.Run(dialog);
                }
                return 0;
            }
            catch(Exception e)
            {
                MessageBox.Show(e.Message,Package.Title,MessageBoxButtons.OK,MessageBoxIcon.Error);
                return 2;
            }
        }
    }

    internal sealed class SetupWindow : Form
    {
        private Package package;
        private static readonly Color Navy=Color.FromArgb(16,23,37), Muted=Color.FromArgb(170,187,209),
            Light=Color.FromArgb(237,242,252), Mint=Color.FromArgb(91,229,203), Slate=Color.FromArgb(39,53,75);
        private readonly Label heading,subtitle,hint;
        private readonly CheckBox desktop;
        private readonly Button proceed,cancel;
#if UNINSTALL
        private readonly Label folderLabel;
#else
        private readonly TextBox folderBox;
        private Button change;
        private string migrateFrom="";
        private bool blocked;
#endif
        private bool complete;
        internal SetupWindow(Package product)
        {
            package=product;
            SuspendLayout();
            AutoScaleDimensions=new SizeF(96,96);
            AutoScaleMode=AutoScaleMode.Dpi;
            StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=false;
            ClientSize=new Size(508,316);
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font=new Font("Microsoft YaHei UI",10f);
            BackColor=Navy;
            ForeColor=Light;
            AddText("SEERPIN     /     "+Package.Version,26,17,454,24,9f,true,Mint);
            heading=AddText("",24,47,460,42,19f,true,Light);
            subtitle=AddText("",26,94,458,30,10f,false,Muted);
#if UNINSTALL
            folderLabel=AddText(package.Root,27,133,456,38,9.5f,false,Light);
            folderLabel.BackColor=Slate;
            folderLabel.Padding=new Padding(10,0,10,0);
            folderLabel.AutoEllipsis=true;
#else
            folderBox=new TextBox { Bounds=new Rectangle(27,135,362,34),Text=package.Root,
                BackColor=Slate,ForeColor=Light,BorderStyle=BorderStyle.FixedSingle,
                Font=new Font("Microsoft YaHei UI",9.5f),AutoSize=false };
            folderBox.Leave+=delegate { ApplyFolder(folderBox.Text); };
            folderBox.KeyDown+=delegate(object sender,KeyEventArgs e)
            {
                if(e.KeyCode!=Keys.Enter) return;
                e.SuppressKeyPress=true;
                ApplyFolder(folderBox.Text);
            };
            Controls.Add(folderBox);
            change=AddButton("浏览…",397,Slate,Light);
            change.Bounds=new Rectangle(397,135,86,34);
            change.Font=new Font("Microsoft YaHei UI",9f,FontStyle.Regular);
            change.Click+=delegate { ChooseFolder(); };
#endif
            desktop=new CheckBox { Bounds=new Rectangle(28,184,449,29),Text="创建桌面快捷方式",
                Checked=!package.Installed || package.HasDesktopLink };
            Controls.Add(desktop);
            hint=AddText("",26,212,455,31,9.5f,false,Muted);
            cancel=AddButton("取消",211,Slate,Light);
            cancel.Click+=delegate { Close(); };
            proceed=AddButton("",351,Mint,Navy);
            proceed.Click+=Run;
            AcceptButton=proceed; CancelButton=cancel;
#if UNINSTALL
            Text=heading.Text="卸载"+Package.Title;
            subtitle.Text="将移除程序、开始菜单入口及指向此安装的桌面快捷方式。";
            desktop.Visible=false;
            hint.Text="保留个人设置和校准记录。";
            proceed.Text="确认卸载";
            proceed.BackColor=Color.FromArgb(251,164,152);
#else
            Text=heading.Text=(package.Installed?"更新":"安装")+Package.Title;
            subtitle.Text="仅为当前 Windows 用户安装，并添加开始菜单快捷方式。";
            hint.Text="路径可直接输入或点「浏览…」更改；安装前请退出阵容钉。";
            proceed.Text=package.Installed ? "更新安装" : "开始安装";
#endif
            ResumeLayout(true);
        }
        private Label AddText(string text,int x,int y,int width,int height,float size,bool bold,Color color)
        {
            Label label=new Label { Text=text,Bounds=new Rectangle(x,y,width,height),
                Font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular),
                ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false };
            Controls.Add(label);
            return label;
        }
        private Button AddButton(string text,int left,Color back,Color fore)
        {
            Button button=new Button { Text=text,Bounds=new Rectangle(left,253,130,40),
                BackColor=back,ForeColor=fore,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
                Font=new Font("Microsoft YaHei UI",10f,FontStyle.Bold) };
            button.FlatAppearance.BorderSize=0;
            Controls.Add(button);
            return button;
        }
#if !UNINSTALL
        // The chosen folder becomes the install root. The uninstaller and later
        // updates find it again through the recorded InstallLocation.
        private void ChooseFolder()
        {
            using(var picker=new FolderBrowserDialog())
            {
                picker.Description="选择安装文件夹，程序文件会直接放在这个文件夹中。";
                picker.ShowNewFolderButton=true;
                string parent=Path.GetDirectoryName(package.Root);
                picker.SelectedPath=Directory.Exists(package.Root)?package.Root:
                    Directory.Exists(parent)?parent:package.Root;
                if(picker.ShowDialog(this)!=DialogResult.OK) return;
                ApplyFolder(picker.SelectedPath);
            }
        }
        private void ApplyFolder(string folder)
        {
            string message;
            if(!Package.Acceptable(folder,out message))
            {
                hint.Text=message;
                blocked=true;
                proceed.Enabled=false;
                return;
            }
            package=Package.At(folder);
            if(!String.Equals(folderBox.Text,package.Root,StringComparison.Ordinal)) folderBox.Text=package.Root;
            string current=Package.RegistryLocation();
            migrateFrom=current.Length>0 &&
                !String.Equals(Path.GetFullPath(current),package.Root,StringComparison.OrdinalIgnoreCase) ? current : "";
            blocked=false;
            Text=heading.Text=(package.Installed?"更新":"安装")+Package.Title;
            desktop.Checked=!package.Installed || package.HasDesktopLink;
            if(migrateFrom.Length>0)
            {
                subtitle.Text="安装后将迁移到新位置，并移除旧位置的程序文件。";
                hint.Text="原位置："+migrateFrom;
            }
            else
            {
                subtitle.Text="仅为当前 Windows 用户安装，并添加开始菜单快捷方式。";
                hint.Text="路径可直接输入或点「浏览…」更改；安装前请退出阵容钉。";
            }
            proceed.Text=package.Installed?"更新安装":"开始安装";
            proceed.Enabled=true;
        }
#endif
        private void Run(object sender,EventArgs args)
        {
            proceed.Enabled=cancel.Enabled=false;
            UseWaitCursor=true;
            try
            {
                if(complete)
                {
#if !UNINSTALL
                    using(var app=Process.Start(new ProcessStartInfo(package.AppPath)
                        { WorkingDirectory=package.Root,UseShellExecute=false })) {}
#endif
                    Close();
                    return;
                }
                if(File.Exists(package.AppPath))
                {
                    try { using(File.Open(package.AppPath,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) {} }
                    catch(IOException) { throw new IOException("程序正在运行或文件被占用。请退出巅峰阵容钉后再试。"); }
                }
#if !UNINSTALL
                if(migrateFrom.Length>0)
                {
                    string oldApp=Path.Combine(migrateFrom,Package.App);
                    if(File.Exists(oldApp))
                    {
                        try { using(File.Open(oldApp,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) {} }
                        catch(IOException) { throw new IOException("旧位置的程序正在运行或文件被占用。请退出巅峰阵容钉后再试。"); }
                        catch(UnauthorizedAccessException) { throw new IOException("无法访问旧位置的程序文件，请检查权限后重试。"); }
                    }
                }
#endif
#if UNINSTALL
                package.Remove();
                heading.Text="卸载完成";
                subtitle.Text="程序及其快捷方式已移除。";
                proceed.Text="完成";
                cancel.Visible=false;
#else
                string keptOld="";
                package.Install(desktop.Checked);
                if(migrateFrom.Length>0)
                {
                    try { Package.At(migrateFrom).RemoveFiles(); migrateFrom=""; }
                    catch(Exception) { keptOld=migrateFrom; }
                }
                heading.Text="安装完成";
                subtitle.Text="进入赛尔号巅峰之战的 BP 界面后，程序将自动识别对手阵容。";
                hint.Text=keptOld.Length>0 ? "旧位置有文件未能移除，可手动删除："+keptOld
                    :"可从开始菜单启动，在 Windows 设置的“已安装的应用”中卸载。";
                proceed.Text="启动阵容钉";
                cancel.Text="关闭";
#endif
                complete=true;
                desktop.Visible=false;
            }
            catch(Exception e) { MessageBox.Show(this,e.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning); }
            finally
            {
                if(!IsDisposed)
                {
                    UseWaitCursor=false;
#if UNINSTALL
                    proceed.Enabled=cancel.Enabled=true;
#else
                    proceed.Enabled=!blocked;
                    cancel.Enabled=true;
#endif
                }
            }
        }
    }
}
