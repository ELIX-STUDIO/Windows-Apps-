using System;
using System.Reflection;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("Pulse Explorer")]
[assembly: AssemblyProduct("Pulse Explorer")]
[assembly: AssemblyDescription("Modern lightweight Windows file manager")]
[assembly: AssemblyVersion("1.8.0.0")]
[assembly: AssemblyFileVersion("1.8.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
namespace PulseExplorer {
    static class Program {
        [DllImport("user32.dll")]
        static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();
        static bool TryFolderArgument(string value,out string folder) {
            folder=null;
            if(String.IsNullOrWhiteSpace(value))return false;
            try {
                // Some Windows invokers quote C:\ with a single final backslash,
                // so the argument parser can leave a final quote. Accept only
                // that root form; arbitrary quotes or relative paths are rejected.
                string path=value;
                if(path.EndsWith("\"") && path.Length==3 && Char.IsLetter(path[0]) && path[1]==':')
                    path=path.Substring(0,2)+"\\";
                if(path.IndexOfAny(new[]{'\0','"','*','?'})>=0)return false;
                bool drive=path.Length>=3 && Char.IsLetter(path[0]) && path[1]==':' && (path[2]=='\\'||path[2]=='/');
                bool unc=path.StartsWith(@"\\",StringComparison.Ordinal) && !path.StartsWith(@"\\.\",StringComparison.Ordinal);
                if(!drive&&!unc)return false;
                folder=Path.GetFullPath(path);
                return !String.IsNullOrWhiteSpace(folder);
            } catch {folder=null;return false;}
        }
        [STAThread]
        static void Main(string[] args) {
            try {if(!SetProcessDpiAwarenessContext(new IntPtr(-4))) SetProcessDPIAware();}
            catch(EntryPointNotFoundException){try{SetProcessDPIAware();}catch{}}
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length==1 && String.Equals(args[0],"--restore-default",StringComparison.OrdinalIgnoreCase)) {
                try {ShellIntegration.Disable();MessageBox.Show("Режим Pulse Explorer по умолчанию отключён.","Pulse Explorer",MessageBoxButtons.OK,MessageBoxIcon.Information);}
                catch(Exception ex){MessageBox.Show(ex.Message,"Не удалось восстановить настройки",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
                return;
            }
            string start=null;
            if(args.Length>=1 && String.Equals(args[0],"--open-folder",StringComparison.OrdinalIgnoreCase)) {
                if(args.Length!=2 || !TryFolderArgument(args[1],out start)) {
                    MessageBox.Show("Не удалось получить полный путь папки.","Pulse Explorer",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                    return;
                }
            } else if(args.Length==1) {
                // Portable manual launch with an optional directory.
                TryFolderArgument(args[0],out start);
            }
            Application.Run(new MainForm(start));
        }
    }
}
