using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace PulseExplorer
{
    public static class FolderIcons
    {
        const int MaxInput=10*1024*1024, MaxDimension=4096, MaxPixels=16*1024*1024;
        const int MaxBindings=4096, MaxCustom=512, MaxMetadata=8*1024*1024, MaxAsset=256*1024;
        const long MaxStorage=64L*1024*1024;
        static readonly object Gate=new object();
        static readonly StringComparer Comparer=StringComparer.OrdinalIgnoreCase;
        static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
        static readonly HashSet<string> Presets=new HashSet<string>(new[]{
            "blue","green","orange","purple","red","yellow","teal","gray","pink","cyan",
            "work","game","music","photo","docs","code","star","lock"
        },StringComparer.Ordinal);
        sealed class IconSnapshot
        {
            public readonly Dictionary<string,string> Bindings;
            public readonly HashSet<string> Ancestors;
            public IconSnapshot(Dictionary<string,string> bindings,HashSet<string> ancestors)
            {Bindings=bindings;Ancestors=ancestors;}
        }
        static volatile IconSnapshot snapshot;

        static string Storage()
        {
            string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolderOption.DoNotVerify);
            if(String.IsNullOrWhiteSpace(local)) throw new IOException("Не найден каталог локальных настроек пользователя.");
            return Path.Combine(local,"PulseExplorer","FolderIcons");
        }
        static string Normalize(string path)
        {
            if(String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path)) throw new ArgumentException("Требуется полный путь к папке.","path");
            if(Environment.OSVersion.Platform==PlatformID.Win32NT)
            {
                // Treat the common extended DOS/UNC forms as the same folder.
                if(path.StartsWith(@"\\?\UNC\",StringComparison.OrdinalIgnoreCase)) path=@"\\"+path.Substring(8);
                else if(path.StartsWith(@"\\?\",StringComparison.OrdinalIgnoreCase) && path.Length>6 && path[5]==':') path=path.Substring(4);
                if(path.StartsWith(@"\\.\",StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Ожидается обычный путь к папке.");
                if(path.Length>=2 && path[1]==':' && (path.Length<3 || (path[2]!='\\' && path[2]!='/'))) throw new ArgumentException("Требуется абсолютный путь.");
                if(path[0]=='\\' && (path.Length<2 || path[1]!='\\')) throw new ArgumentException("Требуется абсолютный путь.");
            }
            path=Path.GetFullPath(path);
            if(path.Length>32767) throw new PathTooLongException();
            string root=Path.GetPathRoot(path);
            string trimmed=path.TrimEnd('\\','/');
            return trimmed.Length<=root.TrimEnd('\\','/').Length?root:trimmed;
        }
        static string Prefix(string path)
        {
            char last=path[path.Length-1];
            return last==Path.DirectorySeparatorChar || last==Path.AltDirectorySeparatorChar?path:path+Path.DirectorySeparatorChar;
        }
        static bool IsBelow(string path,string root)
        {
            return Comparer.Equals(path,root) || path.StartsWith(Prefix(root),StringComparison.OrdinalIgnoreCase);
        }
        static bool IsHash(string value)
        {
            if(value==null || value.Length!=64)return false;
            foreach(char c in value) if(!((c>='0' && c<='9') || (c>='a' && c<='f'))) return false;
            return true;
        }
        static bool ValidDescriptor(string value)
        {
            if(String.IsNullOrEmpty(value))return false;
            if(value.StartsWith("preset:",StringComparison.Ordinal))return Presets.Contains(value.Substring(7));
            return value.StartsWith("custom:",StringComparison.Ordinal) && IsHash(value.Substring(7));
        }
        static Dictionary<string,string> ReadBindings()
        {
            var result=new Dictionary<string,string>(Comparer);
            try
            {
                using(var file=new FileStream(Path.Combine(Storage(),"bindings.tsv"),FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))
                {
                    if(file.Length>MaxMetadata)throw new IOException("Файл настроек значков слишком велик.");
                    using(var input=new StreamReader(file,Encoding.UTF8,true))
                    {
                        string line;
                        var unique=new HashSet<string>(StringComparer.Ordinal);
                        while((line=input.ReadLine())!=null)
                        {
                            int tab=line.IndexOf('\t');
                            if(tab<1 || tab>180000)continue;
                            string descriptor=line.Substring(tab+1);
                            if(!ValidDescriptor(descriptor))continue;
                            try
                            {
                                string path=Normalize(Utf8.GetString(Convert.FromBase64String(line.Substring(0,tab))));
                                if(result.Count>=MaxBindings && !result.ContainsKey(path))continue;
                                if(descriptor.StartsWith("custom:",StringComparison.Ordinal) && !unique.Contains(descriptor) && unique.Count>=MaxCustom)continue;
                                result[path]=descriptor;
                                if(descriptor.StartsWith("custom:",StringComparison.Ordinal))unique.Add(descriptor);
                            }
                            catch(FormatException){}
                            catch(ArgumentException){}
                            catch(NotSupportedException){}
                            catch(PathTooLongException){}
                        }
                    }
                }
            }
            catch(FileNotFoundException){}
            catch(DirectoryNotFoundException){}
            return result;
        }
        static void Publish(Dictionary<string,string> next)
        {
            var index=new HashSet<string>(Comparer);
            foreach(string path in next.Keys)
            {
                string parent=path;
                // Every proper ancestor is represented at most once for O(1) queries.
                while(!String.IsNullOrEmpty(parent) && index.Add(parent))
                {
                    string previous=parent;
                    try { parent=Path.GetDirectoryName(parent); }
                    catch(ArgumentException){break;}
                    if(parent==null)break;
                    if(Comparer.Equals(parent,previous))break;
                }
            }
            // The published collections are never mutated. A single volatile
            // reference commits both indexes together without blocking painting.
            snapshot=new IconSnapshot(next,index);
        }
        static IconSnapshot Current()
        {
            IconSnapshot current=snapshot;
            if(current!=null)return current;
            lock(Gate)
            {
                if(snapshot==null)
                {
                    try{Publish(ReadBindings());}
                    catch(IOException){Publish(new Dictionary<string,string>(Comparer));}
                    catch(UnauthorizedAccessException){Publish(new Dictionary<string,string>(Comparer));}
                }
                return snapshot;
            }
        }
        public static string Get(string path)
        {
            if(String.IsNullOrWhiteSpace(path))return null;
            IconSnapshot current=Current(); if(current.Bindings.Count==0)return null;
            try{path=Normalize(path);}
            catch(ArgumentException){return null;}
            catch(NotSupportedException){return null;}
            catch(PathTooLongException){return null;}
            string descriptor; return current.Bindings.TryGetValue(path,out descriptor)?descriptor:null;
        }
        public static bool HasPathOrDescendant(string path)
        {
            if(String.IsNullOrWhiteSpace(path))return false;
            IconSnapshot current=Current(); if(current.Ancestors.Count==0)return false;
            try{return current.Ancestors.Contains(Normalize(path));}
            catch(ArgumentException){return false;}
            catch(NotSupportedException){return false;}
            catch(PathTooLongException){return false;}
        }
        static FileStream AcquireWriter()
        {
            string dir=Storage();Directory.CreateDirectory(dir);
            string path=Path.Combine(dir,"bindings.lock");
            // Serialize other app instances too, never hold a lock on user folders.
            for(int i=0;;i++)
            {
                try{return new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
                catch(IOException){if(i>=19)throw;Thread.Sleep(25);}
            }
        }
        static void AtomicFile(string path,byte[] bytes)
        {
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {file.Write(bytes,0,bytes.Length);file.Flush(true);}
                if(File.Exists(path))File.Replace(temp,path,null);
                else File.Move(temp,path);
            }
            finally
            {
                try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        static HashSet<string> Referenced(Dictionary<string,string> map)
        {
            var refs=new HashSet<string>(StringComparer.Ordinal);
            foreach(string desc in map.Values)
                if(desc.StartsWith("custom:",StringComparison.Ordinal))refs.Add(desc.Substring(7));
            return refs;
        }
        static void WriteBindings(Dictionary<string,string> next)
        {
            if(next.Count>MaxBindings || Referenced(next).Count>MaxCustom)throw new IOException("Достигнут предел сохранённых значков.");
            using(var memory=new MemoryStream())
            {
                using(var writer=new StreamWriter(memory,Utf8,4096,true))
                {
                    foreach(var pair in next)
                    {
                        writer.Write(Convert.ToBase64String(Utf8.GetBytes(pair.Key)));
                        writer.Write('\t');writer.WriteLine(pair.Value);
                        if(memory.Length>MaxMetadata)throw new IOException("Достигнут предел размера настроек значков.");
                    }
                }
                if(memory.Length>MaxMetadata)throw new IOException("Достигнут предел размера настроек значков.");
                AtomicFile(Path.Combine(Storage(),"bindings.tsv"),memory.ToArray());
            }
        }
        static bool IsAsset(string path,out string hash)
        {
            hash=Path.GetFileNameWithoutExtension(path);
            return String.Equals(Path.GetExtension(path),".png",StringComparison.OrdinalIgnoreCase) && IsHash(hash);
        }
        static long Cleanup(Dictionary<string,string> map)
        {
            var refs=Referenced(map);
            long total=0;
            foreach(string path in Directory.EnumerateFiles(Storage(),"*.png",SearchOption.TopDirectoryOnly))
            {
                string hash;
                if(!IsAsset(path,out hash))continue; // never touch files not owned by this feature
                if(!refs.Contains(hash))
                {
                    try{File.Delete(path);continue;}catch(IOException){}catch(UnauthorizedAccessException){}
                }
                try{long length=new FileInfo(path).Length;total=length>MaxStorage-total?MaxStorage+1:total+length;}
                catch(IOException){}catch(UnauthorizedAccessException){total=MaxStorage+1;}
            }
            return total;
        }
        static void Commit(Dictionary<string,string> next)
        {
            WriteBindings(next);Publish(next);
            // Mapping is committed first; old image files are removed only then.
            try{Cleanup(next);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        public static void SetPreset(string path,string id)
        {
            path=Normalize(path);
            if(id==null || !Presets.Contains(id.ToLowerInvariant()))throw new ArgumentException("Неизвестный значок.","id");
            string descriptor="preset:"+id.ToLowerInvariant();
            lock(Gate)using(AcquireWriter())
            {
                var next=ReadBindings();next[path]=descriptor;Commit(next);
            }
        }
        public static void Reset(string path)
        {
            path=Normalize(path);
            lock(Gate)using(AcquireWriter())
            {
                var next=ReadBindings();if(next.Remove(path))Commit(next);else Publish(next);
            }
        }
        public static void MovePath(string oldPath,string newPath)
        {
            oldPath=Normalize(oldPath);newPath=Normalize(newPath);
            if(String.Equals(oldPath,newPath,StringComparison.Ordinal))return;
            bool caseOnly=Comparer.Equals(oldPath,newPath);
            if(!caseOnly && IsBelow(newPath,oldPath))throw new ArgumentException("Нельзя перенести папку внутрь себя.");
            // Callers can avoid touching disk with HasPathOrDescendant before moving.
            lock(Gate)using(AcquireWriter())
            {
                var next=ReadBindings();
                var changes=new List<KeyValuePair<string,string>>();
                foreach(var pair in next)
                    if(IsBelow(pair.Key,oldPath))changes.Add(pair);
                if(changes.Count==0){Publish(next);return;}
                bool changed=false;
                string oldPrefix=Prefix(oldPath);
                foreach(var pair in changes)
                {
                    string dest=Comparer.Equals(oldPath,pair.Key)?newPath:Prefix(newPath)+pair.Key.Substring(oldPrefix.Length);
                    dest=Normalize(dest);
                    // Preserve existing destination bindings (for moved folders
                    // merged into another hierarchy); leave conflicting source
                    // entries intact rather than silently discarding either.
                    if(!Comparer.Equals(dest,pair.Key) && next.ContainsKey(dest))continue;
                    next.Remove(pair.Key);next[dest]=pair.Value;changed=true;
                }
                if(changed)Commit(next);else Publish(next);
            }
        }

        static byte[] ReadLimited(string path,int limit)
        {
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(file.Length<1 || file.Length>limit)throw new IOException("Файл изображения слишком велик или пуст.");
                var bytes=new byte[(int)file.Length];
                int used=0;
                while(used<bytes.Length)
                {
                    int n=file.Read(bytes,used,bytes.Length-used);
                    if(n==0)throw new IOException("Файл изображения изменился при чтении.");
                    used+=n;
                }
                if(file.ReadByte()!=-1)throw new IOException("Файл изображения изменился при чтении.");
                return bytes;
            }
        }
        static string Hash(byte[] bytes)
        {
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        }
        static uint Big32(byte[] a,int p)
        {return ((uint)a[p]<<24)|((uint)a[p+1]<<16)|((uint)a[p+2]<<8)|a[p+3];}
        static uint Little32(byte[] a,int p)
        {return a[p]|((uint)a[p+1]<<8)|((uint)a[p+2]<<16)|((uint)a[p+3]<<24);}
        static int Little16(byte[] a,int p)
        {return a[p]|(a[p+1]<<8);}
        static int Big16(byte[] a,int p)
        {return (a[p]<<8)|a[p+1];}
        static void Dimensions(long width,long height)
        {
            if(width<1 || height<1 || width>MaxDimension || height>MaxDimension || width*height>MaxPixels)
                throw new IOException("Изображение должно быть не больше 4096 × 4096 и 16 мегапикселей.");
        }
        static bool IsPng(byte[] bytes,int offset,int size)
        {
            return size>=24 && bytes[offset]==137 && bytes[offset+1]==80 && bytes[offset+2]==78 && bytes[offset+3]==71 &&
                bytes[offset+4]==13 && bytes[offset+5]==10 && bytes[offset+6]==26 && bytes[offset+7]==10;
        }
        static void CheckPng(byte[] bytes,int offset,int size)
        {
            if(!IsPng(bytes,offset,size) || Big32(bytes,offset+8)!=13 || Big32(bytes,offset+12)!=0x49484452)
                throw new IOException("Некорректный PNG.");
            Dimensions(Big32(bytes,offset+16),Big32(bytes,offset+20));
        }
        static void CheckJpeg(byte[] bytes)
        {
            int pos=2;
            while(pos<bytes.Length)
            {
                if(bytes[pos++]!=0xff)break;
                while(pos<bytes.Length && bytes[pos]==0xff)pos++;
                if(pos>=bytes.Length)break;
                int marker=bytes[pos++];
                if(marker==0xda || marker==0xd9)break;
                if(marker==0x01 || (marker>=0xd0 && marker<=0xd8))continue;
                if(pos+2>bytes.Length)break;
                int length=Big16(bytes,pos);
                if(length<2 || length>bytes.Length-pos)break;
                if(marker>=0xc0 && marker<=0xcf && marker!=0xc4 && marker!=0xc8 && marker!=0xcc)
                {
                    if(length<8)break;
                    Dimensions(Big16(bytes,pos+5),Big16(bytes,pos+3));return;
                }
                pos+=length;
            }
            throw new IOException("Некорректный JPEG или неподдерживаемый размер.");
        }
        static void CheckIcon(byte[] bytes)
        {
            if(bytes.Length<22)throw new IOException("Некорректный ICO.");
            int count=Little16(bytes,4);
            if(count<1 || count>256 || 6+16*count>bytes.Length)throw new IOException("Некорректный ICO.");
            for(int i=0;i<count;i++)
            {
                int entry=6+16*i;
                int width=bytes[entry]==0?256:bytes[entry],height=bytes[entry+1]==0?256:bytes[entry+1];
                Dimensions(width,height);
                uint length=Little32(bytes,entry+8),start=Little32(bytes,entry+12);
                if(length<12 || start<(uint)(6+16*count) || start>bytes.Length || length>(uint)bytes.Length-start)
                    throw new IOException("Некорректный ICO.");
                int p=(int)start,n=(int)length;
                if(IsPng(bytes,p,n))
                {
                    CheckPng(bytes,p,n);
                    if(Big32(bytes,p+16)!=(uint)width || Big32(bytes,p+20)!=(uint)height)
                        throw new IOException("Размер ICO не соответствует данным.");
                }
                else
                {
                    uint header=Little32(bytes,p);
                    if(header>length)throw new IOException("Некорректный ICO.");
                    long dw,dh;
                    if(header==12){dw=Little16(bytes,p+4);dh=Little16(bytes,p+6);}
                    else if(header>=40){dw=(int)Little32(bytes,p+4);dh=Math.Abs((long)(int)Little32(bytes,p+8));}
                    else throw new IOException("Неподдерживаемый ICO.");
                    // ICO DIB height often includes both the XOR bitmap and AND mask.
                    if(dw!=width || (dh!=height && dh!=height*2L))throw new IOException("Размер ICO не соответствует данным.");
                    Dimensions(dw,dh==height*2L?dh/2:dh);
                }
            }
        }
        // Validate dimensions in the compressed-file header before invoking
        // GDI+, avoiding allocation for giant PNG/JPEG or mismatched ICO frames.
        // 1=PNG, 2=JPEG, 3=ICO.
        static int CheckHeader(byte[] bytes)
        {
            if(IsPng(bytes,0,bytes.Length)){CheckPng(bytes,0,bytes.Length);return 1;}
            if(bytes.Length>=2 && bytes[0]==0xff && bytes[1]==0xd8){CheckJpeg(bytes);return 2;}
            if(bytes.Length>=6 && bytes[0]==0 && bytes[1]==0 && bytes[2]==1 && bytes[3]==0){CheckIcon(bytes);return 3;}
            throw new IOException("Выберите файл PNG, JPEG или ICO.");
        }
        static void NormalizeOrientation(Image image)
        {
            try
            {
                if(Array.IndexOf(image.PropertyIdList,0x112)<0)return;
                byte[] value=image.GetPropertyItem(0x112).Value;
                if(value==null || value.Length<2)return;
                int orientation=value[0]|(value[1]<<8);
                switch(orientation)
                {
                    case 2:image.RotateFlip(RotateFlipType.RotateNoneFlipX);break;
                    case 3:image.RotateFlip(RotateFlipType.Rotate180FlipNone);break;
                    case 4:image.RotateFlip(RotateFlipType.Rotate180FlipX);break;
                    case 5:image.RotateFlip(RotateFlipType.Rotate90FlipX);break;
                    case 6:image.RotateFlip(RotateFlipType.Rotate90FlipNone);break;
                    case 7:image.RotateFlip(RotateFlipType.Rotate270FlipX);break;
                    case 8:image.RotateFlip(RotateFlipType.Rotate270FlipNone);break;
                }
            }
            catch(ArgumentException){}
        }
        static byte[] DrawNormalized(Image image)
        {
            Dimensions(image.Width,image.Height);
            using(var bitmap=new Bitmap(128,128,PixelFormat.Format32bppArgb))
            {
                using(var g=Graphics.FromImage(bitmap))
                {
                    g.Clear(Color.Transparent);g.CompositingMode=CompositingMode.SourceCopy;
                    g.CompositingQuality=CompositingQuality.HighQuality;
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                    double scale=Math.Min(128.0/image.Width,128.0/image.Height);
                    int width=Math.Max(1,(int)Math.Round(image.Width*scale)),height=Math.Max(1,(int)Math.Round(image.Height*scale));
                    var rect=new Rectangle((128-width)/2,(128-height)/2,width,height);
                    using(var attrs=new ImageAttributes())
                    {
                        attrs.SetWrapMode(WrapMode.TileFlipXY);
                        g.DrawImage(image,rect,0,0,image.Width,image.Height,GraphicsUnit.Pixel,attrs);
                    }
                }
                using(var output=new MemoryStream()){bitmap.Save(output,ImageFormat.Png);return output.ToArray();}
            }
        }
        static byte[] ImportImage(string sourcePath)
        {
            byte[] bytes=ReadLimited(sourcePath,MaxInput);
            int format=CheckHeader(bytes);
            try
            {
                using(var stream=new MemoryStream(bytes,false))
                {
                    if(format==3)
                    {
                        using(var icon=new Icon(stream,128,128))
                        using(var image=icon.ToBitmap())return DrawNormalized(image);
                    }
                    using(var image=Image.FromStream(stream,true,true))
                    {
                        Dimensions(image.Width,image.Height);
                        if(format==2)NormalizeOrientation(image);
                        return DrawNormalized(image);
                    }
                }
            }
            catch(ArgumentException ex){throw new IOException("Не удалось декодировать изображение.",ex);}
            catch(System.Runtime.InteropServices.ExternalException ex){throw new IOException("Не удалось декодировать изображение.",ex);}
            catch(OutOfMemoryException ex){throw new IOException("Не удалось декодировать изображение.",ex);}
        }
        public static void SetCustom(string path,string sourcePath)
        {
            path=Normalize(path);
            byte[] normalized=ImportImage(sourcePath);
            if(normalized.Length>MaxAsset)throw new IOException("Превышен размер готового значка.");
            string hash=Hash(normalized);
            lock(Gate)using(AcquireWriter())
            {
                var before=ReadBindings();
                var next=new Dictionary<string,string>(before,Comparer);
                next[path]="custom:"+hash;
                if(next.Count>MaxBindings || Referenced(next).Count>MaxCustom)throw new IOException("Достигнут предел сохранённых значков.");
                long storage=Cleanup(before); // never removes a still-referenced old icon
                string asset=Path.Combine(Storage(),hash+".png");
                bool already=false;
                try{already=Hash(ReadLimited(asset,MaxAsset))==hash;}catch(IOException){}catch(UnauthorizedAccessException){}
                if(!already)
                {
                    if(storage+normalized.Length>MaxStorage)throw new IOException("Достигнут предел размера значков.");
                    AtomicFile(asset,normalized);
                }
                try{Commit(next);}
                catch
                {
                    // A failed mapping write must not leave new unreferenced assets.
                    try{Cleanup(before);}catch(IOException){}catch(UnauthorizedAccessException){}
                    throw;
                }
            }
        }
        public static Bitmap LoadCustom(string descriptor)
        {
            if(!ValidDescriptor(descriptor) || !descriptor.StartsWith("custom:",StringComparison.Ordinal))return null;
            try
            {
                string hash=descriptor.Substring(7);
                byte[] bytes=ReadLimited(Path.Combine(Storage(),hash+".png"),MaxAsset);
                if(Hash(bytes)!=hash || !IsPng(bytes,0,bytes.Length))return null;
                CheckPng(bytes,0,bytes.Length);
                uint w=Big32(bytes,16),h=Big32(bytes,20);
                if(w!=h || w>128)return null;
                using(var stream=new MemoryStream(bytes,false))
                using(var image=Image.FromStream(stream,true,true))
                {
                    if(image.Width!=image.Height || image.Width>128)return null;
                    // Independent pixel buffer, not a reference to the closed stream.
                    var bitmap=new Bitmap(image.Width,image.Height,PixelFormat.Format32bppArgb);
                    try{using(var g=Graphics.FromImage(bitmap)){g.CompositingMode=CompositingMode.SourceCopy;g.DrawImageUnscaled(image,0,0);}return bitmap;}
                    catch{bitmap.Dispose();throw;}
                }
            }
            catch(IOException){return null;}
            catch(UnauthorizedAccessException){return null;}
            catch(ArgumentException){return null;}
            catch(System.Runtime.InteropServices.ExternalException){return null;}
            catch(OutOfMemoryException){return null;}
        }
    }
}
