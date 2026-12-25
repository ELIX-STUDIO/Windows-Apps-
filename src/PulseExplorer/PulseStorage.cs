using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace PulseExplorer
{
    // Read-only, bounded analysis. No file deletion, modification, or
    // elevation, even for duplicates. Native enumeration supplies attributes
    // and sizes together; no per-file stat in the directory traversal.
    internal static class StorageScanner
    {
        internal const int MaxFiles=250000, MaxFolders=50000, MaxDepth=128, MaxVisited=500000;
        internal const long MaxPathChars=24000000, HashBudget=8L*1024*1024*1024;
        internal const int MaxHashFiles=20000, MaxLargest=300, MaxFoldersShown=220, MaxDuplicateRows=3000;
        const uint DirectoryFlag=0x10, ReparseFlag=0x400, OfflineFlag=0x1000, RecallOpen=0x40000,
                   Unpinned=0x100000, RecallData=0x400000;
        const uint SkipFlags=ReparseFlag|OfflineFlag|RecallOpen|Unpinned|RecallData;
        static readonly bool Windows=Environment.OSVersion.Platform==PlatformID.Win32NT;
        static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;

        internal sealed class Drive
        {
            public string Path;
            public long Total,Free;
            public override string ToString(){return Path+"  ·  свободно "+FileEngine.FormatSize(Free);}
        }
        internal sealed class FileRow
        {
            public string Path;
            public long Size;
            public ulong Write;
            public string Type;
            public uint Attr;
        }
        internal sealed class FolderRow
        {public string Path,Name;public long Size,Files;}
        internal sealed class CategoryRow
        {public string Name;public long Size,Files;}
        internal sealed class DuplicateRow
        {
            public string Path,Group;public int GroupId;public long Size;public uint Links,Attr;
            public ulong Write,Created;public HashKey Hash;public PhysicalId Id;
        }
        internal sealed class Result
        {
            public string Path;
            public long Total,Free,Bytes,HashBytes,Files,Folders,Visited,Skipped,Errors,Hardlinks,HashSkipped,HashedFiles;
            public bool Cancelled,Limited,HashLimited,RowsLimited,HashEnabled;
            public readonly List<FileRow> Largest=new List<FileRow>();
            public readonly List<FolderRow> FolderSizes=new List<FolderRow>();
            public readonly List<CategoryRow> Categories=new List<CategoryRow>();
            public readonly List<DuplicateRow> Duplicates=new List<DuplicateRow>();
        }
        internal sealed class ProgressState
        {public long Files,Folders,Bytes,HashBytes,HashedFiles;public bool Hashing;public string Path;}

        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct FindData
        {
            public uint Attributes,CreationLow,CreationHigh,AccessLow,AccessHigh,WriteLow,WriteHigh,
                SizeHigh,SizeLow,Reserved0,Reserved1;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string Name;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=14)]public string AlternateName;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct HandleInfo
        {
            public uint Attr,CreationLow,CreationHigh,AccessLow,AccessHigh,WriteLow,WriteHigh,
                Volume,SizeHigh,SizeLow,Links,IndexHigh,IndexLow;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct FileId {public ulong Volume,Low,High;}
        [DllImport("kernel32.dll",EntryPoint="FindFirstFileExW",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
        static extern IntPtr FindFirst(string pattern,int level,out FindData data,int search,IntPtr filter,uint flags);
        [DllImport("kernel32.dll",EntryPoint="FindNextFileW",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)]static extern bool FindNext(IntPtr handle,out FindData data);
        [DllImport("kernel32.dll",SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)]static extern bool FindClose(IntPtr handle);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
        static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr security,uint disposition,uint flags,IntPtr template);
        [DllImport("kernel32.dll",SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)]static extern bool GetFileInformationByHandle(SafeFileHandle file,out HandleInfo info);
        [DllImport("kernel32.dll",SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)]static extern bool GetFileInformationByHandleEx(SafeFileHandle file,int kind,out FileId info,uint size);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
        static extern uint GetFileAttributesW(string path);
        static readonly IntPtr BadHandle=new IntPtr(-1);
        static ulong Combine(uint low,uint high){return ((ulong)high<<32)|low;}
        static string Extended(string path)
        {
            if(path.Length<248||path.StartsWith(@"\\?\",StringComparison.Ordinal))return path;
            return path.StartsWith(@"\\",StringComparison.Ordinal)?@"\\?\UNC\"+path.Substring(2):@"\\?\"+path;
        }
        static bool Skip(uint attrs){return (attrs&SkipFlags)!=0;}
        internal static long Add(long a,long b)
        {return b<=0?a:a>long.MaxValue-b?long.MaxValue:a+b;}
        // One read-only case-insensitive lookup; no ToLowerInvariant
        // allocation for each of up to 250,000 filenames.
        static readonly Dictionary<string,string> CategoryTypes=MakeCategories();
        static readonly Dictionary<ulong,string> FastCategories=MakeFastCategories();
        static Dictionary<string,string> MakeCategories()
        {
            var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            Action<string,string> add=delegate(string category,string extensions)
            {foreach(string ext in extensions.Split(' '))result[ext]=category;};
            add("Изображения",".jpg .jpeg .png .gif .bmp .tif .tiff .webp .heic .raw .ico");
            add("Видео",".mp4 .mkv .avi .mov .webm .wmv .mpeg .m4v");
            add("Аудио",".mp3 .wav .flac .ogg .m4a .aac .wma");
            add("Документы",".doc .docx .pdf .xls .xlsx .ppt .pptx .txt .rtf .odt .ods .csv .md");
            add("Архивы",".zip .rar .7z .gz .tar .bz2 .xz");
            add("Программы и библиотеки",".exe .msi .dll .sys .ocx .cab");
            add("Образы дисков",".iso .img .vhd .vhdx .vmdk");
            add("Код и конфигурации",".js .ts .py .cs .cpp .c .h .java .lua .html .css .json .xml .bat .cmd .ps1");
            add("Базы данных",".db .sqlite .sqlite3 .mdb .sql");
            add("Временные и журналы",".tmp .log .dmp .cache");
            return result;
        }
        static ulong PackedExtension(string text,int start)
        {
            ulong key=0;
            if(text.Length-start>8)return 0;
            for(int i=start;i<text.Length;i++)
            {
                char c=text[i];
                if(c>127||c==0)return 0;
                if(c>='A'&&c<='Z')c=(char)(c-'A'+'a');
                key=(key<<8)|(byte)c;
            }
            return key;
        }
        static Dictionary<ulong,string> MakeFastCategories()
        {
            var result=new Dictionary<ulong,string>();
            foreach(var pair in CategoryTypes){ulong key=PackedExtension(pair.Key,0);if(key!=0)result.Add(key,pair.Value);}
            return result;
        }
        internal static string Category(string path)
        {
            // The known extensions are ASCII and at most eight characters.
            // Pack the suffix without allocating a substring in the hot path.
            // Fall back to the original Path API for unusual Unicode input.
            if(String.IsNullOrEmpty(path))return "Без расширения";
            int dot=-1;
            for(int i=path.Length-1;i>=0;i--)
            {
                char c=path[i];
                if(c=='.'){dot=i;break;}
                if(c==Path.DirectorySeparatorChar||c==Path.AltDirectorySeparatorChar||c==Path.VolumeSeparatorChar)break;
            }
            if(dot<0||dot==path.Length-1)return "Без расширения";
            string type;
            ulong key=PackedExtension(path,dot);
            if(key!=0)return FastCategories.TryGetValue(key,out type)?type:"Другие файлы";
            string ext;
            try{ext=Path.GetExtension(path);}catch(ArgumentException){return "Другие файлы";}
            return ext.Length==0?"Без расширения":CategoryTypes.TryGetValue(ext,out type)?type:"Другие файлы";
        }
        internal static List<Drive> ReadyDrives()
        {
            var result=new List<Drive>();
            foreach(var drive in DriveInfo.GetDrives())
            {
                try
                {
                    if((drive.DriveType==DriveType.Fixed||drive.DriveType==DriveType.Removable)&&drive.IsReady)
                        result.Add(new Drive{Path=drive.Name,Total=drive.TotalSize,Free=drive.TotalFreeSpace});
                }
                catch(IOException){}catch(UnauthorizedAccessException){}
            }
            return result;
        }
        static string VerifyLocal(string path,out Drive drive)
        {
            if(String.IsNullOrWhiteSpace(path))throw new ArgumentException("Выберите диск или укажите путь к папке.");
            path=Path.GetFullPath(path.Trim().Trim('"'));
            if(Windows&&(path.StartsWith(@"\\",StringComparison.Ordinal)||path.Length<3||path[1]!=':'))
                throw new IOException("Pulse Storage анализирует только локальные диски, не сетевые/специальные пути.");
            var info=new DriveInfo(Path.GetPathRoot(path));
            if((Windows&&info.DriveType!=DriveType.Fixed&&info.DriveType!=DriveType.Removable)||!info.IsReady)
                throw new IOException("Выбранный локальный диск не готов.");
            drive=new Drive{Path=info.Name,Total=info.TotalSize,Free=info.TotalFreeSpace};
            // A user-entered folder may itself be under a junction. Do not
            // silently scan another volume or a redirected/cloud directory.
            string root=Path.GetPathRoot(path),parent=root;
            uint attrs=Attributes(parent);
            if(Skip(attrs)||(attrs&DirectoryFlag)==0)throw new IOException("Папка является ссылкой, облачным или недоступным объектом.");
            foreach(string part in path.Substring(Math.Min(root.Length,path.Length)).Split(new[]{Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar},StringSplitOptions.RemoveEmptyEntries))
            {
                parent=Path.Combine(parent,part);
                attrs=Attributes(parent);
                if(Skip(attrs)||(attrs&DirectoryFlag)==0)throw new IOException("Папка является ссылкой, облачным или недоступным объектом.");
            }
            return path;
        }
        static uint Attributes(string path)
        {
            if(!Windows)return (uint)File.GetAttributes(path);
            uint value=GetFileAttributesW(Extended(path));
            if(value==UInt32.MaxValue)throw new IOException("Папка недоступна.");
            return value;
        }

        static SafeFileHandle LockDirectory(string path)
        {
            if(!Windows)return null;
            // Hold the verified directory without FILE_SHARE_DELETE while
            // enumerating; replacement by a junction cannot race our check.
            var handle=CreateFileW(Extended(path),0x80,3,IntPtr.Zero,3,0x02000000|0x00200000,IntPtr.Zero);
            HandleInfo info;
            if(handle.IsInvalid||!GetFileInformationByHandle(handle,out info)||Skip(info.Attr)||(info.Attr&DirectoryFlag)==0)
            {handle.Dispose();throw new IOException("Папка недоступна или изменилась при анализе.");}
            return handle;
        }
        sealed class Node
        {public string Path,Top;public int Depth;}
        static IEnumerable<FileRow> Entries(string path,CancellationToken token)
        {
            if(!Windows)
            {
                foreach(var f in new DirectoryInfo(path).EnumerateFileSystemInfos())
                {
                    token.ThrowIfCancellationRequested();
                    uint attr=(uint)f.Attributes;
                    bool dir=(attr&DirectoryFlag)!=0;
                    yield return new FileRow{Path=f.FullName,Attr=attr,Size=dir||Skip(attr)?0:((FileInfo)f).Length,Write=(ulong)f.LastWriteTimeUtc.ToFileTimeUtc()};
                }
                yield break;
            }
            string pattern=Extended(Path.Combine(path,"*"));FindData data;
            IntPtr handle=FindFirst(pattern,1,out data,0,IntPtr.Zero,2);
            int code=handle==BadHandle?Marshal.GetLastWin32Error():0;
            if(handle==BadHandle&&(code==87||code==50))
            {handle=FindFirst(pattern,1,out data,0,IntPtr.Zero,0);code=handle==BadHandle?Marshal.GetLastWin32Error():0;}
            if(handle==BadHandle)
            {if(code==2||code==18)yield break;throw new IOException("Папка недоступна.");}
            try
            {
                while(true)
                {
                    token.ThrowIfCancellationRequested();
                    if(data.Name!="."&&data.Name!="..")
                        yield return new FileRow{Path=Path.Combine(path,data.Name),Attr=data.Attributes,
                            Size=(data.Attributes&DirectoryFlag)!=0?0:(long)Combine(data.SizeLow,data.SizeHigh),
                            Write=Combine(data.WriteLow,data.WriteHigh)};
                    if(!FindNext(handle,out data))
                    {if(Marshal.GetLastWin32Error()!=18)throw new IOException("Чтение папки прервано.");break;}
                }
            }
            finally{FindClose(handle);}
        }
        // Fixed-size min heap: reading a million files never creates a
        // million ListView rows or requires a full size sort.
        sealed class TopHeap
        {
            readonly List<FileRow> heap=new List<FileRow>();
            public void Add(FileRow f)
            {
                if(heap.Count<MaxLargest)
                {
                    heap.Add(f);int i=heap.Count-1;
                    while(i>0){int p=(i-1)/2;if(heap[p].Size<=heap[i].Size)break;Swap(p,i);i=p;}
                }
                else if(f.Size>heap[0].Size)
                {
                    heap[0]=f;int i=0;
                    while(true){int l=i*2+1;if(l>=heap.Count)break;int r=l+1,j=r<heap.Count&&heap[r].Size<heap[l].Size?r:l;
                        if(heap[i].Size<=heap[j].Size)break;Swap(i,j);i=j;}
                }
            }
            void Swap(int a,int b){FileRow f=heap[a];heap[a]=heap[b];heap[b]=f;}
            public void Finish(List<FileRow> target){heap.Sort(delegate(FileRow a,FileRow b){return b.Size.CompareTo(a.Size);});target.AddRange(heap);}
        }

        static void Report(Action<ProgressState> progress,Result r,string path,bool hashing,Stopwatch timer,bool force=false)
        {
            if(progress==null||(!force&&timer.ElapsedMilliseconds<220))return;
            timer.Restart();
            progress(new ProgressState{Files=r.Files,Folders=r.Folders,Bytes=r.Bytes,HashBytes=r.HashBytes,HashedFiles=r.HashedFiles,Path=path,Hashing=hashing});
        }
        static long Estimate(long length,int count)
        {if(count<2||length<=0)return 0;return length>long.MaxValue/(count-1)?long.MaxValue:length*(count-1L);}
        internal static Result Analyze(string root,bool duplicates,CancellationToken token,Action<ProgressState> progress)
        {
            token.ThrowIfCancellationRequested();
            Drive drive;root=VerifyLocal(root,out drive);
            var result=new Result{Path=root,Total=drive.Total,Free=drive.Free,HashEnabled=duplicates};
            var pending=new Stack<Node>();pending.Push(new Node{Path=root,Top=root});
            var folderMap=new Dictionary<string,FolderRow>(CI);
            var categories=new Dictionary<string,CategoryRow>(CI);
            var first=new Dictionary<long,FileRow>();var candidates=new Dictionary<long,List<FileRow>>();
            var top=new TopHeap();long pathChars=0;
            var timer=Stopwatch.StartNew();
            try
            {
                while(pending.Count>0)
                {
                    token.ThrowIfCancellationRequested();
                    if(result.Folders>=MaxFolders||result.Files>=MaxFiles||result.Visited>=MaxVisited){result.Limited=true;break;}
                    Node node=pending.Pop();
                    try
                    {
                        // Re-check a discovered directory in case it became a
                        // link while waiting in the traversal stack.
                        if(Skip(Attributes(node.Path))){result.Skipped++;continue;}
                        using(var guard=LockDirectory(node.Path))
                        {
                        result.Folders++;
                        FolderRow folder;
                        folderMap.TryGetValue(node.Top,out folder);
                        if(node.Depth==1&&folder==null)
                            folderMap[node.Top]=folder=new FolderRow{Path=node.Top,Name=Path.GetFileName(node.Top)};
                        foreach(var item in Entries(node.Path,token))
                        {
                            token.ThrowIfCancellationRequested();
                            if(result.Visited>=MaxVisited){result.Limited=true;break;}
                            result.Visited++;
                            if(Skip(item.Attr)){result.Skipped++;continue;}
                            if((item.Attr&DirectoryFlag)!=0)
                            {
                                if(node.Depth>=MaxDepth||pending.Count+result.Folders>=MaxFolders)
                                {result.Skipped++;result.Limited=true;continue;}
                                pending.Push(new Node{Path=item.Path,Top=node.Depth==0?item.Path:node.Top,Depth=node.Depth+1});
                                continue;
                            }
                            if(item.Size<0){result.Errors++;continue;}
                            if(result.Files>=MaxFiles){result.Limited=true;break;}
                            result.Files++;result.Bytes=Add(result.Bytes,item.Size);
                            item.Type=Category(item.Path);top.Add(item);
                            if(folder==null)
                                folderMap[node.Top]=folder=new FolderRow{Path=node.Top,Name=CI.Equals(node.Top,root)?"Файлы в корне":Path.GetFileName(node.Top)};
                            folder.Size=Add(folder.Size,item.Size);folder.Files++;
                            CategoryRow category;
                            if(!categories.TryGetValue(item.Type,out category))
                                categories[item.Type]=category=new CategoryRow{Name=item.Type};
                            category.Size=Add(category.Size,item.Size);category.Files++;
                            if(duplicates&&item.Size>0)
                            {
                                if(pathChars+item.Path.Length>MaxPathChars){result.HashLimited=true;result.HashSkipped++;}
                                else
                                {
                                    pathChars+=item.Path.Length;
                                    FileRow other;List<FileRow> group;
                                    if(candidates.TryGetValue(item.Size,out group))group.Add(item);
                                    else if(first.TryGetValue(item.Size,out other))
                                    {candidates[item.Size]=new List<FileRow>{other,item};first.Remove(item.Size);}
                                    else first[item.Size]=item;
                                }
                            }
                            if((result.Files&63)==0)Report(progress,result,node.Path,false,timer);
                        }
                        }
                    }
                    catch(IOException){result.Errors++;}
                    catch(UnauthorizedAccessException){result.Errors++;}
                    catch(System.Security.SecurityException){result.Errors++;}
                    catch(ArgumentException){result.Errors++;}
                    Report(progress,result,node.Path,false,timer);
                }
                // Unique-size records cannot be duplicates; release their
                // paths before the content-hashing phase.
                first.Clear();
                if(duplicates)HashCandidates(candidates,result,token,progress,timer);
            }
            catch(OperationCanceledException){result.Cancelled=true;}
            finally
            {
                top.Finish(result.Largest);
                result.FolderSizes.AddRange(folderMap.Values);
                result.FolderSizes.Sort(delegate(FolderRow a,FolderRow b){return b.Size.CompareTo(a.Size);});
                if(result.FolderSizes.Count>MaxFoldersShown){result.FolderSizes.RemoveRange(MaxFoldersShown,result.FolderSizes.Count-MaxFoldersShown);result.RowsLimited=true;}
                result.Categories.AddRange(categories.Values);
                result.Categories.Sort(delegate(CategoryRow a,CategoryRow b){return b.Size.CompareTo(a.Size);});
            }
            return result;
        }
        internal struct PhysicalId : IEquatable<PhysicalId>
        {
            public ulong Volume,Low,High;public bool Wide;
            public bool Equals(PhysicalId other){return Volume==other.Volume&&Low==other.Low&&High==other.High&&Wide==other.Wide;}
            public override bool Equals(object other){return other is PhysicalId&&Equals((PhysicalId)other);}
            public override int GetHashCode(){unchecked{return (((Volume.GetHashCode()*397)^Low.GetHashCode())*397^High.GetHashCode())*397^(Wide?1:0);}}
        }
        internal struct HashKey : IEquatable<HashKey>
        {
            readonly ulong A,B,C,D;
            public HashKey(byte[] bytes){A=BitConverter.ToUInt64(bytes,0);B=BitConverter.ToUInt64(bytes,8);C=BitConverter.ToUInt64(bytes,16);D=BitConverter.ToUInt64(bytes,24);}
            public bool Equals(HashKey other){return A==other.A&&B==other.B&&C==other.C&&D==other.D;}
            public override bool Equals(object other){return other is HashKey&&Equals((HashKey)other);}
            public override int GetHashCode(){unchecked{return (((A.GetHashCode()*397)^B.GetHashCode())*397^C.GetHashCode())*397^D.GetHashCode();}}
        }
        static readonly byte[] EmptyBytes=new byte[0];
        sealed class Hashed
        {public HashKey Hash;public PhysicalId Id;public FileRow Row;public uint Links,Attr;public ulong Created;}
        static bool TryIdentity(SafeFileHandle handle,HandleInfo basic,out PhysicalId id)
        {
            FileId wide;
            if(GetFileInformationByHandleEx(handle,18,out wide,24)&&wide.Volume!=0&&(wide.Low!=0||wide.High!=0))
            {id=new PhysicalId{Wide=true,Volume=wide.Volume,Low=wide.Low,High=wide.High};return true;}
            if(basic.Volume!=0&&(basic.IndexHigh!=0||basic.IndexLow!=0))
            {id=new PhysicalId{Volume=basic.Volume,Low=Combine(basic.IndexLow,basic.IndexHigh)};return true;}
            id=new PhysicalId();return false;
        }
        static Hashed ReadHash(FileRow item,CancellationToken token,HashSet<PhysicalId> seen,byte[] buffer,Result result,Action<ProgressState> progress,Stopwatch timer)
        {
            if(!Windows){result.HashSkipped++;return null;} // real identity is required
            // GENERIC_READ, FILE_SHARE_READ only; OPEN_REPARSE_POINT prevents
            // following a file switched to a cloud/symlink after enumeration.
            using(var handle=CreateFileW(Extended(item.Path),0x80000000,1,IntPtr.Zero,3,0x00200000|0x08000000,IntPtr.Zero))
            {
                if(handle.IsInvalid){result.HashSkipped++;return null;}
                HandleInfo before;
                if(!GetFileInformationByHandle(handle,out before)||Skip(before.Attr)||(before.Attr&DirectoryFlag)!=0||
                    Combine(before.SizeLow,before.SizeHigh)!=(ulong)item.Size||Combine(before.WriteLow,before.WriteHigh)!=item.Write)
                {result.HashSkipped++;return null;}
                PhysicalId id;
                if(!TryIdentity(handle,before,out id)){result.HashSkipped++;return null;}
                if(!seen.Add(id)){result.Hardlinks++;return null;}
                // One 256 KiB shared reading buffer already exists. Keep the
                // FileStream's own small buffer at 4 KiB instead of allocating
                // another 256 KiB for short files across 20,000 candidates.
                using(var file=new FileStream(handle,FileAccess.Read,4096,false))
                using(var hash=SHA256.Create())
                {
                    long count=0;
                    while(true)
                    {
                        token.ThrowIfCancellationRequested();
                        int got=file.Read(buffer,0,buffer.Length);if(got==0)break;
                        count+=got;result.HashBytes=Add(result.HashBytes,got);
                        if(count>item.Size||result.HashBytes>HashBudget){result.HashLimited=true;return null;}
                        hash.TransformBlock(buffer,0,got,buffer,0);
                        Report(progress,result,item.Path,true,timer);
                    }
                    if(count!=item.Size){result.HashSkipped++;return null;}
                    hash.TransformFinalBlock(EmptyBytes,0,0);
                    HandleInfo after;
                    if(!GetFileInformationByHandle(handle,out after)||Combine(after.WriteLow,after.WriteHigh)!=item.Write||
                        Combine(after.SizeLow,after.SizeHigh)!=(ulong)item.Size)
                    {result.HashSkipped++;return null;}
                    result.HashedFiles++;
                    return new Hashed{Hash=new HashKey(hash.Hash),Id=id,Row=item,Links=before.Links,Attr=before.Attr,Created=Combine(before.CreationLow,before.CreationHigh)};
                }
            }
        }
        static void HashCandidates(Dictionary<long,List<FileRow>> candidates,Result result,CancellationToken token,Action<ProgressState> progress,Stopwatch timer)
        {
            var groups=new List<List<FileRow>>(candidates.Values);
            candidates.Clear();
            groups.Sort(delegate(List<FileRow>a,List<FileRow>b){return Estimate(b[0].Size,b.Count).CompareTo(Estimate(a[0].Size,a.Count));});
            var seen=new HashSet<PhysicalId>();
            var buffer=new byte[256*1024];int groupNumber=0,attempts=0;
            Report(progress,result,"Сравнение содержимого",true,timer,true);
            for(int groupIndex=0;groupIndex<groups.Count;groupIndex++)
            {
                var sizeGroup=groups[groupIndex];groups[groupIndex]=null;
                token.ThrowIfCancellationRequested();
                if(attempts>=MaxHashFiles||result.HashBytes>=HashBudget){result.HashLimited=true;break;}
                // Most same-size files differ. Store one reference for a
                // unique content key; allocate a list only on a real collision.
                var firstHash=new Dictionary<HashKey,Hashed>();
                var byHash=new Dictionary<HashKey,List<Hashed>>();
                var contentOrder=new List<HashKey>();
                foreach(var item in sizeGroup)
                {
                    token.ThrowIfCancellationRequested();
                    if(attempts>=MaxHashFiles){result.HashLimited=true;break;}
                    if(item.Size>HashBudget-result.HashBytes){result.HashLimited=true;result.HashSkipped++;continue;}
                    attempts++;
                    try
                    {
                        Hashed h=ReadHash(item,token,seen,buffer,result,progress,timer);
                        if(h!=null)
                        {
                            List<Hashed> same;Hashed previous;
                            if(byHash.TryGetValue(h.Hash,out same))same.Add(h);
                            else if(firstHash.TryGetValue(h.Hash,out previous))
                            {byHash[h.Hash]=new List<Hashed>{previous,h};firstHash.Remove(h.Hash);}
                            else {firstHash[h.Hash]=h;contentOrder.Add(h.Hash);}
                        }
                    }
                    catch(IOException){result.HashSkipped++;}
                    catch(UnauthorizedAccessException){result.HashSkipped++;}
                    catch(System.Security.SecurityException){result.HashSkipped++;}
                    Report(progress,result,item.Path,true,timer);
                }
                foreach(var key in contentOrder)
                {
                    List<Hashed> same;
                    if(!byHash.TryGetValue(key,out same)||same.Count<2)continue;
                    if(result.Duplicates.Count+same.Count>MaxDuplicateRows){result.RowsLimited=true;continue;}
                    groupNumber++;
                    string groupLabel="Группа "+groupNumber+" ("+same.Count+")";
                    foreach(Hashed item in same)result.Duplicates.Add(new DuplicateRow{Path=item.Row.Path,Size=item.Row.Size,Group=groupLabel,GroupId=groupNumber,
                        Links=item.Links,Attr=item.Attr,Write=item.Row.Write,Created=item.Created,Hash=item.Hash,Id=item.Id});
                }
            }
        }

        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct StreamInfo
        {
            public long Size;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=296)] public string Name;
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
        static extern IntPtr FindFirstStreamW(string path,int level,out StreamInfo info,uint flags);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)]static extern bool FindNextStreamW(IntPtr handle,out StreamInfo info);
        static bool NoNamedStreams(DuplicateRow row)
        {
            // Refuse a filesystem that cannot prove stream absence. Do not
            // infer "no ADS" from ERROR_ACCESS_DENIED/unsupported APIs.
            StreamInfo data;
            IntPtr handle=FindFirstStreamW(Extended(row.Path),0,out data,0);
            if(handle==BadHandle)return false;
            try
            {
                int seen=0;
                do
                {
                    if(!String.Equals(data.Name,"::$DATA",StringComparison.OrdinalIgnoreCase)||data.Size!=row.Size)return false;
                    seen++;
                }while(FindNextStreamW(handle,out data));
                return Marshal.GetLastWin32Error()==38&&seen==1;
            }
            finally{FindClose(handle);}
        }
        static void VerifyFixedParent(string file)
        {
            Drive parentDrive;
            VerifyLocal(Path.GetDirectoryName(file),out parentDrive);
            if(new DriveInfo(parentDrive.Path).DriveType!=DriveType.Fixed)
                throw new IOException("Безопасное восстановление через Корзину доступно только на стационарном локальном диске: "+file);
        }
        static bool ProtectedCopyPath(string path)
        {
            string full=Path.GetFullPath(path);
            foreach(Environment.SpecialFolder folder in new[]{Environment.SpecialFolder.Windows,Environment.SpecialFolder.ProgramFiles,
                Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.CommonApplicationData})
            {
                string protectedRoot=Environment.GetFolderPath(folder,Environment.SpecialFolderOption.DoNotVerify);
                if(String.IsNullOrWhiteSpace(protectedRoot))continue;
                protectedRoot=Path.GetFullPath(protectedRoot).TrimEnd('\\','/');
                if(CI.Equals(full,protectedRoot)||full.StartsWith(protectedRoot+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return true;
            }
            string root=Path.GetPathRoot(full);
            string tail=full.Substring(Math.Min(root.Length,full.Length));
            int slash=tail.IndexOf(Path.DirectorySeparatorChar);
            string first=slash<0?tail:tail.Substring(0,slash);
            return CI.Equals(first,"$Recycle.Bin")||CI.Equals(first,"System Volume Information")||CI.Equals(first,"Recovery")||CI.Equals(first,"Windows.old");
        }
        static bool MatchesRecorded(SafeFileHandle handle,DuplicateRow row)
        {
            HandleInfo info;PhysicalId id;
            return !handle.IsInvalid&&GetFileInformationByHandle(handle,out info)&&!Skip(info.Attr)&&(info.Attr&(DirectoryFlag|0x1u|0x4u))==0&&
                info.Attr==row.Attr&&info.Links==1&&row.Links==1&&Combine(info.SizeLow,info.SizeHigh)==(ulong)row.Size&&
                Combine(info.WriteLow,info.WriteHigh)==row.Write&&Combine(info.CreationLow,info.CreationHigh)==row.Created&&
                TryIdentity(handle,info,out id)&&id.Equals(row.Id);
        }
        static FileStream ValidateContent(DuplicateRow row,byte[] buffer,CancellationToken token,bool isCopy)
        {
            token.ThrowIfCancellationRequested();VerifyFixedParent(row.Path);
            if(isCopy&&ProtectedCopyPath(row.Path))throw new IOException("Не удаляем копии из системных папок и каталогов установленных программ: "+row.Path);
            // Preserve the original without write/delete sharing. Copies
            // retain their read handles without write sharing but allow the
            // explicitly confirmed native recycle operation.
            SafeFileHandle handle=CreateFileW(Extended(row.Path),0x80000000,isCopy?1u|4u:1u,IntPtr.Zero,3,0x00200000|0x08000000,IntPtr.Zero);
            FileStream stream=null;
            try
            {
                if(!MatchesRecorded(handle,row)||!NoNamedStreams(row))
                    throw new IOException("Файл изменился, защищён (только чтение/системный), содержит жёсткие ссылки/дополнительные потоки или недоступен: "+row.Path);
                stream=new FileStream(handle,FileAccess.Read,4096,false);handle=null;
                using(var sha=SHA256.Create())
                {
                    long total=0;
                    while(true)
                    {
                        token.ThrowIfCancellationRequested();
                        int read=stream.Read(buffer,0,buffer.Length);if(read==0)break;
                        total+=read;
                        if(total>row.Size)throw new IOException("Размер файла изменён: "+row.Path);
                        sha.TransformBlock(buffer,0,read,buffer,0);
                    }
                    sha.TransformFinalBlock(EmptyBytes,0,0);
                    if(total!=row.Size||!new HashKey(sha.Hash).Equals(row.Hash)||
                       !MatchesRecorded(stream.SafeFileHandle,row)||!NoNamedStreams(row))
                        throw new IOException("Содержимое или свойства файла изменились: "+row.Path);
                }
                var verified=stream;stream=null;return verified;
            }
            finally{if(stream!=null)stream.Dispose();if(handle!=null)handle.Dispose();}
        }

        internal sealed class VerifiedDuplicates : IDisposable
        {
            readonly DuplicateRow original;
            readonly Dictionary<string,DuplicateRow> copies;
            readonly Dictionary<string,FileStream> copyLocks;
            FileStream originalLock;
            internal VerifiedDuplicates(DuplicateRow keep,List<DuplicateRow> others,FileStream stream,Dictionary<string,FileStream> lockedCopies)
            {
                original=keep;originalLock=stream;copyLocks=lockedCopies;
                copies=new Dictionary<string,DuplicateRow>(CI);
                foreach(var copy in others)copies.Add(copy.Path,copy);
            }
            // Called on the recycle helper's STA immediately before each
            // item. The original file remains open (no write/delete share).
            internal bool StillVerified(string candidate)
            {
                try
                {
                    DuplicateRow copy;FileStream lockedCopy;
                    if(originalLock==null||!copies.TryGetValue(candidate,out copy)||!copyLocks.TryGetValue(candidate,out lockedCopy))return false;
                    VerifyFixedParent(original.Path);VerifyFixedParent(copy.Path);
                    if(ProtectedCopyPath(copy.Path))return false;
                    if(!MatchesRecorded(originalLock.SafeFileHandle,original)||!MatchesRecorded(lockedCopy.SafeFileHandle,copy))return false;
                    // The path chosen in the dialog must still name the held
                    // original, not merely a live file handle elsewhere.
                    using(var keepPath=CreateFileW(Extended(original.Path),0x80,1,IntPtr.Zero,3,0x00200000,IntPtr.Zero))
                        if(!MatchesRecorded(keepPath,original)||!NoNamedStreams(original))return false;
                    // No write access is shared while this live identity check
                    // is running; the shell owns the subsequent recycle.
                    using(var handle=CreateFileW(Extended(copy.Path),0x80,1|4,IntPtr.Zero,3,0x00200000,IntPtr.Zero))
                        return MatchesRecorded(handle,copy)&&NoNamedStreams(copy);
                }
                catch{return false;}
            }
            public void Dispose()
            {
                if(originalLock!=null){originalLock.Dispose();originalLock=null;}
                foreach(FileStream stream in copyLocks.Values)stream.Dispose();
                copyLocks.Clear();
            }
        }
        internal static VerifiedDuplicates ValidateGroup(DuplicateRow original,List<DuplicateRow> copies,CancellationToken token,Action<string> report)
        {
            if(!Windows||original==null||copies==null||copies.Count==0||copies.Count>128)throw new IOException("Для одной безопасной операции допускается не более 128 копий.");
            var identities=new HashSet<PhysicalId>();identities.Add(original.Id);
            foreach(var copy in copies)
                if(copy.GroupId!=original.GroupId||copy.Size!=original.Size||!copy.Hash.Equals(original.Hash)||!identities.Add(copy.Id))
                    throw new IOException("Группа изменилась. Повторите анализ.");
            byte[] buffer=new byte[256*1024];
            FileStream locked=null;
            var lockedCopies=new Dictionary<string,FileStream>(CI);
            try
            {
                if(report!=null)report("Проверяем выбранный оригинал…");
                locked=ValidateContent(original,buffer,token,false);
                for(int i=0;i<copies.Count;i++)
                {
                    token.ThrowIfCancellationRequested();
                    if(report!=null)report("Проверяем копии: "+(i+1)+" из "+copies.Count);
                    lockedCopies.Add(copies[i].Path,ValidateContent(copies[i],buffer,token,true));
                }
                token.ThrowIfCancellationRequested();
                var result=new VerifiedDuplicates(original,copies,locked,lockedCopies);locked=null;lockedCopies=null;return result;
            }
            finally
            {
                if(locked!=null)locked.Dispose();
                if(lockedCopies!=null)foreach(FileStream stream in lockedCopies.Values)stream.Dispose();
            }
        }
    }

    public sealed class PulseStorage : Form
    {
        static readonly Color Canvas=Color.FromArgb(245,248,252),Surface=Color.White,Ink=Color.FromArgb(24,36,53),
            Muted=Color.FromArgb(100,112,132),Accent=Color.FromArgb(35,105,207),Line=Color.FromArgb(220,229,241);
        readonly string initial;
        readonly Action<string,string> openResult;
        readonly ComboBox drives=new ComboBox();
        readonly TextBox path=new TextBox();
        readonly CheckBox duplicates=new CheckBox();
        readonly Button start,cancel,open,recycle;
        readonly Label summary=new Label(),status=new Label(),details=new Label();
        readonly ProgressBar progress=new ProgressBar();
        readonly ToolTip tips=new ToolTip();
        readonly TabControl tabs=new TabControl();
        readonly ListView largest=new ListView(),folders=new ListView(),categories=new ListView(),matches=new ListView();
        CancellationTokenSource scan;
        bool closed,busy,settingDrive,recycling,duplicateResultsStale;
        int generation;
        string fullNotes="Лимиты: 250 000 файлов, 50 000 папок, 500 000 записей, 128 уровней, 8 ГиБ хеширования / 20 000 кандидатов. Размеры логические; сжатие, разреженные файлы и жёсткие ссылки могут отличаться от физического места. Облачные файлы, ссылки и недоступные объекты не анализируются.";
        StorageScanner.Result result;

        public PulseStorage(string startFolder=null,Action<string,string> openResult=null)
        {
            initial=startFolder;this.openResult=openResult;
            SuspendLayout();
            Text="Pulse Storage — анализ дисков";
            Font=new Font("Segoe UI",10f);AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            Size=new Size(1070,690);MinimumSize=new Size(660,470);StartPosition=FormStartPosition.CenterParent;
            BackColor=Canvas;ShowInTaskbar=false;DoubleBuffered=true;
            var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(13),BackColor=Canvas,Margin=new Padding(0)};
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute,46));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,43));
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute,36));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,44));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,49));
            var title=new Label{Text="Pulse Storage",Dock=DockStyle.Fill,Font=new Font("Segoe UI Semibold",19f),ForeColor=Ink,TextAlign=ContentAlignment.MiddleLeft};
            shell.Controls.Add(title,0,0);
            var controls=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,BackColor=Surface,Padding=new Padding(5,5,5,5),Margin=new Padding(0,0,0,4)};
            controls.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,210));controls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            controls.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,129));controls.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,94));
            drives.DropDownStyle=ComboBoxStyle.DropDownList;drives.Dock=DockStyle.Fill;drives.AccessibleName="Готовые локальные диски";
            drives.Items.Add("Выберите локальный диск…");drives.SelectedIndex=0;
            drives.SelectedIndexChanged+=delegate{if(!settingDrive){var d=drives.SelectedItem as StorageScanner.Drive;if(d!=null)path.Text=d.Path;}};
            path.Dock=DockStyle.Fill;path.AccessibleName="Путь к папке или диску";path.Text=String.IsNullOrWhiteSpace(initial)?"":initial;
            path.KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;RunScan();}};
            start=Button("Анализировать","Начать анализ",RunScan,true);
            cancel=Button("Остановить","Отменить анализ",delegate{if(scan!=null)scan.Cancel();},false);cancel.Enabled=false;
            controls.Controls.Add(drives,0,0);controls.Controls.Add(path,1,0);controls.Controls.Add(start,2,0);controls.Controls.Add(cancel,3,0);
            shell.Controls.Add(controls,0,1);
            var options=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,BackColor=Canvas,Margin=new Padding(0)};
            options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,52));options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,48));
            duplicates.Text="Искать дубликаты по содержимому (SHA-256)";duplicates.Checked=true;duplicates.Dock=DockStyle.Fill;
            duplicates.ForeColor=Ink;duplicates.AccessibleName="Искать дубликаты";
            var limit=new Label{Text="Только чтение  •  Без автоматического удаления",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleRight,ForeColor=Muted,AutoEllipsis=true};
            options.Controls.Add(duplicates,0,0);options.Controls.Add(limit,1,0);shell.Controls.Add(options,0,2);
            var stats=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,BackColor=Surface,Padding=new Padding(8,3,8,3),Margin=new Padding(0,0,0,5)};
            stats.RowStyles.Add(new RowStyle(SizeType.Percent,100));stats.RowStyles.Add(new RowStyle(SizeType.Absolute,8));
            summary.Dock=DockStyle.Fill;summary.ForeColor=Ink;summary.AutoEllipsis=true;summary.Text="Выберите диск или папку и запустите анализ.";summary.TextAlign=ContentAlignment.MiddleLeft;
            progress.Dock=DockStyle.Fill;progress.Margin=new Padding(0);progress.Style=ProgressBarStyle.Blocks;
            stats.Controls.Add(summary,0,0);stats.Controls.Add(progress,0,1);shell.Controls.Add(stats,0,3);
            tabs.Dock=DockStyle.Fill;tabs.Margin=new Padding(0);tabs.SelectedIndexChanged+=delegate{UpdateOpen();};
            AddTab("Крупные файлы",largest,new[]{"Файл","Размер","Категория"},new[]{520,110,155});
            AddTab("Папки первого уровня",folders,new[]{"Расположение","Размер","Файлов"},new[]{520,110,110});
            AddTab("Категории",categories,new[]{"Категория","Размер","Файлов"},new[]{400,140,120});
            AddTab("Дубликаты",matches,new[]{"Файл","Размер","Совпадение","Ссылок"},new[]{450,110,160,75});
            shell.Controls.Add(tabs,0,4);
            var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=2,Margin=new Padding(0),BackColor=Canvas};
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,165));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,198));
            footer.RowStyles.Add(new RowStyle(SizeType.Percent,55));footer.RowStyles.Add(new RowStyle(SizeType.Percent,45));
            status.Dock=DockStyle.Fill;status.ForeColor=Muted;status.AutoEllipsis=true;status.TextAlign=ContentAlignment.MiddleLeft;status.Text="Анализ не запущен.";
            details.Dock=DockStyle.Fill;details.ForeColor=Muted;details.AutoEllipsis=true;details.TextAlign=ContentAlignment.MiddleLeft;
            details.Text="Лимиты и методика: нажмите для подробностей.";
            details.Cursor=Cursors.Hand;tips.SetToolTip(details,fullNotes);
            details.Click+=delegate{MessageBox.Show(this,fullNotes,"Как считается анализ",MessageBoxButtons.OK,MessageBoxIcon.Information);};
            open=Button("Открыть расположение","Открыть расположение выбранного объекта",OpenResult,true);open.Enabled=false;
            recycle=Button("Оставить выбранный","Оставить оригинал и переместить остальные в Корзину",RecycleGroup,true);recycle.Enabled=false;
            tips.SetToolTip(recycle,"Выберите оригинал на вкладке «Дубликаты», затем просмотрите точный список других файлов.");
            footer.Controls.Add(status,0,0);footer.Controls.Add(details,0,1);footer.Controls.Add(open,1,0);footer.SetRowSpan(open,2);
            footer.Controls.Add(recycle,2,0);footer.SetRowSpan(recycle,2);
            shell.Controls.Add(footer,0,5);Controls.Add(shell);
            Shown+=async delegate{
                try{var list=await Task.Run(delegate{return StorageScanner.ReadyDrives();});
                    if(closed)return;settingDrive=true;
                    foreach(var d in list)drives.Items.Add(d);
                    if(String.IsNullOrWhiteSpace(path.Text)&&list.Count>0){drives.SelectedIndex=1;path.Text=list[0].Path;}
                    settingDrive=false;
                }catch(Exception ex){if(!closed)status.Text="Не удалось получить диски: "+ex.Message;}
            };
            Load+=delegate{Rectangle r=Screen.FromControl(this).WorkingArea;int w=Math.Max(320,r.Width-20),h=Math.Max(240,r.Height-25);
                MinimumSize=new Size(Math.Min(MinimumSize.Width,w),Math.Min(MinimumSize.Height,h));Size=new Size(Math.Min(Width,w),Math.Min(Height,h));};
            FormClosing+=delegate(object sender,FormClosingEventArgs e){if(recycling&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;status.Text="Дождитесь завершения операции Корзины.";}};
            FormClosed+=delegate{closed=true;if(scan!=null)scan.Cancel();tips.Dispose();title.Font.Dispose();Font.Dispose();};
            ResumeLayout(true);
        }

        static Button Button(string text,string access,Action click,bool primary)
        {
            var b=new Button{Text=text,AccessibleName=access,Dock=DockStyle.Fill,Margin=new Padding(3,1,2,1),FlatStyle=FlatStyle.Flat,
                BackColor=primary?Accent:Surface,ForeColor=primary?Color.White:Ink,UseVisualStyleBackColor=false,Cursor=Cursors.Hand};
            b.FlatAppearance.BorderColor=Line;b.FlatAppearance.BorderSize=primary?0:1;
            b.Click+=delegate{click();};return b;
        }
        void AddTab(string name,ListView list,string[] headers,int[] widths)
        {
            var page=new TabPage(name){BackColor=Surface,Padding=new Padding(3)};
            list.Dock=DockStyle.Fill;list.View=View.Details;list.FullRowSelect=true;list.MultiSelect=false;list.HideSelection=false;
            list.BorderStyle=BorderStyle.None;list.BackColor=Surface;list.ForeColor=Ink;
            list.VirtualMode=true;list.AccessibleName=name;
            for(int i=0;i<headers.Length;i++)list.Columns.Add(headers[i],widths[i],i==1?HorizontalAlignment.Right:HorizontalAlignment.Left);
            list.RetrieveVirtualItem+=delegate(object s,RetrieveVirtualItemEventArgs e){e.Item=Row(list,e.ItemIndex);};
            list.Resize+=delegate{if(list.Columns.Count>1){int other=0;for(int i=1;i<list.Columns.Count;i++)other+=list.Columns[i].Width;
                    list.Columns[0].Width=Math.Max(180,list.ClientSize.Width-other-SystemInformation.VerticalScrollBarWidth-4);}};
            list.SelectedIndexChanged+=delegate{UpdateOpen();};list.DoubleClick+=delegate{OpenResult();};
            page.Controls.Add(list);tabs.TabPages.Add(page);
        }
        static ListViewItem EmptyRow(ListView list)
        {var text=new string[Math.Max(1,list.Columns.Count)];for(int i=0;i<text.Length;i++)text[i]="";return new ListViewItem(text);}
        ListViewItem Row(ListView list,int i)
        {
            if(result==null||i<0)return EmptyRow(list);
            if(list==largest&&i<result.Largest.Count){var x=result.Largest[i];return new ListViewItem(new[]{x.Path,FileEngine.FormatSize(x.Size),x.Type});}
            if(list==folders&&i<result.FolderSizes.Count){var x=result.FolderSizes[i];return new ListViewItem(new[]{x.Name+"  ·  "+x.Path,FileEngine.FormatSize(x.Size),x.Files.ToString("N0")});}
            if(list==categories&&i<result.Categories.Count){var x=result.Categories[i];return new ListViewItem(new[]{x.Name,FileEngine.FormatSize(x.Size),x.Files.ToString("N0")});}
            if(list==matches&&i<result.Duplicates.Count){var x=result.Duplicates[i];return new ListViewItem(new[]{x.Path,FileEngine.FormatSize(x.Size),x.Group,x.Links.ToString()});}
            return EmptyRow(list);
        }
        void UpdateOpen()
        {
            if(open==null||recycle==null)return;
            open.Enabled=!busy&&openResult!=null&&SelectedPath()!=null;
            recycle.Enabled=!busy&&!duplicateResultsStale&&SelectedDuplicate()!=null;
        }
        string SelectedPath()
        {
            if(result==null)return null;
            ListView list=tabs.SelectedIndex==0?largest:tabs.SelectedIndex==1?folders:tabs.SelectedIndex==3?matches:null;
            if(list==null||list.SelectedIndices.Count!=1)return null;
            int i=list.SelectedIndices[0];
            if(list==largest&&i<result.Largest.Count)return result.Largest[i].Path;
            if(list==folders&&i<result.FolderSizes.Count)return result.FolderSizes[i].Path;
            if(list==matches&&i<result.Duplicates.Count)return result.Duplicates[i].Path;
            return null;
        }
        void OpenResult()
        {
            if(busy||openResult==null)return;
            string selected=SelectedPath();if(selected==null)return;
            try
            {
                string containing=tabs.SelectedIndex==1?selected:Path.GetDirectoryName(selected);
                if(containing!=null){openResult(containing,tabs.SelectedIndex==1?null:selected);Close();}
            }
            catch(Exception ex){status.Text="Не удалось открыть расположение: "+ex.Message;}
        }
        StorageScanner.DuplicateRow SelectedDuplicate()
        {
            if(result==null||tabs.SelectedIndex!=3||matches.SelectedIndices.Count!=1)return null;
            int index=matches.SelectedIndices[0];
            if(index<0||index>=result.Duplicates.Count)return null;
            var row=result.Duplicates[index];int count=0;
            foreach(var x in result.Duplicates)if(x.GroupId==row.GroupId)count++;
            return count>=2?row:null;
        }
        bool ConfirmGroup(StorageScanner.DuplicateRow original,List<StorageScanner.DuplicateRow> copies,int allCopies)
        {
            using(var dialog=new Form())
            using(var font=new Font("Segoe UI",10f))
            {
                dialog.SuspendLayout();dialog.Text="Оставить выбранный оригинал";
                dialog.Font=font;dialog.AutoScaleDimensions=new SizeF(96,96);dialog.AutoScaleMode=AutoScaleMode.Dpi;
                dialog.StartPosition=FormStartPosition.CenterParent;dialog.ShowInTaskbar=false;dialog.MinimizeBox=false;
                dialog.Size=new Size(810,500);dialog.MinimumSize=new Size(540,360);dialog.BackColor=Canvas;
                var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(12),BackColor=Canvas};
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute,36));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,62));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute,allCopies>copies.Count?115:86));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,45));
                var title=new Label{Text="Останется один выбранный файл",Dock=DockStyle.Fill,ForeColor=Ink,TextAlign=ContentAlignment.MiddleLeft};
                var keep=new TextBox{Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Both,BackColor=Surface,
                    Text="ОРИГИНАЛ (останется):\r\n"+original.Path,AccessibleName="Оригинал"};
                long total=0;foreach(var x in copies)total=StorageScanner.Add(total,x.Size);
                var note=new Label{Dock=DockStyle.Fill,ForeColor=Muted,TextAlign=ContentAlignment.MiddleLeft,
                    Text=(allCopies>copies.Count?"В группе "+allCopies+" копий; за раз проверяем "+copies.Count+". Остальные не трогаем, затем повторите анализ. ":"")+
                        "В Корзину: "+copies.Count+" файлов, "+FileEngine.FormatSize(total)+". Имена, даты и права могут отличаться; программы могут нуждаться в файлах по разным путям. "+
                        "Все файлы будут проверены; отмените, если Windows предложит окончательное удаление."};
                var list=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true,IntegralHeight=false,BackColor=Surface,AccessibleName="Копии для Корзины"};
                foreach(var x in copies)list.Items.Add(x.Path);
                var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(0,6,0,0)};
                var no=new Button{Text="Отмена",DialogResult=DialogResult.Cancel,Width=100,Height=32};
                var yes=new Button{Text="В Корзину ("+copies.Count+")",DialogResult=DialogResult.OK,Width=175,Height=32,BackColor=Accent,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
                buttons.Controls.Add(no);buttons.Controls.Add(yes);layout.Controls.Add(title,0,0);layout.Controls.Add(keep,0,1);layout.Controls.Add(note,0,2);layout.Controls.Add(list,0,3);layout.Controls.Add(buttons,0,4);
                dialog.Controls.Add(layout);dialog.CancelButton=no;dialog.AcceptButton=no;dialog.ResumeLayout(true);
                dialog.Shown+=delegate{no.Focus();};
                return dialog.ShowDialog(this)==DialogResult.OK;
            }
        }
        async void RecycleGroup()
        {
            if(closed||busy||duplicateResultsStale)return;
            var original=SelectedDuplicate();if(original==null)return;
            var copies=new List<StorageScanner.DuplicateRow>();
            foreach(var row in result.Duplicates)if(row.GroupId==original.GroupId&&!String.Equals(row.Path,original.Path,StringComparison.OrdinalIgnoreCase))copies.Add(row);
            if(copies.Count==0)return;
            int totalCopies=copies.Count;
            bool batch=totalCopies>128;
            if(batch)copies.RemoveRange(128,totalCopies-128);
            // The modal preview explicitly lists the selected 128 paths and
            // states that every remaining member is untouched.
            if(!ConfirmGroup(original,copies,totalCopies))return;
            busy=true;start.Enabled=false;cancel.Enabled=true;path.Enabled=false;drives.Enabled=false;duplicates.Enabled=false;UpdateOpen();
            progress.Style=ProgressBarStyle.Marquee;progress.MarqueeAnimationSpeed=27;
            var cts=new CancellationTokenSource();scan=cts;int serial=++generation;
            status.Text="Перепроверяем оригинал и выбранные копии…";
            var updates=new Progress<string>(text=>{if(!closed&&serial==generation&&busy&&!recycling)status.Text=text;});
            StorageScanner.VerifiedDuplicates verified=null;
            try
            {
                verified=await Task.Run(delegate{return StorageScanner.ValidateGroup(original,copies,cts.Token,((IProgress<string>)updates).Report);},cts.Token);
                if(closed||serial!=generation||cts.IsCancellationRequested)return;
                recycling=true;cancel.Enabled=false;status.Text="Передаём проверенные копии в Корзину Windows…";
                var paths=new string[copies.Count];for(int i=0;i<copies.Count;i++)paths[i]=copies[i].Path;
                // Native helper requires recycle-only and rechecks each path;
                // originalLock in VerifiedDuplicates is held for the entire call.
                DuplicateRecycle.Result completed=await DuplicateRecycle.RunAsync(paths,this,verified.StillVerified);
                if(closed||serial!=generation)return;
                var removed=new HashSet<string>(completed.Recycled??new string[0],StringComparer.OrdinalIgnoreCase);
                if(removed.Count>0)
                {
                    matches.BeginUpdate();
                    try
                    {
                        matches.SelectedIndices.Clear();matches.VirtualListSize=0;
                        result.Duplicates.RemoveAll(delegate(StorageScanner.DuplicateRow x){return removed.Contains(x.Path);});
                        int remain=0;foreach(var x in result.Duplicates)if(x.GroupId==original.GroupId)remain++;
                        if(remain<2)result.Duplicates.RemoveAll(delegate(StorageScanner.DuplicateRow x){return x.GroupId==original.GroupId;});
                        else foreach(var x in result.Duplicates)if(x.GroupId==original.GroupId)x.Group="Группа "+x.GroupId+" ("+remain+")";
                        matches.VirtualListSize=result.Duplicates.Count;
                    }
                    finally{matches.EndUpdate();}
                }
                if(!String.IsNullOrEmpty(completed.Error)||removed.Count!=copies.Count)
                {
                    duplicateResultsStale=true;
                    status.Text="Подтверждено в Корзине: "+removed.Count+" из "+copies.Count+". Обновите анализ.";
                    MessageBox.Show(this,status.Text+"\r\n"+(completed.Error??"Не все операции подтверждены.")+"\r\nОригинал не удалялся.","Корзина",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                }
                else
                {
                    duplicateResultsStale=batch;
                    status.Text="В Корзине: "+removed.Count+" копий. Оригинал оставлен. "+
                        (batch?"Остальные "+(totalCopies-copies.Count)+" не тронуты; повторите анализ.":"Размеры анализа теперь могут быть устаревшими.");
                }
            }
            catch(OperationCanceledException){if(!closed)status.Text="Проверка отменена. Файлы не удалялись.";}
            catch(Exception ex)
            {
                if(!closed)
                {
                    if(recycling)duplicateResultsStale=true;
                    status.Text=recycling?"Операция завершена не полностью; обновите анализ.":"Не удалось безопасно проверить группу. Файлы не удалялись.";
                    MessageBox.Show(this,status.Text+"\r\n"+ex.Message,"Проверка дубликатов",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                }
            }
            finally
            {
                if(verified!=null)verified.Dispose();recycling=false;
                if(scan==cts)scan=null;cts.Dispose();
                if(!closed&&serial==generation){busy=false;progress.MarqueeAnimationSpeed=0;progress.Style=ProgressBarStyle.Blocks;
                    start.Enabled=true;cancel.Enabled=false;path.Enabled=true;drives.Enabled=true;duplicates.Enabled=true;UpdateOpen();}
            }
        }
        void ClearRows()
        {
            foreach(var list in new[]{largest,folders,categories,matches})
            {list.SelectedIndices.Clear();list.VirtualListSize=0;}
            result=null;duplicateResultsStale=false;UpdateOpen();
        }
        void Apply(StorageScanner.Result value)
        {
            result=value;largest.VirtualListSize=value.Largest.Count;folders.VirtualListSize=value.FolderSizes.Count;
            categories.VirtualListSize=value.Categories.Count;matches.VirtualListSize=value.Duplicates.Count;
            long used=Math.Max(0,value.Total-value.Free);
            summary.Text="Диск: занято "+FileEngine.FormatSize(used)+" из "+FileEngine.FormatSize(value.Total)+"   ·   Свободно "+FileEngine.FormatSize(value.Free)+"   ·   Просканировано "+FileEngine.FormatSize(value.Bytes);
            status.Text=(value.Cancelled?"Остановлено; частичный результат":value.Limited?"Достигнут лимит; частичный результат":"Анализ завершён")+
                "  •  "+value.Files.ToString("N0")+" файлов / "+value.Folders.ToString("N0")+" папок  •  пропущено "+value.Skipped.ToString("N0")+"  •  ошибок "+value.Errors.ToString("N0");
            string notes="Логические размеры: сжатие, sparse и жёсткие ссылки могут отличаться от места на диске.";
            if(value.HashEnabled)notes+="  SHA-256: "+value.HashedFiles.ToString("N0")+" файлов, "+FileEngine.FormatSize(value.HashBytes)+
                "; жёстких ссылок исключено "+value.Hardlinks.ToString("N0")+"; недоступных/пропущенных "+value.HashSkipped.ToString("N0")+
                (value.HashLimited?"; лимит хеширования":"")+".";
            if(value.RowsLimited)notes+="  Показана ограниченная выборка.";
            fullNotes="Лимиты: 250 000 файлов, 50 000 папок, 500 000 записей, 128 уровней; SHA-256: 8 ГиБ / 20 000 кандидатов. "+
                "Пропускаются ссылки, облачные и недоступные объекты. "+notes+
                " Дубликаты — одинаковые размер и SHA-256 у разных идентификаторов файлов. Автоматического удаления и оценки гарантированно освобождаемого места нет.";
            details.Text="Методика, лимиты и пропущенные объекты: нажмите для подробностей.";
            tips.SetToolTip(details,fullNotes);tips.SetToolTip(status,status.Text);
            details.AccessibleDescription=fullNotes;
            UpdateOpen();
        }
        async void RunScan()
        {
            if(closed||busy)return;
            string selected=path.Text;bool hashes=duplicates.Checked;
            if(String.IsNullOrWhiteSpace(selected)){status.Text="Укажите путь к папке или диску.";return;}
            busy=true;start.Enabled=false;cancel.Enabled=true;path.Enabled=false;drives.Enabled=false;duplicates.Enabled=false;
            ClearRows();progress.Style=ProgressBarStyle.Marquee;progress.MarqueeAnimationSpeed=27;
            var cts=new CancellationTokenSource();scan=cts;int serial=++generation;
            var updates=new Progress<StorageScanner.ProgressState>(p=>{
                if(closed||serial!=generation||!busy)return;
                status.Text=p.Hashing?"SHA-256: "+p.HashedFiles.ToString("N0")+" файлов · "+FileEngine.FormatSize(p.HashBytes):
                    "Сканирование: "+p.Files.ToString("N0")+" файлов · "+p.Folders.ToString("N0")+" папок · "+FileEngine.FormatSize(p.Bytes);
                summary.Text=p.Path;
            });
            try
            {
                StorageScanner.Result value=await Task.Run(delegate{return StorageScanner.Analyze(selected,hashes,cts.Token,((IProgress<StorageScanner.ProgressState>)updates).Report);},cts.Token);
                if(!closed&&serial==generation)Apply(value);
            }
            catch(OperationCanceledException){if(!closed)status.Text="Анализ отменён.";}
            catch(Exception ex){if(!closed)status.Text="Не удалось проанализировать путь: "+ex.Message;}
            finally
            {
                if(scan==cts)scan=null;cts.Dispose();
                if(!closed&&serial==generation){busy=false;progress.MarqueeAnimationSpeed=0;progress.Style=ProgressBarStyle.Blocks;progress.Value=result==null?0:100;
                    start.Enabled=true;cancel.Enabled=false;path.Enabled=true;drives.Enabled=true;duplicates.Enabled=true;UpdateOpen();}
            }
        }
    }
}
