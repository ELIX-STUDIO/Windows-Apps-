using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Drawing;
using System.Windows.Forms;

namespace PulseExplorer {
    public static class FileOps {
        const ushort FOF_ALLOWUNDO = 0x0040, FOF_WANTNUKEWARNING = 0x4000, FOF_NO_CONNECTED_ELEMENTS=0x2000, FOF_RENAMEONCOLLISION=8;
        const uint FO_MOVE=1, FO_COPY=2, FO_DELETE=3;
        static int busy;
        public static bool CanUndo{get{return UndoJournal.CanUndo;}}
        public static string UndoLabel{get{return UndoJournal.UndoLabel;}}
        public static async Task UndoAsync(IWin32Window owner) {
            if(Interlocked.CompareExchange(ref busy,1,0)!=0)return;
            try {
                string result=await Task.Run(delegate{return UndoJournal.Undo();});
                MessageBox.Show(owner,result,"Отмена действия",MessageBoxButtons.OK,MessageBoxIcon.Information);
            } catch(Exception ex){Error(owner,ex);}
            finally{Interlocked.Exchange(ref busy,0);}
        }
        [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        private struct SHFILEOPSTRUCT {
            public IntPtr hwnd;
            public uint wFunc;
            public IntPtr pFrom;
            public IntPtr pTo;
            public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpszProgressTitle;
        }
        // Windows SDK packs this structure to 1 byte on x86 only.
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode, Pack=1)]
        private struct SHFILEOPSTRUCT32 {
            public IntPtr hwnd;
            public uint wFunc;
            public IntPtr pFrom,pTo;
            public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpszProgressTitle;
        }
        [DllImport("shell32.dll", CharSet=CharSet.Unicode, EntryPoint="SHFileOperationW", ExactSpelling=true)]
        private static extern int SHFileOperation(ref SHFILEOPSTRUCT op);
        [DllImport("shell32.dll", CharSet=CharSet.Unicode, EntryPoint="SHFileOperationW", ExactSpelling=true)]
        private static extern int SHFileOperation32(ref SHFILEOPSTRUCT32 op);
        static int InvokeShell(ref SHFILEOPSTRUCT op) {
            if(IntPtr.Size==8)return SHFileOperation(ref op);
            var packed=new SHFILEOPSTRUCT32{hwnd=op.hwnd,wFunc=op.wFunc,pFrom=op.pFrom,pTo=op.pTo,fFlags=op.fFlags};
            int result=SHFileOperation32(ref packed);
            op.fAnyOperationsAborted=packed.fAnyOperationsAborted;
            return result;
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        private struct SHELLEXECUTEINFO {
            public int cbSize; public uint fMask; public IntPtr hwnd;
            public string lpVerb,lpFile,lpParameters,lpDirectory; public int nShow;
            public IntPtr hInstApp,lpIDList; public string lpClass; public IntPtr hkeyClass;
            public uint dwHotKey; public IntPtr hIcon,hProcess;
        }
        [DllImport("shell32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShellExecuteEx(ref SHELLEXECUTEINFO info);
        static void Error(IWin32Window owner,Exception ex) {
            MessageBox.Show(owner,ex.Message,"Не удалось выполнить операцию",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
        static string CanonicalFileDropPath(string path) {
            if(String.IsNullOrWhiteSpace(path) || path.IndexOfAny(new[]{'\0','*','?'})>=0)
                throw new IOException("Некорректный путь к файлу.");
            if(Environment.OSVersion.Platform==PlatformID.Win32NT) {
                path=path.Replace('/','\\');
                // SHFileOperation accepts wildcard patterns and DOS device names;
                // never pass those, or drive-relative strings, from external data.
                if(path.StartsWith(@"\\.\",StringComparison.Ordinal) || path.StartsWith(@"\\?\",StringComparison.Ordinal))
                    throw new IOException("Этот специальный путь не поддерживается файловыми операциями.");
                bool drive=path.Length>=3 && Char.IsLetter(path[0]) && path[1]==':' && path[2]=='\\';
                bool unc=path.StartsWith(@"\\",StringComparison.Ordinal);
                if(!drive && !unc)throw new IOException("Требуется полный путь к файлу.");
                if(path.IndexOf(':',drive?2:0)>=0)throw new IOException("Специальный путь или поток данных не поддерживается.");
                string[] parts=path.Substring(drive?3:2).Split(new[]{'\\'},StringSplitOptions.RemoveEmptyEntries);
                if(unc && parts.Length<2)throw new IOException("Неполный сетевой путь.");
                for(int i=unc?2:0;i<parts.Length;i++) {
                    if(parts[i]=="."||parts[i]=="..")continue;
                    if(!IsValidName(parts[i]))throw new IOException("Специальное или недопустимое имя в пути.");
                }
            } else if(!Path.IsPathRooted(path))throw new IOException("Требуется полный путь к файлу.");
            string full=Path.GetFullPath(path);
            string root=Path.GetPathRoot(full);
            if(String.IsNullOrEmpty(root))throw new IOException("Некорректный путь.");
            string trim=full.TrimEnd('\\','/');
            if(String.Equals(trim,root.TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase))return root;
            return trim;
        }
        static string[] NormalizePaths(string[] paths) {
            if(paths==null)return new string[0];
            return paths.Select(CanonicalFileDropPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        static bool Root(string path) {
            return String.Equals(path.TrimEnd('\\','/'), Path.GetPathRoot(path).TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase);
        }
        static int opening;
        static void Launch(string path)
        {
            if(!File.Exists(path) && !Directory.Exists(path))
                throw new IOException("Объект больше не существует.");
            // Disposing a Process does not stop the launched program; it
            // releases just this Explorer's process handle.
            using(var process=Process.Start(new ProcessStartInfo(path){UseShellExecute=true})) { }
        }
        public static void Open(string path) {
            try { Launch(path); } catch(Exception e){Error(null,e);}
        }
        public static async Task OpenAsync(IWin32Window owner,string path)
        {
            // Shell associations can invoke COM/DDE and block for a slow
            // disk. Keep the UI responsive and bound concurrent requests.
            if(Interlocked.Increment(ref opening)>4)
            {
                Interlocked.Decrement(ref opening);
                Error(owner,new IOException("Уже открываются несколько файлов. Попробуйте снова через несколько секунд."));
                return;
            }
            try
            {
                var result=new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
                var worker=new Thread(delegate()
                {
                    try {Launch(path); result.TrySetResult(null);}
                    catch(Exception ex){result.TrySetException(ex);}
                }){IsBackground=true,Name="Pulse Explorer: Shell open"};
                worker.SetApartmentState(ApartmentState.STA);
                worker.Start();
                await result.Task;
            }
            catch(Exception ex)
            {
                var form=owner as Form;
                if(form==null||(!form.IsDisposed&&!form.Disposing)) Error(owner,ex);
            }
            finally{Interlocked.Decrement(ref opening);}
        }
        public static void CopyPaths(string[] paths,bool cut) {
            var p=NormalizePaths(paths).Where(x=>!Root(x)).ToArray();
            if(p.Length==0) throw new IOException("Не выбраны файлы или папки.");
            var data=new DataObject();
            data.SetData(DataFormats.FileDrop,true,p);
            byte[] effect=BitConverter.GetBytes(cut?2:1);
            data.SetData("Preferred DropEffect",new MemoryStream(effect));
            Clipboard.SetDataObject(data,true,4,100);
        }
        static bool Below(string candidate,string parent) {
            string a=Path.GetFullPath(candidate).TrimEnd('\\','/');
            string b=Path.GetFullPath(parent).TrimEnd('\\','/');
            return string.Equals(a,b,StringComparison.OrdinalIgnoreCase) ||
                   a.StartsWith(b+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
        }
        static Task<bool> ShellWork(uint action,string[] paths,string dest,IntPtr owner,ushort extraFlags=0) {
            var tcs=new TaskCompletionSource<bool>();
            var th=new Thread(delegate() {
                IntPtr from=IntPtr.Zero,to=IntPtr.Zero;
                try {
                    // Explicit unmanaged multi-string buffers retain embedded NULs.
                    from=Marshal.StringToHGlobalUni(String.Join("\0",paths)+"\0\0");
                    if(dest!=null)to=Marshal.StringToHGlobalUni(dest+"\0\0");
                    var op=new SHFILEOPSTRUCT{hwnd=owner,wFunc=action,
                        pFrom=from,pTo=to,
                        fFlags=(ushort)(FOF_ALLOWUNDO | FOF_NO_CONNECTED_ELEMENTS | extraFlags | (action==FO_DELETE?FOF_WANTNUKEWARNING:0))};
                    int result=InvokeShell(ref op);
                    if(op.fAnyOperationsAborted) tcs.TrySetResult(false);
                    else if(result!=0) tcs.TrySetException(new IOException("Windows не завершила операцию (код "+result.ToString("X")+")"));
                    else tcs.TrySetResult(true);
                } catch(Exception ex){tcs.TrySetException(ex);}
                finally {if(from!=IntPtr.Zero)Marshal.FreeHGlobal(from); if(to!=IntPtr.Zero)Marshal.FreeHGlobal(to);}
            });
            th.IsBackground=true; th.SetApartmentState(ApartmentState.STA); th.Start(); return tcs.Task;
        }
        sealed class TransferPlan {
            public string Destination;
            public string[] Same, Others;
            public Dictionary<string,string> IconMoves;
            public List<UndoJournal.MoveCandidate> UndoMoves;
        }
        // Compute path checks and move metadata off the UI thread. The shell
        // itself owns overwrite, merge, progress and cancellation decisions.
        static TransferPlan PlanTransfer(string[] raw,string folder,bool move) {
            var plan=new TransferPlan();
            plan.Destination=CanonicalFileDropPath(folder);
            var same=new List<string>();var others=new List<string>();
            plan.IconMoves=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            string dest=plan.Destination;
            if(!Directory.Exists(dest))throw new DirectoryNotFoundException("Папка назначения недоступна.");
            string[] all=NormalizePaths(raw);
            var chosen=new HashSet<string>(all,StringComparer.OrdinalIgnoreCase);
            foreach(string p in all) {
                if(Root(p))throw new IOException("Нельзя копировать или перемещать корень диска.");
                for(string ancestor=Path.GetDirectoryName(p);!String.IsNullOrEmpty(ancestor);ancestor=Path.GetDirectoryName(ancestor)) {
                    if(chosen.Contains(ancestor))throw new IOException("Нельзя одновременно переносить папку и объект внутри неё.");
                    if(Root(ancestor))break;
                }
                if(Below(dest,p))throw new IOException("Нельзя поместить папку внутрь неё самой.");
                string parent=Path.GetDirectoryName(p);
                if(Below(dest,parent)&&Below(parent,dest))same.Add(p);else others.Add(p);
            }
            if(move)foreach(string source in others) {
                if(!FolderIcons.HasPathOrDescendant(source)||!Directory.Exists(source))continue;
                string expected=Path.Combine(dest,Path.GetFileName(source.TrimEnd('\\','/')));
                if(!Directory.Exists(expected)&&!File.Exists(expected))plan.IconMoves[source]=expected;
            }
            plan.Same=same.ToArray();plan.Others=others.ToArray();
            if(move)plan.UndoMoves=UndoJournal.PlanMoves(plan.Others,dest);
            return plan;
        }
        static async Task<bool> TransferAsync(string[] raw,string folder,bool move,IWin32Window owner) {
            if(raw==null || raw.Length==0)return false;
            TransferPlan plan=await Task.Run(delegate{return PlanTransfer(raw,folder,move);});
            if(move && plan.Others.Length==0)return false;
            IntPtr hwnd=owner==null?IntPtr.Zero:owner.Handle;
            bool completed=true;
            if(plan.Others.Length==0&&plan.Same.Length==0)return false;
            bool attempted=false;
            try {
                if(plan.Others.Length>0){attempted=true;completed=await ShellWork(move?FO_MOVE:FO_COPY,plan.Others,plan.Destination,hwnd);}
            if(move && plan.IconMoves.Count>0) {
                try {await Task.Run(delegate {
                    foreach(var pair in plan.IconMoves)
                        if(!Directory.Exists(pair.Key)&&!File.Exists(pair.Key)&&Directory.Exists(pair.Value))
                            FolderIcons.MovePath(pair.Key,pair.Value);
                });} catch(Exception ex){Error(owner,new IOException("Перемещение выполнено, но настройки значков сохранены не полностью: "+ex.Message,ex));}
            }
                if(!move&&completed&&plan.Same.Length>0){attempted=true;completed=await ShellWork(FO_COPY,plan.Same,plan.Destination,hwnd,FOF_RENAMEONCOLLISION);}
                if(move&&attempted)await Task.Run(delegate{UndoJournal.RecordMoves(plan.UndoMoves,completed);});
                else if(attempted)UndoJournal.Barrier("Копирование нельзя безопасно отменить автоматически: Windows могла объединить или заменить объекты.");
                return completed;
            } catch {
                if(attempted)UndoJournal.Barrier("Последний перенос не завершён полностью; предыдущие действия не будут отменены.");
                throw;
            }
        }
        public static async Task PasteAsync(string folder,IWin32Window owner) {
            if(Interlocked.CompareExchange(ref busy,1,0)!=0) return;
            try {
                uint sequence=GetClipboardSequenceNumber();
                IDataObject clip=Clipboard.GetDataObject();
                if(clip==null || !clip.GetDataPresent(DataFormats.FileDrop)) return;
                var raw=clip.GetData(DataFormats.FileDrop) as string[];
                if(raw==null) return;
                bool move=false;
                var e=clip.GetData("Preferred DropEffect");
                var mem=e as MemoryStream;
                byte[] effect=mem!=null?mem.ToArray():e as byte[];
                if(effect!=null && effect.Length>=4)move=(BitConverter.ToInt32(effect,0)&2)!=0;
                bool completed=await TransferAsync(raw,folder,move,owner);
                if(completed && move && GetClipboardSequenceNumber()==sequence) {
                    try {Clipboard.Clear();} catch {}
                }
            } catch(Exception e){Error(owner,e);}
            finally {Interlocked.Exchange(ref busy,0);}
        }
        public static async Task DropAsync(string[] paths,string folder,bool move,IWin32Window owner) {
            if(Interlocked.CompareExchange(ref busy,1,0)!=0)return;
            try {await TransferAsync(paths,folder,move,owner);}
            catch(Exception ex){Error(owner,ex);}
            finally {Interlocked.Exchange(ref busy,0);}
        }
        public static async Task DeleteAsync(string[] paths,IWin32Window owner) {
            if(Interlocked.CompareExchange(ref busy,1,0)!=0) return;
            try {
                var p=NormalizePaths(paths);
                if(p.Length==0) return;
                if(p.Any(Root)) throw new IOException("Удаление корня диска запрещено.");
                string name=p.Length==1?Path.GetFileName(p[0]):p.Length+" объектов";
                if(MessageBox.Show(owner,"Удалить «"+name+"»? Windows переместит объекты в корзину, если это возможно. Для сетевых или съёмных дисков может потребоваться окончательное удаление. Ctrl+Z не восстанавливает удалённое; для возврата используйте Корзину.","Удаление",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK) return;
                try {await ShellWork(FO_DELETE,p,null,owner==null?IntPtr.Zero:owner.Handle);}
                finally {UndoJournal.Barrier("Удаление нельзя безопасно отменить автоматически. Если Windows переместила объект в Корзину, восстановите его оттуда.");}
            } catch(Exception e){Error(owner,e);}
            finally {Interlocked.Exchange(ref busy,0);}
        }
        static readonly Color DialogInk=Color.FromArgb(24,36,53);
        static readonly Color DialogMuted=Color.FromArgb(99,112,132);
        static readonly Color DialogBlue=Color.FromArgb(35,105,207);
        static readonly Color DialogLine=Color.FromArgb(220,229,241);
        static readonly Color DialogCanvas=Color.FromArgb(245,248,252);
        static Button DialogButton(string text,Point at,Size size,bool primary) {
            var button=new Button{Text=text,Location=at,Size=size,FlatStyle=FlatStyle.Flat,UseVisualStyleBackColor=false,
                BackColor=primary?DialogBlue:Color.White,ForeColor=primary?Color.White:DialogInk,Cursor=Cursors.Hand};
            button.FlatAppearance.BorderSize=primary?0:1;
            button.FlatAppearance.BorderColor=DialogLine;
            button.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(28,89,179):Color.FromArgb(235,242,252);
            button.FlatAppearance.MouseDownBackColor=primary?Color.FromArgb(22,75,152):Color.FromArgb(221,234,252);
            return button;
        }
        static void DialogBase(Form d,string title,Font font,Size size) {
            d.Text=title; d.Font=font; d.AutoScaleDimensions=new SizeF(96,96);d.AutoScaleMode=AutoScaleMode.Dpi;
            d.FormBorderStyle=FormBorderStyle.FixedDialog;d.StartPosition=FormStartPosition.CenterParent;
            d.MinimizeBox=false;d.MaximizeBox=false;d.ShowInTaskbar=false;d.ClientSize=size;d.BackColor=Color.White;
        }
        static string AskName(IWin32Window owner,string title,string prompt,string initial,bool selectStem) {
            using(var dialogFont=new Font("Segoe UI",10))
            using(var titleFont=new Font("Segoe UI Semibold",16))
            using(var editFont=new Font("Segoe UI",11))
            using(var d=new Form()) {
                d.SuspendLayout();
                DialogBase(d,title,dialogFont,new Size(480,208));
                var accent=new Panel{Location=new Point(0,0),Size=new Size(480,4),BackColor=DialogBlue,Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right};
                var heading=new Label{Text=title,Location=new Point(24,18),Size=new Size(432,32),Font=titleFont,ForeColor=DialogInk};
                var l=new Label{Text=prompt,Location=new Point(24,59),Size=new Size(432,24),ForeColor=DialogMuted};
                var frame=new Panel{Location=new Point(24,85),Size=new Size(432,36),BackColor=DialogCanvas};
                frame.Paint+=delegate(object sender,PaintEventArgs e){using(var pen=new Pen(DialogLine))e.Graphics.DrawRectangle(pen,0,0,frame.Width-1,frame.Height-1);};
                var edit=new TextBox{Text=initial,Location=new Point(10,7),Width=412,Font=editFont,BorderStyle=BorderStyle.None,
                    ForeColor=DialogInk,BackColor=DialogCanvas,Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top};
                frame.Controls.Add(edit);
                var hint=new Label{Location=new Point(24,126),Size=new Size(432,22),ForeColor=DialogMuted};
                var rule=new Panel{Location=new Point(0,153),Size=new Size(480,1),BackColor=DialogLine,Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top};
                var ok=DialogButton("Готово",new Point(224,166),new Size(112,32),true);
                ok.DialogResult=DialogResult.OK;
                var cancel=DialogButton("Отмена",new Point(344,166),new Size(112,32),false);
                cancel.DialogResult=DialogResult.Cancel;
                Action check=delegate {
                    bool valid=IsValidName(edit.Text);
                    hint.Text=valid?"": "Введите допустимое имя Windows.";
                    hint.ForeColor=valid?DialogMuted:Color.FromArgb(167,54,55);
                    ok.Enabled=valid;
                };
                edit.TextChanged+=delegate{check();};check();
                d.Controls.AddRange(new Control[]{accent,heading,l,frame,hint,rule,ok,cancel});d.AcceptButton=ok;d.CancelButton=cancel;d.ResumeLayout(true);
                d.Shown+=delegate{edit.Focus();int len=initial.Length;if(selectStem){string stem=Path.GetFileNameWithoutExtension(initial);if(stem.Length>0)len=stem.Length;}edit.Select(0,len);};
                return d.ShowDialog(owner)==DialogResult.OK?edit.Text:null;
            }
        }
        public static bool IsValidName(string name) {
            if(String.IsNullOrWhiteSpace(name)||name=="."||name==".." || name.EndsWith(".")||name.EndsWith(" ")||name.Length>255||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0) return false;
            string stem=name.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
            if(stem=="CON"||stem=="PRN"||stem=="AUX"||stem=="NUL"||stem=="CONIN$"||stem=="CONOUT$")return false;
            if(stem.Length==4 && (stem.StartsWith("COM")||stem.StartsWith("LPT")) && ("123456789¹²³".Contains(stem[3].ToString()))) return false;
            return true;
        }
        static string Validate(string name) {
            if(!IsValidName(name))throw new IOException("Недопустимое имя для Windows.");
            return name;
        }
        public static void Rename(string path,IWin32Window owner) {
            try {
                path=Path.GetFullPath(path); if(Root(path))return;
                bool isDir=Directory.Exists(path);
                if(!isDir&&!File.Exists(path))throw new IOException("Объект не найден.");
                string current=Path.GetFileName(path);
                string name=AskName(owner,"Переименовать","Новое имя",current,!isDir);
                if(name==null||name==current)return;
                var dest=Path.Combine(Path.GetDirectoryName(path),Validate(name));
                if(!String.Equals(path,dest,StringComparison.OrdinalIgnoreCase) && (File.Exists(dest)||Directory.Exists(dest)))throw new IOException("Объект с таким именем уже существует.");
                UndoJournal.Identity before=UndoJournal.Capture(path), parent=UndoJournal.Capture(Path.GetDirectoryName(path));
                if(isDir) {
                    Directory.Move(path,dest);
                    try { if(FolderIcons.HasPathOrDescendant(path))FolderIcons.MovePath(path,dest); }
                    catch(Exception ex){ Error(owner,new IOException("Папка переименована, но не удалось перенести её значок: "+ex.Message,ex)); }
                } else File.Move(path,dest);
                UndoJournal.RecordRename(path,dest,before,parent);
            }catch(Exception ex){Error(owner,ex);}
        }
        public static void NewFolder(string folder,IWin32Window owner) {
            try {
                if(!Directory.Exists(folder))throw new DirectoryNotFoundException("Папка недоступна.");
                string name="Новая папка";int i=2;
                while(Directory.Exists(Path.Combine(folder,name))||File.Exists(Path.Combine(folder,name)))name="Новая папка ("+(i++)+")";
                name=AskName(owner,"Создать папку","Имя папки",name,false);
                if(name==null)return;
                string dest=Path.Combine(folder,Validate(name));
                if(Directory.Exists(dest)||File.Exists(dest))throw new IOException("Такое имя уже занято.");
                UndoJournal.CreateNewDirectory(dest);
                UndoJournal.RecordCreation(dest,UndoJournal.Capture(dest));
            }catch(Exception ex){Error(owner,ex);}
        }
        public static void CopyFullPath(string[] paths) {
            var p=NormalizePaths(paths);
            if(p.Length==0)return;
            Clipboard.SetText(String.Join(Environment.NewLine,p));
        }
        public static void OpenInExplorer(string path) {
            // Pass an exact, quoted Windows path directly to the system Explorer, never a command shell.
            path=Path.GetFullPath(path);
            var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
            if(path.IndexOf('"')>=0)throw new IOException("Недопустимый путь.");
            // A root path ending in a backslash needs an escaped final slash for Windows argument parsing.
            string escaped=path.EndsWith("\\")?path+"\\":path;
            using(var proc=Process.Start(new ProcessStartInfo(exe,(Directory.Exists(path)?"":"/select,")+"\""+escaped+"\""){UseShellExecute=false})) {}
        }
        public static void NewTextFile(string folder,IWin32Window owner) {
            if(!Directory.Exists(folder))throw new DirectoryNotFoundException("Папка недоступна.");
            string name="Новый текстовый документ.txt";int i=2;
            while(File.Exists(Path.Combine(folder,name))||Directory.Exists(Path.Combine(folder,name)))name="Новый текстовый документ ("+(i++)+").txt";
            name=AskName(owner,"Создать текстовый файл","Имя нового файла",name,true);
            if(name==null)return;
            Validate(name);
            if(!name.EndsWith(".txt",StringComparison.OrdinalIgnoreCase))name+=".txt";
            string dest=Path.Combine(folder,Validate(name));
            UndoJournal.Identity identity;
            using(var stream=new FileStream(dest,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
                identity=UndoJournal.Capture(stream);
            UndoJournal.RecordCreation(dest,identity);
        }
        public static Task CopyHashAsync(string path,IWin32Window owner) {
            // A modal progress window pumps messages while computation runs off the UI thread.
            using(var dialogFont=new Font("Segoe UI",10))
            using(var titleFont=new Font("Segoe UI Semibold",16))
            using(var hashFont=new Font("Consolas",9.5f))
            using(var d=new Form()) {
                var cancel=new CancellationTokenSource();
                d.SuspendLayout();
                DialogBase(d,"Контрольная сумма SHA-256",dialogFont,new Size(550,236));
                var accent=new Panel{Location=new Point(0,0),Size=new Size(550,4),BackColor=DialogBlue,Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right};
                var heading=new Label{Text="Проверка файла",Location=new Point(24,17),Size=new Size(502,32),Font=titleFont,ForeColor=DialogInk};
                var title=new Label{Text=Path.GetFileName(path),AutoEllipsis=true,Location=new Point(24,56),Size=new Size(502,24),ForeColor=DialogInk};
                var status=new Label{Text="Вычисляем SHA-256…",AutoEllipsis=true,Location=new Point(24,85),Size=new Size(502,25),ForeColor=DialogMuted};
                var progress=new ProgressBar{Location=new Point(24,115),Size=new Size(502,10),Style=ProgressBarStyle.Continuous};
                var result=new TextBox{ReadOnly=true,Location=new Point(24,141),Width=502,Font=hashFont,BackColor=DialogCanvas,ForeColor=DialogInk,Visible=false};
                var rule=new Panel{Location=new Point(0,183),Size=new Size(550,1),BackColor=DialogLine};
                var copy=DialogButton("Копировать",new Point(274,194),new Size(122,32),true);copy.Enabled=false;
                var close=DialogButton("Отмена",new Point(404,194),new Size(122,32),false);
                d.Controls.AddRange(new Control[]{accent,heading,title,status,progress,result,rule,copy,close});
                d.CancelButton=close;d.ResumeLayout(true);
                bool done=false,started=false,closing=false; string hash=null;
                var update=new Progress<int>(pct=>{if(!closing&&!d.IsDisposed&&!done){progress.Value=Math.Max(0,Math.Min(100,pct));status.Text="Вычисляем SHA-256 · "+pct+"%";}});
                d.FormClosing+=delegate { closing=true; if(!done)cancel.Cancel(); };
                close.Click+=delegate{d.Close();};
                copy.Click+=delegate{try{if(hash!=null){Clipboard.SetText(hash);copy.Text="Скопировано";}}catch(Exception ex){Error(d,ex);}};
                d.Shown+=async delegate {
                    started=true;close.Focus();
                    try {
                        hash=await Task.Run(delegate {return FileHash.Compute(path,cancel.Token,((IProgress<int>)update).Report);},cancel.Token);
                        if(!closing&&!d.IsDisposed){status.Text="SHA-256 · готово";progress.Value=100;result.Text=hash;result.Visible=true;copy.Enabled=true;}
                    } catch(OperationCanceledException) {if(!closing&&!d.IsDisposed)status.Text="Вычисление отменено.";}
                    catch(Exception ex) {if(!closing&&!d.IsDisposed)status.Text="Ошибка: "+ex.Message;}
                    finally {done=true;cancel.Dispose();if(!closing&&!d.IsDisposed){close.Text="Закрыть";close.Enabled=true;d.AcceptButton=close;}}
                };
                d.ShowDialog(owner);
                if(!started)cancel.Dispose();
            }
            return Task.FromResult(0);
        }
        public static void Properties(string path,IWin32Window owner) {
            try {
                var info=new SHELLEXECUTEINFO { cbSize=Marshal.SizeOf(typeof(SHELLEXECUTEINFO)), fMask=12, hwnd=owner==null?IntPtr.Zero:owner.Handle, lpVerb="properties",lpFile=path,nShow=1};
                if(!ShellExecuteEx(ref info))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }catch(Exception ex){Error(owner,ex);}
        }
    }
}
