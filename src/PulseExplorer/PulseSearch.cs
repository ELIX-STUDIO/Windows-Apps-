using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PulseExplorer
{
    internal enum PulseSearchKind { All, Files, Folders, Documents, Pictures, Programs, Media, Archives }

    internal sealed class PulseSearchHit
    {
        internal string Name, Path, Parent, Extension, Type;
        internal bool Directory, ProgramShortcut;
        internal long Size;
        internal DateTime Modified;
        // Form-specific display cache, filled only when a row is visible.
        internal string DisplaySize, DisplayModified, DisplayTip;
    }

    // Query evaluation is independent of Windows UI and never reads file content.
    internal sealed class PulseSearchQuery
    {
        sealed class Term { internal string Value; internal bool Extension, Wildcard; }
        readonly List<Term> terms=new List<Term>();

        internal PulseSearchQuery(string text)
        {
            text=(text??"").Trim();
            if(text.Length==0) throw new ArgumentException("Введите имя файла, программы или расширение.");
            if(text.Length>512) throw new ArgumentException("Слишком длинный запрос (максимум 512 символов).");
            bool quoted=false;
            var word=new System.Text.StringBuilder();
            for(int i=0;i<=text.Length;i++)
            {
                bool end=i==text.Length;
                char c=end?' ':text[i];
                if(c=='"' && !end) { quoted=!quoted; continue; }
                if(end || (!quoted && Char.IsWhiteSpace(c)))
                {
                    if(word.Length>0)
                    {
                        string value=word.ToString(); word.Length=0;
                        var term=new Term();
                        if(value.StartsWith("ext:",StringComparison.OrdinalIgnoreCase))
                        {
                            term.Extension=true;
                            value=value.Substring(4);
                            if(value.StartsWith(".",StringComparison.Ordinal)) value=value.Substring(1);
                            if(value.Length==0 || value.IndexOfAny(new[]{'*','?','\\','/'})>=0) throw new ArgumentException("Укажите расширение, например ext:pdf.");
                            term.Value="."+value;
                        }
                        else
                        {
                            term.Value=value;
                            term.Wildcard=value.IndexOfAny(new[]{'*','?'})>=0;
                        }
                        terms.Add(term);
                    }
                    continue;
                }
                word.Append(c);
            }
            if(quoted) throw new ArgumentException("Закройте кавычки в поисковом запросе.");
            if(terms.Count==0) throw new ArgumentException("Введите имя или расширение.");
        }

        // Name terms are cheap and can reject an entry before extracting
        // an extension or constructing a full path. AND is commutative.
        internal bool MatchesName(string name)
        {
            foreach(Term term in terms)
            {
                if(term.Extension)continue;
                if(term.Wildcard){if(!Glob(name,term.Value))return false;}
                else if(name.IndexOf(term.Value,StringComparison.OrdinalIgnoreCase)<0)return false;
            }
            return true;
        }
        internal bool MatchesExtension(string extension,bool directory)
        {
            foreach(Term term in terms)
                if(term.Extension&&(directory||!String.Equals(extension,term.Value,StringComparison.OrdinalIgnoreCase)))return false;
            return true;
        }
        internal bool Matches(string name,string extension,bool directory)
        {return MatchesName(name)&&MatchesExtension(extension,directory);}

        // Iterative glob matching, no regular-expression backtracking or file access.
        internal static bool Glob(string value,string pattern)
        {
            int i=0,j=0,star=-1,checkpoint=0;
            while(i<value.Length)
            {
                if(j<pattern.Length && (pattern[j]=='?' || EqualChar(value[i],pattern[j]))) {i++;j++;}
                else if(j<pattern.Length && pattern[j]=='*') {star=j++;checkpoint=i;}
                else if(star>=0) {j=star+1;i=++checkpoint;}
                else return false;
            }
            while(j<pattern.Length && pattern[j]=='*') j++;
            return j==pattern.Length;
        }
        static bool EqualChar(char a,char b)
        {
            if(a==b)return true;
            if(a<=127&&b<=127)
            {
                if(a>='a'&&a<='z')a=(char)(a-'a'+'A');
                if(b>='a'&&b<='z')b=(char)(b-'a'+'A');
                return a==b;
            }
            return Char.ToUpperInvariant(a)==Char.ToUpperInvariant(b);
        }
    }

    internal sealed class PulseSearchOptions
    {
        internal PulseSearchQuery Query;
        internal PulseSearchKind Kind;
        internal string Folder; // Null = all ready local drives.
        internal bool ShowHidden;
        internal int Limit=3000;
    }

    internal sealed class PulseSearchProgress
    {
        internal PulseSearchHit[] Batch;
        internal long Examined, Directories, Inaccessible, Reparse, Hidden, Unavailable, Offline;
        internal string Current, LimitReason;
        internal int Hits;
        internal bool Capped, Cancelled;
    }

    internal sealed class PulseSearchResult
    {
        internal List<PulseSearchHit> Hits=new List<PulseSearchHit>();
        internal PulseSearchProgress Stats;
        internal string Failure;
    }

    internal static class PulseSearchEngine
    {
        static readonly HashSet<string> docs=new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {".pdf",".txt",".md",".rtf",".doc",".docx",".odt",".xls",".xlsx",".xlsm",".ods",".csv",".ppt",".pptx",".odp",".epub",".fb2",".djvu"};
        static readonly HashSet<string> pictures=new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {".jpg",".jpeg",".png",".webp",".gif",".bmp",".tif",".tiff",".svg",".heic",".heif",".avif",".ico",".raw",".dng",".cr2",".nef",".psd"};
        static readonly HashSet<string> media=new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {".mp3",".wav",".ogg",".opus",".flac",".aac",".m4a",".mp4",".mkv",".avi",".mov",".webm",".wmv",".mpeg",".mpg",".m4v",".wma"};
        static readonly HashSet<string> archives=new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {".zip",".rar",".7z",".tar",".gz",".bz2",".xz",".cab",".iso"};
        static readonly HashSet<string> executables=new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {".exe",".com",".msi",".appref-ms"};

        const uint DirectoryFlag=0x10, HiddenFlag=0x2, ReparseFlag=0x400, LargeFetch=2;
        // OFFLINE | RECALL_ON_OPEN | UNPINNED | RECALL_ON_DATA_ACCESS
        const uint OfflineDirectoryFlags=0x1000|0x40000|0x100000|0x400000;
        const long MaxExamined=5000000;
        const int MaxPending=65536;
        const uint InvalidAttributes=UInt32.MaxValue;
        static readonly IntPtr InvalidHandle=new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct FindData
        {
            internal uint Attributes;
            internal uint CreationLow,CreationHigh,AccessLow,AccessHigh,WriteLow,WriteHigh;
            internal uint SizeHigh,SizeLow,Reserved0,Reserved1;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] internal string Name;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=14)] internal string AlternateName;
        }
        [DllImport("kernel32.dll",EntryPoint="FindFirstFileExW",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
        static extern IntPtr FindFirstFileEx(string path,int info,out FindData file,int operation,IntPtr filter,uint flags);
        [DllImport("kernel32.dll",EntryPoint="FindNextFileW",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)] static extern bool FindNextFile(IntPtr handle,out FindData file);
        [DllImport("kernel32.dll",SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)] static extern bool FindClose(IntPtr handle);
        [DllImport("kernel32.dll",EntryPoint="GetFileAttributesW",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
        static extern uint GetFileAttributesNative(string path);

        struct EntryData
        {
            internal string Name;
            internal uint Attributes;
            internal long Size;
            internal uint WriteLow,WriteHigh;
            internal FileSystemInfo PortableInfo;
        }
        sealed class Counters
        {
            internal long Examined,Directories,Inaccessible,Reparse,Hidden,Unavailable,Offline;
            internal string Current="";
        }

        static bool Windows { get { return Environment.OSVersion.Platform==PlatformID.Win32NT; } }
        static string NativePath(string path)
        {
            if(path.StartsWith(@"\\?\",StringComparison.Ordinal)) return path;
            if(path.Length<248) return path;
            return path.StartsWith(@"\\",StringComparison.Ordinal)?@"\\?\UNC\"+path.Substring(2):@"\\?\"+path;
        }
        static string PathKey(string path)
        {
            string full=Path.GetFullPath(path);
            string root=Path.GetPathRoot(full);
            if(String.Equals(full.TrimEnd('\\','/'),root.TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase)) return root;
            return full.TrimEnd('\\','/');
        }
        static bool SamePath(string a,string b) {return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        static bool Under(string path,string root)
        {
            if(SamePath(path,root)) return true;
            return path.StartsWith(root.TrimEnd('\\','/')+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
        }
        static DateTime FileTime(uint low,uint high)
        {
            long n=((long)high<<32)|low;
            if(n<=0) return DateTime.MinValue;
            try {return DateTime.FromFileTimeUtc(n).ToLocalTime();} catch(ArgumentOutOfRangeException){return DateTime.MinValue;}
        }
        static bool Unsupported(int code) {return code==1 || code==50 || code==87;}
        static uint Attributes(string path)
        {
            if(Windows)
            {
                uint attrs=GetFileAttributesNative(NativePath(path));
                if(attrs==InvalidAttributes) throw new Win32Exception(Marshal.GetLastWin32Error());
                return attrs;
            }
            return (uint)File.GetAttributes(path);
        }
        static IEnumerable<EntryData> Enumerate(string folder,CancellationToken token)
        {
            if(!Windows)
            {
                foreach(var info in new DirectoryInfo(folder).EnumerateFileSystemInfos())
                {
                    token.ThrowIfCancellationRequested();
                    var attrs=info.Attributes; bool dir=(attrs&FileAttributes.Directory)!=0;
                    // Windows enumeration carries raw time/size; the portable
                    // path similarly avoids resolving display metadata for
                    // entries rejected by the query.
                    yield return new EntryData{Name=info.Name,Attributes=(uint)attrs,PortableInfo=info};
                }
                yield break;
            }

            string pattern=NativePath(folder.TrimEnd('\\','/')+Path.DirectorySeparatorChar+"*");
            FindData data;
            IntPtr handle=FindFirstFileEx(pattern,1,out data,0,IntPtr.Zero,LargeFetch);
            int error=handle==InvalidHandle?Marshal.GetLastWin32Error():0;
            if(handle==InvalidHandle && Unsupported(error))
            {
                token.ThrowIfCancellationRequested();
                handle=FindFirstFileEx(pattern,1,out data,0,IntPtr.Zero,0); error=handle==InvalidHandle?Marshal.GetLastWin32Error():0;
            }
            if(handle==InvalidHandle && Unsupported(error))
            {
                token.ThrowIfCancellationRequested();
                handle=FindFirstFileEx(pattern,0,out data,0,IntPtr.Zero,0); error=handle==InvalidHandle?Marshal.GetLastWin32Error():0;
            }
            if(handle==InvalidHandle)
            {
                if(error==2 || error==18)
                {
                    if((Attributes(folder)&DirectoryFlag)==0) throw new IOException("Папка недоступна.");
                    yield break;
                }
                throw new Win32Exception(error);
            }
            try
            {
                do
                {
                    token.ThrowIfCancellationRequested();
                    if(data.Name!="." && data.Name!="..")
                        yield return new EntryData
                        {
                            Name=data.Name, Attributes=data.Attributes,
                            Size=(data.Attributes&DirectoryFlag)!=0?0:((long)data.SizeHigh<<32)|data.SizeLow,
                            WriteLow=data.WriteLow,WriteHigh=data.WriteHigh
                        };
                }
                while(FindNextFile(handle,out data));
                error=Marshal.GetLastWin32Error();
                if(error!=18) throw new Win32Exception(error);
            }
            finally {FindClose(handle);}
        }

        static bool LocalScope(string folder)
        {
            if(!Path.IsPathRooted(folder)) return false;
            if(!Windows) return true; // portable engine tests only
            if(folder.StartsWith(@"\\",StringComparison.Ordinal)) return false;
            string root=Path.GetPathRoot(folder);
            if(String.IsNullOrEmpty(root) || root.Length<3) return false;
            var drive=new DriveInfo(root);
            return (drive.DriveType==DriveType.Fixed || drive.DriveType==DriveType.Removable) && drive.IsReady;
        }
        static bool SafeDirectoryRoot(string path)
        {
            string full=PathKey(path),root=Path.GetPathRoot(full);
            if(String.IsNullOrEmpty(root)) return false;
            string current=root;
            if((Attributes(current)&(DirectoryFlag|ReparseFlag|OfflineDirectoryFlags))!=DirectoryFlag) return false;
            string tail=full.Substring(Math.Min(full.Length,root.Length));
            foreach(string part in tail.Split(new[]{'\\','/'},StringSplitOptions.RemoveEmptyEntries))
            {
                current=Path.Combine(current,part);
                // Check ancestors in order, before probing the rest of a redirected path.
                if((Attributes(current)&(DirectoryFlag|ReparseFlag|OfflineDirectoryFlags))!=DirectoryFlag) return false;
            }
            return true;
        }
        static bool UsableRoot(string path)
        {
            if(String.IsNullOrWhiteSpace(path)) return false;
            try {return LocalScope(path) && SafeDirectoryRoot(path);}
            catch {return false;}
        }

        static List<string> StartMenuRoots()
        {
            var result=new List<string>();
            foreach(Environment.SpecialFolder folder in new[]{Environment.SpecialFolder.StartMenu,Environment.SpecialFolder.CommonStartMenu,Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms})
            {
                try
                {
                    string path=Environment.GetFolderPath(folder);
                    if(!String.IsNullOrWhiteSpace(path))
                    {
                        string key=PathKey(path);
                        if(!result.Exists(delegate(string existing){return SamePath(existing,key);})) result.Add(key);
                    }
                }
                catch {}
            }
            return result;
        }

        static bool ShortcutInMenu(string full,string extension,List<string> menuRoots)
        {
            if(!String.Equals(extension,".lnk",StringComparison.OrdinalIgnoreCase)) return false;
            foreach(string root in menuRoots) if(Under(full,root)) return true;
            return false;
        }
        internal static bool KindMatches(PulseSearchKind kind,bool directory,string extension,bool menuShortcut)
        {
            switch(kind)
            {
                case PulseSearchKind.All:return true;
                case PulseSearchKind.Folders:return directory;
                case PulseSearchKind.Files:return !directory;
                case PulseSearchKind.Documents:return !directory && docs.Contains(extension);
                case PulseSearchKind.Pictures:return !directory && pictures.Contains(extension);
                case PulseSearchKind.Programs:return !directory && (menuShortcut || executables.Contains(extension));
                case PulseSearchKind.Media:return !directory && media.Contains(extension);
                case PulseSearchKind.Archives:return !directory && archives.Contains(extension);
                default:return false;
            }
        }
        static string TypeName(bool directory,string extension,bool menuShortcut)
        {
            if(directory) return "Папка";
            if(menuShortcut || String.Equals(extension,".appref-ms",StringComparison.OrdinalIgnoreCase)) return "Программа · ярлык";
            if(executables.Contains(extension)) return "Программа · "+extension;
            if(docs.Contains(extension)) return "Документ · "+extension;
            if(pictures.Contains(extension)) return "Изображение · "+extension;
            if(media.Contains(extension)) return "Медиа · "+extension;
            if(archives.Contains(extension)) return "Архив · "+extension;
            if(String.Equals(extension,".lnk",StringComparison.OrdinalIgnoreCase)) return "Ярлык · .lnk";
            return extension.Length>0?"Файл · "+extension:"Файл";
        }

        static PulseSearchProgress Snapshot(Counters c,List<PulseSearchHit> batch,int hits,bool capped,bool cancelled,string limitReason)
        {
            return new PulseSearchProgress{Batch=batch==null?new PulseSearchHit[0]:batch.ToArray(),Examined=c.Examined,Directories=c.Directories,
                Inaccessible=c.Inaccessible,Reparse=c.Reparse,Hidden=c.Hidden,Unavailable=c.Unavailable,Offline=c.Offline,Current=c.Current,Hits=hits,Capped=capped,Cancelled=cancelled,LimitReason=limitReason};
        }

        internal static PulseSearchResult Run(PulseSearchOptions options,CancellationToken token,Action<PulseSearchProgress> report)
        {
            if(options==null || options.Query==null) throw new ArgumentNullException("options");
            int limit=Math.Max(1,Math.Min(10000,options.Limit));
            var result=new PulseSearchResult();
            var stats=new Counters();
            var batch=new List<PulseSearchHit>(100);
            var emitted=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool capped=false,cancelled=false;string limitReason=null;
            var clock=Stopwatch.StartNew();
            long lastReport=-1000;
            Action<bool> publish=delegate(bool force)
            {
                if(report==null) return;
                if(!force && batch.Count<100 && clock.ElapsedMilliseconds-lastReport<220) return;
                report(Snapshot(stats,batch,result.Hits.Count,capped,cancelled,limitReason)); batch.Clear(); lastReport=clock.ElapsedMilliseconds;
            };
            try
            {
                token.ThrowIfCancellationRequested();
                var roots=new List<string>();
                var rootsSet=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var menuRoots=StartMenuRoots();
                Action<string> addRoot=delegate(string path)
                {
                    if(UsableRoot(path))
                    {
                        string key=PathKey(path);
                        if(rootsSet.Add(key)) roots.Add(key);
                    }
                };
                if(options.Folder!=null)
                {
                    string requested=options.Folder.Trim().Trim('"');
                    if(String.IsNullOrEmpty(requested) || !Path.IsPathRooted(requested) ||
                        (Windows && (requested.Length<3 || requested[1]!=':' || (requested[2]!='\\' && requested[2]!='/'))))
                        throw new IOException("Укажите полный путь к локальной папке, например C:\\Документы.");
                    string folder=PathKey(requested);
                    if(!LocalScope(folder)) throw new IOException("Поиск поддерживает готовые локальные диски и съёмные накопители.");
                    if(!SafeDirectoryRoot(folder)) throw new IOException("Путь не является обычной папкой или содержит ссылку на другую папку.");
                    rootsSet.Add(folder); roots.Add(folder);
                }
                else
                {
                    // Fast likely locations first, then the complete local drive trees.
                    // Exact priority roots are skipped when encountered later in a drive.
                    if(options.Kind==PulseSearchKind.All || options.Kind==PulseSearchKind.Programs)
                        foreach(string root in menuRoots) {token.ThrowIfCancellationRequested();addRoot(root);}
                    foreach(Environment.SpecialFolder kind in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.MyDocuments,
                        Environment.SpecialFolder.MyPictures,Environment.SpecialFolder.MyMusic,Environment.SpecialFolder.MyVideos})
                    {
                        token.ThrowIfCancellationRequested();
                        try {addRoot(Environment.GetFolderPath(kind));} catch {}
                    }
                    try
                    {
                        string profile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                        if(!String.IsNullOrEmpty(profile)) addRoot(Path.Combine(profile,"Downloads"));
                    }
                    catch {}
                    DriveInfo[] drives=DriveInfo.GetDrives();
                    int readyDrives=0;
                    foreach(DriveInfo drive in drives)
                    {
                        token.ThrowIfCancellationRequested();
                        try
                        {
                            if(drive.DriveType!=DriveType.Fixed && drive.DriveType!=DriveType.Removable) continue;
                            if(!drive.IsReady) {stats.Unavailable++;continue;}
                            int before=roots.Count; addRoot(drive.RootDirectory.FullName);
                            if(roots.Count>before || rootsSet.Contains(PathKey(drive.RootDirectory.FullName))) readyDrives++;
                        }
                        catch {stats.Unavailable++;}
                    }
                    if(readyDrives==0 && roots.Count==0) throw new IOException("Нет готовых локальных дисков.");
                }

                var pending=new Stack<string>();
                for(int i=roots.Count-1;i>=0;i--) pending.Push(roots[i]);
                while(pending.Count>0 && !capped)
                {
                    token.ThrowIfCancellationRequested();
                    string folder=pending.Pop();
                    stats.Current=folder;
                    publish(false);
                    try
                    {
                        uint attrs=Attributes(folder);
                        if((attrs&ReparseFlag)!=0) {stats.Reparse++;continue;}
                        if((attrs&OfflineDirectoryFlags)!=0) {stats.Offline++;continue;}
                        if((attrs&DirectoryFlag)==0) {stats.Inaccessible++;continue;}
                        stats.Directories++;
                        foreach(EntryData item in Enumerate(folder,token))
                        {
                            token.ThrowIfCancellationRequested();
                            stats.Examined++;
                            if(stats.Examined>MaxExamined)
                            {
                                stats.Examined=MaxExamined;capped=true;limitReason="Предел проверки 5 000 000 объектов. Уточните область поиска.";break;
                            }
                            if((stats.Examined&127)==0) publish(false);
                            if((item.Attributes&ReparseFlag)!=0) {stats.Reparse++;continue;}
                            if(!options.ShowHidden && (item.Attributes&HiddenFlag)!=0) {stats.Hidden++;continue;}
                            bool directory=(item.Attributes&DirectoryFlag)!=0;
                            if(directory && (item.Attributes&OfflineDirectoryFlags)!=0) {stats.Offline++;continue;}
                            string path=null;
                            if(directory)
                            {
                                try
                                {
                                    path=Path.Combine(folder,item.Name);
                                    // Priority locations have their own stack entry and should not be visited twice.
                                    if(!rootsSet.Contains(path))
                                    {
                                        if(pending.Count>=MaxPending)
                                        {
                                            capped=true;limitReason="Предел очереди 65 536 папок. Уточните область поиска.";break;
                                        }
                                        pending.Push(path);
                                    }
                                }
                                catch {stats.Inaccessible++;continue;}
                            }
                            // Directory traversal is independent of query matching.
                            // Avoid allocating extensions and full file paths for
                            // the usual case of an entry not matching its name.
                            if(!options.Query.MatchesName(item.Name))continue;
                            if((options.Kind==PulseSearchKind.Folders&&!directory)||
                               (options.Kind!=PulseSearchKind.All&&options.Kind!=PulseSearchKind.Folders&&directory))continue;
                            string extension=directory?"":Path.GetExtension(item.Name);
                            if(!options.Query.MatchesExtension(extension,directory))continue;
                            bool shortcut=false;
                            // The location of a shortcut matters only for the
                            // Programs type; all matching shortcuts get their display
                            // classification below.
                            if(options.Kind==PulseSearchKind.Programs&&String.Equals(extension,".lnk",StringComparison.OrdinalIgnoreCase))
                            {
                                if(path==null)path=Path.Combine(folder,item.Name);
                                shortcut=ShortcutInMenu(path,extension,menuRoots);
                            }
                            if(KindMatches(options.Kind,directory,extension,shortcut))
                            {
                                if(path==null)path=Path.Combine(folder,item.Name);
                                if(!shortcut&&String.Equals(extension,".lnk",StringComparison.OrdinalIgnoreCase))shortcut=ShortcutInMenu(path,extension,menuRoots);
                                if(emitted.Add(path))
                                {
                                    long size=item.PortableInfo==null?item.Size:directory?0:((FileInfo)item.PortableInfo).Length;
                                    DateTime modified=item.PortableInfo==null?FileTime(item.WriteLow,item.WriteHigh):item.PortableInfo.LastWriteTime;
                                    var hit=new PulseSearchHit{Name=item.Name,Path=path,Parent=folder,Extension=extension,Directory=directory,
                                        ProgramShortcut=shortcut,Type=TypeName(directory,extension,shortcut),Size=directory?0:Math.Max(0,size),Modified=modified};
                                    result.Hits.Add(hit);if(report!=null)batch.Add(hit);
                                    if(result.Hits.Count>=limit) {capped=true;limitReason="Достигнут предел "+limit.ToString("N0")+" результатов. Уточните запрос.";break;}
                                }
                            }
                            if(batch.Count>=100) publish(false);
                        }
                    }
                    catch(OperationCanceledException) {throw;}
                    catch(UnauthorizedAccessException) {stats.Inaccessible++;}
                    catch(IOException) {stats.Inaccessible++;}
                    catch(Win32Exception) {stats.Inaccessible++;}
                    catch(ArgumentException) {stats.Inaccessible++;}
                    catch(NotSupportedException) {stats.Inaccessible++;}
                    catch(System.Security.SecurityException) {stats.Inaccessible++;}
                }
            }
            catch(OperationCanceledException) {cancelled=true;}
            catch(Exception ex) {result.Failure=ex.Message;}
            result.Stats=Snapshot(stats,null,result.Hits.Count,capped,cancelled,limitReason);
            publish(true);
            return result;
        }
    }

    /// <summary>On-demand, cancellable local search. No service, indexing database, or network access.</summary>
    public sealed class PulseSearch : Form
    {
        static readonly Color Canvas=Color.FromArgb(239,243,249), Surface=Color.White, Ink=Color.FromArgb(29,40,58),
            Secondary=Color.FromArgb(96,111,133), Accent=Color.FromArgb(30,101,213), Line=Color.FromArgb(223,230,239), SoftBlue=Color.FromArgb(230,240,255);
        readonly string initialFolder;
        readonly Action<string,string> revealFolder;
        readonly TextBox query=new TextBox(), folderPath=new TextBox();
        readonly ComboBox scope=new ComboBox(), kind=new ComboBox();
        readonly CheckBox hidden=new CheckBox();
        readonly Button find=new Button(), stop=new Button(), open=new Button(), reveal=new Button(), copyPath=new Button(), close=new Button();
        readonly Label progressText=new Label(), summary=new Label(), empty=new Label();
        readonly ProgressBar progress=new ProgressBar();
        readonly ListView list=new ListView();
        readonly ImageList icons=new ImageList();
        readonly List<Bitmap> iconSources=new List<Bitmap>();
        readonly ToolTip hints=new ToolTip();
        readonly ContextMenuStrip context=new ContextMenuStrip();
        List<PulseSearchHit> rows=new List<PulseSearchHit>();
        CancellationTokenSource job;
        bool running,closed,ascending=true;
        int serial,sortColumn=-1;

        public PulseSearch(string initialFolder,Action<string,string> openFolder)
        {
            this.initialFolder=initialFolder;
            revealFolder=openFolder;
            Text="Pulse Search";
            Font=new Font("Segoe UI",10f); BackColor=Canvas; ForeColor=Ink;
            AutoScaleMode=AutoScaleMode.Dpi; AutoScaleDimensions=new SizeF(96,96);
            ClientSize=new Size(1120,720); MinimumSize=new Size(780,480);
            StartPosition=FormStartPosition.CenterParent; ShowInTaskbar=false; KeyPreview=true; DoubleBuffered=true;
            try { Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch {}

            var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(16,13,16,13),Margin=new Padding(0),BackColor=Canvas};
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,60));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,111));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,35));
            root.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,48));

            var header=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,Margin=new Padding(0),BackColor=Canvas};
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,158));
            header.RowStyles.Add(new RowStyle(SizeType.Absolute,34));header.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var title=new Label{Text="Pulse Search",Dock=DockStyle.Fill,Font=new Font("Segoe UI Semibold",20f),ForeColor=Ink,Margin=new Padding(0),TextAlign=ContentAlignment.MiddleLeft};
            var subtitle=new Label{Text="Поиск файлов, папок, документов и программ по имени. Без чтения содержимого.",Dock=DockStyle.Fill,ForeColor=Secondary,AutoEllipsis=true,Margin=new Padding(0),TextAlign=ContentAlignment.MiddleLeft};
            var badge=new Label{Text="ЛОКАЛЬНЫЙ ПОИСК",ForeColor=Accent,BackColor=SoftBlue,Dock=DockStyle.Fill,Font=new Font("Segoe UI Semibold",8.5f),Margin=new Padding(9,3,0,4),TextAlign=ContentAlignment.MiddleCenter};
            header.Controls.Add(title,0,0);header.Controls.Add(badge,1,0);header.Controls.Add(subtitle,0,1);header.SetColumnSpan(subtitle,2);
            root.Controls.Add(header,0,0);

            var controls=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=new Padding(0,0,0,5),Padding=new Padding(11,6,11,7),BackColor=Surface};
            controls.RowStyles.Add(new RowStyle(SizeType.Absolute,38));
            controls.RowStyles.Add(new RowStyle(SizeType.Absolute,33));
            controls.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var inputRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=new Padding(0),BackColor=Surface};
            inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,108));inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,92));
            query.Dock=DockStyle.Fill;query.Margin=new Padding(1,5,9,4);query.BorderStyle=BorderStyle.FixedSingle;query.BackColor=Canvas;query.ForeColor=Ink;query.AccessibleName="Имя или расширение для поиска";
            hints.SetToolTip(query,"Например: отчёт 2026, *.pdf, ext:docx, \"имя файла\". Ищутся имена, не содержимое.");
            StyleButton(find,"Найти",true);StyleButton(stop,"Стоп",false);stop.Enabled=false;
            find.Click+=delegate{StartSearch();};stop.Click+=delegate{CancelSearch();};
            inputRow.Controls.Add(query,0,0);inputRow.Controls.Add(find,1,0);inputRow.Controls.Add(stop,2,0);controls.Controls.Add(inputRow,0,0);

            var scopeRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=new Padding(0),BackColor=Surface};
            scopeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,228));scopeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));scopeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160));
            scope.DropDownStyle=ComboBoxStyle.DropDownList;scope.FlatStyle=FlatStyle.Flat;scope.Dock=DockStyle.Fill;scope.Margin=new Padding(1,3,9,0);scope.BackColor=Canvas;scope.ForeColor=Ink;
            scope.Items.AddRange(new object[]{"Весь ПК · локальные диски","Текущая папка","Указанная папка"}); scope.SelectedIndex=0;scope.AccessibleName="Область поиска";
            folderPath.Dock=DockStyle.Fill;folderPath.Margin=new Padding(0,3,9,0);folderPath.BorderStyle=BorderStyle.FixedSingle;folderPath.BackColor=Canvas;folderPath.ForeColor=Ink;folderPath.AccessibleName="Путь к папке для поиска";
            kind.DropDownStyle=ComboBoxStyle.DropDownList;kind.FlatStyle=FlatStyle.Flat;kind.BackColor=Canvas;kind.ForeColor=Ink;kind.Dock=DockStyle.Fill;kind.Margin=new Padding(0,3,1,0);kind.AccessibleName="Тип результатов";
            kind.Items.AddRange(new object[]{"Все объекты","Файлы","Папки","Документы","Изображения","Программы","Медиа","Архивы"});kind.SelectedIndex=0;
            scopeRow.Controls.Add(scope,0,0);scopeRow.Controls.Add(folderPath,1,0);scopeRow.Controls.Add(kind,2,0);controls.Controls.Add(scopeRow,0,1);
            scope.SelectedIndexChanged+=delegate{UpdateScope();};hidden.Text="Включая скрытые файлы и папки";hidden.ForeColor=Secondary;hidden.AutoSize=true;hidden.Dock=DockStyle.Left;hidden.Margin=new Padding(2,2,0,0);hidden.Cursor=Cursors.Hand;
            controls.Controls.Add(hidden,0,2);root.Controls.Add(controls,0,1);UpdateScope();

            var progressRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,BackColor=Canvas,Margin=new Padding(0)};
            progressRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));progressRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160));
            summary.Dock=DockStyle.Fill;summary.ForeColor=Secondary;summary.TextAlign=ContentAlignment.MiddleLeft;summary.Margin=new Padding(2,0,0,0);summary.AutoEllipsis=true;summary.Text="Введите запрос. Примеры: *.pdf, ext:docx, название программы.";
            progress.Dock=DockStyle.Fill;progress.Style=ProgressBarStyle.Marquee;progress.MarqueeAnimationSpeed=0;progress.Visible=false;progress.Margin=new Padding(8,12,0,12);
            progressRow.Controls.Add(summary,0,0);progressRow.Controls.Add(progress,1,0);root.Controls.Add(progressRow,0,2);

            BuildIcons();
            list.Dock=DockStyle.Fill;list.Margin=new Padding(0);list.View=View.Details;list.FullRowSelect=true;list.MultiSelect=false;list.HideSelection=false;
            list.VirtualMode=true;list.HeaderStyle=ColumnHeaderStyle.Clickable;list.BorderStyle=BorderStyle.None;list.BackColor=Surface;list.ForeColor=Ink;list.SmallImageList=icons;list.ShowItemToolTips=true;
            try{typeof(ListView).GetProperty("DoubleBuffered",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(list,true,null);}catch{}
            list.Columns.Add("Имя",245);list.Columns.Add("Расположение",355);list.Columns.Add("Тип",145);list.Columns.Add("Размер",105,HorizontalAlignment.Right);list.Columns.Add("Изменён",150);
            list.RetrieveVirtualItem+=Retrieve;
            list.SelectedIndexChanged+=delegate{UpdateButtons();};
            list.DoubleClick+=delegate{OpenSelected();};
            list.ColumnClick+=delegate(object sender,ColumnClickEventArgs e)
            {
                if(sortColumn==e.Column)ascending=!ascending;else{sortColumn=e.Column;ascending=true;}
                if(!running){SortRows();UpdateRows();}
                else summary.Text="Сортировка будет применена после завершения поиска.";
            };
            list.SizeChanged+=delegate{FitColumns();};
            var host=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),BackColor=Surface};
            empty.Dock=DockStyle.Fill;empty.TextAlign=ContentAlignment.MiddleCenter;
            empty.ForeColor=Secondary;empty.BackColor=Surface;empty.Font=new Font("Segoe UI Semibold",12f);
            empty.Text="Поиск ещё не запущен.\r\nВведите имя или расширение и нажмите «Найти».";
            host.Controls.Add(list);host.Controls.Add(empty);empty.BringToFront();root.Controls.Add(host,0,3);

            var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=5,RowCount=1,Margin=new Padding(0,5,0,0),BackColor=Canvas};
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,93));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,105));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,133));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,90));
            progressText.Dock=DockStyle.Fill;progressText.ForeColor=Secondary;progressText.TextAlign=ContentAlignment.MiddleLeft;progressText.AutoEllipsis=true;
            StyleButton(open,"Открыть",false);StyleButton(reveal,"В папку",true);StyleButton(copyPath,"Копировать путь",false);StyleButton(close,"Закрыть",false);
            open.Click+=delegate{OpenSelected();};reveal.Click+=delegate{RevealSelected();};copyPath.Click+=delegate{CopySelected();};close.Click+=delegate{Close();};
            footer.Controls.Add(progressText,0,0);footer.Controls.Add(open,1,0);footer.Controls.Add(reveal,2,0);footer.Controls.Add(copyPath,3,0);footer.Controls.Add(close,4,0);root.Controls.Add(footer,0,4);
            Controls.Add(root);
            BuildContext();
            summary.TextChanged+=delegate{hints.SetToolTip(summary,summary.Text);};progressText.TextChanged+=delegate{hints.SetToolTip(progressText,progressText.Text);};
            KeyDown+=HandleKeys;
            Shown+=delegate{FitColumns();query.Focus();};
            Load+=delegate
            {
                Rectangle work=Screen.FromControl(this).WorkingArea;
                int w=Math.Max(400,work.Width-20),h=Math.Max(320,work.Height-20);
                MinimumSize=new Size(Math.Min(MinimumSize.Width,w),Math.Min(MinimumSize.Height,h));
                Size=new Size(Math.Min(Width,w),Math.Min(Height,h));
            };
            FormClosed+=delegate
            {
                closed=true;++serial;
                if(job!=null)try{job.Cancel();}catch(ObjectDisposedException){}
                context.Dispose(); hints.Dispose(); icons.Dispose();
                foreach(Bitmap bitmap in iconSources)bitmap.Dispose();iconSources.Clear();
            };
            UpdateButtons();
        }

        void StyleButton(Button b,string text,bool primary)
        {
            b.Text=text;b.Dock=DockStyle.Fill;b.Margin=new Padding(3,3,1,3);b.FlatStyle=FlatStyle.Flat;b.BackColor=primary?Accent:Surface;b.ForeColor=primary?Color.White:Ink;
            b.UseVisualStyleBackColor=false;b.Cursor=Cursors.Hand;b.AutoEllipsis=true;b.AccessibleName=text;
            b.FlatAppearance.BorderColor=primary?Accent:Line;b.FlatAppearance.BorderSize=1;
            b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(28,89,179):SoftBlue;b.FlatAppearance.MouseDownBackColor=primary?Color.FromArgb(25,75,156):Color.FromArgb(217,231,251);
        }

        void UpdateScope()
        {
            int i=scope.SelectedIndex;
            if(i==0){folderPath.Text="Все готовые локальные диски";folderPath.ReadOnly=true;}
            else if(i==1){folderPath.Text=initialFolder??"";folderPath.ReadOnly=true;}
            else {folderPath.ReadOnly=false;if(folderPath.Text=="Все готовые локальные диски" || String.IsNullOrWhiteSpace(folderPath.Text))folderPath.Text=initialFolder??"";}
        }

        async void StartSearch()
        {
            if(running || closed) return;
            PulseSearchQuery parsed;
            try{parsed=new PulseSearchQuery(query.Text);}catch(Exception ex){summary.Text=ex.Message;query.Focus();return;}
            string folder=scope.SelectedIndex==0?null:folderPath.Text.Trim();
            if(folder!=null && folder.Length==0){summary.Text="Укажите путь к локальной папке.";folderPath.Focus();return;}
            var options=new PulseSearchOptions{Query=parsed,Folder=folder,Kind=(PulseSearchKind)Math.Max(0,kind.SelectedIndex),ShowHidden=hidden.Checked,Limit=3000};
            int generation=++serial;var cancellation=new CancellationTokenSource();job=cancellation;
            running=true;rows=new List<PulseSearchHit>();sortColumn=-1;ascending=true;
            string[] headers={"Имя","Расположение","Тип","Размер","Изменён"};
            for(int i=0;i<headers.Length;i++)list.Columns[i].Text=headers[i];
            list.VirtualListSize=0;list.Invalidate();empty.Visible=true;empty.Text="Ищем объекты…";empty.BringToFront();
            find.Enabled=false;stop.Enabled=true;scope.Enabled=false;folderPath.Enabled=false;kind.Enabled=false;hidden.Enabled=false;
            progress.Visible=true;progress.MarqueeAnimationSpeed=30;summary.Text="Начинаем поиск…";progressText.Text="";UpdateButtons();
            var observer=new Progress<PulseSearchProgress>(delegate(PulseSearchProgress state)
            {
                if(closed || !running || serial!=generation)return;
                if(state.Batch.Length>0){rows.AddRange(state.Batch);UpdateRows();}
                DisplayProgress(state,false);
            });
            try
            {
                PulseSearchResult completed=await Task.Run(delegate{return PulseSearchEngine.Run(options,cancellation.Token,delegate(PulseSearchProgress state){((IProgress<PulseSearchProgress>)observer).Report(state);});});
                if(closed || serial!=generation || IsDisposed)return;
                rows=completed.Hits;SortRows();UpdateRows();DisplayProgress(completed.Stats,true);
                if(!String.IsNullOrEmpty(completed.Failure))
                {
                    summary.Text="Поиск не завершён: "+completed.Failure;
                    if(rows.Count==0){empty.Text="Не удалось завершить поиск.\r\n"+completed.Failure;empty.Visible=true;empty.BringToFront();}
                }
                else if(rows.Count==0)
                {
                    empty.Text=completed.Stats.Cancelled?"Поиск остановлен.":completed.Stats.Capped?
                        "До остановки совпадений не найдено.\r\n"+completed.Stats.LimitReason:
                        "Ничего не найдено.\r\nПопробуйте изменить имя, расширение или область поиска.";
                    empty.Visible=true;empty.BringToFront();
                }
            }
            catch(Exception ex)
            {
                if(!closed && serial==generation){summary.Text="Ошибка поиска: "+ex.Message;if(rows.Count==0){empty.Text=summary.Text;empty.Visible=true;empty.BringToFront();}}
            }
            finally
            {
                if(job==cancellation)job=null;cancellation.Dispose();
                if(!closed && serial==generation && !IsDisposed)
                {
                    running=false;find.Enabled=true;stop.Enabled=false;scope.Enabled=true;folderPath.Enabled=true;kind.Enabled=true;hidden.Enabled=true;
                    progress.MarqueeAnimationSpeed=0;progress.Visible=false;UpdateButtons();
                }
            }
        }

        void CancelSearch()
        {
            if(job==null || !running)return;
            stop.Enabled=false;summary.Text="Останавливаем поиск…";
            try{job.Cancel();}catch(ObjectDisposedException){}
        }
        void DisplayProgress(PulseSearchProgress state,bool finished)
        {
            if(state==null)return;
            if(finished)
                summary.Text=state.Capped?"Поиск прерван: "+state.LimitReason+"  ·  Найдено: "+state.Hits.ToString("N0"):state.Cancelled?"Поиск остановлен. Найдено: "+state.Hits.ToString("N0"):"Поиск завершён. Найдено: "+state.Hits.ToString("N0");
            else
                summary.Text="Найдено: "+state.Hits.ToString("N0")+"  ·  "+state.Current;
            progressText.Text="Проверено "+state.Examined.ToString("N0")+" объектов, "+state.Directories.ToString("N0")+" папок"+
                (state.Inaccessible>0?"  ·  недоступно: "+state.Inaccessible.ToString("N0"):"")+
                (state.Reparse>0?"  ·  ссылок пропущено: "+state.Reparse.ToString("N0"):"")+
                (state.Hidden>0?"  ·  скрытых пропущено: "+state.Hidden.ToString("N0"):"")+
                (state.Offline>0?"  ·  автономных/облачных папок: "+state.Offline.ToString("N0"):"")+
                (state.Unavailable>0?"  ·  дисков недоступно: "+state.Unavailable.ToString("N0"):"");
        }

        void UpdateRows()
        {
            list.BeginUpdate();
            try
            {
                if(list.VirtualListSize!=rows.Count)list.VirtualListSize=rows.Count;
                else list.Invalidate();
            }
            finally{list.EndUpdate();}
            if(rows.Count>0&&empty.Visible){empty.Visible=false;list.BringToFront();}
            UpdateButtons();
        }

        void Retrieve(object sender,RetrieveVirtualItemEventArgs e)
        {
            if(e.ItemIndex<0 || e.ItemIndex>=rows.Count){e.Item=new ListViewItem(new[]{"","","","",""});return;}
            PulseSearchHit item=rows[e.ItemIndex];
            if(item.DisplaySize==null)
            {
                item.DisplaySize=item.Directory?"":FileEngine.FormatSize(item.Size);
                item.DisplayModified=item.Modified==DateTime.MinValue?"":item.Modified.ToString("dd.MM.yyyy  HH:mm");
                item.DisplayTip=item.Path+"\n"+item.Type+"\n"+(item.DisplaySize.Length==0?"":item.DisplaySize+"\n")+item.DisplayModified;
            }
            int icon=item.Directory?0:item.ProgramShortcut||item.Type.StartsWith("Программа",StringComparison.Ordinal)?2:1;
            var row=new ListViewItem(new[]{item.Name,item.Parent,item.Type,item.DisplaySize,item.DisplayModified},icon);
            row.BackColor=e.ItemIndex%2==0?Surface:Color.FromArgb(248,250,253);
            row.ToolTipText=item.DisplayTip;
            e.Item=row;
        }

        void FitColumns()
        {
            if(list.Columns.Count!=5)return;
            int px=Math.Max(96,DeviceDpi);
            int[] logical={205,265,135,95,152};
            int[] widths=new int[5];int total=0;
            for(int i=0;i<widths.Length;i++)
            {
                widths[i]=Math.Max(logical[i]*px/96,TextRenderer.MeasureText(list.Columns[i].Text+"  ↓",Font).Width+20*px/96);
                total+=widths[i];
            }
            int free=Math.Max(0,list.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-6-total);
            widths[0]+=free*38/100;widths[1]+=free-free*38/100;
            for(int i=0;i<widths.Length;i++)if(list.Columns[i].Width!=widths[i])list.Columns[i].Width=widths[i];
        }

        void SortRows()
        {
            if(sortColumn<0)return;
            string selected=Selected()==null?null:Selected().Path;
            int column=sortColumn;bool asc=ascending;
            rows.Sort(delegate(PulseSearchHit a,PulseSearchHit b)
            {
                int cmp;
                switch(column){case 1:cmp=StringComparer.OrdinalIgnoreCase.Compare(a.Parent,b.Parent);break;case 2:cmp=StringComparer.OrdinalIgnoreCase.Compare(a.Type,b.Type);break;case 3:cmp=a.Size.CompareTo(b.Size);break;case 4:cmp=a.Modified.CompareTo(b.Modified);break;default:cmp=StringComparer.OrdinalIgnoreCase.Compare(a.Name,b.Name);break;}
                if(cmp==0)cmp=StringComparer.OrdinalIgnoreCase.Compare(a.Path,b.Path);
                return asc?cmp:-Math.Sign(cmp);
            });
            string[] headers={"Имя","Расположение","Тип","Размер","Изменён"};
            for(int i=0;i<headers.Length;i++)list.Columns[i].Text=headers[i]+(i==column?(asc?"  ↑":"  ↓"):"");
            if(selected!=null)
            {
                list.SelectedIndices.Clear();
                for(int i=0;i<rows.Count;i++)if(String.Equals(rows[i].Path,selected,StringComparison.OrdinalIgnoreCase)&&i<list.VirtualListSize){list.SelectedIndices.Add(i);break;}
            }
        }

        PulseSearchHit Selected()
        {
            if(list.SelectedIndices.Count!=1)return null;
            int index=list.SelectedIndices[0];return index>=0 && index<rows.Count?rows[index]:null;
        }
        void UpdateButtons()
        {
            bool has=Selected()!=null;open.Enabled=has;reveal.Enabled=has;copyPath.Enabled=has;
        }
        async void OpenSelected()
        {
            PulseSearchHit hit=Selected();if(hit==null)return;
            if(hit.Directory){NavigateBack(hit.Path,null);return;}
            try{await FileOps.OpenAsync(this,hit.Path);}catch(Exception ex){if(!closed&&!IsDisposed)MessageBox.Show(this,ex.Message,"Не удалось открыть объект",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
        void RevealSelected()
        {
            PulseSearchHit hit=Selected();if(hit!=null)NavigateBack(hit.Parent,hit.Path);
        }
        void NavigateBack(string folder,string select)
        {
            try
            {
                if(revealFolder!=null){if(running)CancelSearch();Close();revealFolder(folder,select);}
                else FileOps.OpenInExplorer(select??folder);
            }
            catch(Exception ex){if(!IsDisposed)MessageBox.Show(this,ex.Message,"Не удалось открыть папку",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
        void CopySelected()
        {
            var hit=Selected();if(hit==null)return;
            try{FileOps.CopyFullPath(new[]{hit.Path});summary.Text="Полный путь скопирован.";}
            catch(Exception ex){MessageBox.Show(this,ex.Message,"Не удалось скопировать путь",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
        void BuildContext()
        {
            var o=context.Items.Add("Открыть",null,delegate{OpenSelected();});
            var r=context.Items.Add("Показать в Pulse Explorer",null,delegate{RevealSelected();});
            var p=context.Items.Add("Копировать полный путь",null,delegate{CopySelected();});
            context.Opening+=delegate{bool ok=Selected()!=null;o.Enabled=r.Enabled=p.Enabled=ok;};
            list.ContextMenuStrip=context;
            list.MouseUp+=delegate(object sender,MouseEventArgs e)
            {
                if(e.Button!=MouseButtons.Right)return;
                var item=list.HitTest(e.Location).Item;
                list.SelectedIndices.Clear();
                if(item!=null && item.Index>=0 && item.Index<rows.Count)list.SelectedIndices.Add(item.Index);
                UpdateButtons();
            };
        }
        void HandleKeys(object sender,KeyEventArgs e)
        {
            if(e.KeyCode==Keys.Escape){if(running)CancelSearch();else Close();e.Handled=true;e.SuppressKeyPress=true;}
            else if(e.Control && e.KeyCode==Keys.F){query.Focus();query.SelectAll();e.Handled=true;e.SuppressKeyPress=true;}
            else if(e.KeyCode==Keys.Enter && (query.Focused || folderPath.Focused)){StartSearch();e.Handled=true;e.SuppressKeyPress=true;}
            else if(e.KeyCode==Keys.Enter && list.Focused){OpenSelected();e.Handled=true;e.SuppressKeyPress=true;}
            else if(e.Control && e.KeyCode==Keys.C && list.Focused){CopySelected();e.Handled=true;e.SuppressKeyPress=true;}
        }
        void BuildIcons()
        {
            icons.ColorDepth=ColorDepth.Depth32Bit;icons.ImageSize=new Size(24,24);
            for(int i=0;i<3;i++)
            {
                var bmp=new Bitmap(24,24);
                using(var g=Graphics.FromImage(bmp))
                {
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    if(i==0)FolderIconPainter.DrawPreset(g,"yellow",new Rectangle(0,0,24,24));
                    else
                    {
                        Color shade=i==2?Accent:Color.FromArgb(102,132,170);
                        using(var fill=new SolidBrush(Color.FromArgb(232,240,251)))
                        using(var pen=new Pen(shade,1.2f))
                        {
                            var path=new[]{new Point(5,3),new Point(14,3),new Point(19,8),new Point(19,21),new Point(5,21)};
                            g.FillPolygon(fill,path);g.DrawPolygon(pen,path);g.DrawLine(pen,14,3,14,8);g.DrawLine(pen,14,8,19,8);
                            if(i==2)g.DrawRectangle(pen,8,11,8,6);
                            else {g.DrawLine(pen,8,12,16,12);g.DrawLine(pen,8,15,16,15);g.DrawLine(pen,8,18,13,18);}
                        }
                    }
                }
                iconSources.Add(bmp);icons.Images.Add(bmp);
            }
        }
    }
}
