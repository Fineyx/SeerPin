using System;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Reflection;

[assembly: AssemblyTitle("巅峰阵容钉")]
[assembly: AssemblyDescription("赛尔号 PC 对方 BP 阵容悬浮窗")]
[assembly: AssemblyVersion("1.3.6.0")]
[assembly: AssemblyFileVersion("1.3.6.0")]
[assembly: AssemblyProduct("SeerPin")]

namespace SeerPin
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();
        [STAThread]
        private static void Main()
        {
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); }
            catch (EntryPointNotFoundException) { SetProcessDPIAware(); }
            bool first;
            using (var one=new Mutex(true,@"Local\SeerPin_9832D95C",out first))
            {
                if(!first)
                {
                    MessageBox.Show("面板已在运行。按 Ctrl + Alt + U 可以显示或隐藏。","巅峰阵容钉");
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new PinForm());
            }
        }
    }
}
