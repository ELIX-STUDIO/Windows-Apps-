using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace PulseExplorer
{
    public class PlaceEntry
    {
        public string Title, Path;
        public bool Heading;
    }

    public static class KnownPlaces
    {
        const uint DontVerify = 0x00004000; // KF_FLAG_DONT_VERIFY
        static readonly bool IsWindows = Environment.OSVersion.Platform == PlatformID.Win32NT;
        static readonly object Gate = new object();
        static readonly StringComparer PathComparer = StringComparer.OrdinalIgnoreCase;
        static List<string> pins;
        static List<PlaceEntry> knownFolders, extraFolders;
        static readonly Dictionary<string,string> labels = new Dictionary<string,string>(PathComparer);
        static readonly Dictionary<string,DateTime> labelChecked = new Dictionary<string,DateTime>(PathComparer);
        static readonly HashSet<string> labelPending = new HashSet<string>(PathComparer);
        // Published immutable snapshots. UI readers never take Gate, which may
        // be held by an on-disk settings or known-folder lookup on a worker.
        static volatile PlaceEntry[] cachedPlaces;
        static volatile HashSet<string> cachedPins;
        static readonly PlaceEntry[] EmptyPlaces=new PlaceEntry[0];
        static int refreshRunning,refreshRequested,forceDriveRefresh;
        static List<string> driveRootsCache;
        static DateTime driveRootsChecked;

        // Called on a worker thread when a local-volume label becomes available.
        // UI listeners should marshal with BeginInvoke (no synchronous invoke).
        public static event EventHandler PlacesChanged;

        [DllImport("shell32.dll", ExactSpelling = true)]
        static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        static extern uint GetLogicalDriveStringsW(uint count, [Out] char[] buffer);

        static string Resolve(string id, Environment.SpecialFolder? fallback)
        {
            if (IsWindows)
            {
                IntPtr pointer = IntPtr.Zero;
                try
                {
                    Guid guid = new Guid(id);
                    if (SHGetKnownFolderPath(ref guid, DontVerify, IntPtr.Zero, out pointer) == 0 && pointer != IntPtr.Zero)
                    {
                        string path = Marshal.PtrToStringUni(pointer);
                        if (!String.IsNullOrWhiteSpace(path)) return path;
                    }
                }
                catch (EntryPointNotFoundException) { }
                finally { if (pointer != IntPtr.Zero) Marshal.FreeCoTaskMem(pointer); }
            }
            return fallback.HasValue ? Environment.GetFolderPath(fallback.Value, Environment.SpecialFolderOption.DoNotVerify) : null;
        }

        static PlaceEntry NewPlace(string title, string path, bool heading)
        {
            return new PlaceEntry { Title = title, Path = path, Heading = heading };
        }
        static void Add(List<PlaceEntry> list, string title, string path)
        {
            if (!String.IsNullOrWhiteSpace(path)) list.Add(NewPlace(title,path,false));
        }

        static List<PlaceEntry> SystemPlaces()
        {
            // A known-folder query with DONT_VERIFY consults the shell's real
            // redirection data but doesn't probe the target on disk or SMB.
            string home = Resolve("5E6C858F-0E22-4760-9AFE-EA3317B67173", Environment.SpecialFolder.UserProfile);
            var list = new List<PlaceEntry>();
            Add(list, "Домашняя папка", home);
            Add(list, "Рабочий стол", Resolve("B4BFCC3A-DB2C-424C-B029-7FE99A87C641", Environment.SpecialFolder.DesktopDirectory));
            Add(list, "Документы", Resolve("FDD39AD0-238F-46AF-ADB4-6C85480369C7", Environment.SpecialFolder.MyDocuments));
            string downloads = Resolve("374DE290-123F-4565-9164-39C4925E467B", null);
            if (String.IsNullOrEmpty(downloads) && !String.IsNullOrEmpty(home)) downloads=Path.Combine(home,"Downloads");
            Add(list, "Загрузки", downloads);
            Add(list, "Изображения", Resolve("33E28130-4E1E-4676-835A-98395C3BC3BB", Environment.SpecialFolder.MyPictures));
            Add(list, "Музыка", Resolve("4BD8D571-6D19-48D3-BE97-422220080E43", Environment.SpecialFolder.MyMusic));
            Add(list, "Видео", Resolve("18989B1D-99B5-455B-841C-AB7C74E4DDFC", Environment.SpecialFolder.MyVideos));
            Add(list, "Недавние (ярлыки)", Resolve("AE50C081-EBD2-438A-8655-8A092E34987A",Environment.SpecialFolder.Recent));
            string oneDrive=Environment.GetEnvironmentVariable("OneDrive");
            if(String.IsNullOrWhiteSpace(oneDrive))oneDrive=Environment.GetEnvironmentVariable("OneDriveConsumer");
            Add(list,"OneDrive",oneDrive);
            string business=Environment.GetEnvironmentVariable("OneDriveCommercial");
            if(!PathComparer.Equals(oneDrive,business))Add(list,"OneDrive (рабочий)",business);
            return list;
        }
        static string Special(Environment.SpecialFolder folder) {
            return Environment.GetFolderPath(folder,Environment.SpecialFolderOption.DoNotVerify);
        }
        static List<PlaceEntry> ExtraPlaces() {
            var list=new List<PlaceEntry>();
            list.Add(NewPlace("ОБЩИЕ ПАПКИ",null,true));
            Add(list,"Общий рабочий стол",Special(Environment.SpecialFolder.CommonDesktopDirectory));
            Add(list,"Общие документы",Special(Environment.SpecialFolder.CommonDocuments));
            Add(list,"Общие изображения",Special(Environment.SpecialFolder.CommonPictures));
            Add(list,"Общая музыка",Special(Environment.SpecialFolder.CommonMusic));
            Add(list,"Общие видео",Special(Environment.SpecialFolder.CommonVideos));
            // These use real Windows paths and do not create or verify directories.
            list.Add(NewPlace("СИСТЕМНЫЕ ПАПКИ",null,true));
            Add(list,"Windows",Special(Environment.SpecialFolder.Windows));
            string pf=Special(Environment.SpecialFolder.ProgramFiles);
            string pf86=Special(Environment.SpecialFolder.ProgramFilesX86);
            Add(list,"Program Files",pf);
            if(!PathComparer.Equals(pf,pf86))Add(list,"Program Files (x86)",pf86);
            Add(list,"ProgramData",Special(Environment.SpecialFolder.CommonApplicationData));
            Add(list,"AppData · Roaming",Special(Environment.SpecialFolder.ApplicationData));
            Add(list,"AppData · Local",Special(Environment.SpecialFolder.LocalApplicationData));
            try {Add(list,"Временные файлы",Path.GetTempPath());} catch(IOException) { }
            return list;
        }

        static List<string> DriveRoots()
        {
            var roots = new List<string>();
            if (IsWindows)
            {
                // GetLogicalDriveStringsW enumerates assigned roots; unlike
                // DriveInfo.IsReady/TotalSize it doesn't touch remote storage.
                char[] buf = new char[256];
                uint chars = GetLogicalDriveStringsW((uint)buf.Length, buf);
                if (chars >= buf.Length)
                {
                    buf = new char[checked((int)chars+1)];
                    chars = GetLogicalDriveStringsW((uint)buf.Length, buf);
                }
                if (chars > 0 && chars < buf.Length)
                {
                    int start=0;
                    for(int i=0;i<(int)chars;i++)
                        if(buf[i]=='\0')
                        {
                            if(i>start) roots.Add(new String(buf,start,i-start));
                            start=i+1;
                        }
                    if(start<(int)chars) roots.Add(new String(buf,start,(int)chars-start));
                    return roots;
                }
            }
            // Only logical root names, no IsReady or storage-volume probes.
            try { foreach (DriveInfo d in DriveInfo.GetDrives()) roots.Add(d.Name); }
            catch (IOException) { }
            return roots;
        }

        static void FetchLabel(string root)
        {
            try
            {
                string found = "";
                // No remote disks, optical drives, or unplugged removable devices
                // are queried for labels. Fixed local drive query stays off UI.
                var drive = new DriveInfo(root);
                if (drive.DriveType == DriveType.Fixed) found = drive.VolumeLabel;
                bool changed;
                lock (Gate)
                {
                    string previous;
                    labels.TryGetValue(root,out previous);
                    changed = !String.Equals(previous ?? "",found ?? "",StringComparison.Ordinal);
                    labels[root] = found ?? "";
                    labelChecked[root] = DateTime.UtcNow;
                }
                if(changed) RequestRefresh(false);
            }
            catch(Exception ex)
            {
                if(!(ex is IOException) && !(ex is UnauthorizedAccessException) && !(ex is ArgumentException))
                    System.Diagnostics.Debug.WriteLine(ex);
                lock(Gate) labelChecked[root] = DateTime.UtcNow;
            }
            finally { lock(Gate) labelPending.Remove(root); }
        }

        static string DriveTitle(string root)
        {
            string label;
            lock(Gate)
            {
                labels.TryGetValue(root,out label);
                DateTime checkedAt;
                if(IsWindows && !labelPending.Contains(root) &&
                    (!labelChecked.TryGetValue(root,out checkedAt) || (DateTime.UtcNow-checkedAt).TotalMinutes>=2))
                {
                    labelPending.Add(root);
                    if(!ThreadPool.QueueUserWorkItem(delegate { FetchLabel(root); }))
                        labelPending.Remove(root);
                }
            }
            string path = root.TrimEnd('\\','/');
            if(String.IsNullOrEmpty(path)) path=root;
            return String.IsNullOrWhiteSpace(label) ? "Диск "+path : "Диск "+path+" · "+label;
        }

        // Per-user settings only. Base64 records preserve Unicode, arbitrary
        // whitespace and access to disconnected paths, without parsing tricks.
        static string SettingsFile()
        {
            string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolderOption.DoNotVerify);
            if(String.IsNullOrWhiteSpace(local)) throw new IOException("Не найден каталог локальных настроек пользователя.");
            return System.IO.Path.Combine(local,"PulseExplorer","pinned-folders.txt");
        }

        static string Normalize(string path)
        {
            if(String.IsNullOrWhiteSpace(path) || !System.IO.Path.IsPathRooted(path)) throw new ArgumentException("Требуется полный путь к папке.","path");
            path=System.IO.Path.GetFullPath(path);
            string root=System.IO.Path.GetPathRoot(path);
            string trimmed=path.TrimEnd('\\','/');
            return trimmed.Length<=root.TrimEnd('\\','/').Length?root:trimmed;
        }

        static List<string> ReadPins()
        {
            string file=SettingsFile();
            var result=new List<string>();
            var found=new HashSet<string>(PathComparer);
            // Don't check any pinned path for existence: it may be an offline
            // disk or a redirected folder.
            try
            {
                using(var input=new StreamReader(file,Encoding.UTF8,true))
                {
                    string line;
                    while((line=input.ReadLine())!=null && result.Count<512)
                    {
                        try
                        {
                            string path=Normalize(Encoding.UTF8.GetString(Convert.FromBase64String(line)));
                            if(found.Add(path)) result.Add(path);
                        }
                        catch(FormatException) { }
                        catch(ArgumentException) { }
                        catch(NotSupportedException) { }
                        catch(PathTooLongException) { }
                    }
                }
            }
            catch(FileNotFoundException) { }
            catch(DirectoryNotFoundException) { }
            return result;
        }

        static void EnsurePins()
        {
            if(pins!=null) return;
            try { pins=ReadPins(); }
            catch(IOException) { pins=new List<string>(); }
            catch(UnauthorizedAccessException) { pins=new List<string>(); }
            cachedPins=new HashSet<string>(pins,PathComparer);
        }

        static void WritePins(List<string> next)
        {
            string file=SettingsFile();
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(var output=new StreamWriter(temp,false,new UTF8Encoding(false)))
                    foreach(string path in next) output.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(path)));
                if(File.Exists(file)) File.Replace(temp,file,null);
                else File.Move(temp,file);
            }
            finally { try { if(File.Exists(temp)) File.Delete(temp); } catch(IOException) { } catch(UnauthorizedAccessException) { } }
        }

        static List<string> CachedDriveRoots()
        {
            bool force=Interlocked.Exchange(ref forceDriveRefresh,0)!=0;
            lock(Gate)
                if(!force && driveRootsCache!=null && (DateTime.UtcNow-driveRootsChecked).TotalSeconds<3)
                    return new List<string>(driveRootsCache);
            List<string> roots=DriveRoots();
            lock(Gate) { driveRootsCache=roots; driveRootsChecked=DateTime.UtcNow; }
            return new List<string>(roots);
        }
        public static PlaceEntry[] GetCachedPlaces()
        {
            return cachedPlaces??EmptyPlaces;
        }
        public static bool HasSnapshot { get { return cachedPlaces!=null; } }
        public static bool IsPinnedCached(string path)
        {
            HashSet<string> current=cachedPins;
            if(current==null || String.IsNullOrWhiteSpace(path)) return false;
            try {return current.Contains(Normalize(path));} catch(ArgumentException){}catch(NotSupportedException){}catch(PathTooLongException){}
            return false;
        }
        public static void RequestRefresh(bool forceDrives=false)
        {
            if(forceDrives) Interlocked.Exchange(ref forceDriveRefresh,1);
            Interlocked.Exchange(ref refreshRequested,1);
            if(Interlocked.CompareExchange(ref refreshRunning,1,0)!=0) return;
            if(!ThreadPool.QueueUserWorkItem(delegate { RefreshWorker(); })) Interlocked.Exchange(ref refreshRunning,0);
        }
        static bool EqualPlaces(PlaceEntry[] a,PlaceEntry[] b)
        {
            if(a==null || b==null || a.Length!=b.Length) return false;
            for(int i=0;i<a.Length;i++)
                if(a[i].Heading!=b[i].Heading || !String.Equals(a[i].Title,b[i].Title,StringComparison.Ordinal) || !PathComparer.Equals(a[i].Path,b[i].Path)) return false;
            return true;
        }
        static void RefreshWorker()
        {
            try
            {
                while(Interlocked.Exchange(ref refreshRequested,0)!=0)
                {
                    try
                    {
                        PlaceEntry[] next=GetPlaces().ToArray();
                        PlaceEntry[] previous=cachedPlaces;
                        if(EqualPlaces(previous,next)) continue;
                        cachedPlaces=next;
                        EventHandler handler=PlacesChanged;
                        if(handler!=null)
                            foreach(EventHandler listener in handler.GetInvocationList())
                                try {listener(null,EventArgs.Empty);}catch(InvalidOperationException){}
                    }
                    catch(Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
                }
            }
            finally
            {
                Interlocked.Exchange(ref refreshRunning,0);
                // A request racing the last loop iteration must not be lost.
                if(Interlocked.CompareExchange(ref refreshRequested,0,0)!=0) RequestRefresh(false);
            }
        }

        public static List<PlaceEntry> GetPlaces()
        {
            List<PlaceEntry> result;
            lock(Gate)
            {
                if(knownFolders==null) knownFolders=SystemPlaces();
                if(extraFolders==null)extraFolders=ExtraPlaces();
                EnsurePins();
                result=new List<PlaceEntry>();
                result.Add(NewPlace("БЫСТРЫЙ ДОСТУП",null,true));
                foreach(PlaceEntry p in knownFolders) result.Add(NewPlace(p.Title,p.Path,false));
                if(pins.Count>0)
                {
                    result.Add(NewPlace("ЗАКРЕПЛЁННЫЕ",null,true));
                    foreach(string path in pins)
                    {
                        string title=System.IO.Path.GetFileName(path.TrimEnd('\\','/'));
                        Add(result,String.IsNullOrWhiteSpace(title)?path:title,path);
                    }
                }
            }
            result.Add(NewPlace("ЭТОТ КОМПЬЮТЕР",null,true));
            foreach(string root in CachedDriveRoots()) Add(result,DriveTitle(root),root);
            lock(Gate)
            {
                string heading=null;bool addedHeading=false;
                foreach(PlaceEntry p in extraFolders)
                {
                    if(p.Heading){heading=p.Title;addedHeading=false;continue;}
                    if(String.IsNullOrWhiteSpace(p.Path))continue;
                    if(!addedHeading && heading!=null){result.Add(NewPlace(heading,null,true));addedHeading=true;}
                    result.Add(NewPlace(p.Title,p.Path,false));
                }
            }
            return result;
        }

        public static void Pin(string path)
        {
            path=Normalize(path);
            lock(Gate)
            {
                EnsurePins();
                // Re-read in case another window saved changes since startup.
                var next=ReadPins();
                if(next.Exists(delegate(string x){return PathComparer.Equals(x,path);})) { pins=next; cachedPins=new HashSet<string>(pins,PathComparer); return; }
                if(next.Count>=512) throw new IOException("Достигнут предел закреплённых папок (512).");
                next.Add(path); WritePins(next); pins=next; cachedPins=new HashSet<string>(pins,PathComparer);
            }
        }

        public static void Unpin(string path)
        {
            path=Normalize(path);
            lock(Gate)
            {
                EnsurePins();
                var next=ReadPins();
                if(next.RemoveAll(delegate(string x){return PathComparer.Equals(x,path);})>0) WritePins(next);
                pins=next; cachedPins=new HashSet<string>(pins,PathComparer);
            }
        }

        public static bool IsPinned(string path)
        {
            if(String.IsNullOrWhiteSpace(path)) return false;
            try { path=Normalize(path); }
            catch(ArgumentException) { return false; }
            catch(NotSupportedException) { return false; }
            catch(PathTooLongException) { return false; }
            lock(Gate)
            {
                EnsurePins();
                return pins.Exists(delegate(string x){return PathComparer.Equals(x,path);});
            }
        }
    }
}
