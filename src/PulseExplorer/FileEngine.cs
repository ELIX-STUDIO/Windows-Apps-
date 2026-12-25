using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace PulseExplorer
{
    public sealed class FileEntry
    {
        public string Path, Name, Type, Extension;
        public bool IsDirectory;
        public long Size;
        public DateTime Modified;
    }

    public static class FileEngine
    {
        const uint DirectoryFlag = 0x10;
        const uint HiddenFlag = 0x2;
        const int NoMoreFiles = 18, FileNotFound = 2, InvalidParameter = 87, NotSupported = 50, InvalidFunction = 1;
        const uint LargeFetch = 2;
        static readonly IntPtr InvalidHandle = new IntPtr(-1);
        static readonly bool IsWindows=Environment.OSVersion.Platform==PlatformID.Win32NT;

        // FindFirstFileEx/FindNextFile return name, attributes, length and time
        // together. No per-file Open/GetAttributes/GetLastWriteTime calls.
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct FindData
        {
            public uint Attributes;
            public uint CreationLow, CreationHigh;
            public uint AccessLow, AccessHigh;
            public uint WriteLow, WriteHigh;
            public uint SizeHigh, SizeLow;
            public uint Reserved0, Reserved1;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
            public string AlternateName;
        }

        [DllImport("kernel32.dll", EntryPoint = "FindFirstFileExW",
            CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        static extern IntPtr FindFirstFileEx(string fileName, int infoLevel, out FindData data,
            int searchOperation, IntPtr filter, uint additionalFlags);

        [DllImport("kernel32.dll", EntryPoint = "FindNextFileW",
            CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool FindNextFile(IntPtr handle, out FindData data);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool FindClose(IntPtr handle);
        [DllImport("kernel32.dll", EntryPoint="GetFileAttributesW", CharSet=CharSet.Unicode, ExactSpelling=true, SetLastError=true)]
        static extern uint GetFileAttributesNative(string path);

        static string NativeLongPath(string path)
        {
            if(path.StartsWith(@"\\?\",StringComparison.Ordinal)||path.StartsWith(@"\\.\",StringComparison.Ordinal))return path;
            if(path.Length<248)return path;
            if(path.StartsWith(@"\\",StringComparison.Ordinal))return @"\\?\UNC\"+path.Substring(2);
            return @"\\?\"+path;
        }
        static string LongSearchPath(string path)
        {
            // Construct only the final enumeration wildcard, never accept one in the directory.
            string plain=path.StartsWith(@"\\?\",StringComparison.Ordinal)?path.Substring(4):path;
            if(plain.IndexOfAny(new[]{'*','?','\0'})>=0 || path.StartsWith(@"\\.\",StringComparison.Ordinal))
                throw new ArgumentException("Некорректный путь к папке.","path");
            return NativeLongPath(path.TrimEnd('\\','/')+System.IO.Path.DirectorySeparatorChar+"*");
        }
        static bool UnsupportedFindMode(int code)
        {return code==InvalidParameter||code==NotSupported||code==InvalidFunction;}
        static void VerifyEmptyDirectory(string path)
        {
            // ERROR_FILE_NOT_FOUND may mean an empty match, but must not silently
            // turn a removed/offline/non-directory target into an empty folder.
            uint attrs=GetFileAttributesNative(NativeLongPath(path));
            if(attrs==UInt32.MaxValue)throw SearchError(Marshal.GetLastWin32Error(),path);
            if((attrs&DirectoryFlag)==0)throw new DirectoryNotFoundException("Это не папка: "+path);
        }
        static string ExactExtension(string name)
        {
            int dot=name.LastIndexOf('.');
            return dot>=0 && dot<name.Length-1?name.Substring(dot):"";
        }
        static DateTime UtcFileTime(uint low, uint high)
        {
            long time = ((long)high << 32) | low;
            if (time <= 0) return DateTime.MinValue;
            try { return DateTime.FromFileTimeUtc(time); }
            catch (ArgumentOutOfRangeException) { return DateTime.MinValue; }
        }

        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct ShellFileType
        {
            public IntPtr Icon; public int IconIndex; public uint Attributes;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string DisplayName;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string TypeName;
        }

        [DllImport("shell32.dll",EntryPoint="SHGetFileInfoW",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern IntPtr GetShellType(string name,uint attrs,out ShellFileType info,uint size,uint flags);
        [DllImport("ole32.dll")] static extern int CoInitializeEx(IntPtr reserved,uint mode);
        [DllImport("ole32.dll")] static extern void CoUninitialize();
        static readonly object TypeGate=new object();
        static readonly Dictionary<string,string> GlobalTypes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        static int typeQueries;
        static string ActualType(string extension,string fallback)
        {
            if(!IsWindows || extension.Length>64) return fallback;
            lock(TypeGate)
            {
                string name;
                if(GlobalTypes.TryGetValue(extension,out name)) return name;
                // Bound cold shell lookups in the entire session (not per file!).
                // Calls are made by the directory scan worker, never by drawing.
                if(typeQueries>=128) return fallback;
                typeQueries++;
            }
            string found=fallback;
            int hr=-1;
            try
            {
                hr=CoInitializeEx(IntPtr.Zero,0); // MTA, or use existing apartment
                if(hr>=0 || hr==unchecked((int)0x80010106))
                {
                    ShellFileType info;
                    // USEFILEATTRIBUTES + TYPENAME, with manufactured name:
                    // no access to real file or disconnected drive, no icon.
                    if(GetShellType("file"+extension,0x80,out info,(uint)Marshal.SizeOf(typeof(ShellFileType)),0x410)!=IntPtr.Zero &&
                       !String.IsNullOrWhiteSpace(info.TypeName)) found=info.TypeName;
                }
            }
            catch(ExternalException) { } // An optional association lookup must never hide files.
            catch(ArgumentException) { }
            catch(EntryPointNotFoundException) { }
            catch(DllNotFoundException) { }
            finally { if(hr>=0) CoUninitialize(); }
            lock(TypeGate) GlobalTypes[extension]=found;
            return found;
        }

        static string TypeName(string extension, bool directory, Dictionary<string,string> cache)
        {
            if (directory) return "Папка";
            if (String.IsNullOrEmpty(extension) || extension.Length <= 1) return "Файл";
            string type;
            if (!cache.TryGetValue(extension, out type))
            {
                type = ActualType(extension,extension.Substring(1).ToUpperInvariant() + "-файл");
                cache.Add(extension, type);
            }
            return type;
        }

        static Exception SearchError(int code, string path)
        {
            var inner = new Win32Exception(code);
            string message = inner.Message + ": " + path;
            if (code == 5) return new UnauthorizedAccessException(message, inner);
            if (code == 3 || code == 15 || code == 53 || code == 67)
                return new DirectoryNotFoundException(message);
            return new IOException(message, inner);
        }

        public static List<FileEntry> Scan(string path, bool showHidden, CancellationToken token)
        {
            if (String.IsNullOrWhiteSpace(path)) throw new ArgumentException("Путь к папке не указан.", "path");
            token.ThrowIfCancellationRequested();
            path = System.IO.Path.GetFullPath(path);
            // Portable branch also allows independent validation of the core
            // without a Windows Desktop runtime.
            if (!IsWindows)
                return ScanPortable(path, showHidden, token);

            var list = new List<FileEntry>();
            var types = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            string pattern = LongSearchPath(path);
            string prefix=path.TrimEnd('\\','/')+System.IO.Path.DirectorySeparatorChar;
            FindData data;
            IntPtr handle = FindFirstFileEx(pattern, 1, out data, 0, IntPtr.Zero, LargeFetch);
            int code = handle == InvalidHandle ? Marshal.GetLastWin32Error() : 0;
            // Some redirectors/filesystems reject LARGE_FETCH. Retry safely
            // without a buffering hint while retaining the cheap info level.
            if (handle == InvalidHandle && UnsupportedFindMode(code))
            {
                token.ThrowIfCancellationRequested();
                handle = FindFirstFileEx(pattern, 1, out data, 0, IntPtr.Zero, 0);
                code = handle == InvalidHandle ? Marshal.GetLastWin32Error() : 0;
            }
            if(handle==InvalidHandle && UnsupportedFindMode(code))
            {
                token.ThrowIfCancellationRequested();
                handle=FindFirstFileEx(pattern,0,out data,0,IntPtr.Zero,0);
                code=handle==InvalidHandle?Marshal.GetLastWin32Error():0;
            }
            if (handle == InvalidHandle)
            {
                token.ThrowIfCancellationRequested();
                if (code == FileNotFound || code == NoMoreFiles) {
                    VerifyEmptyDirectory(path);
                    token.ThrowIfCancellationRequested();
                    return list;
                }
                throw SearchError(code, path);
            }
            try
            {
                while (true)
                {
                    token.ThrowIfCancellationRequested();
                    string name = data.Name;
                    if (!String.IsNullOrEmpty(name) && name != "." && name != ".." &&
                        (showHidden || (data.Attributes & HiddenFlag) == 0))
                    {
                        bool isDir = (data.Attributes & DirectoryFlag) != 0;
                        string extension = isDir ? "" : ExactExtension(name);
                        list.Add(new FileEntry {
                            Path = prefix+name, Name = name, IsDirectory = isDir,
                            Extension = extension, Type = TypeName(extension, isDir, types),
                            Size = isDir ? 0 : ((long)data.SizeHigh << 32) | data.SizeLow,
                            Modified = UtcFileTime(data.WriteLow, data.WriteHigh)
                        });
                    }
                    if (!FindNextFile(handle, out data))
                    {
                        code = Marshal.GetLastWin32Error();
                        if (code != NoMoreFiles) throw SearchError(code, path);
                        break;
                    }
                }
                token.ThrowIfCancellationRequested();
                return list;
            }
            finally { FindClose(handle); }
        }

        static List<FileEntry> ScanPortable(string path, bool showHidden, CancellationToken token)
        {
            var list = new List<FileEntry>();
            var types = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach (FileSystemInfo info in new DirectoryInfo(path).EnumerateFileSystemInfos())
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    FileAttributes attrs = info.Attributes;
                    if (!showHidden && (attrs & FileAttributes.Hidden) != 0) continue;
                    bool dir = (attrs & FileAttributes.Directory) != 0;
                    string extension = dir ? "" : ExactExtension(info.Name);
                    list.Add(new FileEntry {
                        Path = info.FullName, Name = info.Name, Extension = extension, Type = TypeName(extension, dir, types),
                        IsDirectory = dir, Size = !dir && info is FileInfo ? ((FileInfo)info).Length : 0,
                        Modified = info.LastWriteTimeUtc
                    });
                }
                catch (FileNotFoundException) { } // vanished between enumeration and reading metadata
                catch (DirectoryNotFoundException) { }
            }
            token.ThrowIfCancellationRequested();
            return list;
        }

        static bool Digit(char c) { return c >= '0' && c <= '9'; }
        static char Fold(char c)
        {
            if (c >= 'a' && c <= 'z') return (char)(c - 'a' + 'A');
            return c <= 127 ? c : Char.ToUpperInvariant(c);
        }

        // Natural order without allocations, regex, P/Invoke, or parsing
        // integers (runs of arbitrary length are compared by length/digits).
        internal static int NaturalCompare(string a, string b)
        {
            if (Object.ReferenceEquals(a, b)) return 0;
            if (a == null) return -1;
            if (b == null) return 1;
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                char ac = a[i], bc = b[j];
                if (Digit(ac) && Digit(bc))
                {
                    int endA = i, endB = j, nzA = i, nzB = j;
                    while (endA < a.Length && Digit(a[endA])) endA++;
                    while (endB < b.Length && Digit(b[endB])) endB++;
                    while (nzA < endA && a[nzA] == '0') nzA++;
                    while (nzB < endB && b[nzB] == '0') nzB++;
                    int nA = endA - nzA, nB = endB - nzB;
                    if (nA != nB) return nA < nB ? -1 : 1;
                    while (nzA < endA)
                    {
                        if (a[nzA] != b[nzB]) return a[nzA] < b[nzB] ? -1 : 1;
                        nzA++; nzB++;
                    }
                    // Equal number: shorter run first; deterministic even for giant runs.
                    if (endA - i != endB - j) return endA - i < endB - j ? -1 : 1;
                    i = endA; j = endB;
                }
                else
                {
                    if (ac == bc) { i++; j++; continue; }
                    char fa = Fold(ac), fb = Fold(bc);
                    if (fa != fb) return fa < fb ? -1 : 1;
                    i++; j++;
                }
            }
            if (i != a.Length) return 1;
            if (j != b.Length) return -1;
            return 0;
        }

        // A numeric run is encoded using its significant length, digits, then
        // original length. All encoded digits start with '0'; that sorts on
        // the same side of every non-digit character as the whole ASCII 0..9
        // range. The remaining code units are exactly the old Fold() values.
        // Ordinal comparison of these keys therefore gives the natural order.
        // Buffer shared only within one worker sort, no global retained cache.
        static string NaturalKey(string text, ref char[] buffer)
        {
            if(String.IsNullOrEmpty(text)) return text;
            int need=checked(text.Length*6);
            if(buffer.Length<need) buffer=new char[Math.Max(need,buffer.Length*2)];
            int output=0;
            for(int i=0;i<text.Length;)
            {
                char c=text[i];
                if(!Digit(c)) {buffer[output++]=Fold(c);i++;continue;}
                int start=i;
                while(i<text.Length && Digit(text[i])) i++;
                int nonzero=start;
                while(nonzero<i && text[nonzero]=='0') nonzero++;
                int significant=i-nonzero, length=i-start;
                buffer[output++]='0';
                buffer[output++]=(char)(significant>>16);buffer[output++]=(char)significant;
                for(int j=nonzero;j<i;j++) buffer[output++]=text[j];
                buffer[output++]=(char)(length>>16);buffer[output++]=(char)length;
            }
            if(output==text.Length)
            {
                bool same=true;
                for(int i=0;i<output;i++) if(buffer[i]!=text[i]) {same=false;break;}
                if(same) return text;
            }
            return new string(buffer,0,output);
        }
        struct SortKey
        {
            internal FileEntry Entry;
            internal string Name,Primary;
        }

        public static void Sort(List<FileEntry> entries,int column,bool ascending)
        { Sort(entries,column,ascending,CancellationToken.None); }

        public static void Sort(List<FileEntry> entries,int column,bool ascending,CancellationToken token)
        {
            if(entries==null) throw new ArgumentNullException("entries");
            if(column<0 || column>4) throw new ArgumentOutOfRangeException("column");
            token.ThrowIfCancellationRequested();
            // Small lists and very large memory-sensitive directories use the
            // allocation-free comparator. Large normal folders benefit from
            // one fold/number encoding per entry instead of O(n log n).
            bool keyed=(column==0||column==1||column==4) && entries.Count>=4096 && entries.Count<=250000;
            if(keyed)
            {
                long estimated=0;
                int examined=0;
                foreach(FileEntry e in entries)
                {
                    if((++examined&1023)==0)token.ThrowIfCancellationRequested();
                    estimated+=(long)(e.Name==null?0:e.Name.Length)*6L+24L;
                    if(estimated>18000000) {keyed=false;break;}
                }
            }
            int comparisons=0;
            try
            {
                if(keyed)
                {
                    char[] buffer=new char[256];
                    var rows=new SortKey[entries.Count];
                    var repeated=new Dictionary<string,string>(StringComparer.Ordinal);
                    for(int i=0;i<rows.Length;i++)
                    {
                        if((i&255)==0)token.ThrowIfCancellationRequested();
                        FileEntry e=entries[i];
                        string name=NaturalKey(e.Name,ref buffer),primary=null;
                        if(column==1 || column==4)
                        {
                            string raw=column==1?e.Type:e.Extension;
                            if(raw!=null && !repeated.TryGetValue(raw,out primary))
                            {
                                primary=NaturalKey(raw,ref buffer);
                                if(repeated.Count<256) repeated.Add(raw,primary);
                            }
                        }
                        rows[i]=new SortKey{Entry=e,Name=name,Primary=primary};
                    }
                    Array.Sort(rows,delegate(SortKey a,SortKey b)
                    {
                        if((++comparisons&1023)==0)token.ThrowIfCancellationRequested();
                        if(a.Entry.IsDirectory!=b.Entry.IsDirectory) return a.Entry.IsDirectory?-1:1;
                        int compared=column==2?a.Entry.Size.CompareTo(b.Entry.Size):column==3?a.Entry.Modified.CompareTo(b.Entry.Modified):
                                     column==1||column==4?String.CompareOrdinal(a.Primary,b.Primary):String.CompareOrdinal(a.Name,b.Name);
                        if(compared!=0) return ascending?compared:(compared<0?1:-1);
                        if(column!=0) compared=String.CompareOrdinal(a.Name,b.Name);
                        if(compared==0) compared=String.CompareOrdinal(a.Entry.Name,b.Entry.Name);
                        if(compared==0) compared=String.CompareOrdinal(a.Entry.Path,b.Entry.Path);
                        return compared;
                    });
                    token.ThrowIfCancellationRequested();
                    for(int i=0;i<rows.Length;i++) entries[i]=rows[i].Entry;
                }
                else
                {
                    entries.Sort(delegate(FileEntry a,FileEntry b)
                    {
                        if((++comparisons&1023)==0)token.ThrowIfCancellationRequested();
                        if(a.IsDirectory!=b.IsDirectory) return a.IsDirectory?-1:1;
                        int compared;
                        switch(column)
                        {
                            case 1: compared=NaturalCompare(a.Type,b.Type);break;
                            case 2: compared=a.Size.CompareTo(b.Size);break;
                            case 3: compared=a.Modified.CompareTo(b.Modified);break;
                            case 4: compared=NaturalCompare(a.Extension,b.Extension);break;
                            default: compared=NaturalCompare(a.Name,b.Name);break;
                        }
                        if(compared!=0) return ascending?compared:(compared<0?1:-1);
                        if(column!=0) compared=NaturalCompare(a.Name,b.Name);
                        if(compared==0) compared=String.CompareOrdinal(a.Name,b.Name);
                        if(compared==0) compared=String.CompareOrdinal(a.Path,b.Path);
                        return compared;
                    });
                }
            }
            catch(InvalidOperationException ex)
            {
                // Framework sorting wraps exceptions thrown by comparators.
                if(ex.InnerException is OperationCanceledException)throw new OperationCanceledException(token);
                throw;
            }
            token.ThrowIfCancellationRequested();
        }

        static readonly string[] SizeUnits = { "Б", "КБ", "МБ", "ГБ", "ТБ", "ПБ", "ЭБ" };
        public static string FormatSize(long bytes)
        {
            if (bytes < 0) return "—";
            if (bytes < 1024) return bytes.ToString("N0", CultureInfo.CurrentCulture) + " " + SizeUnits[0];
            double size = bytes;
            int unit = 0;
            while (size >= 1024 && unit < SizeUnits.Length - 1) { size /= 1024; unit++; }
            // Avoid displaying "1024 КБ" for a value that already rounds to 1 МБ.
            if (Math.Round(size, size >= 100 ? 0 : 1) >= 1024 && unit < SizeUnits.Length - 1) { size /= 1024; unit++; }
            return size.ToString(size >= 100 ? "0" : "0.#", CultureInfo.CurrentCulture) + " " + SizeUnits[unit];
        }
    }
}
