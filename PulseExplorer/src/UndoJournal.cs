using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace PulseExplorer
{
    // Local to the running application. Never invokes Explorer's global Undo
    // or tries to reconstruct an item from the Recycle Bin.
    internal static class UndoJournal
    {
        const int MaxActions=32, MaxMoveItems=64;
        const uint ReadAttributes=0x80, Traverse=0x20, DeleteAccess=0x10000, ShareRead=1, ShareWrite=2, ShareDelete=4;
        const uint OpenExisting=3, BackupSemantics=0x02000000, OpenReparse=0x00200000;
        const uint DirectoryAttr=0x10, ReparseAttr=0x400;
        const int RenameInfo=3, DispositionInfo=4, IdInfo=18;
        static readonly object Gate=new object();
        static readonly List<Entry> Stack=new List<Entry>();
        static string unavailable="Нет действий для отмены.";

        [StructLayout(LayoutKind.Sequential)]
        struct HandleInfo
        {
            public uint Attr,CreationLow,CreationHigh,AccessLow,AccessHigh,WriteLow,WriteHigh,
                Volume,SizeHigh,SizeLow,Links,IndexHigh,IndexLow;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct FileIdInfo
        {public ulong Volume,Low,High;}
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
        static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr security,uint disposition,uint flags,IntPtr template);
        [DllImport("kernel32.dll",SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)]
        static extern bool GetFileInformationByHandle(SafeFileHandle file,out HandleInfo info);
        [DllImport("kernel32.dll",SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)]
        static extern bool GetFileInformationByHandleEx(SafeFileHandle file,int kind,out FileIdInfo info,uint size);
        [DllImport("kernel32.dll",SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)]
        static extern bool SetFileInformationByHandle(SafeFileHandle file,int kind,IntPtr buffer,uint size);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
        static extern uint GetFileAttributesW(string path);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)]
        static extern bool CreateDirectoryW(string path,IntPtr security);
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct StreamInfo
        {
            public long Size;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=296)] public string Name;
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
        static extern IntPtr FindFirstStreamW(string path,int level,out StreamInfo info,uint flags);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)]
        static extern bool FindNextStreamW(IntPtr stream,out StreamInfo info);
        [DllImport("kernel32.dll",SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)]
        static extern bool FindClose(IntPtr stream);

        internal sealed class Identity
        {
            public bool Wide,Directory;
            public ulong Volume,Low,High,Creation,Write,Size;
            public uint Attr,Links;
        }
        internal sealed class MoveCandidate
        {
            public string OldPath,NewPath;
            public Identity Before,OldParent,NewParent;
        }
        sealed class Item
        {
            public string OldPath,CurrentPath;
            public Identity Identity,OldParent,CurrentParent;
            public bool Created;
        }
        sealed class Entry
        {
            public string Label;
            public readonly List<Item> Items=new List<Item>();
        }
        sealed class LockedItem : IDisposable
        {
            public Item Item;
            public SafeFileHandle Handle,OldParentHandle,CurrentParentHandle;
            public bool Changed;
            public void Dispose(){if(Handle!=null)Handle.Dispose();if(OldParentHandle!=null)OldParentHandle.Dispose();if(CurrentParentHandle!=null)CurrentParentHandle.Dispose();}
        }

        static bool Windows{get{return Environment.OSVersion.Platform==PlatformID.Win32NT;}}
        static ulong Combine(uint low,uint high){return ((ulong)high<<32)|low;}
        static string Extended(string path)
        {
            if(path.Length<248||path.StartsWith(@"\\?\",StringComparison.Ordinal))return path;
            if(path.StartsWith(@"\\",StringComparison.Ordinal))return @"\\?\UNC\"+path.Substring(2);
            return @"\\?\"+path;
        }
        static SafeFileHandle Open(string path,uint access,uint share)
        {
            var file=CreateFileW(Extended(path),access,share,IntPtr.Zero,OpenExisting,BackupSemantics|OpenReparse,IntPtr.Zero);
            if(file.IsInvalid)
            {
                int code=Marshal.GetLastWin32Error();file.Dispose();
                throw new IOException("Объект недоступен: "+path,new Win32Exception(code));
            }
            return file;
        }
        static Identity FromHandle(SafeFileHandle handle)
        {
            HandleInfo basic;
            if(!GetFileInformationByHandle(handle,out basic)||(basic.Attr&ReparseAttr)!=0)return null;
            FileIdInfo wide;
            bool hasWide=GetFileInformationByHandleEx(handle,IdInfo,out wide,(uint)Marshal.SizeOf(typeof(FileIdInfo)))&&
                wide.Volume!=0&&(wide.Low!=0||wide.High!=0);
            ulong oldId=Combine(basic.IndexLow,basic.IndexHigh);
            if(!hasWide&&(basic.Volume==0||oldId==0))return null;
            return new Identity{
                Wide=hasWide,Volume=hasWide?wide.Volume:basic.Volume,Low=hasWide?wide.Low:oldId,High=hasWide?wide.High:0,
                Directory=(basic.Attr&DirectoryAttr)!=0,Creation=Combine(basic.CreationLow,basic.CreationHigh),
                Write=Combine(basic.WriteLow,basic.WriteHigh),Size=Combine(basic.SizeLow,basic.SizeHigh),
                Attr=basic.Attr,Links=basic.Links
            };
        }
        internal static Identity Capture(string path)
        {
            if(!Windows)return null;
            try{using(var file=Open(path,ReadAttributes,ShareRead|ShareWrite|ShareDelete))return FromHandle(file);}
            catch(IOException){return null;}
            catch(UnauthorizedAccessException){return null;}
            catch(ArgumentException){return null;}
        }
        internal static Identity Capture(FileStream file)
        {
            if(!Windows)return null;
            try{return FromHandle(file.SafeFileHandle);}
            catch(IOException){return null;}
            catch(UnauthorizedAccessException){return null;}
        }
        // A false File.Exists result also means access denied; only the Win32
        // file/path-not-found errors establish absence for Undo.
        internal static bool Absent(string path)
        {
            if(!Windows)return false;
            uint attrs=GetFileAttributesW(Extended(path));
            if(attrs!=UInt32.MaxValue)return false;
            int error=Marshal.GetLastWin32Error();return error==2||error==3;
        }
        internal static void CreateNewDirectory(string path)
        {
            // Directory.CreateDirectory would silently adopt a pre-existing
            // directory if another app won a race: never record such a folder.
            if(!Windows)throw new PlatformNotSupportedException();
            if(!CreateDirectoryW(Extended(path),IntPtr.Zero))
                throw new IOException("Не удалось создать новую папку.",new Win32Exception(Marshal.GetLastWin32Error()));
        }
        internal static bool EmptyDataStream(string name,long size)
        {return size==0&&String.Equals(name,"::$DATA",StringComparison.OrdinalIgnoreCase);}
        static bool NoAdditionalStreams(string path)
        {
            // There must be no hidden NTFS alternate data stream. If a
            // filesystem does not support a reliable query, refuse removal.
            try
            {
                StreamInfo data;
                IntPtr found=FindFirstStreamW(Extended(path),0,out data,0);
                if(found==new IntPtr(-1))return Marshal.GetLastWin32Error()==38; // ERROR_HANDLE_EOF: no streams
                try
                {
                    do{if(!EmptyDataStream(data.Name,data.Size))return false;}
                    while(FindNextStreamW(found,out data));
                    return Marshal.GetLastWin32Error()==38;
                }
                finally{FindClose(found);}
            }
            catch(EntryPointNotFoundException){return false;}
        }
        internal static bool SameObject(Identity a,Identity b)
        {
            return a!=null&&b!=null&&a.Wide==b.Wide&&a.Volume==b.Volume&&a.Low==b.Low&&a.High==b.High&&
                a.Directory==b.Directory&&a.Creation==b.Creation;
        }
        internal static bool SameUnchanged(Identity a,Identity b)
        {
            return SameObject(a,b)&&a.Write==b.Write&&a.Size==b.Size&&a.Attr==b.Attr&&a.Links==b.Links;
        }
        static bool SamePath(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        internal static bool CanUndo{get{lock(Gate)return Stack.Count>0;}}
        internal static string UndoLabel{get{lock(Gate)return Stack.Count==0?unavailable:Stack[Stack.Count-1].Label;}}
        internal static void Barrier(string reason)
        {
            lock(Gate){Stack.Clear();unavailable=reason;}
        }
        static void Push(Entry entry)
        {
            lock(Gate)
            {
                Stack.Add(entry);if(Stack.Count>MaxActions)Stack.RemoveAt(0);
                unavailable="Нет действий для отмены.";
            }
        }
        internal static void RecordRename(string oldPath,string newPath,Identity before,Identity oldParent)
        {
            Identity after=Capture(newPath), parent=Capture(Path.GetDirectoryName(newPath));
            if(!SameObject(before,after)||!SameObject(oldParent,parent)||(!SamePath(oldPath,newPath)&&!Absent(oldPath)))
            {
                Barrier("Переименование выполнено, но его нельзя безопасно отменить автоматически.");
                return;
            }
            var entry=new Entry{Label="Переименование"};
            entry.Items.Add(new Item{OldPath=oldPath,CurrentPath=newPath,Identity=after,OldParent=oldParent,CurrentParent=parent});
            Push(entry);
        }
        internal static void RecordCreation(string path,Identity beforeClose)
        {
            Identity after=Capture(path);
            if(!SameObject(beforeClose,after)||(!after.Directory&&(after.Size!=0||after.Links!=1)))
            {
                Barrier("Объект создан, но его нельзя безопасно отменить автоматически.");
                return;
            }
            var entry=new Entry{Label=after.Directory?"Создание папки":"Создание текстового файла"};
            entry.Items.Add(new Item{CurrentPath=path,Identity=after,Created=true});
            Push(entry);
        }
        // All actual sources of a single shell move must have a provably new
        // destination and stable identity. Ambiguous merges/overwrites, large
        // batches, reparse points or cross-volume moves are a history barrier.
        internal static List<MoveCandidate> PlanMoves(string[] sources,string destination)
        {
            if(sources==null||sources.Length==0||sources.Length>MaxMoveItems)return null;
            var targets=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result=new List<MoveCandidate>();
            Identity destinationParent=Capture(destination);
            if(destinationParent==null||!destinationParent.Directory)return null;
            foreach(string source in sources)
            {
                string target=Path.Combine(destination,Path.GetFileName(source));
                if(!targets.Add(target)||!Absent(target))return null;
                Identity before=Capture(source),oldParent=Capture(Path.GetDirectoryName(source));
                if(before==null||oldParent==null||!oldParent.Directory)return null;
                result.Add(new MoveCandidate{OldPath=source,NewPath=target,Before=before,OldParent=oldParent,NewParent=destinationParent});
            }
            return result;
        }
        internal static void RecordMoves(List<MoveCandidate> candidates,bool complete)
        {
            const string reason="Перемещение нельзя безопасно отменить автоматически: итог неоднозначен, другой диск или конфликт.";
            if(!complete||candidates==null||candidates.Count==0){Barrier(reason);return;}
            var entry=new Entry{Label=candidates.Count==1?"Перемещение":"Перемещение ("+candidates.Count+" объектов)"};
            foreach(var c in candidates)
            {
                Identity after=Capture(c.NewPath);
                if(!Absent(c.OldPath)||!SameObject(c.Before,after)||
                   !SameObject(c.OldParent,Capture(Path.GetDirectoryName(c.OldPath)))||
                   !SameObject(c.NewParent,Capture(Path.GetDirectoryName(c.NewPath)))){Barrier(reason);return;}
                entry.Items.Add(new Item{OldPath=c.OldPath,CurrentPath=c.NewPath,Identity=after,OldParent=c.OldParent,CurrentParent=c.NewParent});
            }
            Push(entry);
        }

        static SafeFileHandle OpenParent(string path,Identity expected)
        {
            var handle=Open(Path.GetDirectoryName(path),ReadAttributes|Traverse,ShareRead|ShareWrite);
            if(!SameObject(expected,FromHandle(handle)))
            {
                handle.Dispose();
                throw new IOException("Исходная или конечная папка была заменена. Отмена остановлена: "+path);
            }
            return handle;
        }
        static LockedItem Acquire(Item item)
        {
            SafeFileHandle handle=null,oldParent=null,currentParent=null;
            try
            {
                // No FILE_SHARE_DELETE: prevents renaming/replacing the object
                // while we hold the verified handle. Created empty files also
                // disallow writes for the duration of their undo.
                handle=Open(item.CurrentPath,ReadAttributes|DeleteAccess,item.Created?ShareRead:ShareRead|ShareWrite);
                Identity current=FromHandle(handle);
                if(!SameObject(item.Identity,current))throw new IOException("Объект был заменён или больше недоступен: "+item.CurrentPath);
                if(item.Created)
                {
                    if(!SameUnchanged(item.Identity,current))throw new IOException("Созданный объект был изменён. Данные сохранены: "+item.CurrentPath);
                    if(!NoAdditionalStreams(item.CurrentPath))
                        throw new IOException("Объект содержит дополнительные данные или их отсутствие не удалось проверить. Данные сохранены: "+item.CurrentPath);
                    if(current.Directory)
                    {
                        using(var children=Directory.EnumerateFileSystemEntries(item.CurrentPath).GetEnumerator())
                            if(children.MoveNext())throw new IOException("Папка больше не пуста. Ничего не удалено: "+item.CurrentPath);
                    }
                    else if(current.Size!=0||current.Links!=1)throw new IOException("Текстовый файл больше не пуст.");
                }
                else
                {
                    oldParent=OpenParent(item.OldPath,item.OldParent);
                    currentParent=OpenParent(item.CurrentPath,item.CurrentParent);
                    if(!SamePath(item.OldPath,item.CurrentPath)&&!Absent(item.OldPath))
                        throw new IOException("Исходное имя уже занято. Ничего не заменено: "+item.OldPath);
                }
                var result=new LockedItem{Item=item,Handle=handle,OldParentHandle=oldParent,CurrentParentHandle=currentParent};
                handle=null;oldParent=null;currentParent=null;return result;
            }
            finally{if(handle!=null)handle.Dispose();if(oldParent!=null)oldParent.Dispose();if(currentParent!=null)currentParent.Dispose();}
        }
        static void RenameHandle(SafeFileHandle handle,string path,SafeFileHandle parent)
        {
            // FILE_RENAME_INFO: flags/ReplaceIfExists=0 (never overwrite).
            // Resolve the filename relative to the verified parent handle,
            // so replacement of an ancestor/junction cannot redirect Undo.
            byte[] name=Encoding.Unicode.GetBytes(Path.GetFileName(path));
            int rootOffset=IntPtr.Size==8?8:4;
            int lengthOffset=rootOffset+IntPtr.Size, nameOffset=lengthOffset+4;
            int length=checked(nameOffset+name.Length+2);
            IntPtr buffer=Marshal.AllocHGlobal(length);
            try
            {
                for(int i=0;i<nameOffset;i++)Marshal.WriteByte(buffer,i,0);
                Marshal.WriteIntPtr(buffer,rootOffset,parent.DangerousGetHandle());
                Marshal.WriteInt32(buffer,lengthOffset,name.Length);
                Marshal.Copy(name,0,IntPtr.Add(buffer,nameOffset),name.Length);
                Marshal.WriteInt16(buffer,nameOffset+name.Length,0);
                if(!SetFileInformationByHandle(handle,RenameInfo,buffer,(uint)length))
                    throw new IOException("Не удалось вернуть объект: "+path,new Win32Exception(Marshal.GetLastWin32Error()));
            }
            finally{Marshal.FreeHGlobal(buffer);}
        }
        static void RemoveCreated(SafeFileHandle handle)
        {
            // Only the exact unchanged, empty object opened above. Windows
            // refuses deletion of a nonempty directory; no recursion.
            // Native FILE_DISPOSITION_INFO contains BOOLEAN (one byte).
            IntPtr buffer=Marshal.AllocHGlobal(1);
            try
            {
                Marshal.WriteByte(buffer,1);
                if(!SetFileInformationByHandle(handle,DispositionInfo,buffer,1))
                    throw new IOException("Windows не разрешила убрать пустой созданный объект.",new Win32Exception(Marshal.GetLastWin32Error()));
            }
            finally{Marshal.FreeHGlobal(buffer);}
        }
        internal static string Undo()
        {
            Entry entry;
            lock(Gate)
            {
                if(Stack.Count==0)return unavailable;
                entry=Stack[Stack.Count-1];
            }
            var locked=new List<LockedItem>();
            try
            {
                // Verify every object before changing even the first.
                foreach(Item item in entry.Items)locked.Add(Acquire(item));
                try
                {
                    foreach(var part in locked)
                    {
                        if(part.Item.Created)RemoveCreated(part.Handle);
                        else RenameHandle(part.Handle,part.Item.OldPath,part.OldParentHandle);
                        part.Changed=true;
                    }
                }
                catch(Exception failure)
                {
                    bool rollbackFailed=false;
                    for(int i=locked.Count-1;i>=0;i--)
                    {
                        var part=locked[i];
                        if(!part.Changed)continue;
                        if(part.Item.Created){rollbackFailed=true;continue;}
                        try{RenameHandle(part.Handle,part.Item.CurrentPath,part.CurrentParentHandle);}
                        catch(Exception){rollbackFailed=true;}
                    }
                    if(rollbackFailed)
                    {
                        Barrier("Часть отмены не завершена; история сброшена для безопасности.");
                        throw new IOException("Часть объектов уже возвращена, остальные не изменены. Проверяйте обе папки; данные не перезаписывались.",failure);
                    }
                    throw;
                }
            }
            finally{foreach(var part in locked)part.Dispose();}

            lock(Gate)
            {
                if(Stack.Count>0&&Object.ReferenceEquals(Stack[Stack.Count-1],entry))
                    Stack.RemoveAt(Stack.Count-1);
            }
            // Icon preferences are separate from files; do not turn an icon
            // configuration error into a second attempted filesystem Undo.
            bool iconError=false;
            foreach(Item item in entry.Items)
            {
                if(!item.Identity.Directory)continue;
                try
                {
                    if(item.Created)
                    {if(FolderIcons.Get(item.CurrentPath)!=null)FolderIcons.Reset(item.CurrentPath);}
                    else if(FolderIcons.HasPathOrDescendant(item.CurrentPath))FolderIcons.MovePath(item.CurrentPath,item.OldPath);
                }
                catch(Exception){iconError=true;}
            }
            return iconError?"Действие отменено, но не все настройки значков удалось вернуть.":"Действие отменено: "+entry.Label+".";
        }
    }
}
