using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PulseExplorer
{
    // User-invoked duplicate recycling only. No direct File.Delete, no
    // permanent deletion fallback, and no unconfirmed shell operations.
    public static class DuplicateRecycle
    {
        internal sealed class Result
        {
            internal string[] Recycled=new string[0];
            internal string Error;
        }

        const int Abort=unchecked((int)0x80004004);
        const uint RecycleOnDelete=0x00080000, EarlyFailure=0x00100000;
        const uint AllowUndo=0x40, WantNukeWarning=0x4000, NoConnected=0x2000,
                   NoRecursion=0x1000, FilesOnly=0x80, NoErrorUi=0x400;
        const uint RecycleTransfer=0x80;
        static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
        static readonly Guid ShellItemGuid=new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
        static readonly Guid FileOperationClass=new Guid("3AD05575-8857-4850-9277-11B85BDB8E09");

        [StructLayout(LayoutKind.Sequential)]
        struct RecycleInfo {public uint Size;public long Bytes,Items;}
        [DllImport("shell32.dll",EntryPoint="SHQueryRecycleBinW",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int QueryRecycle(string root,ref RecycleInfo data);
        [DllImport("shell32.dll",EntryPoint="SHCreateItemFromParsingName",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int ShellItem(string path,IntPtr bind,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IShellItem item);

        [ComVisible(true),ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IShellItem
        {
            [PreserveSig]int BindToHandler(IntPtr bind,ref Guid handler,ref Guid iid,out IntPtr result);
            [PreserveSig]int GetParent(out IShellItem parent);
            [PreserveSig]int GetDisplayName(uint kind,out IntPtr name);
            [PreserveSig]int GetAttributes(uint mask,out uint attrs);
            [PreserveSig]int Compare(IShellItem other,uint hint,out int order);
        }

        [ComImport,Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileOperation
        {
            [PreserveSig]int Advise([MarshalAs(UnmanagedType.Interface)]ISink sink,out uint cookie);
            [PreserveSig]int Unadvise(uint cookie);
            [PreserveSig]int SetOperationFlags(uint flags);
            [PreserveSig]int SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)]string message);
            [PreserveSig]int SetProgressDialog(IntPtr dialog);
            [PreserveSig]int SetProperties(IntPtr changes);
            [PreserveSig]int SetOwnerWindow(IntPtr hwnd);
            [PreserveSig]int ApplyPropertiesToItem(IShellItem item);
            [PreserveSig]int ApplyPropertiesToItems(IntPtr items);
            [PreserveSig]int RenameItem(IShellItem item,[MarshalAs(UnmanagedType.LPWStr)]string name,ISink sink);
            [PreserveSig]int RenameItems(IntPtr items,[MarshalAs(UnmanagedType.LPWStr)]string name);
            [PreserveSig]int MoveItem(IShellItem item,IShellItem dest,[MarshalAs(UnmanagedType.LPWStr)]string name,ISink sink);
            [PreserveSig]int MoveItems(IntPtr items,IShellItem dest);
            [PreserveSig]int CopyItem(IShellItem item,IShellItem dest,[MarshalAs(UnmanagedType.LPWStr)]string name,ISink sink);
            [PreserveSig]int CopyItems(IntPtr items,IShellItem dest);
            [PreserveSig]int DeleteItem(IShellItem item,ISink sink);
            [PreserveSig]int DeleteItems(IntPtr items);
            [PreserveSig]int NewItem(IShellItem dest,uint attrs,[MarshalAs(UnmanagedType.LPWStr)]string name,[MarshalAs(UnmanagedType.LPWStr)]string template,ISink sink);
            [PreserveSig]int PerformOperations();
            [PreserveSig]int GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)]out bool aborted);
        }

        [ComVisible(true),ComImport,Guid("04B0F1A7-9490-44BC-96E1-4296A31252E2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface ISink
        {
            [PreserveSig]int StartOperations();
            [PreserveSig]int FinishOperations(int hr);
            [PreserveSig]int PreRenameItem(uint flags,IShellItem item,[MarshalAs(UnmanagedType.LPWStr)]string name);
            [PreserveSig]int PostRenameItem(uint flags,IShellItem item,[MarshalAs(UnmanagedType.LPWStr)]string name,int hr,IShellItem created);
            [PreserveSig]int PreMoveItem(uint flags,IShellItem item,IShellItem destination,[MarshalAs(UnmanagedType.LPWStr)]string name);
            [PreserveSig]int PostMoveItem(uint flags,IShellItem item,IShellItem destination,[MarshalAs(UnmanagedType.LPWStr)]string name,int hr,IShellItem created);
            [PreserveSig]int PreCopyItem(uint flags,IShellItem item,IShellItem destination,[MarshalAs(UnmanagedType.LPWStr)]string name);
            [PreserveSig]int PostCopyItem(uint flags,IShellItem item,IShellItem destination,[MarshalAs(UnmanagedType.LPWStr)]string name,int hr,IShellItem created);
            [PreserveSig]int PreDeleteItem(uint flags,IShellItem item);
            [PreserveSig]int PostDeleteItem(uint flags,IShellItem item,int hr,IShellItem created);
            [PreserveSig]int PreNewItem(uint flags,IShellItem destination,[MarshalAs(UnmanagedType.LPWStr)]string name);
            [PreserveSig]int PostNewItem(uint flags,IShellItem destination,[MarshalAs(UnmanagedType.LPWStr)]string name,[MarshalAs(UnmanagedType.LPWStr)]string template,uint attrs,int hr,IShellItem created);
            [PreserveSig]int UpdateProgress(uint total,uint completed);
            [PreserveSig]int ResetTimer();
            [PreserveSig]int PauseTimer();
            [PreserveSig]int ResumeTimer();
        }

        static string ShellPath(IShellItem item)
        {
            IntPtr value=IntPtr.Zero;
            try
            {
                if(item==null || item.GetDisplayName(0x80058000,out value)!=0 || value==IntPtr.Zero)return null;
                return Marshal.PtrToStringUni(value);
            }
            finally{if(value!=IntPtr.Zero)Marshal.FreeCoTaskMem(value);}
        }

        // No fallback to a non-recyclable target, even if the Shell tries
        // to use a different operation or skip a file.
        [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
        public sealed class Sink : ISink
        {
            readonly HashSet<string> pending;
            readonly Func<string,bool> verify;
            internal readonly List<string> Recycled=new List<string>();
            internal string Error;
            string active;
            internal Sink(string[] paths,Func<string,bool> verification)
            {pending=new HashSet<string>(paths,CI);verify=verification;}
            int Stop(string text){if(Error==null)Error=text;return Abort;}
            public int StartOperations(){return 0;}
            public int FinishOperations(int hr){if(hr<0&&Error==null)Error="Корзина Windows завершила операцию с ошибкой.";return 0;}
            public int PreDeleteItem(uint flags,IShellItem item)
            {
                try
                {
                    if(Error!=null||active!=null)return Stop("Корзина не подтвердила завершение предыдущего файла.");
                    string path=ShellPath(item);
                    if(path==null||!pending.Contains(path))return Stop("Windows предложила объект вне списка подтверждённых копий.");
                    if((flags&RecycleTransfer)==0)return Stop("Windows не подтвердила перенос в Корзину; удаление остановлено.");
                    if(!verify(path))return Stop("Файл изменился или стал недоступен. Остальные файлы оставлены.");
                    active=path;return 0;
                }
                catch{return Stop("Не удалось повторно проверить копию. Удаление остановлено.");}
            }
            public int PostDeleteItem(uint flags,IShellItem item,int hr,IShellItem created)
            {
                try
                {
                    string path=active;
                    active=null;
                    // A newly-created Shell item is the recycled result.
                    // Treat all other results as unknown, never retry.
                    if(path==null||hr!=0||created==null)
                        return Stop("Windows не подтвердила перенос файла в Корзину. Проверьте текущее состояние файлов.");
                    if(File.Exists(path)||Directory.Exists(path))return Stop("Расположение изменилось; дальнейшее удаление остановлено.");
                    pending.Remove(path);Recycled.Add(path);return 0;
                }
                catch{return Stop("Не удалось подтвердить перенос в Корзину.");}
            }
            public int PreRenameItem(uint f,IShellItem i,string n){return Stop("Неожиданное действие Shell.");}
            public int PostRenameItem(uint f,IShellItem i,string n,int h,IShellItem c){return Abort;}
            public int PreMoveItem(uint f,IShellItem i,IShellItem d,string n){return Stop("Неожиданное действие Shell.");}
            public int PostMoveItem(uint f,IShellItem i,IShellItem d,string n,int h,IShellItem c){return Abort;}
            public int PreCopyItem(uint f,IShellItem i,IShellItem d,string n){return Stop("Неожиданное действие Shell.");}
            public int PostCopyItem(uint f,IShellItem i,IShellItem d,string n,int h,IShellItem c){return Abort;}
            public int PreNewItem(uint f,IShellItem d,string n){return Stop("Неожиданное действие Shell.");}
            public int PostNewItem(uint f,IShellItem d,string n,string t,uint a,int h,IShellItem c){return Abort;}
            public int UpdateProgress(uint t,uint c){return Error==null?0:Abort;}
            public int ResetTimer(){return 0;} public int PauseTimer(){return 0;} public int ResumeTimer(){return 0;}
        }

        static bool Under(string path,string directory)
        {
            if(String.IsNullOrWhiteSpace(directory))return false;
            string prefix=directory.TrimEnd('\\','/')+"\\";
            return path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)||CI.Equals(path,directory);
        }
        static bool ProtectedPath(string path,string root)
        {
            if(Under(path,Path.Combine(root,"$Recycle.Bin"))||Under(path,Path.Combine(root,"System Volume Information")))return true;
            foreach(var folder in new[]{Environment.SpecialFolder.Windows,Environment.SpecialFolder.ProgramFiles,
                Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.System,Environment.SpecialFolder.SystemX86})
            {
                string directory=Environment.GetFolderPath(folder,Environment.SpecialFolderOption.DoNotVerify);
                if(Under(path,directory))return true;
            }
            return false;
        }
        static string VerifyPath(string raw,HashSet<string> checkedRoots)
        {
            if(String.IsNullOrWhiteSpace(raw)||raw.IndexOfAny(new[]{'\0','*','?'})>=0||
                raw.Length<4||!Char.IsLetter(raw[0])||raw[1]!=':'||raw[2]!='\\'||raw.IndexOf(':',2)>=0)
                throw new IOException("Поддерживаются только обычные файлы на локальных дисках.");
            string path=Path.GetFullPath(raw);
            if(!CI.Equals(path,raw)||path.Length>=260)
                throw new IOException("Неоднозначный или слишком длинный путь оставлен без изменений.");
            string root=Path.GetPathRoot(path);
            if(ProtectedPath(path,root)) throw new IOException("Системные файлы и файлы установленных программ нельзя удалять через очистку дубликатов: "+path);
            FileAttributes attrs=File.GetAttributes(path);
            if((attrs&(FileAttributes.System|FileAttributes.ReadOnly|FileAttributes.Directory|FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)
                throw new IOException("Системный, защищённый или недоступный объект оставлен без изменений: "+path);
            var drive=new DriveInfo(root);
            if(drive.DriveType!=DriveType.Fixed||!drive.IsReady)
                throw new IOException("Удаление дубликатов доступно только на готовом несъёмном диске.");
            if(checkedRoots.Add(root))
            {
                RecycleInfo data=new RecycleInfo{Size=(uint)Marshal.SizeOf(typeof(RecycleInfo))};
                if(QueryRecycle(root,ref data)!=0)
                    throw new IOException("Корзина недоступна для диска "+root+". Файлы оставлены.");
            }
            return path;
        }

        static Result Run(string[] copies,IntPtr owner,Func<string,bool> verification)
        {
            var result=new Result();
            IFileOperation operation=null;uint cookie=0;bool advised=false;
            Sink sink=null;
            var items=new List<IShellItem>();
            try
            {
                if(Environment.OSVersion.Platform!=PlatformID.Win32NT)
                    throw new PlatformNotSupportedException("Для переноса требуется Windows.");
                if(copies==null||copies.Length==0||copies.Length>128||verification==null)
                    throw new IOException("Выберите от 1 до 128 копий одной группы.");
                var seen=new HashSet<string>(CI);var roots=new HashSet<string>(CI);
                foreach(string raw in copies)
                {
                    string path=VerifyPath(raw,roots);
                    if(!seen.Add(path)||!verification(path))throw new IOException("Один из объектов не прошёл проверку. Ничего не удалено.");
                    Guid iid=ShellItemGuid;IShellItem item;
                    if(ShellItem(path,IntPtr.Zero,ref iid,out item)!=0||item==null)
                        throw new IOException("Не удалось получить объект Windows: "+path);
                    items.Add(item);
                }
                sink=new Sink(copies,verification);
                operation=(IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(FileOperationClass,true));
                // Do not use NOCONFIRMATION or any API for permanent delete.
                Marshal.ThrowExceptionForHR(operation.SetOperationFlags(RecycleOnDelete|EarlyFailure|AllowUndo|WantNukeWarning|NoConnected|NoRecursion|FilesOnly|NoErrorUi));
                if(owner!=IntPtr.Zero)Marshal.ThrowExceptionForHR(operation.SetOwnerWindow(owner));
                Marshal.ThrowExceptionForHR(operation.Advise(sink,out cookie));advised=true;
                foreach(IShellItem item in items)Marshal.ThrowExceptionForHR(operation.DeleteItem(item,null));
                // File actions already confirmed in the application. Clear
                // unsafe previous undo history before a potentially partial group.
                UndoJournal.Barrier("Дубликаты перемещались в Корзину Windows.");
                int hr=operation.PerformOperations();
                bool aborted;
                int abortHr=operation.GetAnyOperationsAborted(out aborted);
                result.Recycled=sink.Recycled.ToArray();
                if(sink.Error!=null)result.Error=sink.Error;
                else if(hr!=0||abortHr!=0||aborted||result.Recycled.Length!=copies.Length)
                    result.Error="Windows не подтвердила перенос всех копий. Повторное удаление не запускается.";
            }
            catch(Exception ex){result.Error=ex.Message;if(sink!=null)result.Recycled=sink.Recycled.ToArray();}
            finally
            {
                if(operation!=null)
                {
                    if(advised)try{operation.Unadvise(cookie);}catch{}
                    try{Marshal.FinalReleaseComObject(operation);}catch{}
                }
                foreach(var item in items)try{Marshal.FinalReleaseComObject(item);}catch{}
            }
            return result;
        }

        internal static Task<Result> RunAsync(string[] copies,IWin32Window owner,Func<string,bool> stillVerified)
        {
            var completion=new TaskCompletionSource<Result>(TaskCreationOptions.RunContinuationsAsynchronously);
            try
            {
                IntPtr hwnd=owner==null?IntPtr.Zero:owner.Handle;
                string[] paths=copies==null?null:(string[])copies.Clone();
                var worker=new Thread(delegate(){try{completion.TrySetResult(Run(paths,hwnd,stillVerified));}
                    catch(Exception ex){completion.TrySetResult(new Result{Error=ex.Message});}}){IsBackground=true,Name="Pulse Explorer: duplicate recycle"};
                worker.SetApartmentState(ApartmentState.STA);worker.Start();
            }
            catch(Exception ex){completion.TrySetResult(new Result{Error=ex.Message});}
            return completion.Task;
        }
    }
}
