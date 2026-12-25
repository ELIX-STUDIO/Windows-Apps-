/* >nul 2>&1
@echo off
setlocal EnableExtensions DisableDelayedExpansion
cd /d "%~dp0"
set "SELF=%~f0"
set "APP=%LOCALAPPDATA%\PulseTask"
if not exist "%APP%" mkdir "%APP%"
if not exist "%APP%" goto folder_fail
set "WORK=%APP%\build-%RANDOM%-%RANDOM%"
mkdir "%WORK%" >nul 2>&1
if errorlevel 1 goto folder_fail
set "COMPILER=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "ARCH=x64"
if not exist "%COMPILER%" set "COMPILER=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" set "ARCH=x86"
if not exist "%COMPILER%" goto compiler_fail
echo Building PulseTask 2.5...
powershell -NoProfile -Command "$ErrorActionPreference='Stop'; $s=[IO.File]::ReadAllText($env:SELF); foreach($n in 'ICON','MANIFEST','CONFIG') { $m=[regex]::Match($s, '(?ms)^BEGIN_'+$n+'\r?\n([A-Za-z0-9+/=\r\n]+?)^END_'+$n+'\r?$'); if(-not $m.Success){throw ('Missing '+$n)}; $f=@{ICON='icon.ico';MANIFEST='app.manifest';CONFIG='PulseTask.exe.config'}[$n]; [IO.File]::WriteAllBytes((Join-Path $env:WORK $f),[Convert]::FromBase64String($m.Groups[1].Value)) }"
if errorlevel 1 goto build_fail
"%COMPILER%" /nologo /langversion:5 /codepage:65001 /optimize+ /target:winexe /platform:%ARCH% /win32icon:"%WORK%\icon.ico" /win32manifest:"%WORK%\app.manifest" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Data.dll /r:System.Xml.dll /r:System.ServiceProcess.dll /out:"%WORK%\PulseTask.exe" "%~f0"
if errorlevel 1 goto build_fail
if not exist "%WORK%\PulseTask.exe" goto build_fail
:replace
powershell -NoProfile -Command "$ErrorActionPreference='Stop'; $dst=Join-Path $env:APP 'PulseTask.exe'; $src=Join-Path $env:WORK 'PulseTask.exe'; if ([IO.File]::Exists($dst)) { $bak=Join-Path $env:WORK 'PulseTask.previous.exe'; [IO.File]::Replace($src,$dst,$bak,$true) } else { [IO.File]::Move($src,$dst) }"
if errorlevel 1 (
 echo.
 echo Could not replace the installed executable.
 echo If PulseTask is open, close it from the tray: right-click PulseTask, Exit.
 echo No running application was force-closed. The previous version is preserved.
 choice /c RC /n /m "Retry after exiting [R] or cancel [C]? "
 if errorlevel 2 goto cancelled
 goto replace
)
copy /y "%WORK%\PulseTask.exe.config" "%APP%\PulseTask.exe.config" >nul
if errorlevel 1 echo Warning: configuration could not be updated.
powershell -NoProfile -Command "$ErrorActionPreference='Stop'; $w=New-Object -ComObject WScript.Shell; foreach ($d in 'Desktop','Programs') { $f=[Environment]::GetFolderPath($d); if ($f -and (Test-Path -LiteralPath $f)) { $s=$w.CreateShortcut((Join-Path $f 'PulseTask.lnk')); $s.TargetPath=(Join-Path $env:APP 'PulseTask.exe'); $s.WorkingDirectory=$env:APP; $s.Save() } }"
rmdir /s /q "%WORK%" >nul 2>&1
echo PulseTask installed successfully.
start "" "%APP%\PulseTask.exe"
exit /b 0
:compiler_fail
echo .NET Framework 4.x compiler was not found. Install/enable .NET Framework 4.8 on Windows.
goto build_fail
:folder_fail
echo Cannot create the PulseTask application/build folder in LocalAppData.
pause
exit /b 1
:build_fail
echo INSTALL FAILED. Nothing was replaced; send a screenshot of the error.
if defined WORK if exist "%WORK%" rmdir /s /q "%WORK%" >nul 2>&1
pause
exit /b 1
:cancelled
if defined WORK if exist "%WORK%" rmdir /s /q "%WORK%" >nul 2>&1
echo Installation cancelled. Previous version preserved.
exit /b 2
BEGIN_ICON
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
END_ICON
BEGIN_MANIFEST
PD94bWwgdmVyc2lvbj0iMS4wIiBlbmNvZGluZz0idXRmLTgiPz4KPGFzc2VtYmx5IG1hbmlmZXN0
VmVyc2lvbj0iMS4wIiB4bWxucz0idXJuOnNjaGVtYXMtbWljcm9zb2Z0LWNvbTphc20udjEiPgog
PGFzc2VtYmx5SWRlbnRpdHkgdmVyc2lvbj0iMi41LjAuMCIgbmFtZT0iUHVsc2VUYXNrIiB0eXBl
PSJ3aW4zMiIvPgogPHRydXN0SW5mbyB4bWxucz0idXJuOnNjaGVtYXMtbWljcm9zb2Z0LWNvbTph
c20udjMiPjxzZWN1cml0eT48cmVxdWVzdGVkUHJpdmlsZWdlcz48cmVxdWVzdGVkRXhlY3V0aW9u
TGV2ZWwgbGV2ZWw9ImFzSW52b2tlciIgdWlBY2Nlc3M9ImZhbHNlIi8+PC9yZXF1ZXN0ZWRQcml2
aWxlZ2VzPjwvc2VjdXJpdHk+PC90cnVzdEluZm8+CiA8Y29tcGF0aWJpbGl0eSB4bWxucz0idXJu
OnNjaGVtYXMtbWljcm9zb2Z0LWNvbTpjb21wYXRpYmlsaXR5LnYxIj48YXBwbGljYXRpb24+PHN1
cHBvcnRlZE9TIElkPSJ7OGUwZjdhMTItYmZiMy00ZmU4LWI5YTUtNDhmZDUwYTE1YTlhfSIvPjwv
YXBwbGljYXRpb24+PC9jb21wYXRpYmlsaXR5PgogPGFwcGxpY2F0aW9uIHhtbG5zPSJ1cm46c2No
ZW1hcy1taWNyb3NvZnQtY29tOmFzbS52MyI+PHdpbmRvd3NTZXR0aW5ncz48ZHBpQXdhcmUgeG1s
bnM9Imh0dHA6Ly9zY2hlbWFzLm1pY3Jvc29mdC5jb20vU01JLzIwMDUvV2luZG93c1NldHRpbmdz
Ij50cnVlL3BtPC9kcGlBd2FyZT48ZHBpQXdhcmVuZXNzIHhtbG5zPSJodHRwOi8vc2NoZW1hcy5t
aWNyb3NvZnQuY29tL1NNSS8yMDE2L1dpbmRvd3NTZXR0aW5ncyI+UGVyTW9uaXRvclYyLFBlck1v
bml0b3I8L2RwaUF3YXJlbmVzcz48L3dpbmRvd3NTZXR0aW5ncz48L2FwcGxpY2F0aW9uPgo8L2Fz
c2VtYmx5Pgo=
END_MANIFEST
BEGIN_CONFIG
PD94bWwgdmVyc2lvbj0iMS4wIiBlbmNvZGluZz0idXRmLTgiID8+Cjxjb25maWd1cmF0aW9uPgog
IDxzdGFydHVwPjxzdXBwb3J0ZWRSdW50aW1lIHZlcnNpb249InY0LjAiIHNrdT0iLk5FVEZyYW1l
d29yayxWZXJzaW9uPXY0LjgiLz48L3N0YXJ0dXA+CiAgPHJ1bnRpbWU+CiAgICA8QXBwQ29udGV4
dFN3aXRjaE92ZXJyaWRlcyB2YWx1ZT0iU3dpdGNoLlN5c3RlbS5JTy5Vc2VMZWdhY3lQYXRoSGFu
ZGxpbmc9ZmFsc2U7U3dpdGNoLlN5c3RlbS5JTy5CbG9ja0xvbmdQYXRocz1mYWxzZSIvPgogIDwv
cnVudGltZT4KICA8U3lzdGVtLldpbmRvd3MuRm9ybXMuQXBwbGljYXRpb25Db25maWd1cmF0aW9u
U2VjdGlvbj4KICAgIDxhZGQga2V5PSJEcGlBd2FyZW5lc3MiIHZhbHVlPSJQZXJNb25pdG9yVjIi
Lz4KICA8L1N5c3RlbS5XaW5kb3dzLkZvcm1zLkFwcGxpY2F0aW9uQ29uZmlndXJhdGlvblNlY3Rp
b24+CjwvY29uZmlndXJhdGlvbj4K
END_CONFIG
*/
using Microsoft.Win32;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using System.Windows.Forms;
using System;

[assembly: AssemblyTitle("PulseTask")]
[assembly: AssemblyProduct("PulseTask")]
[assembly: AssemblyDescription("Windows task and performance monitor")]
[assembly: AssemblyVersion("2.5.0.0")]
[assembly: AssemblyFileVersion("2.5.0.0")]

class TaskMan : Form
{
    [StructLayout(LayoutKind.Sequential)]
    class MemStatus
    {
        public uint Length = (uint)Marshal.SizeOf(typeof(MemStatus));
        public uint Load;
        public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirt, AvailVirt, AvailExt;
    }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] MemStatus m);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr process, out long created, out long exited, out long kernel, out long user);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr process, int access, out IntPtr token);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process, int flags, System.Text.StringBuilder name, ref int size);
    [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr process, int cls, IntPtr[] info, int size, out int length);
    delegate bool WindowProc(IntPtr window, IntPtr param);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowProc proc, IntPtr param);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr window);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr window, out int pid);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr window, System.Text.StringBuilder text, int count);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, int command);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);

    // настоящее окно приложения: то, что видно на панели задач и в Alt+Tab
    static bool IsAppWindow(IntPtr window)
    {
        if (!IsWindowVisible(window) || GetWindowTextLength(window) == 0) return false;
        int style = GetWindowLong(window, -20);
        if ((style & 0x80) != 0) return false; // служебное окно
        if (GetWindow(window, 4) != IntPtr.Zero && (style & 0x40000) == 0) return false; // диалог другого окна
        int cloaked = 0;
        DwmGetWindowAttribute(window, 14, out cloaked, 4); // скрытые приложения из Store
        return cloaked == 0 && Title(window) != "Program Manager";
    }

    static string Title(IntPtr window)
    {
        var text = new System.Text.StringBuilder(512);
        GetWindowText(window, text, text.Capacity);
        return text.ToString();
    }

    static List<IntPtr> AppWindows()
    {
        var result = new List<IntPtr>();
        EnumWindows(delegate(IntPtr window, IntPtr param)
        {
            if (IsAppWindow(window)) result.Add(window);
            return true;
        }, IntPtr.Zero);
        return result;
    }

    static ListView MakeList(string first, int firstWidth, string second, int secondWidth)
    {
        var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false };
        list.Columns.Add(first, firstWidth);
        list.Columns.Add(second, secondWidth);
        return list;
    }

    sealed class AppRow {internal string[] Cells;internal AppWindowTarget Target;}
    sealed class ListLoad {internal bool Busy,ForcePending;internal string Query="";internal DateTime At;internal List<string[]> Rows;}
    static ListLoad ListState(ListView list)
    {
        var state=list.Tag as ListLoad;
        if(state==null){state=new ListLoad();list.Tag=state;}
        return state;
    }
    static bool ListLive(ListView list){return !list.IsDisposed&&!list.Disposing;}
    sealed class AppIdentity
    {internal string Name;internal ActionTarget Target;}
    static bool SameAppTarget(AppWindowTarget a,AppWindowTarget b)
    {
        if(a==null||b==null||a.Window!=b.Window)return false;
        if(a.Process==null||b.Process==null)return a.Process==b.Process;
        return a.Process.Id==b.Process.Id&&a.Process.Created==b.Process.Created;
    }
    static async void LoadApps(ListView list)
    {
        var state=ListState(list);if(state.Busy)return;state.Busy=true;
        try
        {
            var rows=await System.Threading.Tasks.Task.Run(delegate
            {
                var result=new List<AppRow>();
                var byPid=new Dictionary<int,AppIdentity>();
                foreach(IntPtr window in AppWindows())
                {
                    int pid;GetWindowThreadProcessId(window,out pid);
                    AppIdentity identity;
                    if(!byPid.TryGetValue(pid,out identity))
                    {
                        string name="";
                        try{using(var p=Process.GetProcessById(pid))name=p.ProcessName;}catch{}
                        identity=new AppIdentity{Name=name,Target=ReadTarget(pid,name)};
                        byPid[pid]=identity;
                    }
                    result.Add(new AppRow{Cells=new[]{Title(window),identity.Name,IsHungAppWindow(window)?"Не отвечает":"Работает"},
                        Target=new AppWindowTarget{Window=window,Process=identity.Target}});
                }
                return result;
            });
            if(!ListLive(list)||!list.Visible)return;
            if(Control.MouseButtons!=MouseButtons.None&&list.ClientRectangle.Contains(list.PointToClient(Cursor.Position)))return;
            bool same=list.Items.Count==rows.Count;
            if(same)for(int i=0;i<rows.Count;i++)
                if(!SameAppTarget(list.Items[i].Tag as AppWindowTarget,rows[i].Target)){same=false;break;}
            if(same)
            {
                // Leave selection, scroll and the native list structure alone.
                bool changed=false;
                for(int i=0;i<rows.Count&&!changed;i++)for(int j=0;j<rows[i].Cells.Length;j++)
                    if(!String.Equals(list.Items[i].SubItems[j].Text,rows[i].Cells[j],StringComparison.Ordinal)){changed=true;break;}
                if(!changed)return;
                list.BeginUpdate();
                try
                {
                    for(int i=0;i<rows.Count;i++)for(int j=0;j<rows[i].Cells.Length;j++)
                        if(!String.Equals(list.Items[i].SubItems[j].Text,rows[i].Cells[j],StringComparison.Ordinal))list.Items[i].SubItems[j].Text=rows[i].Cells[j];
                }
                finally{list.EndUpdate();}
                return;
            }
            var selected=list.SelectedItems.Count==1?list.SelectedItems[0].Tag as AppWindowTarget:null;
            list.BeginUpdate();
            try
            {
                list.Items.Clear();
                foreach(var row in rows)
                {
                    var item=new ListViewItem(row.Cells){Tag=row.Target};list.Items.Add(item);
                    if(SameAppTarget(selected,row.Target)&&selected!=null&&selected.Process!=null)item.Selected=true;
                }
            }
            finally{list.EndUpdate();}
        }
        catch(Exception ex){if(ListLive(list))list.AccessibleDescription="Не удалось обновить окна: "+ex.Message;}
        finally{state.Busy=false;}
    }
    static void AppWindowAction(ListView list,bool close)
    {
        if(list.SelectedItems.Count!=1)return;
        var window=list.SelectedItems[0].Tag as AppWindowTarget;
        if(window==null||window.Process==null)return;
        IntPtr handle=OpenVerifiedAction(window.Process,0,!close);
        if(handle==IntPtr.Zero){MessageBox.Show("Окно больше не подтверждено или защищено.");return;}
        try
        {
            int pid;GetWindowThreadProcessId(window.Window,out pid);
            if(pid!=window.Process.Id||!IsWindow(window.Window)||!SameIdentity(handle,window.Process))return;
            if(close)PostMessage(window.Window,0x0010,IntPtr.Zero,IntPtr.Zero);
            else{if(IsIconic(window.Window))ShowWindow(window.Window,9);SetForegroundWindow(window.Window);}
        }
        finally{CloseHandle(handle);}
    }

    // фоновые программы пользователя без открытых окон; процессы Windows исключены
    static List<Leftover> CollectLeftovers()
    {
        var withWindow = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var windows = AppWindows();
        foreach (IntPtr window in windows)
        {
            int pid;
            GetWindowThreadProcessId(window, out pid);
            try { using (var p = Process.GetProcessById(pid)) withWindow.Add(p.ProcessName); }
            catch (Exception) { }
        }
        string me;
        using (var current = System.Security.Principal.WindowsIdentity.GetCurrent()) me = current.Name;
        string system = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
        var found = new Dictionary<string, Leftover>(StringComparer.OrdinalIgnoreCase);
        using (var self = Process.GetCurrentProcess())
            foreach (var p in Process.GetProcesses())
                using (p)
                {
                    try
                    {
                        if (p.Id == self.Id || p.SessionId != self.SessionId || withWindow.Contains(p.ProcessName)) continue;
                        Info info = ReadInfo(p.Id);
                        // процессы Windows и чужих пользователей не показываем
                        if (info.User != me || info.Created<=0 || info.Path == null || info.Path.StartsWith(system,StringComparison.OrdinalIgnoreCase) || IsActionNameProtected(p.ProcessName)) continue;
                        Leftover item;
                        if (!found.TryGetValue(p.ProcessName, out item)) found[p.ProcessName] = item = new Leftover { Name=p.ProcessName,About=info.About };
                        item.Targets.Add(new ActionTarget{Id=p.Id,Created=info.Created,Name=p.ProcessName,Type="Фоновый",User=info.User,ParentId=info.Parent});
                        item.Count++;
                        item.Memory += p.WorkingSet64 / 1048576.0;
                    }
                    catch (InvalidOperationException) { }
                }
        var names = new List<string>(found.Keys);
        names.Sort(delegate(string x, string y) { return found[y].Memory.CompareTo(found[x].Memory); });
        var result=new List<Leftover>();
        foreach(string name in names)result.Add(found[name]);
        return result;
    }

    static async void LoadLeftovers(ListView list)
    {
        var state=ListState(list);if(state.Busy)return;state.Busy=true;
        try
        {
            var groups=await System.Threading.Tasks.Task.Run(delegate{return CollectLeftovers();});
            if(!ListLive(list)||!list.Visible)return;
            list.BeginUpdate();
            try
            {
                list.Items.Clear();
                foreach(var item in groups)
                    list.Items.Add(new ListViewItem(new[]{item.Name,item.About.Length==0?"Без описания":item.About,item.Count.ToString(),item.Memory.ToString("0")+" МБ"}){Tag=item});
            }
            finally{list.EndUpdate();}
        }
        catch(Exception ex){if(ListLive(list))list.AccessibleDescription="Ошибка обновления: "+ex.Message;}
        finally{state.Busy=false;}
    }

    class Leftover { public string Name,About;public int Count;public double Memory;public readonly List<ActionTarget> Targets=new List<ActionTarget>(); }

    // мини-окно с предупреждением перед закрытием
    bool ConfirmClose(ListView list)
    {
        var names = new List<string>();
        foreach (ListViewItem item in list.CheckedItems) {var group=item.Tag as Leftover;if(group!=null)names.Add(group.Name+" ("+group.Targets.Count+")");}
        using (var window = new Form { Text = "Внимание", Size = new Size(460, 320), FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false })
        {
            var warning = new Label { Dock = DockStyle.Top, Height = 70, Padding = new Padding(12),
                Text = "Несохранённые данные могут быть потеряны! Загрузки, синхронизация и уведомления этих программ прервутся." };
            var chosen = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                Text = string.Join(Environment.NewLine, names.ToArray()) };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
            var cancel = new Button { Text = "Отмена", AutoSize = true, DialogResult = DialogResult.Cancel };
            var ok = new Button { Text = "Всё равно закрыть", AutoSize = true, DialogResult = DialogResult.OK };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            window.Controls.Add(chosen);
            window.Controls.Add(warning);
            window.Controls.Add(buttons);
            window.AcceptButton = cancel;
            window.CancelButton = cancel;
            Paint_(window);
            warning.ForeColor = Color.FromArgb(159, 87, 13);
            return window.ShowDialog(this) == DialogResult.OK;
        }
    }

    void CloseLeftovers(ListView list)
    {
        if(actionBusy)return;
        if(list.CheckedItems.Count==0){MessageBox.Show(this,"Отметьте галочками, что закрыть.");return;}
        var targets=new List<ActionTarget>();
        foreach(ListViewItem item in list.CheckedItems)
        {
            var group=item.Tag as Leftover;
            if(group!=null)targets.AddRange(group.Targets);
        }
        if(targets.Count==0||!ConfirmClose(list))return;
        // Do not terminate a process that gained a visible window since
        // the snapshot. Never discover additional targets by name.
        var open=new HashSet<int>();
        foreach(IntPtr window in AppWindows()){int pid;GetWindowThreadProcessId(window,out pid);open.Add(pid);}
        targets.RemoveAll(delegate(ActionTarget t){return open.Contains(t.Id);});
        TerminateTargets(targets,"Фоновые программы",delegate{if(ListLive(list))LoadLeftovers(list);},true);
    }

    class Info
    {
        public string User="нет доступа",About="",Path,Name;
        public int Parent,Session,Pid;
        public long Created,PendingOrder;
    }
    class CpuMark { public long Created, Cpu, Tick; }
    readonly Dictionary<int, Info> infos = new Dictionary<int, Info>();
    readonly ComboBox kind = new ComboBox();

    static Info ReadInfo(int pid)
    {
        var info = new Info();
        IntPtr process = OpenProcess(0x1000, false, pid);
        if (process == IntPtr.Zero) return info;
        try
        {
            long born,exited,kernel,user;
            if(!GetProcessTimes(process,out born,out exited,out kernel,out user)||exited!=0)return info;
            info=ReadInfo(process);info.Created=born;return info;
        }
        finally { CloseHandle(process); }
    }

    sealed class DescriptionEntry { public string Value; public long Expires; }
    static readonly object descriptionGate=new object();
    static readonly Dictionary<string,DescriptionEntry> descriptions=new Dictionary<string,DescriptionEntry>(StringComparer.OrdinalIgnoreCase);
    static string Description(string path)
    {
        long now=Stopwatch.GetTimestamp();
        lock(descriptionGate)
        {
            DescriptionEntry cached;
            if(descriptions.TryGetValue(path,out cached)&&cached.Expires>now)return cached.Value;
        }
        string value="";
        try{value=FileVersionInfo.GetVersionInfo(path).FileDescription??"";}catch(Exception){}
        lock(descriptionGate)
        {
            // Keep a small bounded cache shared by instances of one program,
            // without blocking the lock during disk version-resource reads.
            if(descriptions.Count>=512&&!descriptions.ContainsKey(path))
            {
                string oldest=null;long until=Int64.MaxValue;
                foreach(var pair in descriptions)if(pair.Value.Expires<until){oldest=pair.Key;until=pair.Value.Expires;}
                if(oldest!=null)descriptions.Remove(oldest);
            }
            descriptions[path]=new DescriptionEntry{Value=value,Expires=now+300L*Stopwatch.Frequency};
        }
        return value;
    }
    static Info ReadInfo(IntPtr process)
    {
        var info = new Info();
        {
            var path = new System.Text.StringBuilder(1024);
            int size = path.Capacity, length;
            if (QueryFullProcessImageName(process, 0, path, ref size)) info.Path = path.ToString();
            var basic = new IntPtr[6];
            if (NtQueryInformationProcess(process, 0, basic, IntPtr.Size * 6, out length) == 0) info.Parent = basic[5].ToInt32();
            IntPtr token;
            if (OpenProcessToken(process, 8, out token))
            {
                try { using (var user = new System.Security.Principal.WindowsIdentity(token)) info.User = user.Name; }
                catch (Exception) { }
                finally { CloseHandle(token); }
            }
            if(info.Path!=null)info.About=Description(info.Path);
        }
        return info;
    }

    // pid -> true, если окно программы зависло
    static Dictionary<int, bool> Windows()
    {
        var result = new Dictionary<int, bool>();
        EnumWindows(delegate(IntPtr window, IntPtr param)
        {
            if (IsAppWindow(window))
            {
                int pid;
                GetWindowThreadProcessId(window, out pid);
                bool hung;
                result.TryGetValue(pid, out hung);
                result[pid] = hung || IsHungAppWindow(window);
            }
            return true;
        }, IntPtr.Zero);
        return result;
    }

    static readonly string WindowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
    static readonly HashSet<string> systemNames=new HashSet<string>(
        new[]{"idle","system","registry","smss","csrss","wininit","winlogon","services","lsass","svchost","dwm","explorer","fontdrvhost","applicationframehost"},
        StringComparer.OrdinalIgnoreCase);
    static string TypeOf(string name, int session, int pid, Info info, Dictionary<int, bool> windows)
    {
        if (session == 0 || systemNames.Contains(name)) return "Windows";
        // The window snapshot already proves that an application is
        // visible/hung. Its owner/path may still be pending; the action guard
        // separately protects any unverified metadata and grouping.
        bool hung;
        if(windows.TryGetValue(pid,out hung))return hung?"Не отвечает":"Приложение";
        if(info.PendingOrder!=0)return "Уточняется";
        if (info.Path == null || info.Path.StartsWith(WindowsFolder, StringComparison.OrdinalIgnoreCase)) return "Windows";
        return "Фоновый";
    }

    // Never act on a PID alone. A process ID can be reused while a
    // confirmation dialog is open; the native creation time must match.
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool TerminateProcess(IntPtr process,uint exitCode);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetPriorityClass(IntPtr process,uint priorityClass);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool IsProcessCritical(IntPtr process,[MarshalAs(UnmanagedType.Bool)]out bool critical);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool ProcessIdToSessionId(uint pid,out uint session);
    [DllImport("user32.dll")]
    static extern bool IsWindow(IntPtr window);

    sealed class ActionTarget
    {
        internal int Id,ParentId;
        internal long Created;
        internal string Name,Type,User;
    }
    sealed class AppWindowTarget
    {
        internal IntPtr Window;
        internal ActionTarget Process;
    }
    readonly Dictionary<int,ActionTarget> actionSnapshot=new Dictionary<int,ActionTarget>();
    bool actionBusy;
    static readonly int SelfPid=CurrentPid();
    static int CurrentPid(){using(var p=Process.GetCurrentProcess())return p.Id;}
    static string CurrentUser()
    {using(var identity=System.Security.Principal.WindowsIdentity.GetCurrent())return identity.Name;}
    static readonly string[] ProtectedNames={"idle","system","registry","smss","csrss","wininit","winlogon","services",
        "lsass","svchost","dwm","explorer","fontdrvhost","applicationframehost","audiodg","msmpeng","securityhealthservice",
        "securityhealthsystray","secure system","sihost","taskhostw","winlogon","logonui","pulsetask"};

    static bool IsActionNameProtected(string name)
    {
        if(String.IsNullOrWhiteSpace(name))return true;
        foreach(string x in ProtectedNames)if(String.Equals(x,name,StringComparison.OrdinalIgnoreCase))return true;
        return false;
    }
    void CaptureActionSnapshot(List<Snap> snaps)
    {
        actionSnapshot.Clear();
        foreach(var snap in snaps)
            actionSnapshot[snap.Id]=new ActionTarget{Id=snap.Id,Created=snap.Created,Name=snap.Name,Type=snap.Type,User=snap.User,ParentId=snap.ParentId};
    }
    static ActionTarget ReadTarget(int pid,string name)
    {
        IntPtr handle=OpenProcess(0x1000,false,pid);
        if(handle==IntPtr.Zero)return null;
        try
        {
            long born,exited,kernel,user;
            if(!GetProcessTimes(handle,out born,out exited,out kernel,out user)||born<=0||exited!=0)return null;
            var path=new System.Text.StringBuilder(1024);int size=path.Capacity;
            if(!QueryFullProcessImageName(handle,0,path,ref size))return null;
            string actual=Path.GetFileNameWithoutExtension(path.ToString());
            if(!String.Equals(name,actual,StringComparison.OrdinalIgnoreCase))return null;
            return new ActionTarget{Id=pid,Created=born,Name=actual};
        }
        finally{CloseHandle(handle);}
    }
    static bool SameIdentity(IntPtr handle,ActionTarget target)
    {
        long born,exited,kernel,user;
        return target!=null&&target.Created>0&&handle!=IntPtr.Zero&&
            GetProcessTimes(handle,out born,out exited,out kernel,out user)&&born==target.Created&&exited==0;
    }
    ActionTarget SelectedTarget()
    {
        ActionTarget target;long born;
        int id=SelectedPid();
        if(id<=0||!actionSnapshot.TryGetValue(id,out target)||!iconBirths.TryGetValue(id,out born)||
           born!=target.Created||born<=0)return null;
        return target;
    }
    static bool SnapshotCanAct(ActionTarget target)
    {return target!=null&&target.Id>4&&target.Id!=SelfPid&&target.Created>0&&target.Type!="Windows"&&target.Type!="Уточняется"&&target.User!="Уточняется"&&!IsActionNameProtected(target.Name);}
    // Open query/operation rights once, verify against THAT handle and
    // return it; termination/priority writes use the very same handle.
    static IntPtr OpenVerifiedAction(ActionTarget target,int access,bool allowReadOnly)
    {
        if(target==null||target.Created<=0||target.Id<=0||(!allowReadOnly&&!SnapshotCanAct(target)))return IntPtr.Zero;
        IntPtr handle=OpenProcess(access|0x1000,false,target.Id);
        if(handle==IntPtr.Zero)return IntPtr.Zero;
        bool keep=false;
        try
        {
            if(!SameIdentity(handle,target))return IntPtr.Zero;
            if(!allowReadOnly)
            {
                uint session;bool critical;
                if(!ProcessIdToSessionId((uint)target.Id,out session)||session==0||
                   !IsProcessCritical(handle,out critical)||critical)return IntPtr.Zero;
                var path=new System.Text.StringBuilder(1024);int size=path.Capacity;
                if(!QueryFullProcessImageName(handle,0,path,ref size))return IntPtr.Zero;
                string executable=path.ToString();
                if(executable.StartsWith(WindowsFolder,StringComparison.OrdinalIgnoreCase)||
                   IsActionNameProtected(Path.GetFileNameWithoutExtension(executable))||
                   !String.Equals(target.Name,Path.GetFileNameWithoutExtension(executable),StringComparison.OrdinalIgnoreCase))return IntPtr.Zero;
                IntPtr token;
                if(!OpenProcessToken(handle,8,out token))return IntPtr.Zero;
                try
                {
                    using(var identity=new System.Security.Principal.WindowsIdentity(token))
                        if(!String.Equals(identity.Name,CurrentUser(),StringComparison.OrdinalIgnoreCase))return IntPtr.Zero;
                }
                finally{CloseHandle(token);}
                if(!SameIdentity(handle,target))return IntPtr.Zero;
            }
            keep=true;return handle;
        }
        catch{return IntPtr.Zero;}
        finally{if(!keep)CloseHandle(handle);}
    }
    bool IsProtected()
    {
        if(actionBusy)return true;
        if(SelectedPid()<0){MessageBox.Show(this,"Сначала выберите процесс в списке.","Выбор процесса");return true;}
        var target=SelectedTarget();
        if(SnapshotCanAct(target))return false;
        MessageBox.Show(this,"Процесс Windows, защищённый, завершившийся или не подтверждённый. Действие не выполнено.","Защита",
            MessageBoxButtons.OK,MessageBoxIcon.Information);
        return true;
    }
    static List<ActionTarget> TreeTargets(ActionTarget root,IEnumerable<ActionTarget> candidates)
    {
        var byParent=new Dictionary<int,List<ActionTarget>>();
        foreach(var item in candidates)
        {
            List<ActionTarget> children;
            if(!byParent.TryGetValue(item.ParentId,out children))byParent[item.ParentId]=children=new List<ActionTarget>();
            children.Add(item);
        }
        var seen=new HashSet<int>();var ordered=new List<ActionTarget>();
        var queue=new Queue<ActionTarget>();
        if(SnapshotCanAct(root)){queue.Enqueue(root);seen.Add(root.Id);}
        while(queue.Count>0)
        {
            var parent=queue.Dequeue();ordered.Add(parent);List<ActionTarget> children;
            if(!byParent.TryGetValue(parent.Id,out children))continue;
            foreach(var child in children)
                if(child.Created>=parent.Created&&SnapshotCanAct(child)&&seen.Add(child.Id))queue.Enqueue(child);
        }
        ordered.Reverse();return ordered;
    }
    async void TerminateTargets(List<ActionTarget> targets,string title,Action after=null,bool backgroundOnly=false)
    {
        if(actionBusy||targets==null||targets.Count==0)return;
        actionBusy=true;
        try
        {
            int[] counts=await System.Threading.Tasks.Task.Run(delegate
            {
                int done=0,skipped=0;
                foreach(var target in targets)
                {
                    IntPtr handle=OpenVerifiedAction(target,1,false);
                    if(handle==IntPtr.Zero){skipped++;continue;}
                    try
                    {
                        if(backgroundOnly)
                        {
                            bool visible=false;
                            foreach(IntPtr window in AppWindows()){int pid;GetWindowThreadProcessId(window,out pid);if(pid==target.Id){visible=true;break;}}
                            if(visible){skipped++;continue;}
                        }
                        if(TerminateProcess(handle,1))done++;else skipped++;
                    }
                    finally{CloseHandle(handle);}
                }
                return new[]{done,skipped};
            });
            if(!IsDisposed&&!Disposing)
            {
                MessageBox.Show(this,"Завершено: "+counts[0]+". Пропущено (изменились, защищены или нет доступа): "+counts[1]+".",title);
                RefreshList();if(after!=null)after();
            }
        }
        catch(Exception ex){if(!IsDisposed&&!Disposing)MessageBox.Show(this,ex.Message,title);}
        finally{actionBusy=false;}
    }

    readonly DataTable table = new DataTable();
    readonly BindingSource processBinding=new BindingSource();
    readonly HistoryView recorder = new HistoryView();
    NotifyIcon tray;
    bool exiting;
    int highLoad;
    DateTime lastAlert;
    readonly CheckBox grouping = new CheckBox();
    bool keepInTray=LoadTrayPreference();
    Dictionary<int, List<int>> members = new Dictionary<int, List<int>>();
    Form widget;
    Label widgetText;
    class Growth { public double Start, Previous; public DateTime Since; public string Name; public long Created; }
    readonly Dictionary<int, Growth> growth = new Dictionary<int, Growth>();
    readonly DataGridView grid = new DataGridView();
    readonly TextBox search = new TextBox();
    readonly ToolStripStatusLabel status = new ToolStripStatusLabel();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly Dictionary<int, CpuMark> lastCpu = new Dictionary<int, CpuMark>();
    readonly Stopwatch watch = Stopwatch.StartNew();
    readonly Dictionary<int, long> unavailableUntil = new Dictionary<int, long>();
    // The sampler is single-flight. Only this flag crosses the worker/UI boundary.
    volatile bool HasPendingMetadata;
    bool metadataFirstSnapshot=true;
    long nextMetadataOrder;
    readonly List<Info> pendingMetadata=new List<Info>();
    readonly Dictionary<int, long> iconBirths = new Dictionary<int, long>();
    long lastIdle, lastTotal;
    bool cpuBaseline;
    readonly List<float> cpuHistory = new List<float>();
    readonly List<float> ramHistory = new List<float>();
    Panel cpuGraph, ramGraph, cards;
    string cpuText = "—", ramText = "—", countText = "—", netText = "—";
    bool cpuSampleValid,ramSampleValid;
    readonly Dictionary<int, Image> icons = new Dictionary<int, Image>();
    readonly Dictionary<int,string> iconPaths=new Dictionary<int,string>();
    readonly Dictionary<int,long> iconPending=new Dictionary<int,long>();
    readonly Dictionary<int,long> iconFailed=new Dictionary<int,long>();
    Image fallbackIcon;
    int iconJobs;
    volatile bool iconClosing;
    struct TrafficMark{internal long Received,Sent,Tick;}
    Dictionary<string,TrafficMark> previousTraffic=new Dictionary<string,TrafficMark>(StringComparer.Ordinal);
    Dictionary<string,TrafficMark> nextTraffic=new Dictionary<string,TrafficMark>(StringComparer.Ordinal);
    long nextAdapterRefresh;

    static readonly Color Back = Color.FromArgb(245, 247, 251);
    static readonly Color Card = Color.White;
    static readonly Color Border = Color.FromArgb(221, 227, 236);
    static readonly Color Muted = Color.FromArgb(91, 105, 126);
    static Color Accent = Color.FromArgb(37, 103, 213);
    static readonly Color Fore = Color.FromArgb(28, 42, 64);
    static readonly Color CpuColor = Color.FromArgb(37, 103, 213);
    static readonly Color RamColor = Color.FromArgb(117, 77, 193);

    static Color Blend(Color a, Color b, float t)
    {
        return Color.FromArgb((int)(a.R + (b.R-a.R)*t), (int)(a.G + (b.G-a.G)*t), (int)(a.B + (b.B-a.B)*t));
    }

    static Color SelectionColor() { return Blend(Color.White, Accent, .15f); }

    static GraphicsPath RoundRect(Rectangle r, int radius)
    {
        int d = Math.Max(1, Math.Min(radius*2, Math.Min(r.Width,r.Height)));
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right-d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right-d, r.Bottom-d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom-d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int on = 0;
        try { DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch (Exception) { }
        RegisterHotKey(Handle, 1, 0x0001 | 0x0002, (int)Keys.K); // Ctrl+Alt+K
    }

    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, int modifiers, int key);

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (IsHandleCreated) UnregisterHotKey(Handle, 1);
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312) // горячая клавиша: показать окно поверх всего
        {
            Show();
            WindowState = FormWindowState.Normal;
            bool was = TopMost;
            TopMost = true;
            Activate();
            TopMost = was;
        }
        base.WndProc(ref m);
    }

    static void Paint_(Control c)
    {
        if(c is PulseResources||c is PulseProcessTree||c is PulseWatchPanel)return;
        c.ForeColor = Fore;
        if (c is TextBox)
        {
            c.BackColor = Card;
            ((TextBox)c).BorderStyle = BorderStyle.FixedSingle;
        }
        else if (c is ComboBox)
        {
            var box = (ComboBox)c;
            box.BackColor = Card;
            box.FlatStyle = FlatStyle.Flat;
            if (box.DropDownStyle == ComboBoxStyle.DropDownList)
            {
                box.DrawMode = DrawMode.OwnerDrawFixed;
                box.ItemHeight = Math.Max(20, box.Font.Height + 6);
                box.DrawItem += delegate(object sender, DrawItemEventArgs e)
                {
                    if (e.Index < 0) return;
                    bool selected = (e.State & DrawItemState.Selected) != 0;
                    using (var brush = new SolidBrush(selected ? SelectionColor() : Card))
                        e.Graphics.FillRectangle(brush, e.Bounds);
                    var r = Rectangle.Inflate(e.Bounds, -5, 0);
                    TextRenderer.DrawText(e.Graphics, box.GetItemText(box.Items[e.Index]), box.Font, r, Fore,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    e.DrawFocusRectangle();
                };
            }
        }
        else if (c is Button)
        {
            var b = (Button)c;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Border;
            b.FlatAppearance.MouseOverBackColor = Blend(Card, Accent, .14f);
            b.FlatAppearance.MouseDownBackColor = SelectionColor();
            b.BackColor = Card;
            b.Padding = new Padding(10, 2, 10, 2);
            b.MinimumSize = new Size(0, 32);
            b.AccessibleName = b.Text;
            b.Cursor = Cursors.Hand;
            if (b.Text == "Завершить процесс" || b.Text == "Завершить" || b.Text == "Закрыть отмеченные" || b.Text == "Остановить")
            {
                b.ForeColor = Color.FromArgb(167, 36, 46);
                b.FlatAppearance.BorderColor = Color.FromArgb(239, 196, 202);
            }
        }
        else if (!(c is DataGridView) && !(c is ListView))
            c.BackColor = c.Name == "pulseSurface" || c is TabPage ? Card : Back;
        foreach (Control child in c.Controls) Paint_(child);
    }

    static void MarkNavigation(List<Button> buttons, int selected)
    {
        for (int i = 0; i < buttons.Count; i++)
        {
            Button b = buttons[i];
            bool on = i == selected;
            var navigation = b as NavigationButton;
            if (navigation != null && navigation.Active != on) { navigation.Active = on; navigation.Invalidate(); }
            Color fill=on?SelectionColor():Back, ink=on?Fore:Muted;
            if(b.BackColor!=fill)b.BackColor=fill;
            if(b.ForeColor!=ink)b.ForeColor=ink;
            if(b.FlatAppearance.BorderColor!=Back)b.FlatAppearance.BorderColor=Back;
            string stateText=on?"Выбранный раздел":"";
            if(b.AccessibleDescription!=stateText)b.AccessibleDescription=stateText;
        }
    }

    int UiPixels(int value)
    {
        using (var g = CreateGraphics()) return Math.Max(1, (int)Math.Round(value * g.DpiX / 96f));
    }

    sealed class NavigationButton : Button
    {
        readonly int kind;
        bool hover, down;
        public bool Active;
        public NavigationButton(int kind)
        {
            this.kind = kind;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (SystemInformation.HighContrast) { base.OnPaint(e); return; }
            Graphics g = e.Graphics;
            float scale = g.DpiX / 96f;
            int pad = Math.Max(1, (int)(12*scale)), icon = Math.Max(16, (int)(18*scale));
            g.Clear(Back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(1, 1, Math.Max(1, Width-2), Math.Max(1, Height-2));
            Color fill = Active || down ? SelectionColor() : hover ? Blend(Back, Accent, .07f) : Back;
            using (var path = RoundRect(rect, (int)(8 * scale)))
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);
            if (Active)
                using (var brush = new SolidBrush(Color.FromArgb(37, 103, 213)))
                    g.FillRectangle(brush, 2, Height/4, Math.Max(2, (int)(3*scale)), Height/2);
            var state = g.Save();
            g.TranslateTransform(pad, (Height-icon)/2);
            g.ScaleTransform(icon/20f, icon/20f);
            using (var pen = new Pen(Active ? Color.FromArgb(37, 103, 213) : Muted, 1.7f))
            {
                pen.StartCap = pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                if (kind == 0) { for (int i=0;i<3;i++) { g.DrawRectangle(pen,2,2+i*6,3,3); g.DrawLine(pen,8,3+i*6,18,3+i*6); } }
                else if (kind == 1) { g.DrawRectangle(pen,2,3,16,11); g.DrawLine(pen,7,17,13,17); g.DrawLine(pen,10,14,10,17); }
                else if (kind == 2) { g.DrawEllipse(pen,2,2,16,16); g.DrawLines(pen,new [] {new Point(6,10),new Point(9,13),new Point(15,7)}); }
                else if (kind == 3) { g.DrawEllipse(pen,2,2,16,16); g.DrawLines(pen,new [] {new Point(10,5),new Point(10,10),new Point(14,12)}); }
                else if (kind == 4) { g.DrawLines(pen,new [] {new Point(1,18),new Point(1,2)}); g.DrawLine(pen,1,18,19,18); g.DrawLines(pen,new [] {new Point(3,14),new Point(7,8),new Point(11,12),new Point(17,3)}); }
                else if (kind == 5) { g.DrawEllipse(pen,3,3,14,14); g.DrawLine(pen,10,1,10,9); }
                else if (kind == 6) { g.DrawEllipse(pen,2,2,16,16); g.DrawLine(pen,10,8,10,14); g.DrawLine(pen,10,5,10,5); }
                else if(kind==8){g.DrawEllipse(pen,3,2,14,5);g.DrawLine(pen,3,5,3,15);g.DrawLine(pen,17,5,17,15);g.DrawArc(pen,3,7,14,5,0,180);g.DrawArc(pen,3,12,14,5,0,180);}
                else if(kind==9){g.DrawRectangle(pen,8,2,4,4);g.DrawLine(pen,10,6,10,10);g.DrawLine(pen,4,10,16,10);g.DrawLine(pen,4,10,4,13);g.DrawLine(pen,16,10,16,13);g.DrawRectangle(pen,2,13,4,4);g.DrawRectangle(pen,14,13,4,4);}
                else if(kind==10){g.DrawArc(pen,5,3,10,10,180,180);g.DrawLines(pen,new[]{new Point(5,8),new Point(4,13),new Point(2,14),new Point(18,14),new Point(16,13),new Point(15,8)});g.DrawArc(pen,8,14,4,4,0,180);}
                else { g.DrawRectangle(pen,3,3,14,14); for (int i=0;i<3;i++) g.DrawLine(pen,6,6+i*4,14,6+i*4); }
            }
            g.Restore(state);
            int left = pad + icon + Math.Max(6,(int)(8*scale));
            TextRenderer.DrawText(g, Text, Font, new Rectangle(left,0,Math.Max(1,Width-left-pad/2), Height), Fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(rect,-3,-3), Fore, fill);
        }
    }

    void StyleGrid()
    {
        grid.BackgroundColor = Card;
        grid.BorderStyle = BorderStyle.None;
        grid.GridColor = Border;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersHeight = 40;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Back;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9f);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Fore;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Card;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(5, 0, 4, 0);
        grid.DefaultCellStyle.BackColor = Card;
        grid.DefaultCellStyle.ForeColor = Fore;
        grid.DefaultCellStyle.SelectionBackColor = SelectionColor();
        grid.DefaultCellStyle.SelectionForeColor = Fore;
        grid.DefaultCellStyle.Padding = new Padding(5, 0, 3, 0);
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
        grid.RowTemplate.Height = 34;
        grid.DefaultCellStyle.NullValue = "";
        grid.ShowCellToolTips = true;
    }

    TaskMan()
    {
        Font = new Font("Segoe UI", 9.5f);
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;
        StyleGrid();
        Text = "PulseTask 2.5 — диспетчер задач";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
        Rectangle work = Screen.PrimaryScreen.WorkingArea;
        MinimumSize = new Size(Math.Min(900, work.Width), Math.Min(560, work.Height));
        Size = new Size(Math.Min(1200, work.Width), Math.Min(760, work.Height));
        StartPosition = FormStartPosition.CenterScreen;

        table.Columns.Add("PID", typeof(int));
        table.Columns.Add("Имя", typeof(string));
        table.Columns.Add("ЦП %", typeof(double));
        table.Columns.Add("Память МБ", typeof(double));
        table.Columns.Add("Потоки", typeof(int));
        foreach (var column in new[] { "Описание", "Тип", "Пользователь", "Запустил" })
            table.Columns.Add(column, typeof(string));
        table.Columns.Add("Копий", typeof(int));
        table.Columns.Add("Порядок", typeof(int));
        table.PrimaryKey = new[] { table.Columns["PID"] };

        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.RowHeadersVisible = false;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(grid, true, null);
        processBinding.DataSource=table;
        grid.DataSource=processBinding;

        // One adaptive toolbar. Secondary controls are grouped in a keyboard-accessible menu.
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(5, 4, 5, 4), WrapContents = true, Name = "pulseSurface" };
        var tips = new ToolTip { InitialDelay=350, ReshowDelay=100, AutoPopDelay=7000, ShowAlways=true };
        search.Width = 164;
        search.AccessibleName = "Поиск по имени, PID или пользователю";
        search.Margin = new Padding(3, 7, 3, 3);
        search.HandleCreated += delegate { SetSearchCue(search); };
        search.TextChanged += delegate { ApplyFilter(); };
        tips.SetToolTip(search,"Поиск по имени, пользователю или PID (Ctrl+F). Например: pid:123. Escape — очистить.");
        top.Controls.Add(search);
        kind.DropDownStyle = ComboBoxStyle.DropDownList;
        kind.FlatStyle = FlatStyle.Flat;
        kind.Width = 136;
        kind.AccessibleName = "Категория процессов";
        kind.Margin = new Padding(3, 6, 3, 3);
        kind.Items.AddRange(new object[] { "Все процессы", "Приложения", "Фоновые", "Windows" });
        kind.SelectedIndex = 0;
        kind.SelectedIndexChanged += delegate { ApplyFilter(); };
        top.Controls.Add(kind);
        grouping.Text = "Объединять одинаковые процессы";
        grouping.Checked = true;
        grouping.CheckedChanged += delegate { RefreshList(); };

        Func<string,string,Action,Button> command = delegate(string text,string help,Action action)
        {
            var button = new Button { Text=text, AccessibleName=help, AutoSize=true, AutoSizeMode=AutoSizeMode.GrowAndShrink, Margin=new Padding(3), MinimumSize=new Size(0,32) };
            button.Click += delegate { action(); };
            top.Controls.Add(button);
            tips.SetToolTip(button,help);
            return button;
        };
        var details = command("Подробнее","Инспектор выбранного процесса (двойной щелчок по строке)",ShowDetails);
        var ending = command("Завершить","Завершить выбранный процесс с подтверждением",KillSelected);
        command("Обновить","Обновить список процессов (F5)",RefreshList);
        Button pause = null;
        pause=command("Пауза","Приостановить или продолжить автоматическое обновление",delegate
        {
            monitoringRequested=!monitoringRequested;
            timer.Enabled=startupReady&&monitoringRequested;
            pause.Text=monitoringRequested?"Пауза":"Продолжить";
            pause.AccessibleName=monitoringRequested?"Приостановить обновление":"Продолжить обновление";
            RefreshMetadataTimer();RefreshGraphAnimation();
            if(monitoringRequested&&startupReady)AutoRefresh();
            else if(!monitoringRequested)status.Text="Автоматическое обновление приостановлено • F5: обновить";
        });

        var columnMenu = new ContextMenuStrip { BackColor=Card, ForeColor=Fore, ShowCheckMargin=true, ShowImageMargin=false };
        Button columns=null;
        columns = command("Столбцы ▾","Выбрать дополнительные столбцы таблицы",delegate
        {
            FillColumnMenu(columnMenu);
            columnMenu.Show(columns,new Point(0,columns.Height));
        });
        var more = new ContextMenuStrip { BackColor=Card, ForeColor=Fore, ShowCheckMargin=true, ShowImageMargin=false };
        more.Items.Add("Запустить программу…",null,delegate { RunProgram(); });
        more.Items.Add("Открыть папку процесса",null,delegate { OpenFolder(); });
        more.Items.Add("Открыть в Pulse Explorer",null,delegate { OpenPulseFolder(); });
        more.Items.Add("Наблюдать процесс (PID)…",null,delegate{WatchProcess(ToolRowFromSelection());});
        more.Items.Add(new ToolStripSeparator());
        more.Items.Add("Экспорт CSV…",null,delegate { ExportCsv(); });
        more.Items.Add("Что тормозит сейчас?",null,delegate { Diagnose(); });
        more.Items.Add("Игровой режим",null,delegate { GameMode(); });
        more.Items.Add("Мини-виджет",null,delegate { ToggleWidget(); });
        more.Items.Add(new ToolStripSeparator());
        var groupMenu = new ToolStripMenuItem("Объединять одинаковые процессы") { CheckOnClick=true, Checked=grouping.Checked };
        groupMenu.CheckedChanged += delegate { grouping.Checked=groupMenu.Checked; };
        more.Items.Add(groupMenu);
        var onTop = new ToolStripMenuItem("Поверх всех окон") { CheckOnClick=true, Checked=TopMost };
        onTop.CheckedChanged += delegate { TopMost=onTop.Checked; };
        more.Items.Add(onTop);
        var trayMode = new ToolStripMenuItem("Работать в трее") { CheckOnClick=true, Checked=keepInTray, ToolTipText="Оставлять диспетчер запущенным при закрытии и сворачивании." };
        trayMode.CheckedChanged += delegate { keepInTray=trayMode.Checked; };
        more.Items.Add(trayMode);
        var speed = new ToolStripMenuItem("Частота обновления");
        foreach (int ms in new [] {1000,3000,5000,10000})
        {
            int value=ms;
            var item=new ToolStripMenuItem((value/1000)+" с") { Checked=interval==value, Tag=value };
            item.Click += delegate
            {
                interval=value;timer.Interval=interval;
                foreach(ToolStripMenuItem option in speed.DropDownItems)option.Checked=(int)option.Tag==interval;
            };
            speed.DropDownItems.Add(item);
        }
        more.Items.Add(speed);
        more.Items.Add(new ToolStripSeparator());
        more.Items.Add("Цвет темы…",null,delegate { PickAccent(); });
        more.Items.Add("Запустить от администратора",null,delegate { RestartAsAdmin(); });
        Button extra=null;
        extra=command("Ещё ▾","Дополнительные команды и настройки",delegate
        {
            groupMenu.Checked=grouping.Checked;onTop.Checked=TopMost;trayMode.Checked=keepInTray;
            more.Show(extra,new Point(0,extra.Height));
        });
        Action syncActions = delegate
        {
            bool selected=grid.CurrentRow!=null&&grid.CurrentRow.Selected&&SelectedPid()>0;
            string type=selected?Convert.ToString(grid.CurrentRow.Cells["Тип"].Value):"";
            bool pending=selected&&Convert.ToString(grid.CurrentRow.Cells["Пользователь"].Value)=="Уточняется";
            details.Enabled=selected;ending.Enabled=selected&&!pending&&type!="Windows"&&type!="Уточняется";
        };
        grid.SelectionChanged+=delegate{syncActions();};
        grid.DataBindingComplete+=delegate{syncActions();};
        grid.CellValueChanged+=delegate(object sender,DataGridViewCellEventArgs e)
        {if(e.ColumnIndex>=0&&(grid.Columns[e.ColumnIndex].Name=="Тип"||grid.Columns[e.ColumnIndex].Name=="Пользователь"))syncActions();};
        syncActions();
        FormClosed+=delegate { tips.Dispose();more.Dispose();columnMenu.Dispose();grouping.Dispose(); };

        var bar = new StatusStrip { Padding = new Padding(12, 2, 12, 2), SizingGrip = false };
        bar.Items.Add(status);
        var tabs = new TabControl { Dock = DockStyle.Fill };
        var processes = new TabPage("Процессы");
        processes.Padding = new Padding(10, 0, 10, 10);
        processes.Controls.Add(grid);
        processes.Controls.Add(top);

        // Keep the original page indices for hotkeys and workspace navigation.
        // Only the Process page has children during startup. Each other page is
        // populated on its first actual activation; state stays alive afterwards.
        var appsPage = new TabPage("Приложения");
        var leftPage = new TabPage("Можно закрыть");
        var historyPage = new TabPage("История");
        var performance = new TabPage("Производительность");
        var startup = new TabPage("Автозагрузка");
        var system = new TabPage("Система");
        var servicesPage = new TabPage("Службы");
        var resourcesPage = new TabPage("Ресурсы");
        var treePage = new TabPage("Дерево процессов");
        var watchPage = new TabPage("Наблюдение");
        tabs.TabPages.AddRange(new [] { processes,appsPage,leftPage,historyPage,performance,startup,system,servicesPage,resourcesPage,treePage,watchPage });
        performance.Padding = new Padding(5);

        var factories = new Action[tabs.TabPages.Count];
        var activate = new Action[tabs.TabPages.Count];
        var initialized = new bool[tabs.TabPages.Count];
        var initializing = new bool[tabs.TabPages.Count];
        initialized[0]=true;
        ListView appsList=null;
        bool historyActionAdded=false;

        factories[1]=delegate
        {
            var apps = MakeList("Окно", 420, "Программа", 180);
            apps.Columns.Add("Состояние", 130);
            var appsBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            AddButton(appsBar,"Переключиться",delegate{AppWindowAction(apps,false);});
            AddButton(appsBar,"Закрыть окно",delegate{AppWindowAction(apps,true);});
            AddButton(appsBar,"Обновить",delegate{LoadApps(apps);});
            appsPage.Controls.Add(apps);
            appsPage.Controls.Add(appsBar);
            appsList=apps;
            activate[1]=delegate{LoadApps(apps);};
        };
        factories[2]=delegate
        {
            var left = MakeList("Программа", 160, "Описание", 420);
            left.Columns.Add("Процессов", 90);
            left.Columns.Add("Память", 100);
            left.CheckBoxes = true;
            var leftBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            AddButton(leftBar,"Закрыть отмеченные",delegate{CloseLeftovers(left);});
            AddButton(leftBar,"Обновить",delegate{LoadLeftovers(left);});
            leftBar.Controls.Add(new Label { AutoSize = true, Margin = new Padding(8, 8, 0, 0),
                Text = "Окна этих программ закрыты, но они работают в фоне." });
            leftPage.Controls.Add(left);
            leftPage.Controls.Add(leftBar);
            activate[2]=delegate{LoadLeftovers(left);};
        };
        factories[3]=delegate
        {
            recorder.EnsureVisuals();
            if(!historyActionAdded)
            {
                AddButton(recorder.Bar,"Что тормозит сейчас?",Diagnose);
                historyActionAdded=true;
            }
            historyPage.Controls.Add(recorder);
            activate[3]=delegate{recorder.ActivateHistory();};
        };
        factories[4]=delegate
        {
            var graphs = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
            graphs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            graphs.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            graphs.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            cpuGraph = MakeGraph("Процессор", cpuHistory, CpuColor);
            ramGraph = MakeGraph("Память", ramHistory, RamColor);
            graphs.Controls.Add(cpuGraph, 0, 0);
            graphs.Controls.Add(ramGraph, 0, 1);
            performance.Controls.Add(graphs);
        };
        factories[5]=delegate
        {
            var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
            list.Columns.Add("Имя", 180);
            list.Columns.Add("Команда", 440);
            list.Columns.Add("Для кого", 110);
            startup.Controls.Add(list);
            activate[5]=delegate{LoadStartup(list);};
        };
        factories[6]=delegate
        {
            var info = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
            info.Columns.Add("Параметр", 200);
            info.Columns.Add("Значение", 520);
            system.Controls.Add(info);
            activate[6]=delegate{FillSystemInfo(info);};
        };
        factories[7]=delegate
        {
            var services = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false };
            services.Columns.Add("Служба", 360);
            services.Columns.Add("Системное имя", 220);
            services.Columns.Add("Состояние", 130);
            var serviceBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            var serviceSearch = new TextBox { Width = 220, Margin = new Padding(6, 6, 6, 0), AccessibleName = "Поиск служб" };
            serviceBar.Controls.Add(new Label{Text="Служба:",AutoSize=true,Margin=new Padding(6,8,0,0)});
            serviceBar.Controls.Add(serviceSearch);
            Action load=delegate{LoadServices(services,serviceSearch.Text);};
            serviceSearch.TextChanged+=delegate{load();};
            AddButton(serviceBar,"Обновить",delegate{LoadServices(services,serviceSearch.Text,true);});
            AddButton(serviceBar,"Запустить",delegate{ControlService(services,true,delegate{LoadServices(services,serviceSearch.Text,true);});});
            AddButton(serviceBar,"Остановить",delegate{ControlService(services,false,delegate{LoadServices(services,serviceSearch.Text,true);});});
            servicesPage.Controls.Add(services);
            servicesPage.Controls.Add(serviceBar);
            activate[7]=load;
        };
        factories[8]=delegate
        {
            var resourceMonitor=new PulseResources{Dock=DockStyle.Fill};
            AttachLazyUserControl(resourcesPage,resourceMonitor);
        };
        factories[9]=delegate
        {
            processTree=new PulseProcessTree(OpenInspector,WatchProcess);
            AttachLazyUserControl(treePage,processTree);
        };
        factories[10]=delegate
        {
            watchPanel=new PulseWatchPanel(delegate(string message)
            {
                if((!Visible||WindowState==FormWindowState.Minimized)&&tray!=null&&tray.Visible)
                    tray.ShowBalloonTip(4000,"PulseTask • Наблюдение",message,ToolTipIcon.Info);
            });
            AttachLazyUserControl(watchPage,watchPanel);
            activate[10]=delegate{watchPanel.Render();};
        };

        Func<int,bool> ensurePage=delegate(int index)
        {
            if(index<0||index>=initialized.Length)return false;
            if(initialized[index])return true;
            if(initializing[index]||factories[index]==null)return false;
            var page=tabs.TabPages[index];
            initializing[index]=true;
            page.SuspendLayout();
            try
            {
                // Remove only a previous initialization error notice, if any.
                while(page.Controls.Count>0)
                {
                    var old=page.Controls[0];page.Controls.RemoveAt(0);
                    if(!ReferenceEquals(old,recorder))old.Dispose();
                }
                factories[index]();
                if(index<8)PrepareLazyPage(page);
                initialized[index]=true;
                factories[index]=null; // one-time construction; retain only activation callbacks
                return true;
            }
            catch(Exception ex)
            {
                while(page.Controls.Count>0)
                {
                    var old=page.Controls[0];page.Controls.RemoveAt(0);
                    if(!ReferenceEquals(old,recorder))old.Dispose();
                }
                activate[index]=null;
                if(index==1)appsList=null;
                if(index==4){cpuGraph=null;ramGraph=null;}
                if(index==9)processTree=null;
                if(index==10)watchPanel=null;
                page.Controls.Add(new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Muted,
                    Text="Не удалось открыть раздел: "+ex.Message+"\nПерейдите в другой раздел и повторите попытку."});
                return false;
            }
            finally{initializing[index]=false;page.ResumeLayout(true);}
        };
        ensureWatchPanel=delegate{return ensurePage(10);};
        showWatchPage=delegate{tabs.SelectedTab=watchPage;};
        VisibleChanged+=delegate{if(Visible&&treeActive)RefreshTreeView();};
        timer.Tick += delegate
        {
            var apps=appsList;
            if(apps!=null&&!apps.IsDisposed&&apps.Visible&&Visible&&WindowState!=FormWindowState.Minimized&&
                (Control.MouseButtons==MouseButtons.None||!apps.ClientRectangle.Contains(apps.PointToClient(Cursor.Position))))LoadApps(apps);
        };
        tabs.SelectedIndexChanged+=delegate
        {
            int index=tabs.SelectedIndex;
            treeActive=false;
            if(!ensurePage(index))return;
            treeActive=index==9&&processTree!=null;
            if(treeActive)RefreshTreeView();
            if(activate[index]!=null)activate[index]();
        };
        // The history buffer exists from launch, but may never have been parented.
        FormClosed+=delegate{if(recorder.Parent==null)recorder.Dispose();};
        // свои кнопки вкладок вместо стандартных светлых
        tabs.Appearance = TabAppearance.FlatButtons;
        tabs.SizeMode = TabSizeMode.Fixed;
        tabs.ItemSize = new Size(0, 1);
        // Only three primary workspaces; existing native pages stay alive and retain
        // their state/handlers. Context chips are created once, and never rebuilt on samples.
        var nav = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode=AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight, WrapContents = true, Padding = new Padding(8,5,8,2) };
        var brand = new Label { Text = "PulseTask", Width = 144, Height = 35, Font = new Font("Segoe UI Semibold", 14f),
            Margin = new Padding(3,1,10,1), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(32,0,0,0) };
        brand.Paint += delegate(object snd, PaintEventArgs pe)
        {
            int d = Math.Max(22, (int)(25 * pe.Graphics.DpiX / 96f));
            var rect = new Rectangle(2, (brand.Height-d)/2, d, d);
            pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = RoundRect(rect, Math.Max(4, d/4)))
            using (var brush = new SolidBrush(Color.FromArgb(37, 103, 213)))
                pe.Graphics.FillPath(brush, path);
            using (var pen = new Pen(Color.White, Math.Max(1.5f, d/15f)))
                pe.Graphics.DrawLines(pen, new [] { new PointF(rect.X+d*.14f, rect.Y+d*.55f), new PointF(rect.X+d*.35f, rect.Y+d*.55f), new PointF(rect.X+d*.48f, rect.Y+d*.24f), new PointF(rect.X+d*.61f, rect.Y+d*.76f), new PointF(rect.X+d*.72f, rect.Y+d*.43f), new PointF(rect.X+d*.86f, rect.Y+d*.43f) });
        };
        nav.Controls.Add(brand);
        var groupNames = new [] { "Процессы", "Мониторинг", "Система" };
        int[][] groupPages = { new [] {0,1,2,9,10}, new [] {4,8,3}, new [] {6,5,7} };
        int[] groupIcons = {0,4,6};
        int[] groupOfPage = new int[tabs.TabPages.Count];
        int[] lastPageByGroup = new int[groupPages.Length];
        var groupButtons = new List<Button>();
        for(int g=0;g<groupPages.Length;g++)
        {
            int group=g;
            lastPageByGroup[g]=groupPages[g][0];
            foreach(int pageIndex in groupPages[g])groupOfPage[pageIndex]=g;
            var button = new NavigationButton(groupIcons[g]) { Text=groupNames[g], Width=g==1?158:140, Height=35,
                Margin=new Padding(3,1,3,1), AccessibleName=groupNames[g] };
            button.Click += delegate { tabs.SelectedIndex=lastPageByGroup[group]; };
            groupButtons.Add(button); nav.Controls.Add(button);
        }
        tips.SetToolTip(groupButtons[0],"Процессы, приложения, фоновые программы, дерево и наблюдение");
        tips.SetToolTip(groupButtons[1],"Производительность, ресурсы и история");
        tips.SetToolTip(groupButtons[2],"Сведения о системе, автозагрузка и службы");

        var subnav = new FlowLayoutPanel { Dock=DockStyle.Top, AutoSize=true, AutoSizeMode=AutoSizeMode.GrowAndShrink,
            FlowDirection=FlowDirection.LeftToRight, WrapContents=true, Padding=new Padding(10,1,8,3) };
        var navButtons = new List<Button>();
        string[] chipNames={"Список процессов","Приложения","Можно закрыть","История","Производительность","Автозагрузка",
            "Сведения","Службы","Ресурсы","Дерево","Наблюдение"};
        for(int i=0;i<tabs.TabPages.Count;i++)
        {
            int pageIndex=i;
            var b=new Button { Text=chipNames[i], AutoSize=true, AutoSizeMode=AutoSizeMode.GrowAndShrink,
                MinimumSize=new Size(0,30), Margin=new Padding(3,1,3,1), AccessibleName=tabs.TabPages[i].Text };
            string shortcut=i<9?"Ctrl+"+(i+1):i==9?"Ctrl+0":"Ctrl+Shift+0";
            tips.SetToolTip(b,tabs.TabPages[i].Text+" ("+shortcut+")");
            b.Click+=delegate{tabs.SelectedIndex=pageIndex;};
            navButtons.Add(b);
        }
        foreach(var group in groupPages)foreach(int pageIndex in group)subnav.Controls.Add(navButtons[pageIndex]);

        int visibleGroup=-1, selectedPage=-1;
        Action updateNavigation=delegate
        {
            int page=tabs.SelectedIndex;
            if(page<0||page>=groupOfPage.Length)return;
            int group=groupOfPage[page];
            lastPageByGroup[group]=page;
            if(visibleGroup!=group)
            {
                subnav.SuspendLayout();
                try
                {
                    for(int i=0;i<navButtons.Count;i++)navButtons[i].Visible=groupOfPage[i]==group;
                    MarkNavigation(groupButtons,group);
                    visibleGroup=group;
                }
                finally{subnav.ResumeLayout(true);}
            }
            if(selectedPage!=page)
            {
                MarkNavigation(navButtons,page);
                selectedPage=page;
            }
        };
        tabs.SelectedIndexChanged+=delegate{updateNavigation();};
        Controls.Add(tabs);
        cards = new Panel { Dock = DockStyle.Top, Height = 84 };
        tabs.SelectedIndexChanged += delegate
        {
            bool dashboard=tabs.SelectedTab==processes;
            cards.Visible=dashboard;
            if(dashboard)cards.Invalidate();
        };
        typeof(Panel).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(cards, true, null);
        cards.Resize += delegate { if(cards.Visible)cards.Invalidate(); };
        cards.Paint += DrawCards;
        Controls.Add(cards);
        Controls.Add(subnav);
        Controls.Add(nav);
        Controls.Add(bar);

        Paint_(this);
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(249, 251, 254);
        foreach (TabPage page in tabs.TabPages)
            if (page != processes && page != performance) page.Padding = new Padding(10, 0, 10, 10);
        BuildMenu();
        SetupTray();
        grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e) { if (e.RowIndex >= 0) ShowDetails(); };
        KeyPreview = true;
        KeyDown += delegate(object s, KeyEventArgs e)
        {
            if(e.Control&&e.KeyCode==Keys.F){if(treeActive&&processTree!=null)processTree.FocusSearch();else{tabs.SelectedTab=processes;search.Focus();}e.SuppressKeyPress=true;}
            else if(e.KeyCode==Keys.Escape){if(treeActive&&processTree!=null)processTree.ClearSearch();else search.Clear();}
            else if (e.KeyCode == Keys.F5) RefreshList();
            else if(e.Control&&e.KeyCode>=Keys.D1&&e.KeyCode<=Keys.D9&&e.KeyCode-Keys.D1<navButtons.Count)
            {
                tabs.SelectedIndex=e.KeyCode-Keys.D1;e.SuppressKeyPress=true;
            }
            else if(e.Control&&e.KeyCode==Keys.D0&&navButtons.Count>9){tabs.SelectedIndex=e.Shift&&navButtons.Count>10?10:9;e.SuppressKeyPress=true;}
        };
        bar.BackColor = Card;
        bar.SizingGrip = false;
        status.ForeColor = Fore;
        updateNavigation();
        syncActions();

        grid.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Delete) KillSelected(); };
        timer.Interval = interval;
        anim.Interval = 33; // около 30 кадров в секунду
        anim.Tick += delegate
        {
            if(!ShouldAnimateGraphs()){anim.Stop();return;}
            cpuGraph.Invalidate();ramGraph.Invalidate();
        };
        tabs.SelectedIndexChanged+=delegate{RefreshGraphAnimation();};
        VisibleChanged+=delegate{RefreshGraphAnimation();};
        Resize+=delegate{RefreshGraphAnimation();};
        RefreshGraphAnimation();
        timer.Tick+=delegate{AutoRefresh();};
        startupTimer.Tick+=delegate
        {
            startupTimer.Stop();
            if(IsDisposed||Disposing||animationClosed)return;
            startupReady=true;
            if(monitoringRequested){timer.Start();RefreshList();}
            else status.Text="Обновление приостановлено • F5: обновить";
            RefreshMetadataTimer();
        };
        metadataTimer.Tick+=delegate{if(ShouldWarmMetadata())AutoRefresh();else metadataTimer.Stop();};
        iconRefreshTimer.Tick+=delegate
        {
            iconRefreshTimer.Stop();
            if(!iconClosing&&Visible&&WindowState!=FormWindowState.Minimized&&grid.Visible&&grid.Columns.Contains("icon"))
                grid.InvalidateColumn(grid.Columns["icon"].Index);
        };
        Shown+=delegate
        {
            // WM_TIMER runs after pending first-window paints; process
            // enumeration never races the Load/layout work.
            if(!startupReady&&!startupTimer.Enabled){status.Text="Получение текущих данных…";startupTimer.Start();}
        };
        tabs.SelectedIndexChanged+=delegate{RefreshMetadataTimer();};
        VisibleChanged+=delegate{RefreshMetadataTimer();};
        Resize+=delegate{RefreshMetadataTimer();};
        status.Text="Подготовка интерфейса…";
        Load += delegate
        {
            SetSearchCue(search);
            // Custom vector primary group buttons do not report text preferred width.
            // Measure once after auto scaling; subviews use native autosizing.
            foreach(var button in groupButtons)
            {
                int need=TextRenderer.MeasureText(button.Text,button.Font).Width+UiPixels(54);
                if(button.Width<need)button.Width=need;
            }
            var icon = new DataGridViewImageColumn { Name = "icon", HeaderText = "", ImageLayout = DataGridViewImageCellLayout.Zoom,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None, Width = UiPixels(36) };
            icon.DefaultCellStyle.Padding = new Padding(4);
            grid.Columns.Add(icon);
            icon.DisplayIndex = 0;
            grid.CellFormatting += delegate(object s, DataGridViewCellFormattingEventArgs e)
            {
                if(e.RowIndex>=0&&e.ColumnIndex>=0&&grid.Columns[e.ColumnIndex].Name=="Имя")
                {
                    object copies=grid.Rows[e.RowIndex].Cells["Копий"].Value;
                    if(copies is int&&(int)copies>1&&!grid.Columns["Копий"].Visible)
                    {e.Value=Convert.ToString(e.Value)+" ("+((int)copies)+")";e.FormattingApplied=true;}
                }
                if(e.RowIndex>=0&&e.ColumnIndex>=0&&grid.Columns[e.ColumnIndex].Name=="ЦП %"&&(e.Value==null||e.Value==DBNull.Value))
                {e.Value="—";e.FormattingApplied=true;return;}
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && (grid.Columns[e.ColumnIndex].Name == "ЦП %" || grid.Columns[e.ColumnIndex].Name == "Память МБ"))
                {
                    double usage;
                    if (e.Value != null && double.TryParse(Convert.ToString(e.Value), out usage))
                    {
                        bool cpu = grid.Columns[e.ColumnIndex].Name == "ЦП %";
                        double ratio = cpu ? usage / 100d : Math.Log10(1 + Math.Max(0, usage)) / 4d;
                        e.CellStyle.BackColor = Blend(Card, cpu ? CpuColor : RamColor, (float)Math.Max(0, Math.Min(.20, ratio * .20)));
                    }
                }
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && grid.Columns[e.ColumnIndex].Name == "Тип")
                {
                    string type = Convert.ToString(e.Value);
                    e.CellStyle.ForeColor = type == "Не отвечает" ? Color.FromArgb(177, 38, 48) : type == "Приложение" ? Color.FromArgb(0, 110, 85)
                        : type == "Фоновый" ? Color.FromArgb(52, 104, 169) : Color.Gray;
                }
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex].Name != "icon") return;
                e.Value = GetIcon((int)grid.Rows[e.RowIndex].Cells["PID"].Value);
                e.FormattingApplied = true;
            };
            table.DefaultView.Sort = "[Порядок] ASC, [Память МБ] DESC";
            grid.Columns["Порядок"].Visible = false;
            grid.ColumnHeadersHeight = UiPixels(40);
            grid.RowTemplate.Height = UiPixels(34);
            string[] shown = { "icon", "Имя", "ЦП %", "Память МБ", "Тип", "PID", "Описание", "Пользователь", "Запустил", "Потоки", "Копий" };
            for (int i = 0; i < shown.Length; i++) grid.Columns[shown[i]].DisplayIndex = i;
            grid.Columns["Описание"].FillWeight = 180;
            grid.Columns["PID"].FillWeight = 50;
            grid.Columns["Копий"].FillWeight = 50;
            foreach (string columnName in new[] { "ЦП %", "Память МБ", "Копий", "PID" })
                grid.Columns[columnName].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            grid.Columns["Имя"].MinimumWidth = UiPixels(115);
            grid.Columns["Описание"].MinimumWidth = UiPixels(125);
            grid.Columns["ЦП %"].MinimumWidth = UiPixels(67);
            grid.Columns["Память МБ"].MinimumWidth = UiPixels(95);
            grid.Columns["Тип"].MinimumWidth = UiPixels(97);
            grid.Columns["Пользователь"].MinimumWidth = UiPixels(95);
            grid.Columns["Запустил"].MinimumWidth = UiPixels(95);
            grid.Columns["PID"].MinimumWidth = UiPixels(56);
            grid.Columns["Копий"].MinimumWidth = UiPixels(58);
            grid.Columns["Имя"].FillWeight = 150;
            grid.Columns["ЦП %"].FillWeight = 65;
            grid.Columns["Память МБ"].FillWeight = 75;
            grid.Columns["Тип"].FillWeight = 95;
            grid.Columns["Пользователь"].FillWeight = 100;
            grid.Columns["Запустил"].FillWeight = 100;
            grid.Columns["Потоки"].MinimumWidth=UiPixels(72);
            grid.Columns["Потоки"].FillWeight=55;
            ResetColumns();RestoreColumns();
            syncActions();
            Rectangle screen = Screen.FromControl(this).WorkingArea;
            MinimumSize = new Size(Math.Min(MinimumSize.Width, screen.Width), Math.Min(MinimumSize.Height, screen.Height));
            Size = new Size(Math.Min(Width, screen.Width), Math.Min(Height, screen.Height));
            Location = new Point(Math.Max(screen.Left, Math.Min(Left, screen.Right-Width)), Math.Max(screen.Top, Math.Min(Top, screen.Bottom-Height)));
            // The first sample is scheduled in Shown, after an initial paint.
        };
    }

    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr hwnd,uint msg,IntPtr wparam,string text);
    static void SetSearchCue(TextBox box)
    {
        if(!box.IsHandleCreated)return;
        try { SendMessage(box.Handle,0x1501,new IntPtr(1),"Имя / PID / пользователь"); } catch { }
    }
    static readonly string[] OptionalColumns = { "Описание", "Пользователь", "Запустил", "Потоки", "Копий" };
    void ResetColumns()
    {
        // The hidden internal sort key is never exposed. Core visible columns cannot be hidden.
        foreach(string name in OptionalColumns)if(grid.Columns.Contains(name))
        {
            if(grid.CurrentCell!=null&&grid.CurrentCell.OwningColumn.Name==name)
                grid.CurrentCell=grid.CurrentRow.Cells["Имя"];
            grid.Columns[name].Visible=false;
        }
    }
    static string ColumnsPreferencePath()
    {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PulseTask","ColumnsMode.txt");}
    void RestoreColumns()
    {
        try
        {
            string path=ColumnsPreferencePath();int mask;
            if(!File.Exists(path)||new FileInfo(path).Length>16||
                !Int32.TryParse(File.ReadAllText(path).Trim(),out mask)||mask<0||mask>31)return;
            for(int i=0;i<OptionalColumns.Length;i++)if(grid.Columns.Contains(OptionalColumns[i]))
                grid.Columns[OptionalColumns[i]].Visible=(mask&(1<<i))!=0;
        }
        catch{}
    }
    void SaveColumns()
    {
        string tmp=null;
        try
        {
            int mask=0;
            for(int i=0;i<OptionalColumns.Length;i++)if(grid.Columns.Contains(OptionalColumns[i])&&grid.Columns[OptionalColumns[i]].Visible)mask|=1<<i;
            string target=ColumnsPreferencePath(),value=mask.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if(File.Exists(target)&&new FileInfo(target).Length<=16&&String.Equals(File.ReadAllText(target).Trim(),value,StringComparison.Ordinal))return;
            if(mask==0&&!File.Exists(target))return;
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";File.WriteAllText(tmp,value);
            if(File.Exists(target))File.Replace(tmp,target,null);else File.Move(tmp,target);
        }
        catch{}
        finally{try{if(tmp!=null&&File.Exists(tmp))File.Delete(tmp);}catch{}}
    }
    void FillColumnMenu(ContextMenuStrip menu)
    {
        while(menu.Items.Count>0){var old=menu.Items[0];menu.Items.RemoveAt(0);old.Dispose();}
        var title=new ToolStripMenuItem("Дополнительные столбцы") { Enabled=false, ForeColor=Muted };
        menu.Items.Add(title);
        foreach(string key in OptionalColumns)
        {
            if(!grid.Columns.Contains(key))continue;
            string name=key;
            var column=grid.Columns[name];
            var option=new ToolStripMenuItem(name) { Checked=column.Visible, CheckOnClick=true };
            option.Click+=delegate
            {
                // Move the current cell before hiding a column; keep the selected process.
                if(!option.Checked&&grid.CurrentCell!=null&&grid.CurrentCell.OwningColumn==column)
                    grid.CurrentCell=grid.CurrentRow.Cells["Имя"];
                column.Visible=option.Checked;SaveColumns();
            };
            menu.Items.Add(option);
        }
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Сбросить столбцы",null,delegate{ResetColumns();SaveColumns();});
    }

    static void AttachLazyUserControl(TabPage page, UserControl child)
    {
        // Let the custom control manage its own nested DPI scaling, instead of
        // forcing the legacy theme through its independently styled controls.
        child.AutoScaleDimensions=new SizeF(96f,96f);
        child.AutoScaleMode=AutoScaleMode.Dpi;
        page.Controls.Add(child);
    }

    void PrepareLazyPage(TabPage page)
    {
        Paint_(page);
        var lists=new List<ListView>();
        var pending=new Stack<Control>();
        foreach(Control child in page.Controls)pending.Push(child);
        while(pending.Count>0)
        {
            var child=pending.Pop();var list=child as ListView;
            if(list!=null)lists.Add(list);
            foreach(Control nested in child.Controls)pending.Push(nested);
        }
        // Call the list paint hooks only once after the controls have inherited
        // the form's font/theme. Native column widths are explicit pixel sizes.
        var widths=new Dictionary<ListView,int[]>();
        foreach(var list in lists)
        {
            var original=new int[list.Columns.Count];
            for(int n=0;n<original.Length;n++)original[n]=list.Columns[n].Width;
            widths[list]=original;
            StyleList(list);
        }
        float scale=UiPixels(96)/96f;
        if(Math.Abs(scale-1f)>.01f)
        {
            foreach(Control child in page.Controls)child.Scale(new SizeF(scale,scale));
            foreach(var pair in widths)
                for(int n=0;n<pair.Value.Length;n++)
                    pair.Key.Columns[n].Width=Math.Max(1,(int)Math.Round(pair.Value[n]*scale));
        }
    }

    void StyleList(ListView list)
    {
        list.BackColor = Card;
        list.ForeColor = Fore;
        list.BorderStyle = BorderStyle.None;
        list.HideSelection = false;
        list.ShowItemToolTips = true;
        list.OwnerDraw = true;
        list.DrawColumnHeader += delegate(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            using (var brush = new SolidBrush(Back)) e.Graphics.FillRectangle(brush, e.Bounds);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, Font, Rectangle.Inflate(e.Bounds, -7, 0), Fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        };
        // Keep native first-cell drawing for checkboxes and image lists, including accessibility.
        list.DrawItem += delegate(object sender, DrawListViewItemEventArgs e) { e.DrawDefault = true; };
        list.DrawSubItem += delegate(object sender, DrawListViewSubItemEventArgs e) { e.DrawDefault = true; };
    }

    void BuildMenu()
    {
        var menu = new ContextMenuStrip { BackColor = Card, ForeColor = Fore, ShowImageMargin = false };
        menu.Items.Add("Завершить процесс", null, delegate { KillSelected(); });
        menu.Items.Add("Открыть папку", null, delegate { OpenFolder(); });
        menu.Items.Add("Открыть в Pulse Explorer",null,delegate { OpenPulseFolder(); });
        menu.Items.Add("Копировать имя", null, delegate
        {
            if (grid.CurrentRow != null) Clipboard.SetText(Convert.ToString(grid.CurrentRow.Cells["Имя"].Value));
        });
        menu.Items.Add("Подробнее", null, delegate { ShowDetails(); });
        menu.Items.Add("Наблюдать процесс (PID)…",null,delegate{WatchProcess(ToolRowFromSelection());});
        menu.Items.Add("Завершить вместе с дочерними", null, delegate { KillTree(); });
        AddPriority(menu, "Приоритет: высокий", ProcessPriorityClass.High);
        AddPriority(menu, "Приоритет: обычный", ProcessPriorityClass.Normal);
        AddPriority(menu, "Приоритет: низкий", ProcessPriorityClass.Idle);
        grid.ContextMenuStrip = menu;
        grid.MouseDown+=delegate(object sender,MouseEventArgs e)
        {if(e.Button==MouseButtons.Right&&grid.HitTest(e.X,e.Y).RowIndex<0){grid.CurrentCell=null;grid.ClearSelection();}};
        grid.CellMouseDown += delegate(object s, DataGridViewCellMouseEventArgs e)
        {
            if(e.Button==MouseButtons.Right&&e.RowIndex>=0)SelectVisibleCell(grid.Rows[e.RowIndex],e.ColumnIndex);
        };
    }

    void AddPriority(ContextMenuStrip menu,string text,ProcessPriorityClass level)
    {
        menu.Items.Add(text,null,delegate
        {
            if(IsProtected())return;
            var target=SelectedTarget();
            if(target==null)return;
            if(level==ProcessPriorityClass.High &&
                MessageBox.Show(this,"Повысить приоритет "+target.Name+"? Это может снизить отзывчивость других программ.",
                    "Приоритет",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            IntPtr handle=OpenVerifiedAction(target,0x200,false);
            if(handle==IntPtr.Zero){MessageBox.Show(this,"Процесс изменился или защищён. Приоритет не изменён.");return;}
            try{if(!SetPriorityClass(handle,(uint)level))MessageBox.Show(this,"Windows не разрешила изменить приоритет.");}
            finally{CloseHandle(handle);}
        });
    }

    static string TrayPreferencePath()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PulseTask","TrayMode.txt");
    }
    static bool LoadTrayPreference()
    {
        try
        {
            string path=TrayPreferencePath();
            return File.Exists(path)&&new FileInfo(path).Length<=16&&String.Equals(File.ReadAllText(path).Trim(),"on",StringComparison.Ordinal);
        }
        catch{return false;}
    }
    static void SaveTrayPreference(bool mode)
    {
        string tmp=null;
        try
        {
            string target=TrayPreferencePath();
            if(File.Exists(target)&&new FileInfo(target).Length<=16&&String.Equals(File.ReadAllText(target).Trim(),mode?"on":"off",StringComparison.Ordinal))return;
            if(!mode&&!File.Exists(target))return;
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllText(tmp,mode?"on":"off");
            if(File.Exists(target))File.Replace(tmp,target,null);
            else File.Move(tmp,target);
        }
        catch{}
        finally{try{if(tmp!=null&&File.Exists(tmp))File.Delete(tmp);}catch{}}
    }
    void SetupTray()
    {
        tray = new NotifyIcon { Icon = Icon ?? SystemIcons.Application, Text = "PulseTask" };
        Action restore = delegate { Show(); WindowState = FormWindowState.Normal; Activate(); tray.Visible = false; };
        tray.DoubleClick += delegate { restore(); };
        var menu = new ContextMenuStrip();
        menu.Items.Add("Открыть", null, delegate { restore(); });
        menu.Items.Add("Выход", null, delegate { exiting = true; Close(); });
        bool told = false;
        FormClosing += delegate(object s, FormClosingEventArgs e)
        {
            if (exiting || e.CloseReason != CloseReason.UserClosing || !keepInTray) return;
            e.Cancel = true;
            tray.Visible = true;
            Hide();
            if (!told) tray.ShowBalloonTip(4000, "PulseTask работает в фоне", "Пишет историю нагрузки. Выход: правый клик по значку.", ToolTipIcon.Info);
            told = true;
        };
        tray.ContextMenuStrip = menu;
        Resize += delegate
        {
            if(WindowState==FormWindowState.Minimized)
            {
                tray.Visible=true;
                if(keepInTray)Hide();
            }
            else if(Visible)tray.Visible=false;
        };
        VisibleChanged += delegate { if (Visible) tray.Visible = false; };
        FormClosed += delegate
        {
            SaveTrayPreference(keepInTray);
            animationClosed=true;
            timer.Stop();anim.Stop();startupTimer.Stop();metadataTimer.Stop();iconRefreshTimer.Stop();
            timer.Dispose();anim.Dispose();startupTimer.Dispose();metadataTimer.Dispose();iconRefreshTimer.Dispose();
            if (widget != null) widget.Close();
            foreach(var inspector in new List<PulseInspector>(inspectors.Values))if(!inspector.IsDisposed)inspector.Close();
            inspectors.Clear();
            iconClosing=true;
            foreach (var image in icons.Values) image.Dispose();
            icons.Clear(); iconBirths.Clear(); iconPaths.Clear(); iconPending.Clear(); iconFailed.Clear();
            if(fallbackIcon!=null){fallbackIcon.Dispose();fallbackIcon=null;}
            processBinding.Dispose();
            tray.Visible = false;
            tray.Dispose(); menu.Dispose();
        };
    }

    void PickAccent()
    {
        using (var dialog = new ColorDialog { Color = Accent })
        {
            if (dialog.ShowDialog() != DialogResult.OK) return;
            Color old = Accent;
            Accent = dialog.Color;
            grid.DefaultCellStyle.SelectionBackColor = SelectionColor();
            Recolor(this, old);
            Invalidate(true);
        }
    }

    static void Recolor(Control c, Color old)
    {
        var b = c as Button;
        if (b != null)
        {
            if (b.FlatAppearance.BorderColor.ToArgb() == old.ToArgb())
            {
                b.FlatAppearance.BorderColor = Accent;
                b.BackColor = SelectionColor();
            }
            b.FlatAppearance.MouseOverBackColor = Blend(Card, Accent, .14f);
            b.FlatAppearance.MouseDownBackColor = SelectionColor();
        }
        foreach (Control child in c.Controls) Recolor(child, old);
    }

    void ExportCsv()
    {
        using (var dialog = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "processes.csv" })
        {
            if (dialog.ShowDialog() != DialogResult.OK) return;
            var lines = new List<string> { "PID;Имя;ЦП %;Память МБ;Потоки;Описание;Тип;Пользователь;Запустил;Копий;Порядок" };
            foreach (DataRowView r in table.DefaultView)
                lines.Add(string.Join(";", Array.ConvertAll(r.Row.ItemArray,
                    delegate(object v) { return Convert.ToString(v).Replace(";", ","); })));
            try { File.WriteAllLines(dialog.FileName, lines.ToArray(), System.Text.Encoding.UTF8); }
            catch (Exception e) { MessageBox.Show("Не получилось: " + e.Message); }
        }
    }

    static List<string[]> ReadServices()
    {
        var rows=new List<string[]>();var all=ServiceController.GetServices();
        foreach(var service in all)
        {
            using(service)
            {
                try
                {
                    var status=service.Status;
                    string text=status==ServiceControllerStatus.Running?"Работает":
                        status==ServiceControllerStatus.Stopped?"Остановлена":status==ServiceControllerStatus.Paused?"Пауза":"Переходное состояние";
                    rows.Add(new[]{service.DisplayName,service.ServiceName,text});
                }
                catch(InvalidOperationException){}
                catch(System.ComponentModel.Win32Exception){}
            }
        }
        rows.Sort(delegate(string[] a,string[] b){return String.Compare(a[0],b[0],StringComparison.CurrentCultureIgnoreCase);});
        return rows;
    }
    static void ApplyServiceRows(ListView list,ListLoad state)
    {
        if(!ListLive(list)||!list.Visible||state.Rows==null)return;
        string selected=list.SelectedItems.Count==1?list.SelectedItems[0].SubItems[1].Text:null;
        list.BeginUpdate();
        try
        {
            list.Items.Clear();
            foreach(var row in state.Rows)
                if((row[0]+" "+row[1]).IndexOf(state.Query,StringComparison.CurrentCultureIgnoreCase)>=0)
                {
                    var item=new ListViewItem(row);list.Items.Add(item);
                    if(String.Equals(row[1],selected,StringComparison.OrdinalIgnoreCase))item.Selected=true;
                }
        }
        finally{list.EndUpdate();}
    }
    static async void LoadServices(ListView list,string query,bool force=false)
    {
        var state=ListState(list);state.Query=query??"";
        if(state.Busy){if(force)state.ForcePending=true;ApplyServiceRows(list,state);return;}
        if(!force&&state.Rows!=null&&(DateTime.UtcNow-state.At).TotalSeconds<5)
        {ApplyServiceRows(list,state);return;}
        state.Busy=true;
        try
        {
            state.Rows=await System.Threading.Tasks.Task.Run(delegate{return ReadServices();});state.At=DateTime.UtcNow;
            ApplyServiceRows(list,state);
        }
        catch(Exception ex){if(ListLive(list))list.AccessibleDescription="Службы недоступны: "+ex.Message;}
        finally
        {
            state.Busy=false;
            if(state.ForcePending&&ListLive(list)){state.ForcePending=false;LoadServices(list,state.Query,true);}
        }
    }
    static bool serviceBusy;
    static async void ControlService(ListView list,bool start,Action after=null)
    {
        if(serviceBusy||list.SelectedItems.Count!=1)return;
        string name=list.SelectedItems[0].SubItems[1].Text;
        string[] blocked={"RpcSs","DcomLaunch","RpcEptMapper","LSM","SamSs","PlugPlay","EventLog","Power","WinDefend","WdNisSvc","BFE","MpsSvc","SecurityHealthService","CryptSvc"};
        if(!start&&Array.Exists(blocked,delegate(string x){return String.Equals(name,x,StringComparison.OrdinalIgnoreCase);}))
        {MessageBox.Show("Критическая системная служба защищена.");return;}
        if(MessageBox.Show((start?"Запустить":"Остановить")+" службу "+name+"?\nНезнакомые службы лучше не трогать.",
            "Подтверждение",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        serviceBusy=true;
        try
        {
            await System.Threading.Tasks.Task.Run(delegate
            {
                using(var service=new ServiceController(name))
                {
                    if(start){if(service.Status!=ServiceControllerStatus.Running)service.Start();}
                    else
                    {
                        if(!service.CanStop&&service.Status!=ServiceControllerStatus.Stopped)throw new InvalidOperationException("Службу нельзя остановить.");
                        var dependencies=service.DependentServices;
                        try{foreach(var dependent in dependencies)if(dependent.Status!=ServiceControllerStatus.Stopped)
                            throw new InvalidOperationException("Служба используется: "+dependent.DisplayName+". Другие службы не остановлены.");}
                        finally{foreach(var dependent in dependencies)dependent.Dispose();}
                        if(service.Status!=ServiceControllerStatus.Stopped)service.Stop();
                    }
                    service.WaitForStatus(start?ServiceControllerStatus.Running:ServiceControllerStatus.Stopped,TimeSpan.FromSeconds(10));
                }
            });
        }
        catch(Exception e){if(ListLive(list))MessageBox.Show("Не получилось: "+e.Message);}
        finally{serviceBusy=false;if(ListLive(list)&&after!=null)after();}
    }

    PulseProcessTree processTree;
    PulseWatchPanel watchPanel;
    Func<bool> ensureWatchPanel;
    bool treeActive;
    Action showWatchPage;
    List<Snap> latestToolSnaps;
    readonly Dictionary<string,PulseInspector> inspectors=new Dictionary<string,PulseInspector>(StringComparer.Ordinal);

    static ProcessToolRow ToolRow(Snap x)
    {
        return new ProcessToolRow{Id=x.Id,Parent=x.ParentId,Created=x.Created,Name=x.Name,Type=x.Type,User=x.User,Memory=x.Mem,
            Threads=x.Threads,Cpu=x.Cpu is double?(double?)((double)x.Cpu):null};
    }
    static List<ProcessToolRow> ToolRows(List<Snap> snaps)
    {
        var rows=new List<ProcessToolRow>(snaps==null?0:snaps.Count);
        if(snaps!=null)foreach(var x in snaps)rows.Add(ToolRow(x));
        return rows;
    }
    void RefreshTreeView()
    {
        if(processTree!=null&&treeActive&&Visible)processTree.UpdateRows(ToolRows(latestToolSnaps));
    }
    void UpdateProcessTools(List<Snap> snaps)
    {
        latestToolSnaps=snaps;
        bool showTree=treeActive&&processTree!=null&&Visible&&WindowState!=FormWindowState.Minimized;
        bool watching=watchPanel!=null&&watchPanel.HasRules;
        if(!showTree&&!watching)return;
        var rows=new List<ProcessToolRow>(showTree?snaps.Count:32);
        foreach(var x in snaps)if(showTree||watchPanel.Watching(x.Id,x.Created))rows.Add(ToolRow(x));
        if(showTree)try{processTree.UpdateRows(rows);}catch(Exception ex){status.Text="Дерево: "+ex.Message;}
        if(watching)try{watchPanel.UpdateRows(rows);}catch(Exception ex){status.Text="Наблюдение: "+ex.Message;}
    }
    void OpenInspector(ProcessToolRow row)
    {
        if(row==null||row.Id<=0||row.Created<=0){MessageBox.Show(this,"Идентификатор процесса недоступен. Повторите обновление.");return;}
        PulseInspector inspector;
        if(inspectors.TryGetValue(row.Key,out inspector)&&!inspector.IsDisposed)
        {inspector.Show();if(inspector.WindowState==FormWindowState.Minimized)inspector.WindowState=FormWindowState.Normal;inspector.Activate();return;}
        inspectors.Remove(row.Key);
        if(inspectors.Count>=4){MessageBox.Show(this,"Закройте один из открытых инспекторов (одновременно до четырёх).");return;}
        string key=row.Key;
        inspector=new PulseInspector(row.Id,row.Created,row.Name);
        inspectors[key]=inspector;
        inspector.FormClosed+=delegate{inspectors.Remove(key);};
        inspector.Show(this);
    }
    ProcessToolRow ToolRowFromSelection()
    {
        var target=SelectedTarget();if(target==null)return null;
        if(latestToolSnaps!=null)foreach(var x in latestToolSnaps)
            if(x.Id==target.Id&&x.Created==target.Created)return ToolRow(x);
        return null; // never offer a stale displayed group head for monitoring.
    }
    void ShowDetails()
    {OpenInspector(ToolRowFromSelection());}
    void WatchProcess(ProcessToolRow row)
    {
        if(row==null||row.Id<=0||row.Created<=0){MessageBox.Show(this,"Обновите список и выберите доступный процесс.");return;}
        if(watchPanel==null&&(ensureWatchPanel==null||!ensureWatchPanel()))
        {MessageBox.Show(this,"Не удалось открыть наблюдение. Повторите попытку.");return;}
        if(watchPanel!=null&&watchPanel.AddRule(row)&&showWatchPage!=null)showWatchPage();
    }

    void KillTree()
    {
        if(IsProtected())return;
        var target=SelectedTarget();
        var list=TreeTargets(target,actionSnapshot.Values);
        if(list.Count==0)return;
        if(MessageBox.Show(this,"Завершить "+target.Name+" и "+(list.Count-1)+" подтверждённых дочерних процессов?\n"+
            "Будут пропущены защищённые, неизвестные и новые процессы. Несохранённые данные могут пропасть.",
            "Подтверждение",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        TerminateTargets(list,"Завершение дерева процессов");
    }

    void RunProgram()
    {
        using (var dialog = new OpenFileDialog { Filter = "Программы (*.exe)|*.exe" })
        {
            if (dialog.ShowDialog() != DialogResult.OK) return;
            try { Process.Start(dialog.FileName); }
            catch (Exception e) { MessageBox.Show("Не получилось: " + e.Message); }
        }
    }

    void RestartAsAdmin()
    {
        try
        {
            Process.Start(new ProcessStartInfo(Application.ExecutablePath) { Verb = "runas", UseShellExecute = true, Arguments = "--restart" });
            exiting = true;
            Close();
        }
        catch (Exception e) { MessageBox.Show("Не получилось: " + e.Message); }
    }

    static void AddInfo(ListView list, string name, string value)
    {
        list.Items.Add(new ListViewItem(new[] { name, value }));
    }

    static async void FillSystemInfo(ListView list)
    {
        var state=ListState(list);if(state.Busy)return;state.Busy=true;
        try
        {
            var rows=await System.Threading.Tasks.Task.Run(delegate
            {
                var result=new List<string[]>();
                Action<string,string> add=delegate(string n,string v){result.Add(new[]{n,v});};
                add("Компьютер",Environment.MachineName);add("Пользователь",Environment.UserName);
                using(var k=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    if(k!=null)add("Система",Convert.ToString(k.GetValue("ProductName")));
                using(var k=Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                    if(k!=null)add("Процессор",Convert.ToString(k.GetValue("ProcessorNameString")));
                add("Логических ядер",Environment.ProcessorCount.ToString());
                var m=new MemStatus();if(GlobalMemoryStatusEx(m))add("Оперативная память",(m.TotalPhys/1073741824.0).ToString("0.0")+" ГБ");
                foreach(var d in DriveInfo.GetDrives())
                    try{if((d.DriveType==DriveType.Fixed||d.DriveType==DriveType.Removable)&&d.IsReady)
                        add("Диск "+d.Name,String.Format("свободно {0:0} ГБ из {1:0} ГБ",d.AvailableFreeSpace/1073741824.0,d.TotalSize/1073741824.0));}
                    catch(IOException){}catch(UnauthorizedAccessException){}
                return result;
            });
            if(!ListLive(list)||!list.Visible)return;
            list.BeginUpdate();
            try{list.Items.Clear();foreach(var row in rows)list.Items.Add(new ListViewItem(row));}
            finally{list.EndUpdate();}
        }
        catch(Exception ex){if(ListLive(list))list.AccessibleDescription="Не удалось получить сведения: "+ex.Message;}
        finally{state.Busy=false;}
    }

    void ReleaseIcon(int id)
    {
        Image image;
        if (icons.TryGetValue(id, out image))
        {
            icons.Remove(id);
            image.Dispose();
        }
        iconPaths.Remove(id);iconFailed.Remove(id);
    }

    Image GetIcon(int id)
    {
        Image image;
        if(icons.TryGetValue(id,out image))return image;
        if(iconClosing)return null;
        if(fallbackIcon==null)fallbackIcon=SystemIcons.Application.ToBitmap();
        long birth,failed,pending;
        string path;
        if(iconClosing||iconJobs>=(HasPendingMetadata?1:2)||!iconBirths.TryGetValue(id,out birth)||
            !iconPaths.TryGetValue(id,out path)||String.IsNullOrWhiteSpace(path)||
            (iconFailed.TryGetValue(id,out failed)&&failed==birth)||
            (iconPending.TryGetValue(id,out pending)&&pending==birth))
            return fallbackIcon;
        iconJobs++;iconPending[id]=birth;
        // No Process.MainModule/ExtractAssociatedIcon calls on the paint
        // thread. At most two icon jobs are active, and old PID generations
        // never install their results.
        if(!System.Threading.ThreadPool.QueueUserWorkItem(delegate
        {
            Image loaded=null;
            try{using(var icon=Icon.ExtractAssociatedIcon(path))if(icon!=null)loaded=icon.ToBitmap();}
            catch(Exception){}
            if(iconClosing){if(loaded!=null)loaded.Dispose();return;}
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    iconJobs--;
                    long current,scheduled;string currentPath;
                    if(iconPending.TryGetValue(id,out scheduled)&&scheduled==birth)iconPending.Remove(id);
                    if(iconClosing||!iconBirths.TryGetValue(id,out current)||current!=birth||
                        !iconPaths.TryGetValue(id,out currentPath)||!String.Equals(currentPath,path,StringComparison.OrdinalIgnoreCase))
                    {if(loaded!=null)loaded.Dispose();return;}
                    if(loaded==null)iconFailed[id]=birth;
                    else
                    {
                        Image previous;
                        if(icons.TryGetValue(id,out previous))previous.Dispose();
                        icons[id]=loaded;
                    }
                    if(grid.Visible&&Visible&&!iconRefreshTimer.Enabled)iconRefreshTimer.Start();
                });
            }
            catch(Exception){if(loaded!=null)loaded.Dispose();}
        }))
        {iconJobs--;iconPending.Remove(id);iconFailed[id]=birth;}
        return fallbackIcon;
    }

    void DrawCards(object sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float scale = g.DpiX / 96f;
        Func<int,int> px = v => Math.Max(1, (int)Math.Round(v*scale));
        string[] titles = { "ПРОЦЕССОР", "ПАМЯТЬ", "СЕТЬ · КБ/С", "ПРОЦЕССЫ" };
        string[] values = { cpuText, ramText, netText, countText };
        Color[] colors = { CpuColor, RamColor, Color.FromArgb(0,130,112), Color.FromArgb(167,99,20) };
        int gap = px(9), available = cards.ClientSize.Width - gap*5;
        int height = cards.ClientSize.Height - gap*2;
        if (available < px(180) || height < px(52)) return;
        using (var small = new Font("Segoe UI Semibold", 8.5f))
        using (var big = new Font("Segoe UI Semibold", 19f))
        using (var compact = new Font("Segoe UI Semibold", 13f))
        using (var fill = new SolidBrush(Card))
        using (var border = new Pen(Border))
        for (int i=0;i<4;i++)
        {
            int x = gap*(i+1) + available*i/4;
            int w = available*(i+1)/4 - available*i/4;
            var r = new Rectangle(x,gap,w,height);
            using (var path = RoundRect(r,px(10))) { g.FillPath(fill,path); g.DrawPath(border,path); }
            using (var dot = new SolidBrush(colors[i]))
                g.FillEllipse(dot,r.X+px(12),r.Y+px(9),px(7),px(7));
            TextRenderer.DrawText(g,titles[i],small,new Rectangle(r.X+px(25),r.Y+px(1),Math.Max(1,w-px(32)),px(23)),Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            List<float> trend = i == 0 ? cpuHistory : i == 1 ? ramHistory : null;
            int reserve = trend != null && trend.Count > 1 && w > px(216) ? px(78) : 0;
            var valueRect = new Rectangle(r.X+px(8),r.Y+px(23),Math.Max(1,w-px(16)-reserve),Math.Max(px(24),height-px(34)));
            Font valueFont = TextRenderer.MeasureText(g,values[i],big).Width <= valueRect.Width ? big : compact;
            TextRenderer.DrawText(g,values[i],valueFont,valueRect,Fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (trend != null && trend.Count > 1 && reserve > 0)
            {
                var points = new PointF[trend.Count];
                for(int j=0;j<points.Length;j++)
                    points[j] = new PointF(r.Right-px(76)+j*px(64)/(float)(points.Length-1),r.Bottom-px(10)-Math.Max(0,Math.Min(100,trend[j]))*px(27)/100f);
                using(var pen=new Pen(colors[i],Math.Max(1.5f,scale*1.6f))) g.DrawLines(pen,points);
            }
            else if (trend != null && trend.Count > 0 && w > px(40))
            {
                float level = Math.Max(0,Math.Min(1,trend[trend.Count-1]/100f));
                var track = new Rectangle(r.X+px(11),r.Bottom-px(10),w-px(22),px(4));
                using (var brush=new SolidBrush(Border)) g.FillRectangle(brush,track);
                using (var brush=new SolidBrush(colors[i])) g.FillRectangle(brush,track.X,track.Y,track.Width*level,track.Height);
            }
        }
    }

    internal static double? TrafficRate(long before,long after,long beforeTick,long afterTick,long frequency)
    {
        if(before<0||after<before||frequency<=0||beforeTick<0||afterTick<=beforeTick)return null;
        double elapsed=(afterTick-beforeTick)/(double)frequency;
        // A paused or hidden card resumes with a fresh measurement, rather
        // than reporting an old session's bytes as an instantaneous spike.
        if(elapsed<=0||elapsed>30)return null;
        return (after-before)/(1024.0*elapsed);
    }
    void ResetNetworkCard()
    {
        if(previousTraffic.Count==0&&adapters==null)return;
        previousTraffic.Clear();nextTraffic.Clear();adapters=null;nextAdapterRefresh=0;
    }
    string NetSpeed()
    {
        long tick=Stopwatch.GetTimestamp();
        if(adapters==null||tick>=nextAdapterRefresh)
        {
            adapters=NetworkInterface.GetAllNetworkInterfaces();nextAdapterRefresh=tick+10L*Stopwatch.Frequency;
        }
        nextTraffic.Clear();double down=0,up=0;int active=0,valid=0;bool incomplete=false;
        foreach(var adapter in adapters)
        {
            if(adapter.OperationalStatus!=OperationalStatus.Up||adapter.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
            active++;
            try
            {
                var st=adapter.GetIPStatistics();
                var current=new TrafficMark{Received=st.BytesReceived,Sent=st.BytesSent,Tick=tick};
                if(current.Received<0||current.Sent<0){incomplete=true;continue;}
                nextTraffic[adapter.Id]=current;
                TrafficMark previous;
                if(previousTraffic.TryGetValue(adapter.Id,out previous))
                {
                    double? read=TrafficRate(previous.Received,current.Received,previous.Tick,tick,Stopwatch.Frequency);
                    double? write=TrafficRate(previous.Sent,current.Sent,previous.Tick,tick,Stopwatch.Frequency);
                    if(read.HasValue&&write.HasValue){down+=read.Value;up+=write.Value;valid++;}
                    else incomplete=true;
                }
                else incomplete=true;
            }
            catch(NetworkInformationException){incomplete=true;nextAdapterRefresh=0;}
            catch(NotSupportedException){incomplete=true;}
        }
        var old=previousTraffic;previousTraffic=nextTraffic;nextTraffic=old;
        if(active==0)return "—";
        if(valid==0)return "…";
        return (incomplete?"~":"")+String.Format("↓{0:0}  ↑{1:0}",down,up);
    }

    static void ReadStartupRows(List<string[]> rows,RegistryKey root,string path,string who)
    {
        try
        {
            using(var key=root.OpenSubKey(path))
            {
                if(key==null)return;
                foreach(string name in key.GetValueNames())
                    rows.Add(new[]{name,Convert.ToString(key.GetValue(name)),who});
            }
        }
        catch(System.Security.SecurityException){}
        catch(UnauthorizedAccessException){}
        catch(IOException){}
    }
    static void ApplyStartupRows(ListView list,List<string[]> rows)
    {
        if(!ListLive(list)||!list.Visible||rows==null)return;
        bool same=list.Items.Count==rows.Count;
        if(same)for(int i=0;i<rows.Count&&same;i++)
            for(int j=0;j<rows[i].Length;j++)if(!String.Equals(list.Items[i].SubItems[j].Text,rows[i][j],StringComparison.Ordinal)){same=false;break;}
        if(same)return;
        list.BeginUpdate();
        try{list.Items.Clear();foreach(var row in rows)list.Items.Add(new ListViewItem(row));}
        finally{list.EndUpdate();}
    }
    static async void LoadStartup(ListView list)
    {
        var state=ListState(list);
        if(state.Rows!=null&&(DateTime.UtcNow-state.At).TotalSeconds<5){ApplyStartupRows(list,state.Rows);return;}
        if(state.Busy)return;
        state.Busy=true;
        try
        {
            state.Rows=await System.Threading.Tasks.Task.Run(delegate
            {
                var rows=new List<string[]>();
                ReadStartupRows(rows,Registry.CurrentUser,@"Software\Microsoft\Windows\CurrentVersion\Run","Текущий");
                ReadStartupRows(rows,Registry.LocalMachine,@"Software\Microsoft\Windows\CurrentVersion\Run","Все");
                ReadStartupRows(rows,Registry.LocalMachine,@"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run","Все (x86)");
                return rows;
            });
            state.At=DateTime.UtcNow;ApplyStartupRows(list,state.Rows);
        }
        catch(Exception ex){if(ListLive(list))list.AccessibleDescription="Автозагрузка: "+ex.Message;}
        finally{state.Busy=false;}
    }

    static Panel MakeGraph(string title, List<float> history, Color color)
    {
        var panel = new Panel { Name = "pulseSurface", Dock = DockStyle.Fill, BackColor = Card, Margin = new Padding(7) };
        typeof(Panel).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(panel, true, null);
        panel.Resize += delegate { panel.Invalidate(); };
        panel.Paint += delegate(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int w = panel.ClientSize.Width, h = panel.ClientSize.Height;
            if (w < 100 || h < 80) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float scale = g.DpiX / 96f;
            Func<int,int> px = v => Math.Max(1,(int)Math.Round(v*scale));
            if (w < px(110) || h < px(80)) return;
            Rectangle plot = new Rectangle(px(17), px(43), w-px(77), h-px(65));
            using (var line = new Pen(Border))
            {
                for (int i = 0; i <= 4; i++)
                {
                    int y = plot.Top + plot.Height*i/4;
                    g.DrawLine(line, plot.Left, y, plot.Right, y);
                    TextRenderer.DrawText(g, (100-i*25).ToString()+"%", panel.Font,
                        new Rectangle(plot.Right+px(6), y-px(10), px(49), px(20)), Muted,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                }
                for (int i = 0; i <= 6; i++)
                {
                    int x = plot.Left + plot.Width*i/6;
                    g.DrawLine(line, x, plot.Top, x, plot.Bottom);
                }
            }
            float last = history.Count == 0 ? 0 : history[history.Count-1];
            TextRenderer.DrawText(g, title, panel.Font, new Rectangle(px(16), px(6), Math.Max(1,w-px(130)), px(30)), Fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            using (var valueFont = new Font("Segoe UI Semibold", 15f))
                TextRenderer.DrawText(g, last.ToString("0")+"%", valueFont,
                    new Rectangle(w-px(110), px(4), px(96), px(32)), color, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            if (history.Count == 0) return;
            float step = plot.Width / 59f;
            float phase = Math.Min(1f, sinceData.ElapsedMilliseconds / (float)interval);
            float start = plot.Right - (history.Count - 1) * step + (1 - phase) * step;
            PointF[] stroke = new PointF[history.Count + 1];
            for (int i = 0; i < history.Count; i++)
                stroke[i] = new PointF(start + i*step, plot.Bottom - plot.Height*history[i]/100f);
            // A flat continuation of the latest measurement keeps the right edge filled while scrolling.
            stroke[history.Count] = new PointF(Math.Max(plot.Right, stroke[history.Count-1].X), stroke[history.Count-1].Y);
            var state = g.Save();
            g.SetClip(plot);
            if (history.Count > 1)
            {
                using (var area = new GraphicsPath())
                using (var fill = new LinearGradientBrush(plot, Color.FromArgb(46, color), Color.FromArgb(3, color), LinearGradientMode.Vertical))
                {
                    area.AddLines(stroke);
                    area.AddLine(stroke[stroke.Length-1], new PointF(stroke[stroke.Length-1].X, plot.Bottom));
                    area.AddLine(new PointF(stroke[stroke.Length-1].X, plot.Bottom), new PointF(stroke[0].X, plot.Bottom));
                    area.CloseFigure();
                    g.FillPath(fill, area);
                }
            }
            using (var pen = new Pen(color, Math.Max(1.5f,2f*scale)))
                g.DrawLines(pen, stroke);
            g.Restore(state);
        };
        return panel;
    }

    static void Push(List<float> history, double value)
    {
        history.Add((float)Math.Max(0, Math.Min(100, value)));
        if (history.Count > 60) history.RemoveAt(0);
    }

    static void AddButton(Control parent, string text, Action action)
    {
        var b = new Button { Text = text, AccessibleName = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(3, 3, 3, 3) };
        b.Click += delegate { action(); };
        parent.Controls.Add(b);
    }

    internal static string BuildProcessFilter(string text,int kindIndex)
    {
        string raw=(text??"").Trim();
        if(raw.Length>256)raw=raw.Substring(0,256);
        var q=new System.Text.StringBuilder(raw.Length);
        foreach(char c in raw)
        {
            if(c=='\'')q.Append("''");
            else if("[]%*".IndexOf(c)>=0)q.Append('[').Append(c).Append(']');
            else q.Append(c);
        }
        var parts=new List<string>();
        int pid=0;
        bool direct=raw.StartsWith("pid:",StringComparison.OrdinalIgnoreCase)&&
            Int32.TryParse(raw.Substring(4).Trim(),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out pid)&&pid>=0;
        if(direct)parts.Add("[PID] = "+pid.ToString(System.Globalization.CultureInfo.InvariantCulture));
        else if(raw.Length>0)
        {
            string term=q.ToString();
            var or=new List<string>();
            foreach(string column in new[]{"Имя","Описание","Пользователь","Запустил"})
                or.Add("["+column+"] LIKE '%"+term+"%'");
            if(Int32.TryParse(raw,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out pid)&&pid>=0)
                or.Add("[PID] = "+pid.ToString(System.Globalization.CultureInfo.InvariantCulture));
            parts.Add("("+String.Join(" OR ",or.ToArray())+")");
        }
        if(kindIndex>=1&&kindIndex<=3)
            parts.Add(new[]{"[Порядок] <= 1","[Порядок] = 2","[Порядок] = 3"}[kindIndex-1]);
        return String.Join(" AND ",parts.ToArray());
    }

    void ApplyFilter()
    {
        string next=BuildProcessFilter(search.Text,kind.SelectedIndex);
        var view=table.DefaultView;
        if(String.Equals(view.RowFilter,next,StringComparison.Ordinal))return;
        int selected=SelectedPid();long oldBirth;
        iconBirths.TryGetValue(selected,out oldBirth);
        int preferred=grid.CurrentCell==null?-1:grid.CurrentCell.ColumnIndex;
        try
        {
            view.RowFilter=next;
            // A filtered-out selection must not silently become the first
            // unrelated process. Restore only the previously selected object.
            grid.CurrentCell=null;grid.ClearSelection();
            if(selected>=0&&oldBirth>0)
                foreach(DataGridViewRow row in grid.Rows)
                {
                    long currentBirth;
                    if(row.Cells["PID"].Value is int&&(int)row.Cells["PID"].Value==selected&&
                       iconBirths.TryGetValue(selected,out currentBirth)&&currentBirth==oldBirth)
                    {SelectVisibleCell(row,preferred);break;}
                }
        }
        catch(System.Data.EvaluateException){status.Text="Некорректный поисковый запрос.";}
        catch(System.Data.SyntaxErrorException){status.Text="Некорректный поисковый запрос.";}
    }
    int SelectedPid()
    {
        return grid.CurrentRow!=null&&grid.CurrentRow.Selected&&grid.CurrentRow.Cells["PID"].Value is int?(int)grid.CurrentRow.Cells["PID"].Value:-1;
    }
    void SelectVisibleCell(DataGridViewRow row,int preferred)
    {
        if(row==null||!row.Visible)return;
        DataGridViewCell cell=null;
        if(preferred>=0&&preferred<grid.Columns.Count&&grid.Columns[preferred].Visible)cell=row.Cells[preferred];
        else if(grid.Columns.Contains("Имя")&&grid.Columns["Имя"].Visible)cell=row.Cells["Имя"];
        else
        {
            int display=Int32.MaxValue;
            foreach(DataGridViewColumn col in grid.Columns)
                if(col.Visible&&col.DisplayIndex<display){display=col.DisplayIndex;cell=row.Cells[col.Index];}
        }
        if(cell!=null){grid.CurrentCell=cell;row.Selected=true;}
    }

    class Snap
    {
        public int Id, Threads, Count = 1, ParentId;
        public long Created;
        public string Name, Type, User, Parent, About, Path;
        public object Cpu;
        public double Mem;
    }

    volatile bool busy;
    bool startupReady,monitoringRequested=true,initialSnapshotCommitted;
    long lastSampleStart;
    readonly System.Windows.Forms.Timer startupTimer=new System.Windows.Forms.Timer{Interval=50};
    readonly System.Windows.Forms.Timer metadataTimer=new System.Windows.Forms.Timer{Interval=750};
    readonly System.Windows.Forms.Timer iconRefreshTimer=new System.Windows.Forms.Timer{Interval=125};
    bool ShouldWarmMetadata()
    {
        return startupReady&&!animationClosed&&!IsDisposed&&!Disposing&&monitoringRequested&&HasPendingMetadata&&Visible&&
            WindowState!=FormWindowState.Minimized&&(grid.Visible||treeActive);
    }
    void RefreshMetadataTimer()
    {
        if(animationClosed||IsDisposed||Disposing)return;
        bool wanted=ShouldWarmMetadata();
        if(metadataTimer.Enabled!=wanted)metadataTimer.Enabled=wanted;
    }
    void AutoRefresh()
    {
        if(!startupReady||!monitoringRequested||busy)return;
        long now=Stopwatch.GetTimestamp();
        // Normal and temporary clocks cannot create back-to-back scans.
        if(lastSampleStart!=0&&now-lastSampleStart<Stopwatch.Frequency*6L/10L)return;
        RefreshList();
    }
    static readonly Stopwatch sinceData = Stopwatch.StartNew();
    static int interval = 3000;
    readonly System.Windows.Forms.Timer anim = new System.Windows.Forms.Timer();
    NetworkInterface[] adapters;

    // сбор данных идёт в фоне, поэтому окно не подвисает
    void RefreshList()
    {
        if(!startupReady||busy||IsDisposed||Disposing||!IsHandleCreated)return;
        busy=true;
        lastSampleStart=Stopwatch.GetTimestamp();
        // Read WinForms state on its own thread. The separate Resources
        // page has its own visible-only network sampler; no duplicate scan.
        bool showNetwork=initialSnapshotCommitted&&Visible&&WindowState!=FormWindowState.Minimized&&cards!=null&&cards.Visible;
        if(!System.Threading.ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                var snaps = Collect();
                string net="—";
                try {if(showNetwork)net=NetSpeed();else ResetNetworkCard();}
                catch(Exception){ResetNetworkCard();net="—";}
                BeginInvoke((MethodInvoker)delegate
                {
                    try{if(!IsDisposed&&!Disposing){Apply(snaps,net);initialSnapshotCommitted=true;}}
                    catch(Exception ex){if(!IsDisposed&&!Disposing)status.Text="Не удалось обновить список: "+ex.Message;}
                    finally{busy=false;RefreshMetadataTimer();}
                });
            }
            catch(Exception ex)
            {
                busy=false;
                try{BeginInvoke((MethodInvoker)delegate{if(!IsDisposed&&!Disposing)status.Text="Не удалось получить данные: "+ex.Message;});}catch{}
            }
        }))
        {busy=false;status.Text="Не удалось запустить опрос. Повторите F5."; }
    }

    // One native, read-only snapshot for CPU, memory, parent and thread count.
    // Validate the internal Windows layout against this process, then use the
    // original Process.GetProcesses implementation whenever native parsing fails.
    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int cls, IntPtr buffer, int length, out int needed);
    class NativeProcess
    {
        public int Id, Parent, Session, Threads;
        public long Created, Cpu, Memory;
        public string Name;
    }
    // Sampling scratch is worker-owned; the busy gate prevents overlapping samples.
    readonly Dictionary<int,string> sampleNames=new Dictionary<int,string>();
    readonly HashSet<int> sampleAlive=new HashSet<int>();
    readonly List<int> sampleExpired=new List<int>();
    bool nativeVerified, nativeUnavailable;
    int nativeCapacity=1024*1024;
    static long ReadNativePointer(IntPtr value,int offset,bool wide)
    {return wide?Marshal.ReadInt64(value,offset):(long)(uint)Marshal.ReadInt32(value,offset);}
    static List<NativeProcess> ParseNativeProcesses(IntPtr buffer,int length,bool wide)
    {
        int minimum=wide?152:108;
        int namePointer=wide?64:60, pidOffset=wide?80:68, parentOffset=wide?88:72,
            sessionOffset=wide?100:80, memoryOffset=wide?144:104;
        var result=new List<NativeProcess>();
        var ids=new HashSet<int>();
        int offset=0;
        while(true)
        {
            if(offset<0||length-offset<minimum||result.Count>=100000) throw new InvalidOperationException("Invalid process snapshot.");
            IntPtr entry=IntPtr.Add(buffer,offset);
            int next=Marshal.ReadInt32(entry), threads=Marshal.ReadInt32(entry,4);
            if(threads<0||threads>1000000||(next!=0&&(next<minimum||next>length-offset||(next&3)!=0)))
                throw new InvalidOperationException("Invalid process record.");
            long pid=ReadNativePointer(entry,pidOffset,wide),parent=ReadNativePointer(entry,parentOffset,wide);
            int session=Marshal.ReadInt32(entry,sessionOffset);
            long created=Marshal.ReadInt64(entry,32),user=Marshal.ReadInt64(entry,40),kernel=Marshal.ReadInt64(entry,48);
            long memory=ReadNativePointer(entry,memoryOffset,wide);
            if(pid<0||pid>Int32.MaxValue||parent<0||parent>Int32.MaxValue||session<0||created<0||user<0||kernel<0||
               user>Int64.MaxValue-kernel||memory<0||!ids.Add((int)pid))
                throw new InvalidOperationException("Invalid process values.");
            int nameBytes=(ushort)Marshal.ReadInt16(entry,56), maximum=(ushort)Marshal.ReadInt16(entry,58);
            string name;
            if(nameBytes==0)
            {if(pid==0)name="Idle";else if(pid==4)name="System";else throw new InvalidOperationException("Missing process name.");}
            else
            {
                long address=ReadNativePointer(entry,namePointer,wide),baseAddress=wide?buffer.ToInt64():(long)(uint)buffer.ToInt32();
                long relative=address-baseAddress;
                if((nameBytes&1)!=0||nameBytes>maximum||nameBytes>32766||relative<0||relative>length-nameBytes)
                    throw new InvalidOperationException("Invalid process name pointer.");
                name=Marshal.PtrToStringUni(IntPtr.Add(buffer,(int)relative),nameBytes/2);
                if(String.IsNullOrEmpty(name))throw new InvalidOperationException("Missing process name.");
                if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name=name.Substring(0,name.Length-4);
            }
            result.Add(new NativeProcess{Id=(int)pid,Parent=(int)parent,Session=session,Threads=threads,
                Created=created,Cpu=user+kernel,Memory=memory,Name=name});
            if(next==0)break;
            offset+=next;
        }
        if(result.Count==0)throw new InvalidOperationException("Empty process snapshot.");
        return result;
    }
    List<NativeProcess> NativeProcesses()
    {
        const int limit=64*1024*1024;
        while(nativeCapacity<=limit)
        {
            IntPtr buffer=Marshal.AllocHGlobal(nativeCapacity);
            try
            {
                int needed;
                int result=NtQuerySystemInformation(5,buffer,nativeCapacity,out needed);
                if(result==unchecked((int)0xC0000004)||result==unchecked((int)0xC0000023))
                {
                    long proposed=Math.Max(nativeCapacity*2L,(long)needed+65536);
                    if(proposed>limit)throw new InvalidOperationException("Native process snapshot exceeds limit.");
                    nativeCapacity=(int)proposed;continue;
                }
                if(result!=0||needed<=0||needed>nativeCapacity)throw new InvalidOperationException("Native process query failed.");
                return ParseNativeProcesses(buffer,needed,IntPtr.Size==8);
            }
            finally{Marshal.FreeHGlobal(buffer);}
        }
        throw new InvalidOperationException("Native process snapshot exceeds limit.");
    }
    static bool VerifyNativeLayout(List<NativeProcess> processes)
    {
        try
        {
            using(var self=Process.GetCurrentProcess())
            {
                NativeProcess match=processes.Find(delegate(NativeProcess x){return x.Id==self.Id;});
                long born,exited,kernel,user;
                long working=self.WorkingSet64;
                return match!=null&&match.Threads>0&&Math.Abs(match.Threads-self.Threads.Count)<64&&
                    match.Memory>0&&working>0&&Math.Abs((double)match.Memory-working)<Math.Max(32*1048576.0,working*0.75)&&match.Session==self.SessionId&&
                    GetProcessTimes(self.Handle,out born,out exited,out kernel,out user)&&born==match.Created&&
                    String.Equals(match.Name,self.ProcessName,StringComparison.OrdinalIgnoreCase)&&match.Cpu<=kernel+user;
            }
        }
        catch(Exception){return false;}
    }
    static object SampleCpu(long created,long total,long tick,CpuMark previous)
    {
        if(created<=0||previous==null||previous.Created!=created||tick<=previous.Tick||total<previous.Cpu)return DBNull.Value;
        double seconds=(tick-previous.Tick)/(double)Stopwatch.Frequency;
        return Math.Max(0,Math.Min(100,Math.Round((total-previous.Cpu)/10000000.0/seconds/Environment.ProcessorCount*100,1)));
    }
    List<Snap> Collect()
    {
        if(!nativeUnavailable)
        {
            List<NativeProcess> processes=null;
            long sampleTick=0;
            try
            {
                processes=NativeProcesses();
                sampleTick=watch.ElapsedTicks;
                if(!nativeVerified)
                {
                    nativeVerified=VerifyNativeLayout(processes);
                    if(!nativeVerified)throw new InvalidOperationException("Unexpected process layout.");
                }
            }
            catch(Exception){nativeUnavailable=true;}
            if(processes!=null&&!nativeUnavailable)return CollectNative(processes,sampleTick);
        }
        return CollectLegacy();
    }
    Info QueueMetadata(int pid,string name,int session,long born,int parent,long tick)
    {
        Info info;long retry;
        bool same=infos.TryGetValue(pid,out info)&&info.Created==born&&info.Name==name&&info.Session==session;
        if(!same)
        {
            unavailableUntil.Remove(pid);
            info=new Info{Pid=pid,Name=name,Session=session,Created=born,Parent=parent};
            infos[pid]=info;
            if(born>0&&pid>0)MarkPending(info);
            else unavailableUntil[pid]=tick+30L*Stopwatch.Frequency;
        }
        else
        {
            // Native parent is known on the first sample. Legacy parent
            // comes from the bounded metadata query instead.
            if(parent>=0)info.Parent=parent;
            if(info.PendingOrder==0&&born>0&&unavailableUntil.TryGetValue(pid,out retry)&&tick>=retry)
                MarkPending(info);
        }
        if(info.PendingOrder!=0)pendingMetadata.Add(info);
        return info;
    }

    void MarkPending(Info info)
    {
        info.PendingOrder=++nextMetadataOrder;
        info.User="Уточняется";
        info.About="Сведения загружаются";
        info.Path=null;
    }

    // First paint gets the complete raw snapshot with zero cold metadata
    // calls. Subsequent snapshots process the oldest pending identities
    // first. One slow OS call may exceed the soft time slice, but no second
    // call starts past the deadline. Unknown access is retried later.
    void EnrichMetadata(bool native)
    {
        int attempted=0;
        if(!metadataFirstSnapshot&&pendingMetadata.Count>0)
        {
            pendingMetadata.Sort(delegate(Info a,Info b){return a.PendingOrder.CompareTo(b.PendingOrder);});
            long start=Stopwatch.GetTimestamp();
            long budget=Math.Max(1,Stopwatch.Frequency/50); // ~20ms
            foreach(Info pending in pendingMetadata)
            {
                if(attempted>=16||(attempted>0&&Stopwatch.GetTimestamp()-start>=budget))break;
                attempted++;
                Info info=new Info();
                IntPtr handle=OpenProcess(0x1000,false,pending.Pid);
                bool verified=false;
                try
                {
                    long born,exited,kernel,user;
                    if(handle!=IntPtr.Zero&&GetProcessTimes(handle,out born,out exited,out kernel,out user)&&
                        born==pending.Created&&exited==0)
                    {info=ReadInfo(handle);verified=true;}
                }
                catch(Exception){info=new Info();verified=false;}
                finally{if(handle!=IntPtr.Zero)CloseHandle(handle);}
                info.Pid=pending.Pid;info.Name=pending.Name;info.Session=pending.Session;info.Created=pending.Created;
                if(native)info.Parent=pending.Parent;
                else if(!verified)info.Parent=-1;
                infos[info.Pid]=info;
                if(verified&&info.Path!=null)unavailableUntil.Remove(info.Pid);
                else unavailableUntil[info.Pid]=watch.ElapsedTicks+30L*Stopwatch.Frequency;
            }
        }
        metadataFirstSnapshot=false;
        HasPendingMetadata=pendingMetadata.Count>attempted;
        pendingMetadata.Clear();
    }

    void FinishSnapshot(List<Snap> result,Dictionary<int,bool> windows,HashSet<int> alive,bool native)
    {
        RemoveMissing(lastCpu,alive,sampleExpired);
        RemoveMissing(infos,alive,sampleExpired);
        RemoveMissing(unavailableUntil,alive,sampleExpired);
        if(metadataFirstSnapshot&&pendingMetadata.Count>1&&windows.Count>0)
        {
            // Visible applications get their names/owners/icons first,
            // but only on the initial queue. Later arrivals cannot jump
            // ahead of the remaining FIFO, so no background starvation.
            pendingMetadata.Sort(delegate(Info a,Info b)
            {
                bool visibleA=windows.ContainsKey(a.Pid),visibleB=windows.ContainsKey(b.Pid);
                return visibleA==visibleB?a.PendingOrder.CompareTo(b.PendingOrder):(visibleA?-1:1);
            });
            for(int i=0;i<pendingMetadata.Count;i++)pendingMetadata[i].PendingOrder=i+1L;
            nextMetadataOrder=pendingMetadata.Count;
        }
        EnrichMetadata(native);
        var names=sampleNames;names.Clear();
        foreach(var snap in result)names[snap.Id]=snap.Name;
        foreach(var snap in result)
        {
            Info info=infos[snap.Id];
            snap.User=info.User;snap.About=info.About;snap.Path=info.Path;
            snap.Type=TypeOf(snap.Name,info.Session,snap.Id,info,windows);
            snap.ParentId=info.Parent;
            string parent;
            snap.Parent=names.TryGetValue(info.Parent,out parent)?parent:
                info.PendingOrder!=0&&info.Parent<0?"Уточняется":info.Parent<0?"нет доступа":"уже закрыт";
        }
    }

    List<Snap> CollectNative(List<NativeProcess> processes,long tick)
    {
        var result=new List<Snap>(processes.Count);
        var windows=Windows();
        var alive=sampleAlive;alive.Clear();
        pendingMetadata.Clear();
        foreach(var p in processes)
        {
            var snap=new Snap{Id=p.Id,Name=p.Name,Created=p.Created,ParentId=p.Parent,Threads=p.Threads,
                Mem=Math.Round(p.Memory/1048576.0),Cpu=DBNull.Value};
            CpuMark previous;
            lastCpu.TryGetValue(p.Id,out previous);
            if(p.Id!=0)snap.Cpu=SampleCpu(p.Created,p.Cpu,tick,previous);
            if(previous==null)lastCpu[p.Id]=previous=new CpuMark();
            previous.Created=p.Created;previous.Cpu=p.Cpu;previous.Tick=tick;
            QueueMetadata(p.Id,p.Name,p.Session,p.Created,p.Parent,tick);
            result.Add(snap);alive.Add(p.Id);
        }
        FinishSnapshot(result,windows,alive,true);
        return result;
    }

    List<Snap> CollectLegacy()
    {
        var result=new List<Snap>();
        var windows=Windows();
        var alive=sampleAlive;alive.Clear();
        pendingMetadata.Clear();
        foreach(var p in Process.GetProcesses())
        {
            using(p)
            {
                try
                {
                    var snap=new Snap{Id=p.Id,Name=p.ProcessName,Cpu=DBNull.Value,
                        Mem=Math.Round(p.WorkingSet64/1048576.0),Threads=p.Threads.Count};
                    int session=p.SessionId;
                    long tick=watch.ElapsedTicks,retry;
                    Info cached;
                    bool known=infos.TryGetValue(snap.Id,out cached)&&cached.Name==snap.Name&&cached.Session==session;
                    // Legacy needs a per-PID timing handle for exact CPU/identity.
                    // Previously denied identities retry after 30 seconds.
                    bool query=!known||cached.Created>0||!unavailableUntil.TryGetValue(snap.Id,out retry)||tick>=retry;
                    IntPtr handle=query?OpenProcess(0x1000,false,snap.Id):IntPtr.Zero;
                    try
                    {
                        long born=0,terminated=0,kernel=0,user=0;
                        bool timed=handle!=IntPtr.Zero&&GetProcessTimes(handle,out born,out terminated,out kernel,out user)&&terminated==0;
                        if(timed)
                        {
                            tick=watch.ElapsedTicks;snap.Created=born;
                            long total=kernel+user;
                            CpuMark previous;
                            lastCpu.TryGetValue(snap.Id,out previous);
                            if(snap.Id!=0)snap.Cpu=SampleCpu(born,total,tick,previous);
                            if(previous==null)lastCpu[snap.Id]=previous=new CpuMark();
                            previous.Created=born;previous.Cpu=total;previous.Tick=tick;
                        }
                        else lastCpu.Remove(snap.Id);
                        Info info=QueueMetadata(snap.Id,snap.Name,session,snap.Created,-1,tick);
                        if(query&&!timed)unavailableUntil[snap.Id]=tick+30L*Stopwatch.Frequency;
                        result.Add(snap);alive.Add(snap.Id);
                    }
                    finally{if(handle!=IntPtr.Zero)CloseHandle(handle);}
                }
                catch(InvalidOperationException){}
                catch(System.ComponentModel.Win32Exception){}
                catch(NotSupportedException){}
            }
        }
        FinishSnapshot(result,windows,alive,false);
        return result;
    }

    static void RemoveMissing<T>(Dictionary<int,T> cache,HashSet<int> alive,List<int> expired)
    {
        // Enumerate first, then remove. Reuse only IDs of exited processes.
        expired.Clear();
        foreach(var pair in cache)if(!alive.Contains(pair.Key))expired.Add(pair.Key);
        foreach(int id in expired)cache.Remove(id);
        expired.Clear();
    }

    static void Set(DataRow row, string column, object value)
    {
        if (Equals(row[column], value)) return;
        if (!row.HasVersion(DataRowVersion.Proposed)) row.BeginEdit();
        row[column] = value;
    }

    void Apply(List<Snap> snaps, string net)
    {
        bool visibleGrid=grid.Visible&&Visible&&WindowState!=FormWindowState.Minimized;
        bool selecting=visibleGrid&&Control.MouseButtons!=MouseButtons.None&&grid.ClientRectangle.Contains(grid.PointToClient(Cursor.Position));
        bool menuOpen=grid.ContextMenuStrip!=null&&grid.ContextMenuStrip.Visible;
        if (table.Rows.Count == 0 || (visibleGrid && !selecting && !menuOpen))
        {
            var previousMembers=members;
            try
            {
                UpdateTable(grouping.Checked ? Group(snaps) : Ungroup(snaps));
                CaptureActionSnapshot(snaps);
            }
            catch{members=previousMembers;throw;}
        }
        UpdateStats(snaps.Count, net);
        Record(snaps);
        UpdateProcessTools(snaps);
    }

    static void InsertTop(List<Usage> list, string name, double value)
    {
        int i = 0;
        while (i < list.Count && list[i].Value >= value) i++;
        if (i >= 5) return;
        list.Insert(i, new Usage { Name = name, Value = value });
        if (list.Count > 5) list.RemoveAt(list.Count - 1);
    }

    void Record(List<Snap> snaps)
    {
        TrackLeaks(snaps);
        if(widget!=null)widgetText.Text="ЦП "+cpuText+"   ОЗУ "+ramText;
        if(!cpuSampleValid||!ramSampleValid){highLoad=0;return;}
        var sample=new Sample{Time=DateTime.Now,Cpu=cpuHistory[cpuHistory.Count-1],Ram=ramHistory[ramHistory.Count-1]};
        foreach(var snap in snaps)
        {
            if(snap.Id==0)continue;
            if(snap.Cpu is double)InsertTop(sample.TopCpu,snap.Name,(double)snap.Cpu);
            InsertTop(sample.TopRam,snap.Name,snap.Mem);
        }
        recorder.Add(sample);
        highLoad=sample.Cpu>=90||sample.Ram>=92?highLoad+1:0;
        if(highLoad>=3&&(!Visible||WindowState==FormWindowState.Minimized)&&tray!=null&&
           (DateTime.Now-lastAlert).TotalMinutes>=5)
        {
            var top=sample.Cpu>=90?sample.TopCpu:sample.TopRam;
            if(top.Count>0)
            {
                lastAlert=DateTime.Now;
                tray.ShowBalloonTip(5000,"Компьютер сильно загружен",
                    String.Format("ЦП {0:0}%, память {1:0}%. Больше всех: {2}",sample.Cpu,sample.Ram,top[0].Name),ToolTipIcon.Warning);
            }
        }
    }

    static double CpuOf(Snap s)
    {
        return s.Cpu is double ? (double)s.Cpu : 0;
    }

    // замечает программы, память которых растёт и не освобождается
    readonly HashSet<int> growthAlive=new HashSet<int>();
    readonly List<int> growthExpired=new List<int>();
    void TrackLeaks(List<Snap> snaps)
    {
        var alive=growthAlive;alive.Clear();
        DateTime now=DateTime.Now;
        foreach (var x in snaps)
        {
            alive.Add(x.Id);
            Growth g;
            if (!growth.TryGetValue(x.Id, out g) || g.Name != x.Name || g.Created != x.Created || x.Mem < g.Previous * 0.9)
                growth[x.Id] = g = new Growth { Start = x.Mem, Since = now, Name = x.Name, Created = x.Created };
            g.Previous = x.Mem;
        }
        RemoveMissing(growth,alive,growthExpired);
    }

    void ToggleWidget()
    {
        if (widget != null) { widget.Close(); return; }
        widget = new Form { FormBorderStyle = FormBorderStyle.None, TopMost = true, ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual, Size = new Size(200, 44), BackColor = Card, Opacity = 0.9 };
        Rectangle area = Screen.PrimaryScreen.WorkingArea;
        widget.Location = new Point(area.Right - 216, area.Top + 16);
        widgetText = new Label { Dock = DockStyle.Fill, ForeColor = Fore, TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI Semibold", 11f), Text = "ЦП " + cpuText + "   ОЗУ " + ramText };
        widget.Controls.Add(widgetText);
        Point grab = Point.Empty;
        widgetText.MouseDown += delegate(object s, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) grab = e.Location;
        };
        widgetText.MouseMove += delegate(object s, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                widget.Location = new Point(widget.Left + e.X - grab.X, widget.Top + e.Y - grab.Y);
        };
        widgetText.MouseUp += delegate(object s, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) widget.Close();
        };
        widget.FormClosed += delegate { widget = null; };
        widget.Show();
    }

    // показывает тяжёлые фоновые программы; закрывает только отмеченные пользователем
    void GameMode()
    {
        if(actionBusy)return;
        string[] keep={"steam","stalcraft","stalzone","exbo","java","anticheat","battleye","eac","pulsetask",
            "nvidia","nvcontainer","amd","radeon","audiodg","msmpeng","antivirus","avast","kaspersky","avp"};
        var chosenTargets=new List<ActionTarget>();
        using(var window=new Form{Text="Игровой режим",Size=new Size(520,520),StartPosition=FormStartPosition.CenterParent})
        {
            var list=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true,BorderStyle=BorderStyle.None};
            foreach(DataRow row in table.Rows)
            {
                ActionTarget target;int id=(int)row["PID"];string name=Convert.ToString(row["Имя"]);
                if(!actionSnapshot.TryGetValue(id,out target)||!SnapshotCanAct(target)||(double)row["Память МБ"]<80||
                   Array.Exists(keep,delegate(string k){return name.IndexOf(k,StringComparison.OrdinalIgnoreCase)>=0;}))continue;
                chosenTargets.Add(target);list.Items.Add(String.Format("{0} ({1}, {2:0} МБ)",name,row["Тип"],row["Память МБ"]));
            }
            var close=new Button{Text="Закрыть отмеченные",Dock=DockStyle.Bottom,Height=40,DialogResult=DialogResult.OK};
            var hint=new Label{Dock=DockStyle.Top,Height=48,Text="Отметьте знакомые программы. Они могут предложить сохранить работу."};
            window.Controls.Add(list);window.Controls.Add(hint);window.Controls.Add(close);Paint_(window);list.BackColor=Card;
            if(window.ShowDialog(this)!=DialogResult.OK||list.CheckedIndices.Count==0)return;
            int asked=0,skipped=0;
            foreach(int index in list.CheckedIndices)
            {
                var target=chosenTargets[index];
                IntPtr handle=OpenVerifiedAction(target,0,false);
                if(handle==IntPtr.Zero){skipped++;continue;}
                try
                {
                    bool sent=false;
                    foreach(IntPtr app in AppWindows())
                    {
                        int pid;GetWindowThreadProcessId(app,out pid);
                        if(pid==target.Id&&SameIdentity(handle,target)&&IsWindow(app))
                            sent|=PostMessage(app,0x0010,IntPtr.Zero,IntPtr.Zero);
                    }
                    if(sent)asked++;else skipped++;
                }
                finally{CloseHandle(handle);}
            }
            MessageBox.Show(this,String.Format("Запрос на закрытие отправлен: {0}. Без окна или недоступны: {1}.",asked,skipped),"Игровой режим");
        }
    }

    // объясняет простыми словами, что мешает прямо сейчас
    void Diagnose()
    {
        var text = new System.Text.StringBuilder();
        Sample last = recorder.Last;
        if (last == null) return;
        if (last.Cpu >= 80 && last.TopCpu.Count > 0)
            text.AppendLine("• Процессор загружен. Больше всех: " + last.TopCpu[0].Name + ".");
        if (last.Ram >= 85 && last.TopRam.Count > 0)
            text.AppendLine("• Мало свободной памяти. Больше всех занимает: " + last.TopRam[0].Name + ".");
        foreach (DataRow row in table.Rows)
            if (Convert.ToString(row["Тип"]) == "Не отвечает") text.AppendLine("• Зависла программа: " + row["Имя"] + ".");
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (d.DriveType == DriveType.Fixed && d.IsReady && d.AvailableFreeSpace < d.TotalSize / 10)
                    text.AppendLine("• На диске " + d.Name + " меньше 10% свободного места.");
            }
            catch (IOException) { }
        }
        foreach (var g in growth.Values)
            if (g.Previous - g.Start >= 300 && (DateTime.Now - g.Since).TotalMinutes >= 10)
                text.AppendLine(string.Format("• Возможная утечка: {0}, память выросла на {1:0} МБ за {2:0} мин.",
                    g.Name, g.Previous - g.Start, (DateTime.Now - g.Since).TotalMinutes));
        if (text.Length == 0) text.Append("Явных проблем с процессором, памятью и местом на дисках не видно.");
        MessageBox.Show(text.ToString(), "Что тормозит сейчас");
    }

    static int OrderOf(string type)
    {
        return type == "Не отвечает" ? 0 : type == "Приложение" ? 1 : type == "Фоновый" ? 2 : type == "Уточняется" ? 4 : 3;
    }

    List<Snap> Ungroup(List<Snap> snaps)
    {
        members=new Dictionary<int,List<int>>();
        return snaps;
    }

    // одна строка на программу: память и ЦП копий складываются
    List<Snap> Group(List<Snap> snaps)
    {
        var sorted = new List<Snap>(snaps);
        sorted.Sort(delegate(Snap a, Snap b)
        {
            int c = OrderOf(a.Type).CompareTo(OrderOf(b.Type)); // главной будет копия с окном
            return c != 0 ? c : a.Id.CompareTo(b.Id);
        });
        var groups = new Dictionary<string, Snap>();
        var result = new List<Snap>();
        members = new Dictionary<int, List<int>>();
        foreach (var x in sorted)
        {
            string key = x.User=="Уточняется" ? "pending:"+x.Id : "known:"+x.Name+"|"+x.User+"|"+(x.Type=="Windows");
            Snap head;
            if (!groups.TryGetValue(key, out head))
            {
                head = new Snap { Id = x.Id, Created = x.Created, ParentId=x.ParentId, Path=x.Path, Name = x.Name, Type = x.Type, User = x.User, Parent = x.Parent, About = x.About,
                    Cpu = x.Cpu, Mem = x.Mem, Threads = x.Threads };
                groups[key] = head;
                result.Add(head);
                members[head.Id] = new List<int> { x.Id };
                continue;
            }
            head.Count++;
            head.Mem += x.Mem;
            head.Threads += x.Threads;
            if (x.Cpu is double) head.Cpu = Math.Round((head.Cpu is double ? (double)head.Cpu : 0) + (double)x.Cpu, 1);
            members[head.Id].Add(x.Id);
        }
        return result;
    }

    bool KillGroup(int id)
    {
        List<int> ids;
        if(!members.TryGetValue(id,out ids)||ids.Count<2)return false;
        var targets=new List<ActionTarget>();
        foreach(int pid in ids)
        {
            ActionTarget target;
            if(actionSnapshot.TryGetValue(pid,out target)&&SnapshotCanAct(target))targets.Add(target);
        }
        if(targets.Count==0){MessageBox.Show(this,"Нет подтверждённых процессов для завершения.");return true;}
        string name=Convert.ToString(grid.CurrentRow.Cells["Имя"].Value);
        if(MessageBox.Show(this,"Завершить "+targets.Count+" подтверждённых копий "+name+"?\n"+
            "Защищённые и новые процессы пропускаются. Несохранённые данные могут пропасть.",
            "Подтверждение",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
            TerminateTargets(targets,"Завершение группы");
        return true;
    }

    readonly Dictionary<int,DataRow> tableRows=new Dictionary<int,DataRow>();
    readonly HashSet<int> tableAlive=new HashSet<int>();
    void UpdateTable(List<Snap> snaps)
    {
        int selected=SelectedPid();
        long selectedBirth;
        bool hadBirth=iconBirths.TryGetValue(selected,out selectedBirth);
        int column=grid.CurrentCell==null?-1:grid.CurrentCell.ColumnIndex;
        int scroll=grid.FirstDisplayedScrollingRowIndex, firstPid=-1;
        if(scroll>=0&&scroll<grid.Rows.Count&&grid.Rows[scroll].Cells["PID"].Value is int)
            firstPid=(int)grid.Rows[scroll].Cells["PID"].Value;
        var oldRows=tableRows;oldRows.Clear();
        foreach(DataRow row in table.Rows)oldRows[(int)row["PID"]]=row;
        var alive=tableAlive;alive.Clear();
        grid.SuspendLayout();
        bool bulk=false;
        try
        {
            // Suppress repeated DataView resort/list-change events for a large
            // snapshot. The primary-key map is captured before disabling
            // index maintenance.
            bool batch=snaps.Count>=96;
            if(batch)processBinding.RaiseListChangedEvents=false;
            try
            {
                if(batch){table.BeginLoadData();bulk=true;}
                foreach(var snap in snaps)
                {
                    DataRow row;
                    bool isNew=!oldRows.TryGetValue(snap.Id,out row);
                    if(isNew){row=table.NewRow();row["PID"]=snap.Id;}
                    long cachedBirth;string cachedPath;
                    if((iconBirths.TryGetValue(snap.Id,out cachedBirth)&&cachedBirth!=snap.Created)||
                        (iconPaths.TryGetValue(snap.Id,out cachedPath)&&!String.Equals(cachedPath,snap.Path,StringComparison.OrdinalIgnoreCase)))
                        ReleaseIcon(snap.Id);
                    iconBirths[snap.Id]=snap.Created;iconPaths[snap.Id]=snap.Path;
                    Set(row,"Имя",snap.Name);
                    Set(row,"ЦП %",snap.Cpu);
                    Set(row,"Память МБ",snap.Mem);
                    Set(row,"Потоки",snap.Threads);
                    Set(row,"Копий",snap.Count);
                    Set(row,"Описание",snap.About);
                    Set(row,"Тип",snap.Type);
                    Set(row,"Пользователь",snap.User);
                    Set(row,"Запустил",snap.Parent);
                    Set(row,"Порядок",OrderOf(snap.Type));
                    if(row.HasVersion(DataRowVersion.Proposed))row.EndEdit();
                    if(isNew)table.Rows.Add(row);
                    alive.Add(snap.Id);
                }
                foreach(var pair in oldRows)
                    if(!alive.Contains(pair.Key))
                    {table.Rows.Remove(pair.Value);ReleaseIcon(pair.Key);iconBirths.Remove(pair.Key);}
            }
            finally
            {
                try{if(bulk)table.EndLoadData();}
                finally
                {
                    if(batch){processBinding.RaiseListChangedEvents=true;processBinding.ResetBindings(false);}
                }
            }

            long currentBirth;
            bool sameIdentity=selected>=0&&iconBirths.TryGetValue(selected,out currentBirth)&&
                (!hadBirth||selectedBirth==currentBirth);
            if(!sameIdentity||SelectedPid()!=selected||grid.CurrentRow==null||!grid.CurrentRow.Selected)
            {
                grid.CurrentCell=null;grid.ClearSelection();
                if(sameIdentity)
                    foreach(DataGridViewRow r in grid.Rows)
                    {
                        if(!(r.Cells["PID"].Value is int)||(int)r.Cells["PID"].Value!=selected)continue;
                        SelectVisibleCell(r,column);break;
                    }
            }
            if(scroll>=0&&grid.Rows.Count>0)
            {
                int target=Math.Min(scroll,grid.Rows.Count-1);
                // At the top, leave sorted leading rows visible. When the
                // reader scrolled, keep their first visible process stable.
                if(scroll>0&&firstPid>=0)
                    foreach(DataGridViewRow r in grid.Rows)
                        if(r.Cells["PID"].Value is int&&(int)r.Cells["PID"].Value==firstPid){target=r.Index;break;}
                try{grid.FirstDisplayedScrollingRowIndex=target;}catch(InvalidOperationException){}catch(ArgumentOutOfRangeException){}
            }
        }
        finally{oldRows.Clear();alive.Clear();grid.ResumeLayout();}
    }

    bool animationClosed;
    bool ShouldAnimateGraphs()
    {
        return !animationClosed&&!IsDisposed&&!Disposing&&Visible&&WindowState!=FormWindowState.Minimized&&
               timer.Enabled&&cpuGraph!=null&&ramGraph!=null&&cpuGraph.Visible&&ramGraph.Visible&&
               sinceData.ElapsedMilliseconds<=interval+anim.Interval;
    }
    void RefreshGraphAnimation()
    {
        if(animationClosed||IsDisposed||Disposing)return;
        bool wanted=ShouldAnimateGraphs();
        if(anim.Enabled!=wanted)anim.Enabled=wanted;
    }

    void UpdateStats(int count,string net)
    {
        long idle,kernel,user;double load=0;
        cpuSampleValid=false;
        if(GetSystemTimes(out idle,out kernel,out user))
        {
            long total=kernel+user;
            if(cpuBaseline&&total>lastTotal&&idle>=lastIdle)
            {load=Math.Max(0,Math.Min(100,100.0*(1-(double)(idle-lastIdle)/(total-lastTotal))));cpuSampleValid=true;}
            lastIdle=idle;lastTotal=total;cpuBaseline=true;
        }
        else cpuBaseline=false;
        var m=new MemStatus();ramSampleValid=GlobalMemoryStatusEx(m);
        status.Text=String.Format("Процессов: {0}    ОЗУ всего: {1}",count,ramSampleValid?(m.TotalPhys/1073741824.0).ToString("0.0")+" ГБ":"—")+
            (HasPendingMetadata?"    ·    Уточняются сведения…":"");
        cpuText=cpuSampleValid?load.ToString("0")+"%":"—";
        ramText=ramSampleValid?m.Load+"%":"—";
        countText=count.ToString();netText=net;
        if(cpuSampleValid)Push(cpuHistory,load);
        if(ramSampleValid)Push(ramHistory,m.Load);
        sinceData.Restart();RefreshGraphAnimation();
        if(Visible&&WindowState!=FormWindowState.Minimized)
        {
            if(cards!=null&&cards.Visible)cards.Invalidate();
            if(cpuGraph!=null&&cpuGraph.Visible)cpuGraph.Invalidate();
            if(ramGraph!=null&&ramGraph.Visible)ramGraph.Invalidate();
        }
    }

    void KillSelected()
    {
        if(IsProtected())return;
        var target=SelectedTarget();
        if(target==null||KillGroup(target.Id))return;
        if(MessageBox.Show(this,"Завершить "+target.Name+" (PID "+target.Id+")?\nНесохранённые данные могут пропасть.",
            "Подтверждение",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
            TerminateTargets(new List<ActionTarget>{target},"Завершение процесса");
    }

    void OpenFolder()
    {
        var target=SelectedTarget();if(target==null)return;
        IntPtr handle=OpenVerifiedAction(target,0,true);
        if(handle==IntPtr.Zero){MessageBox.Show(this,"Процесс уже изменился или завершился.");return;}
        try
        {
            var info=ReadInfo(handle);
            if(String.IsNullOrEmpty(info.Path)||!SameIdentity(handle,target))throw new IOException("Путь процесса недоступен.");
            using(var opened=Process.Start("explorer.exe","/select,\""+info.Path+"\"")){}
        }
        catch(Exception e){MessageBox.Show(this,"Нет доступа к файлу процесса: "+e.Message);}
        finally{CloseHandle(handle);}
    }

    void OpenPulseFolder()
    {
        var target=SelectedTarget();if(target==null)return;
        string explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PulseExplorer","PulseExplorer.exe");
        if(!File.Exists(explorer)){MessageBox.Show(this,"Pulse Explorer не установлен. Используйте «Открыть папку».");return;}
        IntPtr handle=OpenVerifiedAction(target,0,true);
        if(handle==IntPtr.Zero){MessageBox.Show(this,"Процесс уже изменился или завершился.");return;}
        try
        {
            var info=ReadInfo(handle);
            if(String.IsNullOrEmpty(info.Path)||!SameIdentity(handle,target))throw new IOException("Путь процесса недоступен.");
            string folder=Path.GetDirectoryName(info.Path);
            if(String.IsNullOrEmpty(folder))throw new IOException("Папка процесса недоступна.");
            // App's documented --open-folder startup mode; preserve a drive root.
            string argument=Path.Combine(folder,".");
            using(var opened=Process.Start(new ProcessStartInfo(explorer,"--open-folder \""+argument+"\""){UseShellExecute=true})){}
        }
        catch(Exception ex){MessageBox.Show(this,ex.Message);}
        finally{CloseHandle(handle);}
    }

    [STAThread]
    static void Main()
    {
        // Monitoring stays at normal priority; it should not compete with
        // games or the currently active user application.
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool restart=Array.IndexOf(Environment.GetCommandLineArgs(),"--restart")>=0;
        using(var mutex=new System.Threading.Mutex(false,"PulseTask.Single"))
        {
            bool taken=false;
            try
            {
                try{taken=mutex.WaitOne(restart?10000:0);}catch(System.Threading.AbandonedMutexException){taken=true;}
                if(!taken)
                {MessageBox.Show("PulseTask уже запущен. Нажмите Ctrl+Alt+K или значок возле часов.","PulseTask");return;}
                Application.Run(new TaskMan());
            }
            finally{if(taken)mutex.ReleaseMutex();}
        }
    }
}

class Usage { public string Name; public double Value; }

class Sample
{
    public DateTime Time;
    public float Cpu, Ram;
    public readonly List<Usage> TopCpu = new List<Usage>(6);
    public readonly List<Usage> TopRam = new List<Usage>(6);
}

// «чёрный ящик»: хранит последний час нагрузки и показывает виновников
class HistoryView : Panel
{
    public FlowLayoutPanel Bar {get;private set;}
    public ListView Details {get;private set;}
    readonly List<Sample> samples = new List<Sample>();
    Panel chart;
    ComboBox range;
    bool realized;
    Sample selected,displayed;
    DateTime end;
    bool Renderable
    {
        get { if(!realized||Parent==null||!Visible||IsDisposed)return false;var form=FindForm();return form==null||form.WindowState!=FormWindowState.Minimized; }
    }

    public Sample Last { get { return samples.Count == 0 ? null : samples[samples.Count - 1]; } }

    public HistoryView()
    {
        Dock=DockStyle.Fill;
    }

    public void EnsureVisuals()
    {
        if(realized)return;
        Bar=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true};
        Details=new ListView{Dock=DockStyle.Bottom,Height=190,View=View.Details,FullRowSelect=true};
        chart=new Panel{Dock=DockStyle.Fill};
        range=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=110,FlatStyle=FlatStyle.Flat};
        range.Items.AddRange(new object[] { "5 минут", "15 минут", "60 минут" });
        range.SelectedIndex = 1;
        range.SelectedIndexChanged += delegate { chart.Invalidate(); };
        Bar.Controls.Add(range);
        var peak = new Button { Text = "Найти пик", AutoSize = true };
        peak.Click += delegate
        {
            Sample best = null;
            foreach (var x in samples)
                if (x.Time >= DateTime.Now - Span && (best == null || x.Cpu > best.Cpu)) best = x;
            Pick(best);
        };
        Bar.Controls.Add(peak);
        var now = new Button { Text = "К текущему", AutoSize = true };
        now.Click += delegate { selected = null; ShowDetails(Last); chart.Invalidate(); };
        Bar.Controls.Add(now);

        Details.Columns.Add("Время и нагрузка", 230);
        Details.Columns.Add("Программа", 260);
        Details.Columns.Add("Использует", 130);

        typeof(Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(chart, true, null);
        chart.Paint += DrawChart;
        chart.Name = "pulseSurface";
        chart.Resize += delegate { chart.Invalidate(); };
        chart.MouseClick += delegate(object s, MouseEventArgs e)
        {
            DateTime at = end - Span + TimeSpan.FromSeconds(Span.TotalSeconds * e.X / Math.Max(1, chart.Width));
            Sample near = null;
            foreach (var x in samples)
                if (near == null || Math.Abs((x.Time - at).TotalSeconds) < Math.Abs((near.Time - at).TotalSeconds)) near = x;
            Pick(near);
        };
        Controls.Add(chart);
        Controls.Add(Details);
        Controls.Add(Bar);
        realized=true;
        VisibleChanged += delegate { ActivateHistory(); };
    }

    public void ActivateHistory()
    {
        if(Renderable){ShowDetails(selected??Last);chart.Invalidate();}
    }

    TimeSpan Span { get { return TimeSpan.FromMinutes(range.SelectedIndex == 0 ? 5 : range.SelectedIndex == 1 ? 15 : 60); } }

    public void Add(Sample sample)
    {
        DateTime cutoff = sample.Time.AddMinutes(-60);
        if (samples.Count > 0 && sample.Time < samples[samples.Count - 1].Time)
            samples.RemoveAll(delegate(Sample x) { return x.Time > sample.Time; });
        int expired = 0;
        while (expired < samples.Count && samples[expired].Time < cutoff) expired++;
        if (expired > 0) samples.RemoveRange(0, expired);
        samples.Add(sample);
        if (!Renderable) return;
        ShowDetails(selected??sample);
        chart.Invalidate();
    }

    void Pick(Sample sample)
    {
        selected = sample;
        ShowDetails(sample);
        chart.Invalidate();
    }

    void ShowDetails(Sample sample)
    {
        if (sample == null || ReferenceEquals(displayed,sample)) return;
        displayed=sample;
        Details.BeginUpdate();
        Details.Items.Clear();
        string head = string.Format("{0:HH:mm:ss}  ЦП {1:0}%  ОЗУ {2:0}%", sample.Time, sample.Cpu, sample.Ram);
        foreach (var u in sample.TopCpu)
            Details.Items.Add(new ListViewItem(new[] { head, u.Name, u.Value.ToString("0.0") + "% ЦП" }));
        foreach (var u in sample.TopRam)
            Details.Items.Add(new ListViewItem(new[] { head, u.Name, u.Value.ToString("0") + " МБ" }));
        Details.EndUpdate();
    }

    static int LowerBound(List<Sample> items,DateTime time)
    {
        int lo=0,hi=items.Count;
        while(lo<hi){int mid=lo+(hi-lo)/2;if(items[mid].Time<time)lo=mid+1;else hi=mid;}
        return lo;
    }

    void DrawChart(object sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float scale = g.DpiX/96f;
        Func<int,int> px = v => Math.Max(1,(int)Math.Round(v*scale));
        int w = chart.Width, h = chart.Height - px(50), top = px(30);
        if (w < 2 || h < 2) return;
        end = DateTime.Now;
        TimeSpan span=Span;
        DateTime start=end-span;
        double seconds=span.TotalSeconds;
        int first=LowerBound(samples,start);
        using (var lines = new Pen(Color.FromArgb(221, 227, 236)))
            for (int i = 0; i <= 4; i++) g.DrawLine(lines, 0, top + h * i / 4, w, top + h * i / 4);
        using (var cpu = new Pen(Color.FromArgb(37, 103, 213), 2))
        using (var ram = new Pen(Color.FromArgb(117, 77, 193), 2))
            for (int i = Math.Max(1,first+1); i < samples.Count; i++)
            {
                Sample a = samples[i - 1], b = samples[i];
                if ((b.Time - a.Time).TotalSeconds > 30) continue;
                float x1 = (float)(w * (a.Time - start).TotalSeconds / seconds);
                float x2 = (float)(w * (b.Time - start).TotalSeconds / seconds);
                g.DrawLine(cpu, x1, top + h - h * a.Cpu / 100f, x2, top + h - h * b.Cpu / 100f);
                g.DrawLine(ram, x1, top + h - h * a.Ram / 100f, x2, top + h - h * b.Ram / 100f);
            }
        if (selected != null && selected.Time >= start)
        {
            float x = (float)(w * (selected.Time - start).TotalSeconds / seconds);
            g.DrawLine(Pens.SlateGray, x, top, x, top + h);
        }
        TextRenderer.DrawText(g, "ЦП", Font, new Rectangle(px(12), px(5), px(43), px(24)), Color.FromArgb(37, 103, 213),
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        TextRenderer.DrawText(g, "ОЗУ", Font, new Rectangle(px(60), px(5), px(58), px(24)), Color.FromArgb(117, 77, 193),
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        TextRenderer.DrawText(g, "Нажмите на график для просмотра нагрузки", Font,
            new Rectangle(px(120), px(5), Math.Max(1,w-px(130)), px(24)), Color.FromArgb(91, 105, 126),
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }
}


public sealed class PulseResources : UserControl
{
    static readonly Color Ink = Color.FromArgb(28,42,64), Muted = Color.FromArgb(91,105,126);
    static readonly Color Line = Color.FromArgb(221,227,236), Blue = Color.FromArgb(37,103,213), Green = Color.FromArgb(0,130,112);
    readonly System.Windows.Forms.Timer timer;
    readonly HistoryGraph diskGraph, netGraph;
    readonly ListView drives, adapters;
    readonly Label summary, status;
    Form host;
    Session current;
    Snapshot shown;
    bool disposed;

    public PulseResources()
    {
        Name = "pulseSurface"; BackColor = Color.White;
        AutoScaleMode = AutoScaleMode.Dpi;
        AccessibleName = "Ресурсы системы";
        var rows = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount=1, RowCount=7, Padding=new Padding(8), Name="pulseSurface" };
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        rows.RowStyles.Add(new RowStyle(SizeType.Absolute,35));
        rows.RowStyles.Add(new RowStyle(SizeType.Percent,42));
        rows.RowStyles.Add(new RowStyle(SizeType.Absolute,28));
        rows.RowStyles.Add(new RowStyle(SizeType.Percent,24));
        rows.RowStyles.Add(new RowStyle(SizeType.Absolute,28));
        rows.RowStyles.Add(new RowStyle(SizeType.Percent,34));
        rows.RowStyles.Add(new RowStyle(SizeType.Absolute,26));
        summary = TextLabel("Время работы: —   •   Выделено памяти: —");
        rows.Controls.Add(summary,0,0);
        var plots = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=2, RowCount=1, Margin=new Padding(0), Name="pulseSurface" };
        plots.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        plots.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        plots.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        diskGraph = new HistoryGraph("Диски", "Чтение", "Запись");
        netGraph = new HistoryGraph("Сетевые интерфейсы", "Получение", "Отправка");
        plots.Controls.Add(diskGraph,0,0); plots.Controls.Add(netGraph,1,0);
        rows.Controls.Add(plots,0,1);
        rows.Controls.Add(TextLabel("Локальные диски   •   свободное место"),0,2);
        drives=MakeList(new[]{"Диск","Лимит","Доступно","Занято*"},new[]{24,26,26,24});
        rows.Controls.Add(drives,0,3);
        rows.Controls.Add(TextLabel("Сеть   •   каждый интерфейс"),0,4);
        adapters=MakeList(new[]{"Адаптер","Состояние","Получение / с","Отправка / с"},new[]{39,21,20,20});
        rows.Controls.Add(adapters,0,5);
        status=TextLabel("Сбор при открытии вкладки.");
        rows.Controls.Add(status,0,6);
        Controls.Add(rows);
        timer=new System.Windows.Forms.Timer { Interval=500 };
        timer.Tick += Tick;
    }

    static Label TextLabel(string text)
    {
        return new Label { Text=text, Dock=DockStyle.Fill, AutoEllipsis=true, TextAlign=ContentAlignment.MiddleLeft,
            ForeColor=Ink, Margin=new Padding(4,0,4,0), Name="pulseSurface" };
    }
    static ListView MakeList(string[] cols,int[] weights)
    {
        var list=new ListView { Dock=DockStyle.Fill, View=View.Details, FullRowSelect=true,
            HideSelection=false, MultiSelect=false, HeaderStyle=ColumnHeaderStyle.Nonclickable,
            BorderStyle=BorderStyle.FixedSingle, UseCompatibleStateImageBehavior=false,
            BackColor=Color.White, ForeColor=Ink, Margin=new Padding(4), Name="pulseSurface" };
        for(int i=0;i<cols.Length;i++) list.Columns.Add(cols[i],100);
        list.Resize += delegate {
            int width=Math.Max(80,list.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-2);
            for(int i=0;i<weights.Length;i++) list.Columns[i].Width=Math.Max(30,width*weights[i]/100);
        };
        return list;
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        host=FindForm();
        if(host!=null) host.Resize+=HostResize;
        UpdateActivity();
    }
    protected override void OnHandleDestroyed(EventArgs e)
    {
        if(host!=null) { host.Resize-=HostResize; host=null; }
        StopSampling();
        base.OnHandleDestroyed(e);
    }
    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e); UpdateActivity();
    }
    void HostResize(object sender,EventArgs e) { UpdateActivity(); }
    bool Active { get { return !disposed && IsHandleCreated && Visible && (host==null || host.WindowState!=FormWindowState.Minimized); } }
    void UpdateActivity()
    {
        if(timer==null || disposed) return;
        if(!Active) { StopSampling(); return; }
        timer.Start();
        StartIfIdle();
    }
    void StopSampling()
    {
        if(timer!=null && !disposed) timer.Stop();
        if(current!=null) current.Cancel.Cancel();
    }
    void StartIfIdle()
    {
        if(current!=null)
        {
            if(!current.Work.IsCompleted) return;
            current.Cancel.Dispose(); current=null;
        }
        if(!Active) return;
        diskGraph.Clear(); netGraph.Clear();
        shown=null; status.Text="Получение текущих данных…";
        current=new Session();
        Session session=current;
        session.Work=Task.Factory.StartNew(delegate { Collect(session); }, CancellationToken.None,
            TaskCreationOptions.LongRunning,TaskScheduler.Default);
    }
    void Tick(object sender,EventArgs e)
    {
        if(!Active) { StopSampling(); return; }
        StartIfIdle();
        if(current==null || current.Cancel.IsCancellationRequested) return;
        Snapshot data;
        lock(current.Gate) data=current.Latest;
        if(data==null || ReferenceEquals(data,shown)) return;
        ShowSample(data);
    }
    void ShowSample(Snapshot data)
    {
        shown=data;
        diskGraph.Add(data.DiskRead,data.DiskWrite);
        netGraph.Add(data.NetRead,data.NetWrite);
        string commit=data.Commit.HasValue && data.Limit.HasValue
            ? Format(data.Commit.Value)+" / "+Format(data.Limit.Value) : "недоступно";
        summary.Text="Время работы: "+(data.Uptime.HasValue ? UptimeText(data.Uptime.Value) : "недоступно")+"   •   Выделено памяти: "+commit;
        Fill(drives,data.Drives);
        Fill(adapters,data.Adapters);
        status.Text="Интервал ~2 с • "+(data.DiskRead.HasValue || data.DiskWrite.HasValue ? "PDH активен" : "Счётчики диска недоступны / разогрев")+
            " • *По доступному лимиту • VPN и виртуальная сеть могут дублировать трафик";
    }
    static void Fill(ListView list,List<string[]> rows)
    {
        if(rows==null) return;
        bool same=list.Items.Count==rows.Count;
        if(same)
            for(int i=0;i<rows.Count;i++)
                if(list.Items[i].Text!=rows[i][0]) { same=false; break; }
        list.BeginUpdate();
        try
        {
            if(!same)
            {
                string selected=list.SelectedItems.Count>0 ? list.SelectedItems[0].Text:null;
                list.Items.Clear();
                foreach(string[] row in rows)
                {
                    var item=new ListViewItem(row);
                    list.Items.Add(item);
                    if(selected!=null && row[0]==selected) item.Selected=true;
                }
            }
            else for(int i=0;i<rows.Count;i++)
                for(int j=1;j<rows[i].Length;j++)
                    if(list.Items[i].SubItems[j].Text!=rows[i][j]) list.Items[i].SubItems[j].Text=rows[i][j];
        }
        finally { list.EndUpdate(); }
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing && !disposed)
        {
            disposed=true;
            if(host!=null) { host.Resize-=HostResize; host=null; }
            StopSampling(); timer.Stop(); timer.Dispose();
            if(current!=null)
            {
                Session old=current; current=null;
                old.Work.ContinueWith(delegate { old.Cancel.Dispose(); },TaskScheduler.Default);
            }
        }
        base.Dispose(disposing);
    }

    sealed class Session
    {
        internal readonly object Gate=new object();
        internal readonly CancellationTokenSource Cancel=new CancellationTokenSource();
        internal Task Work;
        internal Snapshot Latest;
    }
    sealed class Snapshot
    {
        internal double? DiskRead,DiskWrite,NetRead,NetWrite,Commit,Limit,Uptime;
        internal List<string[]> Drives,Adapters;
    }
    sealed class NetMark
    {
        internal long Received,Sent,Tick;
    }
    static void Collect(Session session)
    {
        CancellationToken token=session.Cancel.Token;
        var marks=new Dictionary<string,NetMark>(StringComparer.Ordinal);
        List<string[]> driveRows=null;
        long nextDrive=0;
        using(var disk=new DiskCounters())
        {
            while(!token.IsCancellationRequested)
            {
                var snap=new Snapshot();
                long now=Stopwatch.GetTimestamp();
                disk.Read(out snap.DiskRead,out snap.DiskWrite);
                snap.Adapters=ReadNetwork(marks,token,out snap.NetRead,out snap.NetWrite);
                ReadMemory(snap);
                if(now>=nextDrive)
                {
                    driveRows=ReadDrives(token);
                    nextDrive=Stopwatch.GetTimestamp()+20L*Stopwatch.Frequency;
                }
                snap.Drives=driveRows;
                if(token.IsCancellationRequested) break;
                lock(session.Gate) session.Latest=snap;
                if(token.WaitHandle.WaitOne(2000)) break;
            }
        }
    }
    internal static double? Rate(long before,long after,long beforeTick,long afterTick,long frequency)
    {
        if(before<0 || after<before || beforeTick<0 || afterTick<=beforeTick || frequency<=0) return null;
        double elapsed=(afterTick-beforeTick)/(double)frequency;
        double rate=(after-before)/elapsed;
        return Double.IsNaN(rate)||Double.IsInfinity(rate)||rate<0 ? (double?)null : rate;
    }
    static List<string[]> ReadNetwork(Dictionary<string,NetMark> marks,CancellationToken token,out double? totalRead,out double? totalWrite)
    {
        var rows=new List<string[]>(); var next=new Dictionary<string,NetMark>(StringComparer.Ordinal);
        double read=0,write=0; int active=0,readCount=0,writeCount=0;
        totalRead=totalWrite=null;
        try
        {
            foreach(var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if(token.IsCancellationRequested) break;
                try
                {
                    if(nic.NetworkInterfaceType==NetworkInterfaceType.Loopback) continue;
                    bool up=nic.OperationalStatus==OperationalStatus.Up;
                    double? r=null,w=null;
                    if(up)
                    {
                        active++;
                        var stats=nic.GetIPStatistics();
                        var m=new NetMark { Received=stats.BytesReceived,Sent=stats.BytesSent,Tick=Stopwatch.GetTimestamp() };
                        NetMark old;
                        if(marks.TryGetValue(nic.Id,out old))
                        {
                            r=Rate(old.Received,m.Received,old.Tick,m.Tick,Stopwatch.Frequency);
                            w=Rate(old.Sent,m.Sent,old.Tick,m.Tick,Stopwatch.Frequency);
                        }
                        if(r.HasValue) {read+=r.Value;readCount++;}
                        if(w.HasValue) {write+=w.Value;writeCount++;}
                        next[nic.Id]=m;
                    }
                    rows.Add(new[]{nic.Name,up?"Активен":"Не активен",RateText(r),RateText(w)});
                }
                catch(Exception) { rows.Add(new[]{"Интерфейс","Недоступен","—","—"}); }
            }
            marks.Clear(); foreach(var item in next) marks[item.Key]=item.Value;
            if(active==0 && rows.Count>0) totalRead=totalWrite=0;
            else
            {
                if(active>0 && readCount==active) totalRead=read;
                if(active>0 && writeCount==active) totalWrite=write;
            }
        }
        catch(Exception) { marks.Clear(); rows.Clear(); rows.Add(new[]{"Сеть","Недоступно","—","—"}); }
        rows.Sort(delegate(string[] a,string[] b){return StringComparer.CurrentCultureIgnoreCase.Compare(a[0],b[0]);});
        return rows;
    }

    [DllImport("kernel32.dll")] static extern uint GetLogicalDrives();
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern uint GetDriveType(string root);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool GetDiskFreeSpaceEx(string root,out ulong available,out ulong total,out ulong totalFree);
    static List<string[]> ReadDrives(CancellationToken token)
    {
        var rows=new List<string[]>();
        try
        {
            uint flags=GetLogicalDrives();
            for(int i=0;i<26;i++)
            {
                if(token.IsCancellationRequested) break;
                if((flags&(1u<<i))==0) continue;
                string root=((char)('A'+i))+":\\";
                uint type=GetDriveType(root);
                if(type!=3 && type!=6) continue; // fixed and RAM disks only; no removable, optical, or remote paths
                ulong available,total,free;
                if(GetDiskFreeSpaceEx(root,out available,out total,out free))
                {
                    double occupied=total>0 ? 100.0*(1-Math.Min(available,total)/(double)total) : 0;
                    rows.Add(new[]{root,Format(total),Format(available),occupied.ToString("0.0",CultureInfo.CurrentCulture)+"%"});
                }
                else rows.Add(new[]{root,"Недоступно","—","—"});
            }
        }
        catch(Exception) { }
        if(rows.Count==0) rows.Add(new[]{"Нет доступных дисков","—","—","—"});
        return rows;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct PerformanceInformation
    {
        internal uint Size;
        internal UIntPtr CommitTotal,CommitLimit,CommitPeak,PhysicalTotal,PhysicalAvailable,
            SystemCache,KernelTotal,KernelPaged,KernelNonpaged,PageSize;
        internal uint HandleCount,ProcessCount,ThreadCount;
    }
    [DllImport("psapi.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool GetPerformanceInfo(out PerformanceInformation info,uint size);
    [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
    static void ReadMemory(Snapshot snap)
    {
        try
        {
            PerformanceInformation info;
            if(GetPerformanceInfo(out info,(uint)Marshal.SizeOf(typeof(PerformanceInformation))))
            {
                snap.Commit=(double)info.CommitTotal.ToUInt64()*info.PageSize.ToUInt64();
                snap.Limit=(double)info.CommitLimit.ToUInt64()*info.PageSize.ToUInt64();
            }
        }
        catch(Exception) { }
        try { snap.Uptime=GetTickCount64()/1000.0; } catch(Exception) { }
    }
    sealed class DiskCounters : IDisposable
    {
        IntPtr query,read,write;
        bool primed;
        [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhOpenQuery(string source,UIntPtr user,out IntPtr q);
        [DllImport("pdh.dll",CharSet=CharSet.Unicode,EntryPoint="PdhAddEnglishCounterW")]
        static extern uint AddCounter(IntPtr q,string path,UIntPtr user,out IntPtr counter);
        [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr q);
        [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr q);
        [StructLayout(LayoutKind.Explicit,Size=16)]
        struct Value { [FieldOffset(0)] internal uint Status; [FieldOffset(8)] internal double Number; }
        [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterValue(IntPtr counter,uint format,IntPtr type,out Value value);
        internal DiskCounters()
        {
            try
            {
                if(PdhOpenQuery(null,UIntPtr.Zero,out query)!=0) {query=IntPtr.Zero;return;}
                if(AddCounter(query,@"\PhysicalDisk(_Total)\Disk Read Bytes/sec",UIntPtr.Zero,out read)!=0) read=IntPtr.Zero;
                if(AddCounter(query,@"\PhysicalDisk(_Total)\Disk Write Bytes/sec",UIntPtr.Zero,out write)!=0) write=IntPtr.Zero;
            }
            catch(Exception) { Dispose(); }
        }
        internal void Read(out double? r,out double? w)
        {
            r=w=null;
            try { if(query!=IntPtr.Zero && PdhCollectQueryData(query)==0) {if(primed){r=Get(read);w=Get(write);} primed=true;} else primed=false; }
            catch(Exception) { }
        }
        static double? Get(IntPtr counter)
        {
            Value value;
            if(counter==IntPtr.Zero || PdhGetFormattedCounterValue(counter,0x200,IntPtr.Zero,out value)!=0 ||
                value.Status>1 || value.Number<0 || Double.IsInfinity(value.Number)||Double.IsNaN(value.Number)) return null;
            return value.Number;
        }
        public void Dispose()
        {
            if(query!=IntPtr.Zero) {try{PdhCloseQuery(query);}catch(Exception){} query=IntPtr.Zero;}
            read=write=IntPtr.Zero;
        }
    }
    internal static string Format(double bytes)
    {
        if(bytes<0 || Double.IsNaN(bytes)||Double.IsInfinity(bytes)) return "—";
        string[] units={"Б","КиБ","МиБ","ГиБ","ТиБ","ПиБ"};
        int index=0; while(bytes>=1024 && index<units.Length-1) {bytes/=1024;index++;}
        return bytes.ToString(index==0?"0":"0.0",CultureInfo.CurrentCulture)+" "+units[index];
    }
    internal static string RateText(double? bytes) { return bytes.HasValue ? Format(bytes.Value)+"/с":"—"; }
    internal static string UptimeText(double seconds)
    {
        if(seconds<0 || seconds>TimeSpan.MaxValue.TotalSeconds || Double.IsNaN(seconds)) return "—";
        var time=TimeSpan.FromSeconds(seconds);
        return time.Days.ToString(CultureInfo.CurrentCulture)+" д "+time.Hours+" ч "+time.Minutes+" мин";
    }

    sealed class HistoryGraph : Control
    {
        const int Capacity=60;
        readonly double?[] one=new double?[Capacity],two=new double?[Capacity];
        readonly string title,left,right;
        int cursor,count;
        internal HistoryGraph(string title,string left,string right)
        {
            this.title=title;this.left=left;this.right=right;
            Dock=DockStyle.Fill;Margin=new Padding(4);BackColor=Color.White;
            Name="pulseSurface";AccessibleName=title;
            SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.ResizeRedraw,true);
        }
        internal void Clear() { Array.Clear(one,0,Capacity);Array.Clear(two,0,Capacity);cursor=count=0;Invalidate(); }
        internal void Add(double? a,double? b)
        {
            one[cursor]=a;two[cursor]=b;cursor=(cursor+1)%Capacity;count=Math.Min(Capacity,count+1);
            AccessibleDescription=left+" "+RateText(a)+", "+right+" "+RateText(b);Invalidate();
        }
        double? At(double?[] values,int i) { return values[(cursor-count+i+Capacity)%Capacity]; }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g=e.Graphics; Rectangle r=ClientRectangle;
            if(r.Width<24 || r.Height<42) return;
            using(var border=new Pen(Line))g.DrawRectangle(border,0,0,r.Width-1,r.Height-1);
            int h=Font.Height+6;
            TextRenderer.DrawText(g,title,Font,new Rectangle(8,5,r.Width-16,h),Ink,TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            int index=(cursor+Capacity-1)%Capacity;
            int half=(r.Width-16)/2;
            TextRenderer.DrawText(g,left+" "+RateText(one[index]),Font,new Rectangle(8,h+5,half,h),Blue,TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g,right+" "+RateText(two[index]),Font,new Rectangle(8+half,h+5,half,h),Green,TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            var plot=new Rectangle(9,2*h+9,r.Width-18,r.Height-3*h-16);
            if(plot.Width<10 || plot.Height<8) return;
            double max=1024;
            for(int i=0;i<count;i++) {max=Math.Max(max,At(one,i)??0);max=Math.Max(max,At(two,i)??0);}
            max*=1.08;
            using(var pen=new Pen(Line))for(int j=0;j<=4;j++) {float y=plot.Top+plot.Height*j/4f;g.DrawLine(pen,plot.Left,y,plot.Right,y);}
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Draw(g,plot,one,max,Blue);Draw(g,plot,two,max,Green);
            TextRenderer.DrawText(g,"До "+Format(max)+"/с  •  последние "+count+" замеров",Font,
                new Rectangle(8,plot.Bottom+3,r.Width-16,h),Muted,TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        }
        void Draw(Graphics g,Rectangle plot,double?[] values,double max,Color color)
        {
            using(var pen=new Pen(color,1.8f))
            {
                PointF? previous=null;
                for(int i=0;i<count;i++)
                {
                    double? value=At(values,i);
                    if(!value.HasValue) {previous=null;continue;}
                    var p=new PointF(plot.Left+(float)(Capacity-count+i)*plot.Width/(Capacity-1),
                        plot.Bottom-(float)(Math.Min(value.Value,max)/max)*plot.Height);
                    if(previous.HasValue)g.DrawLine(pen,previous.Value,p);
                    else g.DrawEllipse(pen,p.X-1,p.Y-1,2,2);
                    previous=p;
                }
            }
        }
    }
}


public sealed class PulseInspector : Form
{
    const uint QueryLimited = 0x1000, Query = 0x400, VmRead = 0x10;
    static readonly Color Surface = Color.White, Background = Color.FromArgb(245,247,251),
        Ink = Color.FromArgb(28,42,64), Secondary = Color.FromArgb(91,105,126),
        Border = Color.FromArgb(221,227,236), Blue = Color.FromArgb(37,103,213), Purple = Color.FromArgb(117,77,193);
    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    readonly int pid;
    readonly long creation;
    readonly string displayName;
    readonly CancellationTokenSource stop = new CancellationTokenSource();
    readonly System.Windows.Forms.Timer interval = new System.Windows.Forms.Timer { Interval = 1000 };
    readonly Label state = new Label(), cpu = new Label(), ram = new Label();
    readonly TextBox path = new TextBox(), account = new TextBox();
    readonly Button copy = new Button(), openFolder = new Button();
    readonly Dictionary<string,Label> fields = new Dictionary<string,Label>();
    readonly List<PointSample> samples = new List<PointSample>(60);
    readonly Plot cpuPlot, ramPlot;
    NativeSample previous, current;
    bool closed, running, terminal, opening;
    double? cpuValue, readRate, writeRate;

    [DllImport("kernel32.dll", SetLastError=true)] static extern IntPtr OpenProcess(uint access, bool inherit, int id);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool GetProcessTimes(IntPtr handle, out long born, out long exited, out long kernel, out long user);
    [DllImport("kernel32.dll", SetLastError=true)] static extern uint GetPriorityClass(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool GetProcessHandleCount(IntPtr handle, out uint count);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool QueryFullProcessImageName(IntPtr handle, uint flags, StringBuilder name, ref int size);
    [DllImport("advapi32.dll", SetLastError=true)] static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool GetProcessIoCounters(IntPtr handle, out IoCounters counts);
    [DllImport("psapi.dll", SetLastError=true)] static extern bool GetProcessMemoryInfo(IntPtr process, out MemoryCounters counters, uint size);
    [DllImport("kernel32.dll", SetLastError=true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint id);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool Thread32First(IntPtr snapshot, ref ThreadEntry entry);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool Thread32Next(IntPtr snapshot, ref ThreadEntry entry);
    [StructLayout(LayoutKind.Sequential)] struct ThreadEntry
    {
        public uint Size, Usage, ThreadId, OwnerId;
        public int BasePriority, DeltaPriority;
        public uint Flags;
    }
    [StructLayout(LayoutKind.Sequential)] struct IoCounters
    {
        public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes;
    }
    [StructLayout(LayoutKind.Sequential)] struct MemoryCounters
    {
        public uint Size, PageFaults;
        public UIntPtr PeakWorkingSet, WorkingSet, QuotaPeakPagedPool, QuotaPagedPool,
            QuotaPeakNonPagedPool, QuotaNonPagedPool, Pagefile, PeakPagefile, PrivateUsage;
    }
    sealed class NativeSample
    {
        public bool Valid, Ended;
        public string Reason, Path, User;
        public DateTime Captured;
        public long Tick, Cpu;
        public ulong? Ram, Private, PeakRam, Read, Written, Other;
        public uint? Handles, Threads, Priority;
    }
    sealed class PointSample
    {
        public double? Cpu, Ram;
    }

    static bool Identity(IntPtr handle,long expected,out long cpu)
    {
        long born, exited, kernel, user;
        cpu=0;
        if (handle==IntPtr.Zero || expected<=0 || !GetProcessTimes(handle,out born,out exited,out kernel,out user)
            || born!=expected || exited!=0 || kernel<0 || user<0 || kernel>long.MaxValue-user) return false;
        cpu=kernel+user; return true;
    }

    static string ReadAccount(IntPtr handle)
    {
        IntPtr token;
        if(!OpenProcessToken(handle,8,out token))return null;
        try { using(var identity=new WindowsIdentity(token))return identity.Name; }
        catch(Exception){return null;}
        finally {CloseHandle(token);}
    }
    static string ReadPath(IntPtr handle)
    {
        var buffer=new StringBuilder(32768); int length=buffer.Capacity;
        return QueryFullProcessImageName(handle,0,buffer,ref length)&&length>0?buffer.ToString():null;
    }
    static uint? ThreadCount(int id,CancellationToken cancel)
    {
        IntPtr snapshot=CreateToolhelp32Snapshot(4,0);
        if(snapshot==new IntPtr(-1)||snapshot==IntPtr.Zero)return null;
        try
        {
            ThreadEntry entry=new ThreadEntry(); entry.Size=(uint)Marshal.SizeOf(typeof(ThreadEntry));
            if(!Thread32First(snapshot,ref entry))return null;
            uint count=0;
            do
            {
                cancel.ThrowIfCancellationRequested();
                if(entry.Size>=16 && entry.OwnerId==(uint)id)count++;
                entry.Size=(uint)Marshal.SizeOf(typeof(ThreadEntry));
            }while(Thread32Next(snapshot,ref entry));
            // ERROR_NO_MORE_FILES means complete; all other errors leave this metric unavailable.
            return Marshal.GetLastWin32Error()==18?(uint?)count:null;
        }
        finally{CloseHandle(snapshot);}
    }

    static NativeSample ReadSample(int id,long expected,NativeSample cached,CancellationToken token)
    {
        var sample=new NativeSample { Reason="Нет доступа к процессу" };
        if(expected<=0 || id<=0){sample.Ended=true;sample.Reason="Невозможно подтвердить идентификатор процесса";return sample;}
        token.ThrowIfCancellationRequested();
        IntPtr handle=OpenProcess(Query|VmRead,false,id);
        if(handle==IntPtr.Zero)handle=OpenProcess(QueryLimited,false,id);
        if(handle==IntPtr.Zero)
        {
            int error=Marshal.GetLastWin32Error();
            sample.Ended=error==87||error==1168;
            sample.Reason=sample.Ended?"Процесс завершён или больше недоступен":"Нет доступа к процессу (код "+error+")";
            return sample;
        }
        try
        {
            long total;
            if(!Identity(handle,expected,out total)){sample.Ended=true;sample.Reason="Не удалось подтвердить исходный процесс: завершён, PID изменился или нет доступа";return sample;}
            token.ThrowIfCancellationRequested();
            sample.Cpu=total; sample.Tick=Stopwatch.GetTimestamp(); sample.Captured=DateTime.UtcNow;
            IoCounters io;
            if(GetProcessIoCounters(handle,out io)){sample.Read=io.ReadBytes;sample.Written=io.WriteBytes;sample.Other=io.OtherBytes;}
            uint handles;
            if(GetProcessHandleCount(handle,out handles))sample.Handles=handles;
            uint priority=GetPriorityClass(handle); if(priority!=0)sample.Priority=priority;
            MemoryCounters mem;
            uint size=(uint)Marshal.SizeOf(typeof(MemoryCounters));
            if(GetProcessMemoryInfo(handle,out mem,size))
            {sample.Ram=mem.WorkingSet.ToUInt64();sample.PeakRam=mem.PeakWorkingSet.ToUInt64();sample.Private=mem.PrivateUsage.ToUInt64();}
            token.ThrowIfCancellationRequested();
            // The system-wide thread snapshot is used only for this one PID; the exact process
            // identity is checked again after it, so a successor cannot contribute its values.
            sample.Threads=ThreadCount(id,token);
            sample.Path=cached==null?ReadPath(handle):cached.Path;
            sample.User=cached==null?ReadAccount(handle):cached.User;
            token.ThrowIfCancellationRequested();
            if(!Identity(handle,expected,out total))
               return new NativeSample{Ended=true,Reason="Процесс завершился во время обновления"};
            sample.Valid=true; sample.Reason=null;
            return sample;
        }
        finally{CloseHandle(handle);}
    }
    // Pure rate calculations: first sample, restarted counters and non-positive intervals are unknown.
    static double? CpuPercent(long oldValue,long newValue,long elapsedTicks,long frequency,int cores)
    {
        if(elapsedTicks<=0||frequency<=0||cores<=0||oldValue<0||newValue<oldValue)return null;
        return Math.Max(0,Math.Min(100,(newValue-oldValue)/10000000d/(elapsedTicks/(double)frequency)/cores*100));
    }
    static double? BytesPerSecond(ulong? oldValue,ulong? newValue,long elapsedTicks,long frequency)
    {
        if(!oldValue.HasValue||!newValue.HasValue||newValue.Value<oldValue.Value||elapsedTicks<=0||frequency<=0)return null;
        return (newValue.Value-oldValue.Value)/(elapsedTicks/(double)frequency);
    }
    static string Amount(double? n)
    {
        if(!n.HasValue||n.Value<0||double.IsNaN(n.Value)||double.IsInfinity(n.Value))return "—";
        double v=n.Value; string[] units={"Б","КБ","МБ","ГБ","ТБ","ПБ"}; int i=0;
        while(v>=1024&&i<units.Length-1){v/=1024;i++;}
        return v.ToString(i==0?"0":"0.0",Ru)+" "+units[i];
    }
    static double? Number(ulong? x){return x.HasValue?(double?)x.Value:null;}
    static string Count(uint? v){return v.HasValue?v.Value.ToString("N0",Ru):"—";}
    static string Percent(double? v){return v.HasValue?v.Value.ToString("0.0",Ru)+"%":"—";}
    static string PriorityName(uint? value)
    {
        if(!value.HasValue)return "—";
        switch(value.Value){case 0x40:return "Низкий";case 0x4000:return "Ниже обычного";case 0x20:return "Обычный";case 0x8000:return "Выше обычного";case 0x80:return "Высокий";case 0x100:return "Реального времени";default:return "Класс "+value.Value;}
    }
    static string Age(DateTime created,DateTime at)
    {
        TimeSpan span=at-created;
        if(span<TimeSpan.Zero)return "—";
        return (span.Days>0?span.Days+" д  ":"")+span.ToString(@"hh\:mm\:ss");
    }

    public PulseInspector(int pid,long creationTime,string name)
    {
        this.pid=pid;creation=creationTime;displayName=string.IsNullOrWhiteSpace(name)?"Процесс":name;
        Font=new Font("Segoe UI",10f);
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        Text="PulseTask · Инспектор процесса"; BackColor=Background; ForeColor=Ink;
        StartPosition=FormStartPosition.CenterParent; Size=new Size(840,660); MinimumSize=new Size(650,480);
        ShowInTaskbar=false; DoubleBuffered=true;
        var footer=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=50,Padding=new Padding(12,5,12,5),FlowDirection=FlowDirection.RightToLeft,WrapContents=false,BackColor=Surface};
        ConfigureButton(copy,"Копировать диагностику",delegate{CopyDiagnostics();});
        ConfigureButton(openFolder,"Папка программы",delegate{OpenContaining();});
        var done=new Button();ConfigureButton(done,"Закрыть",delegate{Close();});
        copy.Enabled=openFolder.Enabled=false;
        footer.Controls.Add(done);footer.Controls.Add(copy);footer.Controls.Add(openFolder);
        CancelButton=done;
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(16,12,16,12)};
        var body=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,Padding=new Padding(0),BackColor=Background};
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        var title=new Label{Dock=DockStyle.Fill,AutoSize=true,MaximumSize=new Size(680,0),Text=displayName,Font=new Font("Segoe UI Semibold",21f),ForeColor=Ink,Margin=new Padding(2,0,0,0)};
        AddRow(body,title);
        state.Text="PID "+pid+" · получение данных…"; state.ForeColor=Secondary;state.AutoSize=true;state.Margin=new Padding(3,0,3,10);AddRow(body,state);

        cpuPlot=new Plot(samples,true,Blue); ramPlot=new Plot(samples,false,Purple);
        var plots=new TableLayoutPanel{Dock=DockStyle.Fill,Height=190,MinimumSize=new Size(0,190),ColumnCount=2,RowCount=1,Margin=new Padding(0,0,0,10)};
        plots.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));plots.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        plots.Controls.Add(ChartCard("Процессор",cpu,cpuPlot,Blue,"Последние 60 измерений · % всей мощности ЦП"),0,0);
        plots.Controls.Add(ChartCard("Рабочий набор",ram,ramPlot,Purple,"Последние 60 измерений · масштаб по максимуму"),1,0);
        AddRow(body,plots);

        var info=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=4,Padding=new Padding(12,8,12,8),BackColor=Surface,Margin=new Padding(0,0,0,10)};
        info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));
        info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));
        AddSection(info,"Состояние и ресурсы");
        AddPair(info,"Запущен","Время работы");AddPair(info,"Потоки","Дескрипторы");
        AddPair(info,"Приоритет","Частная память");AddPair(info,"Пиковый рабочий набор","Прочитано всего");
        AddPair(info,"Записано всего","Другой ввод-вывод");AddPair(info,"Чтение сейчас","Запись сейчас");
        var explanation=new Label{Text="Ввод-вывод включает операции с файлами, устройствами и сетью; это не только нагрузка диска.",AutoSize=true,ForeColor=Secondary,Margin=new Padding(3,8,3,5),Dock=DockStyle.Fill};
        int note=info.RowCount++;info.Controls.Add(explanation,0,note);info.SetColumnSpan(explanation,4);
        AddRow(body,info);
        var meta=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=1,BackColor=Surface,Padding=new Padding(12,8,12,10),Margin=new Padding(0,0,0,2)};
        AddRow(meta,new Label{Text="Путь к программе",AutoSize=true,ForeColor=Secondary,Margin=new Padding(3,3,3,3)});
        ConfigureText(path,"Путь к программе");AddRow(meta,path);
        AddRow(meta,new Label{Text="Пользователь",AutoSize=true,ForeColor=Secondary,Margin=new Padding(3,8,3,3)});
        ConfigureText(account,"Пользователь");AddRow(meta,account);
        AddRow(body,meta);scroll.Controls.Add(body);Controls.Add(scroll);Controls.Add(footer);
        interval.Tick+=delegate{RefreshSample();};
        Shown+=delegate
        {
            Rectangle area=Screen.FromControl(this).WorkingArea;
            MinimumSize=new Size(Math.Min(MinimumSize.Width,area.Width),Math.Min(MinimumSize.Height,area.Height));
            Size=new Size(Math.Min(Width,area.Width),Math.Min(Height,area.Height));
            Location=new Point(Math.Max(area.Left,Math.Min(Left,area.Right-Width)),Math.Max(area.Top,Math.Min(Top,area.Bottom-Height)));
            interval.Start();RefreshSample();
        };
        FormClosed+=delegate{closed=true;interval.Stop();interval.Dispose();stop.Cancel();if(!running)stop.Dispose();};
    }
    static void ConfigureText(TextBox box,string name)
    {box.ReadOnly=true;box.Text="—";box.AccessibleName=name;box.Dock=DockStyle.Fill;box.BorderStyle=BorderStyle.FixedSingle;box.BackColor=Background;box.ForeColor=Ink;}
    static void ConfigureButton(Button b,string text,Action click)
    {
        b.Text=text;b.AccessibleName=text;b.AutoSize=true;b.AutoSizeMode=AutoSizeMode.GrowAndShrink;b.MinimumSize=new Size(0,32);b.Padding=new Padding(9,3,9,3);
        b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=Border;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(234,241,253);b.BackColor=Surface;b.ForeColor=Ink;b.Cursor=Cursors.Hand;
        b.Click+=delegate{click();};
    }
    static void AddRow(TableLayoutPanel panel,Control item){int row=panel.RowCount++;panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.Controls.Add(item,0,row);}
    static Control ChartCard(string title,Label metric,Plot plot,Color c,string detail)
    {
        var card=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Surface,ColumnCount=1,RowCount=4,Padding=new Padding(10,8,10,6),Margin=new Padding(3,0,3,0)};
        card.RowStyles.Add(new RowStyle(SizeType.Absolute,25));card.RowStyles.Add(new RowStyle(SizeType.Absolute,36));card.RowStyles.Add(new RowStyle(SizeType.Percent,100));card.RowStyles.Add(new RowStyle(SizeType.Absolute,24));
        card.Controls.Add(new Label{Text=title,Dock=DockStyle.Fill,ForeColor=Secondary,Font=new Font("Segoe UI Semibold",10f),TextAlign=ContentAlignment.MiddleLeft},0,0);
        metric.Text="—";metric.Font=new Font("Segoe UI Semibold",22f);metric.ForeColor=c;metric.Dock=DockStyle.Fill;metric.TextAlign=ContentAlignment.MiddleLeft;
        card.Controls.Add(metric,0,1);card.Controls.Add(plot,0,2);
        card.Controls.Add(new Label{Text=detail,ForeColor=Secondary,Dock=DockStyle.Fill,Font=new Font("Segoe UI",8f),AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft},0,3);
        return card;
    }
    static void AddSection(TableLayoutPanel panel,string text)
    {
        int row=panel.RowCount++;var label=new Label{Text=text,Font=new Font("Segoe UI Semibold",12f),ForeColor=Ink,AutoSize=true,Margin=new Padding(3,3,3,9)};
        panel.Controls.Add(label,0,row);panel.SetColumnSpan(label,4);
    }
    void AddPair(TableLayoutPanel panel,string a,string b)
    {
        int row=panel.RowCount++;
        AddMetric(panel,a,0,row);AddMetric(panel,b,2,row);
    }
    void AddMetric(TableLayoutPanel panel,string key,int column,int row)
    {
        panel.Controls.Add(new Label{Text=key,ForeColor=Secondary,AutoSize=true,Dock=DockStyle.Fill,Margin=new Padding(3,5,3,5)},column,row);
        var value=new Label{Text="—",ForeColor=Ink,AutoSize=true,Dock=DockStyle.Fill,Margin=new Padding(3,5,3,5)};
        fields[key]=value;panel.Controls.Add(value,column+1,row);
    }

    async void RefreshSample()
    {
        if(closed||running||terminal)return;
        running=true;
        CancellationToken token=stop.Token;
        NativeSample cached=current;
        try
        {
            NativeSample next=await Task.Run(()=>ReadSample(pid,creation,cached,token),token);
            if(closed||IsDisposed||token.IsCancellationRequested)return;
            if(!next.Valid)
            {
                previous=null;current=null;cpuValue=readRate=writeRate=null;
                state.Text="PID "+pid+" · "+next.Reason;state.ForeColor=Color.FromArgb(159,87,13);
                ClearValues();copy.Enabled=openFolder.Enabled=false;AppendPoint(null,null);
                if(next.Ended){terminal=true;interval.Stop();}
                return;
            }
            previous=cached;current=next;
            long dt=previous==null?0:next.Tick-previous.Tick;
            cpuValue=previous==null?null:CpuPercent(previous.Cpu,next.Cpu,dt,Stopwatch.Frequency,Environment.ProcessorCount);
            readRate=previous==null?null:BytesPerSecond(previous.Read,next.Read,dt,Stopwatch.Frequency);
            writeRate=previous==null?null:BytesPerSecond(previous.Written,next.Written,dt,Stopwatch.Frequency);
            Display(next);AppendPoint(cpuValue,Number(next.Ram));
        }
        catch(OperationCanceledException){}
        catch(Exception ex)
        {
            if(!closed&&!IsDisposed){previous=current=null; ClearValues();copy.Enabled=openFolder.Enabled=false;state.Text="Не удалось обновить: "+ex.GetType().Name;state.ForeColor=Color.FromArgb(159,87,13);AppendPoint(null,null);}
        }
        finally{running=false;if(closed)stop.Dispose();}
    }
    void ClearValues()
    {
        cpu.Text=ram.Text=path.Text=account.Text="—";
        foreach(var f in fields.Values)f.Text="—";
    }
    void AppendPoint(double? c,double? m)
    {
        samples.Add(new PointSample{Cpu=c,Ram=m});if(samples.Count>60)samples.RemoveAt(0);
        cpuPlot.Invalidate();ramPlot.Invalidate();
    }
    void Display(NativeSample s)
    {
        state.ForeColor=Secondary;state.Text="PID "+pid+" · обновлено "+s.Captured.ToLocalTime().ToString("HH:mm:ss",Ru);
        cpu.Text=Percent(cpuValue);ram.Text=Amount(Number(s.Ram));
        try{DateTime created=DateTime.FromFileTimeUtc(creation);fields["Запущен"].Text=created.ToLocalTime().ToString("g",Ru);fields["Время работы"].Text=Age(created,s.Captured);}catch{fields["Запущен"].Text=fields["Время работы"].Text="—";}
        fields["Потоки"].Text=Count(s.Threads);fields["Дескрипторы"].Text=Count(s.Handles);
        fields["Приоритет"].Text=PriorityName(s.Priority);fields["Частная память"].Text=Amount(Number(s.Private));fields["Пиковый рабочий набор"].Text=Amount(Number(s.PeakRam));
        fields["Прочитано всего"].Text=Amount(Number(s.Read));fields["Записано всего"].Text=Amount(Number(s.Written));fields["Другой ввод-вывод"].Text=Amount(Number(s.Other));
        fields["Чтение сейчас"].Text=readRate.HasValue?Amount(readRate)+"/с":"—";fields["Запись сейчас"].Text=writeRate.HasValue?Amount(writeRate)+"/с":"—";
        path.Text=string.IsNullOrEmpty(s.Path)?"—":s.Path;
        account.Text=string.IsNullOrEmpty(s.User)?"—":s.User;
        copy.Enabled=true;openFolder.Enabled=!opening&&!string.IsNullOrEmpty(s.Path);
    }
    void CopyDiagnostics()
    {
        if(current==null||!current.Valid)return;
        var text=new StringBuilder();
        text.AppendLine(displayName+" · PID "+pid);text.AppendLine(state.Text);
        text.AppendLine("Процессор: "+cpu.Text);text.AppendLine("Рабочий набор: "+ram.Text);
        foreach(var f in fields)text.AppendLine(f.Key+": "+f.Value.Text);
        text.AppendLine("Путь: "+path.Text);text.AppendLine("Пользователь: "+account.Text);
        try{Clipboard.SetText(text.ToString());state.Text="Диагностика скопирована";}
        catch(Exception ex){MessageBox.Show(this,"Не удалось скопировать: "+ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
    async void OpenContaining()
    {
        NativeSample snap=current;
        if(snap==null||!snap.Valid||string.IsNullOrEmpty(snap.Path)||closed||terminal||opening)return;
        opening=true;openFolder.Enabled=false;
        try
        {
            string target=await Task.Run(()=>
            {
                // A fresh exact process identity check; never execute the inspected program.
                IntPtr handle=OpenProcess(QueryLimited,false,pid);
                if(handle==IntPtr.Zero)return null;
                try{long ignored;if(!Identity(handle,creation,out ignored))return null;string exact=ReadPath(handle);if(!string.Equals(exact,snap.Path,StringComparison.OrdinalIgnoreCase))return null;string folder=Path.GetDirectoryName(exact);return !string.IsNullOrEmpty(folder)&&Directory.Exists(folder)?folder:null;}
                finally{CloseHandle(handle);}
            });
            if(closed||IsDisposed)return;
            if(string.IsNullOrEmpty(target)){MessageBox.Show(this,"Папка недоступна или процесс изменился.",Text);return;}
            // Direct system Explorer avoids any custom directory shell integration and argument injection.
            using(var launch=Process.Start(new ProcessStartInfo{FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),Arguments="\""+target+(target.EndsWith("\\",StringComparison.Ordinal)?"\\":"")+"\"",UseShellExecute=false})){}
        }
        catch(Exception ex){if(!closed)MessageBox.Show(this,"Не удалось открыть папку: "+ex.Message,Text);}
        finally{opening=false;if(!closed&&!IsDisposed)openFolder.Enabled=current!=null&&current.Valid&&!string.IsNullOrEmpty(current.Path);}
    }
    sealed class Plot:Panel
    {
        readonly List<PointSample> items;readonly bool isCpu;readonly Color color;
        public Plot(List<PointSample> items,bool isCpu,Color color){this.items=items;this.isCpu=isCpu;this.color=color;Dock=DockStyle.Fill;BackColor=Surface;SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.ResizeRedraw|ControlStyles.UserPaint,true);}
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);if(Width<40||Height<20)return;
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            float pad=Math.Max(5,5*g.DpiX/96f);
            var r=new RectangleF(pad,pad,Width-2*pad,Height-2*pad);
            double max=isCpu?100:1;
            if(!isCpu)foreach(var sample in items)if(sample.Ram.HasValue)max=Math.Max(max,sample.Ram.Value);
            using(var line=new Pen(Border))for(int i=0;i<=3;i++){float y=r.Top+r.Height*i/3;g.DrawLine(line,r.Left,y,r.Right,y);}
            using(var pen=new Pen(color,Math.Max(1.5f,2*g.DpiX/96f)))
            {
                PointF? before=null;float step=r.Width/59f;
                for(int i=0;i<items.Count;i++)
                {
                    double? n=isCpu?items[i].Cpu:items[i].Ram;
                    if(!n.HasValue){before=null;continue;}
                    var now=new PointF(r.Right-(items.Count-1-i)*step,r.Bottom-(float)(Math.Max(0,Math.Min(1,n.Value/max))*r.Height));
                    if(before.HasValue)g.DrawLine(pen,before.Value,now);else using(var dot=new SolidBrush(color))g.FillEllipse(dot,now.X-2,now.Y-2,4,4);
                    before=now;
                }
            }
        }
    }
}


// Read-only rows shared by the tree and per-process watch list.
internal sealed class ProcessToolRow
{
    internal int Id,Parent,Threads;
    internal long Created;
    internal string Name,Type,User;
    internal double Memory;
    internal double? Cpu;
    internal string Key{get{return Id.ToString()+":"+Created.ToString();}}
}

internal static class ProcessToolModel
{
    internal sealed class Node
    {
        internal ProcessToolRow Row;
        internal Node Parent;
        internal readonly List<Node> Children=new List<Node>();
    }
    internal sealed class VisibleRow
    {
        internal ProcessToolRow Row;internal int Depth;internal bool HasChildren,Expanded;
    }
    internal static List<VisibleRow> Flatten(IList<ProcessToolRow> input,HashSet<string> collapsed,string query)
    {
        var byId=new Dictionary<int,Node>();
        foreach(var row in input)
            if(row!=null&&row.Id>=0&&!byId.ContainsKey(row.Id))byId.Add(row.Id,new Node{Row=row});
        var roots=new List<Node>();
        foreach(Node n in byId.Values)
        {
            Node parent;
            // An absent or newer parent may be a reused PID. Keep the
            // child visible at the root rather than guess its parent.
            if(n.Row.Id!=n.Row.Parent&&n.Row.Created>0&&byId.TryGetValue(n.Row.Parent,out parent)&&parent.Row.Created>0&&
                parent.Row.Created<=n.Row.Created)
            {n.Parent=parent;parent.Children.Add(n);}
            else roots.Add(n);
        }
        Comparison<Node> cmp=delegate(Node a,Node b)
        {
            int c=StringComparer.OrdinalIgnoreCase.Compare(a.Row.Name,b.Row.Name);
            return c!=0?c:a.Row.Id.CompareTo(b.Row.Id);
        };
        roots.Sort(cmp);foreach(Node n in byId.Values)n.Children.Sort(cmp);
        bool searching=!String.IsNullOrWhiteSpace(query);query=(query??"").Trim();
        HashSet<int> included=null;
        if(searching)
        {
            included=new HashSet<int>();
            foreach(Node n in byId.Values)
            {
                var r=n.Row;
                if((r.Name??"").IndexOf(query,StringComparison.OrdinalIgnoreCase)<0&&
                   r.Id.ToString().IndexOf(query,StringComparison.OrdinalIgnoreCase)<0&&
                   (r.Type??"").IndexOf(query,StringComparison.OrdinalIgnoreCase)<0&&
                   (r.User??"").IndexOf(query,StringComparison.OrdinalIgnoreCase)<0)continue;
                // Include the complete ancestry, bounded even on a malformed cycle.
                var ancestor=n;
                while(ancestor!=null&&included.Add(ancestor.Row.Id))ancestor=ancestor.Parent;
            }
        }
        var result=new List<VisibleRow>();
        var visited=new HashSet<int>();
        var pending=new Stack<KeyValuePair<Node,int>>();
        Action<Node,int> visit=delegate(Node root,int depth)
        {
            pending.Push(new KeyValuePair<Node,int>(root,depth));
            while(pending.Count>0)
            {
                var pair=pending.Pop();Node n=pair.Key;
                if(!visited.Add(n.Row.Id))continue;
                if(searching&&!included.Contains(n.Row.Id))continue;
                bool expandable=n.Children.Count>0, expanded=searching||!collapsed.Contains(n.Row.Key);
                result.Add(new VisibleRow{Row=n.Row,Depth=pair.Value,HasChildren=expandable,Expanded=expanded});
                if(expanded)
                {
                    for(int i=n.Children.Count-1;i>=0;i--)pending.Push(new KeyValuePair<Node,int>(n.Children[i],pair.Value+1));
                }
                else
                {
                    // Mark hidden descendants visited without displaying them,
                    // so the orphan recovery below cannot undo a collapse.
                    var hidden=new Stack<Node>();
                    foreach(var child in n.Children)hidden.Push(child);
                    while(hidden.Count>0){var child=hidden.Pop();if(visited.Add(child.Row.Id))foreach(var x in child.Children)hidden.Push(x);}
                }
            }
        };
        foreach(var root in roots)visit(root,0);
        // Defensive recovery for cycles or filtered malformed snapshots.
        var remaining=new List<Node>();
        foreach(var n in byId.Values)if(!visited.Contains(n.Row.Id)&&(!searching||included.Contains(n.Row.Id)))remaining.Add(n);
        remaining.Sort(cmp);
        foreach(var n in remaining)if(!visited.Contains(n.Row.Id))visit(n,0);
        return result;
    }
}

internal sealed class PulseProcessTree : UserControl
{
    static readonly Color Canvas=Color.FromArgb(245,247,251),Surface=Color.White,Ink=Color.FromArgb(29,40,58),
        Muted=Color.FromArgb(94,110,132),Accent=Color.FromArgb(37,103,213),Line=Color.FromArgb(221,229,239);
    readonly TextBox query=new TextBox();
    readonly ListView list=new ListView();
    readonly Label status=new Label();
    readonly Button details,watch;
    readonly HashSet<string> collapsed=new HashSet<string>(StringComparer.Ordinal);
    readonly Action<ProcessToolRow> openInspector,watchProcess;
    IList<ProcessToolRow> input=new List<ProcessToolRow>();
    List<ProcessToolModel.VisibleRow> shown=new List<ProcessToolModel.VisibleRow>();
    readonly System.Windows.Forms.Timer debounce=new System.Windows.Forms.Timer{Interval=150};

    internal PulseProcessTree(Action<ProcessToolRow> openInspector,Action<ProcessToolRow> watchProcess)
    {
        this.openInspector=openInspector;this.watchProcess=watchProcess;
        Dock=DockStyle.Fill;BackColor=Canvas;ForeColor=Ink;Font=new Font("Segoe UI",9.5f);
        var outer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Margin=new Padding(0),BackColor=Canvas};
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute,34));outer.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
        outer.RowStyles.Add(new RowStyle(SizeType.Percent,100));outer.RowStyles.Add(new RowStyle(SizeType.Absolute,27));
        var hint=new Label{Text="Поиск по имени, PID или пользователю • Реальные родительские связи",Dock=DockStyle.Fill,
            ForeColor=Muted,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
        outer.Controls.Add(hint,0,0);
        var toolbar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=5,RowCount=1,Margin=new Padding(0),BackColor=Canvas};
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,96));toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,96));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,114));toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,126));
        query.Dock=DockStyle.Fill;query.Margin=new Padding(2,7,6,4);query.BorderStyle=BorderStyle.FixedSingle;
        query.AccessibleName="Поиск процесса, PID, пользователя";query.TextChanged+=delegate{debounce.Stop();debounce.Start();};
        debounce.Tick+=delegate{debounce.Stop();Rebuild();};
        toolbar.Controls.Add(query,0,0);
        toolbar.Controls.Add(Button("Развернуть",delegate{collapsed.Clear();Rebuild();},false),1,0);
        toolbar.Controls.Add(Button("Свернуть",delegate
        {
            collapsed.Clear();foreach(var r in input)if(r!=null)collapsed.Add(r.Key);
            Rebuild();
        },false),2,0);
        details=Button("Подробнее",delegate{OpenSelected();},false);toolbar.Controls.Add(details,3,0);
        watch=Button("Наблюдать",delegate{WatchSelected();},true);toolbar.Controls.Add(watch,4,0);
        outer.Controls.Add(toolbar,0,1);
        list.Dock=DockStyle.Fill;list.View=View.Details;list.FullRowSelect=true;list.MultiSelect=false;list.HideSelection=false;
        list.VirtualMode=true;list.BorderStyle=BorderStyle.None;list.BackColor=Surface;list.ForeColor=Ink;list.ShowItemToolTips=true;
        list.Columns.Add("Процесс",250);list.Columns.Add("PID",72);list.Columns.Add("ЦП",70,HorizontalAlignment.Right);
        list.Columns.Add("ОЗУ, МБ",96,HorizontalAlignment.Right);list.Columns.Add("Потоки",70,HorizontalAlignment.Right);
        list.Columns.Add("Категория",105);list.Columns.Add("Пользователь",145);
        list.RetrieveVirtualItem+=Retrieve;
        list.SelectedIndexChanged+=delegate{UpdateButtons();};
        list.DoubleClick+=delegate{OpenSelected();};
        list.KeyDown+=delegate(object sender,KeyEventArgs e)
        {
            if(e.KeyCode==Keys.Space){ToggleSelected();e.SuppressKeyPress=true;}
            else if(e.KeyCode==Keys.Enter){OpenSelected();e.SuppressKeyPress=true;}
        };
        list.MouseDown+=delegate(object sender,MouseEventArgs e)
        {
            if(e.Button!=MouseButtons.Left||!String.IsNullOrEmpty(query.Text.Trim()))return;
            ListViewHitTestInfo hit=list.HitTest(e.Location);
            if(hit.Item==null)return;int index=hit.Item.Index;
            if(index<0||index>=shown.Count||!shown[index].HasChildren)return;
            // Toggle only in the leading indent/glyph zone, not on ordinary row selection.
            if(e.X<=18+Math.Min(10,shown[index].Depth)*14){Toggle(index);}
        };
        list.SizeChanged+=delegate{FitColumns();};
        var context=new ContextMenuStrip();
        context.Items.Add("Подробнее",null,delegate{OpenSelected();});
        context.Items.Add("Наблюдать",null,delegate{WatchSelected();});
        context.Items.Add("Развернуть / свернуть",null,delegate{ToggleSelected();});
        list.ContextMenuStrip=context;
        outer.Controls.Add(list,0,2);
        status.Dock=DockStyle.Fill;status.ForeColor=Muted;status.TextAlign=ContentAlignment.MiddleLeft;status.AutoEllipsis=true;
        outer.Controls.Add(status,0,3);Controls.Add(outer);
        Disposed+=delegate{debounce.Stop();debounce.Dispose();context.Dispose();};
        UpdateButtons();
    }
    static Button Button(string name,Action action,bool primary)
    {
        var b=new Button{Text=name,Dock=DockStyle.Fill,Margin=new Padding(2,4,2,4),FlatStyle=FlatStyle.Flat,
            ForeColor=primary?Color.White:Ink,BackColor=primary?Accent:Surface,UseVisualStyleBackColor=false,Cursor=Cursors.Hand,AutoEllipsis=true};
        b.FlatAppearance.BorderColor=Line;b.FlatAppearance.BorderSize=primary?0:1;b.Click+=delegate{action();};return b;
    }
    void FitColumns()
    {
        if(list.Columns.Count!=7)return;
        int other=0;for(int i=1;i<list.Columns.Count;i++)other+=list.Columns[i].Width;
        list.Columns[0].Width=Math.Max(160,list.ClientSize.Width-other-SystemInformation.VerticalScrollBarWidth-5);
    }
    internal void FocusSearch(){query.Focus();query.SelectAll();}
    internal void ClearSearch(){query.Clear();}
    internal void UpdateRows(IList<ProcessToolRow> rows)
    {
        input=rows??new List<ProcessToolRow>();
        var keys=new HashSet<string>();
        foreach(var row in input)if(row!=null)keys.Add(row.Key);
        collapsed.RemoveWhere(delegate(string key){return !keys.Contains(key);});
        if(Visible)Rebuild();
    }
    internal void Rebuild()
    {
        if(IsDisposed||Disposing)return;
        string selected=null,top=null;
        int ix=list.SelectedIndices.Count==1?list.SelectedIndices[0]:-1;
        if(ix>=0&&ix<shown.Count)selected=shown[ix].Row.Key;
        try{if(list.TopItem!=null&&list.TopItem.Index<shown.Count)top=shown[list.TopItem.Index].Row.Key;}catch{}
        var next=ProcessToolModel.Flatten(input,collapsed,query.Text);
        list.BeginUpdate();
        try
        {
            list.SelectedIndices.Clear();shown=next;
            if(list.VirtualListSize!=shown.Count)list.VirtualListSize=shown.Count;
            if(top!=null)
            {
                int i=shown.FindIndex(x=>x.Row.Key==top);
                if(i>=0&&i<shown.Count)try{list.TopItem=list.Items[i];}catch{}
            }
            if(selected!=null)
            {
                int i=shown.FindIndex(x=>x.Row.Key==selected);
                if(i>=0)list.SelectedIndices.Add(i);
            }
            list.Invalidate();
        }
        finally{list.EndUpdate();}
        status.Text="Показано: "+shown.Count.ToString("N0")+" / "+input.Count.ToString("N0")+" • Пробел: раскрыть ветку • Enter: подробности";
        UpdateButtons();
    }
    void Retrieve(object sender,RetrieveVirtualItemEventArgs e)
    {
        if(e.ItemIndex<0||e.ItemIndex>=shown.Count){e.Item=new ListViewItem(new[]{"","","","","","",""});return;}
        var v=shown[e.ItemIndex];var r=v.Row;
        string indent=new string(' ',Math.Min(v.Depth,10)*3);
        string prefix=v.HasChildren?(v.Expanded?"▾ ":"▸ "):"  ";
        var item=new ListViewItem(new[]{indent+prefix+r.Name,r.Id.ToString(),r.Cpu.HasValue?r.Cpu.Value.ToString("0.0")+" %":"—",
            r.Memory.ToString("N0"),r.Threads.ToString(),r.Type??"",r.User??""});
        item.ToolTipText=r.Name+" • PID "+r.Id+" • Родитель "+r.Parent;
        item.BackColor=e.ItemIndex%2==0?Surface:Color.FromArgb(249,251,254);e.Item=item;
    }
    ProcessToolRow Selected()
    {int i=list.SelectedIndices.Count==1?list.SelectedIndices[0]:-1;return i>=0&&i<shown.Count?shown[i].Row:null;}
    void UpdateButtons()
    {
        if(details==null||watch==null)return;
        var row=Selected();details.Enabled=watch.Enabled=row!=null&&row.Id>0&&row.Created>0;
    }
    void OpenSelected(){var row=Selected();if(row!=null&&row.Id>0&&row.Created>0&&openInspector!=null)openInspector(row);}
    void WatchSelected(){var row=Selected();if(row!=null&&row.Id>0&&row.Created>0&&watchProcess!=null)watchProcess(row);}
    void ToggleSelected(){int i=list.SelectedIndices.Count==1?list.SelectedIndices[0]:-1;if(i>=0)Toggle(i);}
    void Toggle(int i)
    {
        if(i<0||i>=shown.Count||!shown[i].HasChildren||!String.IsNullOrWhiteSpace(query.Text))return;
        string key=shown[i].Row.Key;if(!collapsed.Add(key))collapsed.Remove(key);Rebuild();
    }
}

internal static class ProcessWatchState
{
    internal sealed class Rule
    {
        internal int Id;internal long Created;internal string Name;
        internal double CpuLimit,MemoryLimit;internal bool CpuEnabled,MemoryEnabled;
        internal long Start,Last;internal bool Alerted;internal int Samples;
        internal ProcessToolRow Current;internal string Status="Ждём измерение";
        internal string Key{get{return Id.ToString()+":"+Created.ToString();}}
    }
    internal static bool Observe(Rule rule,ProcessToolRow sample,long tick,long frequency)
    {
        if(frequency<=0)return false;
        rule.Current=sample;
        if(sample==null||sample.Id!=rule.Id||sample.Created!=rule.Created)
        {rule.Start=rule.Last=0;rule.Samples=0;rule.Alerted=false;rule.Status="Не найден / нет данных";rule.Current=null;return false;}
        bool cpu=rule.CpuEnabled&&sample.Cpu.HasValue&&sample.Cpu.Value>=rule.CpuLimit;
        bool mem=rule.MemoryEnabled&&sample.Memory>=rule.MemoryLimit;
        if(!cpu&&!mem)
        {rule.Start=rule.Last=0;rule.Samples=0;rule.Alerted=false;rule.Status=rule.CpuEnabled&&!sample.Cpu.HasValue?(rule.MemoryEnabled?"ЦП недоступен; ОЗУ в норме":"ЦП недоступен"):"В норме";return false;}
        if(rule.Samples==0||tick<rule.Last||tick-rule.Last>frequency*30L)
        {rule.Start=tick;rule.Samples=0;rule.Alerted=false;}
        rule.Last=tick;rule.Samples++;
        var delay=(tick-rule.Start)/(double)frequency;
        rule.Status=rule.Alerted?"Превышен порог":"Высокая нагрузка "+Math.Max(0,(int)delay)+" c";
        if(!rule.Alerted&&rule.Samples>=2&&delay>=10)
        {rule.Alerted=true;rule.Status="Превышен порог";return true;}
        return false;
    }
}

internal sealed class PulseWatchPanel : UserControl
{
    static readonly Color Canvas=Color.FromArgb(245,247,251),Surface=Color.White,Ink=Color.FromArgb(29,40,58),
        Muted=Color.FromArgb(94,110,132),Accent=Color.FromArgb(37,103,213),Line=Color.FromArgb(221,229,239);
    readonly List<ProcessWatchState.Rule> rules=new List<ProcessWatchState.Rule>();
    readonly ListView list=new ListView();
    readonly Label status=new Label(),alert=new Label();
    readonly CheckBox notify=new CheckBox();
    readonly Action<string> notification;
    readonly Button remove,edit;
    internal bool HasRules{get{return rules.Count>0;}}
    internal bool Watching(int pid,long created)
    {foreach(var rule in rules)if(rule.Id==pid&&rule.Created==created)return true;return false;}
    internal PulseWatchPanel(Action<string> notification)
    {
        this.notification=notification;Dock=DockStyle.Fill;BackColor=Canvas;ForeColor=Ink;Font=new Font("Segoe UI",9.5f);
        var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Margin=new Padding(0),BackColor=Canvas};
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute,38));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute,30));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,28));
        var hint=new Label{Text="Добавьте процесс из списка или дерева. Правила действуют только в текущем сеансе.",Dock=DockStyle.Fill,ForeColor=Muted,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
        shell.Controls.Add(hint,0,0);
        var toolbar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=new Padding(0)};
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,125));toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,110));
        notify.Text="Уведомлять, когда окно свёрнуто";notify.Checked=true;notify.Dock=DockStyle.Fill;notify.AutoSize=true;notify.Margin=new Padding(3,2,3,0);
        edit=Button("Изменить порог",delegate{var r=Selected();if(r!=null)Configure(r);},false);
        remove=Button("Убрать",delegate{var r=Selected();if(r!=null){rules.Remove(r);Render();}},false);
        toolbar.Controls.Add(notify,0,0);toolbar.Controls.Add(edit,1,0);toolbar.Controls.Add(remove,2,0);
        shell.Controls.Add(toolbar,0,1);
        alert.Dock=DockStyle.Fill;alert.ForeColor=Accent;alert.TextAlign=ContentAlignment.MiddleLeft;alert.AutoEllipsis=true;alert.Text="Оповещения выключены, пока нет правил.";
        shell.Controls.Add(alert,0,2);
        list.Dock=DockStyle.Fill;list.View=View.Details;list.FullRowSelect=true;list.MultiSelect=false;list.HideSelection=false;
        list.BorderStyle=BorderStyle.None;list.BackColor=Surface;list.ForeColor=Ink;
        list.Columns.Add("Процесс",190);list.Columns.Add("PID",70);list.Columns.Add("ЦП / предел",115);list.Columns.Add("ОЗУ / предел",140);list.Columns.Add("Состояние",180);
        list.SelectedIndexChanged+=delegate{Buttons();};list.DoubleClick+=delegate{var r=Selected();if(r!=null)Configure(r);};
        list.SizeChanged+=delegate{if(list.Columns.Count==5){int other=0;for(int i=1;i<5;i++)other+=list.Columns[i].Width;list.Columns[0].Width=Math.Max(135,list.ClientSize.Width-other-SystemInformation.VerticalScrollBarWidth-5);}};
        shell.Controls.Add(list,0,3);
        status.Dock=DockStyle.Fill;status.ForeColor=Muted;status.AutoEllipsis=true;status.TextAlign=ContentAlignment.MiddleLeft;
        shell.Controls.Add(status,0,4);Controls.Add(shell);Render();
    }
    static Button Button(string text,Action action,bool primary)
    {
        var b=new Button{Text=text,Dock=DockStyle.Fill,Margin=new Padding(2,4,2,4),FlatStyle=FlatStyle.Flat,BackColor=primary?Accent:Surface,ForeColor=primary?Color.White:Ink,
            UseVisualStyleBackColor=false,Cursor=Cursors.Hand,AutoEllipsis=true};
        b.FlatAppearance.BorderColor=Line;b.FlatAppearance.BorderSize=primary?0:1;b.Click+=delegate{action();};return b;
    }
    ProcessWatchState.Rule Selected(){return list.SelectedItems.Count==1?list.SelectedItems[0].Tag as ProcessWatchState.Rule:null;}
    void Buttons(){if(edit!=null&&remove!=null)edit.Enabled=remove.Enabled=Selected()!=null;}
    internal bool AddRule(ProcessToolRow row)
    {
        if(row==null||row.Created<=0||row.Id<=0)return false;
        var previous=rules.Find(x=>x.Id==row.Id&&x.Created==row.Created);
        if(previous!=null)return Configure(previous);
        if(rules.Count>=32){MessageBox.Show(this,"Достигнут предел 32 правил.");return false;}
        var r=new ProcessWatchState.Rule{Id=row.Id,Created=row.Created,Name=row.Name,CpuLimit=50,MemoryLimit=1024,CpuEnabled=true,MemoryEnabled=true,Current=row};
        if(!Configure(r,false))return false;
        rules.Add(r);alert.Text="Наблюдение включено. Ожидаем измерения.";Render();return true;
    }
    bool Configure(ProcessWatchState.Rule r,bool render=true)
    {
        using(var dialog=new Form{Text="Порог наблюдения",Size=new Size(475,270),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
            MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false,BackColor=Canvas,Font=Font,AutoScaleMode=AutoScaleMode.Dpi})
        {
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=5,Padding=new Padding(14),BackColor=Canvas};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,62));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,36));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,38));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,38));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,43));
            var heading=new Label{Text=r.Name+" • PID "+r.Id,Dock=DockStyle.Fill,ForeColor=Ink,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
            layout.Controls.Add(heading,0,0);layout.SetColumnSpan(heading,2);
            var cpuOn=new CheckBox{Text="ЦП (выше %)",Checked=r.CpuEnabled,Dock=DockStyle.Fill};
            var memOn=new CheckBox{Text="ОЗУ (выше МБ)",Checked=r.MemoryEnabled,Dock=DockStyle.Fill};
            var cpu=new NumericUpDown{Minimum=1,Maximum=100,Value=(decimal)r.CpuLimit,Dock=DockStyle.Fill,Margin=new Padding(4,6,4,6)};
            var mem=new NumericUpDown{Minimum=1,Maximum=1048576,Value=(decimal)r.MemoryLimit,Dock=DockStyle.Fill,Margin=new Padding(4,6,4,6)};
            layout.Controls.Add(cpuOn,0,1);layout.Controls.Add(cpu,1,1);layout.Controls.Add(memOn,0,2);layout.Controls.Add(mem,1,2);
            var hint=new Label{Text="Оповещение при непрерывном превышении не менее 10 секунд. Никакие процессы не завершаются.",Dock=DockStyle.Fill,ForeColor=Muted,TextAlign=ContentAlignment.MiddleLeft};
            layout.Controls.Add(hint,0,3);layout.SetColumnSpan(hint,2);
            var cancel=Button("Отмена",delegate{dialog.DialogResult=DialogResult.Cancel;},false);
            var ok=Button("Сохранить",delegate{if(cpuOn.Checked||memOn.Checked)dialog.DialogResult=DialogResult.OK;},true);
            layout.Controls.Add(cancel,0,4);layout.Controls.Add(ok,1,4);dialog.CancelButton=cancel;dialog.AcceptButton=ok;
            dialog.Controls.Add(layout);
            if(dialog.ShowDialog(FindForm())!=DialogResult.OK)return false;
            r.CpuEnabled=cpuOn.Checked;r.MemoryEnabled=memOn.Checked;r.CpuLimit=(double)cpu.Value;r.MemoryLimit=(double)mem.Value;
            r.Alerted=false;r.Samples=0;r.Start=r.Last=0;r.Status="Ждём измерение";
            if(render)Render();return true;
        }
    }
    internal void UpdateRows(IList<ProcessToolRow> rows)
    {
        if(rules.Count==0)return;
        var index=new Dictionary<string,ProcessToolRow>(StringComparer.Ordinal);
        foreach(var row in rows)if(row!=null&&row.Created>0)index[row.Key]=row;
        int triggered=0;string first=null;long now=Stopwatch.GetTimestamp();
        foreach(var r in rules)
        {
            ProcessToolRow row;index.TryGetValue(r.Key,out row);
            if(ProcessWatchState.Observe(r,row,now,Stopwatch.Frequency))
            {triggered++;if(first==null)first=r.Name;}
        }
        if(triggered>0)
        {
            string text="Превышен установленный порог: "+first+(triggered>1?" и ещё "+(triggered-1):"");
            alert.Text="Последнее оповещение: "+text;
            if(notify.Checked&&notification!=null)notification(text);
        }
        var host=FindForm();
        if(Visible&&(host==null||host.WindowState!=FormWindowState.Minimized))Render();
    }
    internal void Render()
    {
        if(IsDisposed||Disposing)return;
        var selected=Selected();list.BeginUpdate();
        try
        {
            list.Items.Clear();
            foreach(var r in rules)
            {
                string cpu=r.Current!=null&&r.Current.Cpu.HasValue?r.Current.Cpu.Value.ToString("0.0")+"%":"—";
                string memory=r.Current!=null?r.Current.Memory.ToString("N0"):"—";
                var item=new ListViewItem(new[]{r.Name,r.Id.ToString(),cpu+" / "+(r.CpuEnabled?r.CpuLimit.ToString("0")+"%":"выкл."),
                    memory+" / "+(r.MemoryEnabled?r.MemoryLimit.ToString("N0")+" МБ":"выкл."),r.Status}){Tag=r};
                if(r.Alerted)item.ForeColor=Color.FromArgb(157,61,39);
                list.Items.Add(item);if(Object.ReferenceEquals(selected,r))item.Selected=true;
            }
        }
        finally{list.EndUpdate();}
        status.Text="Правила: "+rules.Count+" / 32 • Фоновые действия отключены • Только оповещения";
        if(rules.Count==0)alert.Text="Добавьте правило, чтобы получать оповещения.";Buttons();
    }
}
