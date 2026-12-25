using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Horizon
{
    internal static class Theme
    {
        internal static readonly Color Canvas=Color.FromArgb(245,247,251), White=Color.White, Ink=Color.FromArgb(27,42,63), Muted=Color.FromArgb(94,108,129), Line=Color.FromArgb(220,227,236), Accent=Color.FromArgb(36,104,216), Selected=Color.FromArgb(227,238,253);
        internal static Button Button(string text,string accessible,Action click)
        {
            var b=new Button{Text=text,AccessibleName=accessible,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,MinimumSize=new Size(32,32),Margin=new Padding(2),Padding=new Padding(6,1,6,1),
                FlatStyle=FlatStyle.Flat,BackColor=White,ForeColor=Ink,Cursor=Cursors.Hand,UseVisualStyleBackColor=false};
            b.FlatAppearance.BorderColor=Line;b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Selected;b.FlatAppearance.MouseDownBackColor=Color.FromArgb(207,225,252);
            b.Click+=delegate{click();};return b;
        }
        internal static void Select(Button button,bool selected)
        {button.BackColor=selected?Selected:Canvas;button.ForeColor=selected?Ink:Muted;}
    }

    internal static class AddressResolver
    {
        // User-entered addresses only. Unknown schemes are not executed by the host.
        internal static string Resolve(string input,string engine)
        {
            string q=(input??"").Trim();if(q.Length==0)return null;
            if(q.Length>8192)throw new ArgumentException("Слишком длинный адрес или запрос.");
            Uri uri;
            if(String.Equals(q,"about:blank",StringComparison.OrdinalIgnoreCase))return "about:blank";
            if(q.StartsWith("https://",StringComparison.OrdinalIgnoreCase)||q.StartsWith("http://",StringComparison.OrdinalIgnoreCase))
            {
                if(!Uri.TryCreate(q,UriKind.Absolute,out uri)||String.IsNullOrEmpty(uri.Host))throw new ArgumentException("Проверьте адрес сайта.");
                return uri.AbsoluteUri;
            }
            if(q.StartsWith("file://",StringComparison.OrdinalIgnoreCase))
            {
                if(!Uri.TryCreate(q,UriKind.Absolute,out uri)||!uri.IsFile)throw new ArgumentException("Проверьте адрес файла.");
                return uri.AbsoluteUri;
            }
            bool whitespace=false;foreach(char c in q)if(Char.IsWhiteSpace(c)){whitespace=true;break;}
            if(!whitespace&&!q.Contains("://"))
            {
                if(Uri.TryCreate("https://"+q,UriKind.Absolute,out uri)&&String.IsNullOrEmpty(uri.UserInfo))
                {
                    string host=uri.Host;IPAddress ip;
                    bool local=String.Equals(host,"localhost",StringComparison.OrdinalIgnoreCase)||IPAddress.TryParse(host.Trim('[',']'),out ip);
                    if(local||host.IndexOf('.')>0)
                    {
                        if(local) return "http://"+q; // conventional local development HTTP
                        return uri.AbsoluteUri;
                    }
                }
            }
            string prefix=engine=="Google"?"https://www.google.com/search?q=":engine=="DuckDuckGo"?"https://duckduckgo.com/?q=":"https://yandex.ru/search/?text=";
            return prefix+Uri.EscapeDataString(q);
        }
        internal static bool IsWeb(string value){Uri u;return Uri.TryCreate(value,UriKind.Absolute,out u)&&(u.Scheme=="http"||u.Scheme=="https")&&!String.IsNullOrEmpty(u.Host)&&String.IsNullOrEmpty(u.UserInfo);}
        internal static bool IsStorableWeb(string value){return IsWeb(value)&&value.Length<=8192&&Encoding.UTF8.GetByteCount(value)<=8192;}
    }

    internal sealed class LibraryEntry
    {
        internal readonly string Url,Title; internal readonly long Tick;
        internal LibraryEntry(string url,string title,long tick){Url=url;Title=String.IsNullOrWhiteSpace(title)?url:title;Tick=tick;}
    }
    internal sealed class LocalLibrary
    {
        readonly string path;
        readonly object gate=new object();
        readonly List<LibraryEntry> bookmarks=new List<LibraryEntry>(), history=new List<LibraryEntry>();
        long version, savedVersion; bool writerRunning;
        string engine="Яндекс";
        internal string Engine{get{lock(gate)return engine;}}
        internal event Action Changed;
        internal LocalLibrary(string path)
        {
            this.path=path;
            try
            {
                var info=new FileInfo(path);
                if(!info.Exists||info.Length>24L*1024*1024)return;
                string legacyProvider=null,versionedProvider=null;
                foreach(string line in File.ReadLines(path,Encoding.UTF8))
                {
                    string[] parts=line.Split('\t');
                    if(parts.Length==2&&(parts[0]=="E"||parts[0]=="E2"))
                    {
                        string value=parts[1];
                        if(value=="Google"||value=="Яндекс"||value=="DuckDuckGo")
                        {
                            if(parts[0]=="E2")versionedProvider=value;else legacyProvider=value;
                        }
                        continue;
                    }
                    if(parts.Length!=4||parts[0]!="B"&&parts[0]!="H")continue;
                    long tick; if(!Int64.TryParse(parts[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out tick)||tick<0||tick>DateTime.MaxValue.Ticks)continue;
                    try
                    {
                        string url=Decode(parts[2]),title=Decode(parts[3]);
                        if(!AddressResolver.IsStorableWeb(url)||title.Length>1024)continue;
                        var target=parts[0]=="B"?bookmarks:history;
                        if(target.Count<(parts[0]=="B"?500:1000))
                            target.Add(new LibraryEntry(url,title,tick));
                    }
                    catch(FormatException){}
                }
                // 1.0/1.1 wrote E=Google even without an explicit choice. Migrate
                // that indistinguishable legacy default exactly once. E2 records
                // retain the user's subsequent choice, including explicit Google.
                if(versionedProvider!=null)engine=versionedProvider;
                else if(legacyProvider!=null)
                {
                    engine=legacyProvider=="Google"?"Яндекс":legacyProvider;
                    lock(gate)Dirty(); // persist migration, preserving loaded history/bookmarks
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        static string Encode(string x){return Convert.ToBase64String(Encoding.UTF8.GetBytes(x??""));}
        static string Decode(string x){return Encoding.UTF8.GetString(Convert.FromBase64String(x));}
        static string BoundedTitle(string s,string url){s=String.IsNullOrWhiteSpace(s)?url:s;return s.Length>1024?s.Substring(0,1024):s;}
        internal LibraryEntry[] List(bool bookmark){lock(gate)return (bookmark?bookmarks:history).ToArray();}
        internal bool Contains(string url){lock(gate)return bookmarks.Exists(e=>e.Url==url);}
        internal void ToggleBookmark(string url,string title)
        {
            if(!AddressResolver.IsStorableWeb(url))return;
            lock(gate)
            {
                int i=bookmarks.FindIndex(e=>e.Url==url);
                if(i>=0)bookmarks.RemoveAt(i);
                else{bookmarks.Insert(0,new LibraryEntry(url,BoundedTitle(title,url),DateTime.UtcNow.Ticks));if(bookmarks.Count>500)bookmarks.RemoveAt(bookmarks.Count-1);}
                Dirty();
            }
            Notify();
        }
        internal void RemoveBookmark(string url){lock(gate){if(bookmarks.RemoveAll(e=>e.Url==url)==0)return;Dirty();}Notify();}
        internal void Visit(string url,string title,bool titleOnly)
        {
            if(!AddressResolver.IsStorableWeb(url))return;
            lock(gate)
            {
                title=BoundedTitle(title,url);
                if(titleOnly)
                {
                    int i=history.FindIndex(e=>e.Url==url);
                    if(i<0||history[i].Title==title)return;
                    history[i]=new LibraryEntry(url,title,history[i].Tick);
                }
                else
                {
                    if(history.Count>0&&history[0].Url==url)
                    {
                        if(history[0].Title==title)return;
                        history[0]=new LibraryEntry(url,title,DateTime.UtcNow.Ticks);
                    }
                    else history.Insert(0,new LibraryEntry(url,title,DateTime.UtcNow.Ticks));
                    if(history.Count>1000)history.RemoveAt(history.Count-1);
                }
                Dirty();
            }
            Notify();
        }
        internal void ClearHistory(){lock(gate){history.Clear();Dirty();}Notify();}
        internal void SetEngine(string value)
        {
            if(value!="Google"&&value!="Яндекс"&&value!="DuckDuckGo")return;
            lock(gate){if(engine==value)return;engine=value;Dirty();}Notify();
        }
        void Notify(){var callback=Changed;if(callback!=null)callback();}
        void Dirty()
        {
            version++;
            if(writerRunning)return;
            writerRunning=true;
            ThreadPool.QueueUserWorkItem(delegate{WriteLoop();});
        }
        void WriteLoop()
        {
            for(;;)
            {
                Thread.Sleep(120); // coalesce bursts of redirects/title changes
                long snapshot;LibraryEntry[] b,h;string provider;
                lock(gate)
                {
                    snapshot=version;b=bookmarks.ToArray();h=history.ToArray();provider=engine;
                }
                bool success=Write(Serialize(b,h,provider));
                lock(gate)
                {
                    if(success)savedVersion=snapshot;
                    if(version==snapshot||!success){writerRunning=false;Monitor.PulseAll(gate);return;}
                }
            }
        }
        static string[] Serialize(LibraryEntry[] bookmarks,LibraryEntry[] history,string engine)
        {
            var lines=new List<string>(bookmarks.Length+history.Length+1){"E2\t"+engine};
            foreach(var b in bookmarks)lines.Add("B\t"+b.Tick.ToString(CultureInfo.InvariantCulture)+"\t"+Encode(b.Url)+"\t"+Encode(b.Title));
            foreach(var h in history)lines.Add("H\t"+h.Tick.ToString(CultureInfo.InvariantCulture)+"\t"+Encode(h.Url)+"\t"+Encode(h.Title));
            return lines.ToArray();
        }
        bool Write(string[] lines)
        {
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllLines(tmp,lines,new UTF8Encoding(false));
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
                return true;
            }
            catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
            finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch{}}
        }
        internal void Flush()
        {
            // Last window only. Never wait indefinitely for a slow or unavailable filesystem.
            LibraryEntry[] b=null,h=null;string provider=null;
            lock(gate)
            {
                DateTime deadline=DateTime.UtcNow.AddSeconds(2);
                while(writerRunning&&DateTime.UtcNow<deadline)Monitor.Wait(gate,100);
                if(!writerRunning&&savedVersion!=version){b=bookmarks.ToArray();h=history.ToArray();provider=engine;}
            }
            if(b!=null)Write(Serialize(b,h,provider));
        }
    }

    // A small local-only suggestion index. Constructed once per changed library,
    // never on startup or from a private window; each query retains only its best K.
    internal sealed class SearchSuggestion
    {
        internal readonly string Url,Title,Address,ExactAddress;
        internal readonly long Tick;
        internal readonly bool Bookmark;
        internal SearchSuggestion(string url,string title,long tick,bool bookmark)
        {
            Url=url;Title=String.IsNullOrWhiteSpace(title)?url:title;Tick=tick;Bookmark=bookmark;
            string address=url;
            int scheme=address.IndexOf("://",StringComparison.Ordinal);
            if(scheme>=0)address=address.Substring(scheme+3);
            if(address.StartsWith("www.",StringComparison.OrdinalIgnoreCase))address=address.Substring(4);
            Address=address;ExactAddress=address.TrimEnd('/');
        }
        public override string ToString(){return (Bookmark?"Закладка: ":"")+Title+" — "+Url;}
    }
    internal sealed class SuggestionIndex
    {
        readonly SearchSuggestion[] entries;
        internal SuggestionIndex(LibraryEntry[] bookmarks,LibraryEntry[] history)
        {
            var unique=new Dictionary<string,SearchSuggestion>(StringComparer.Ordinal);
            if(bookmarks!=null)foreach(var e in bookmarks)
            {
                if(e==null||!AddressResolver.IsStorableWeb(e.Url))continue;
                SearchSuggestion before;
                if(!unique.TryGetValue(e.Url,out before)||e.Tick>before.Tick)
                    unique[e.Url]=new SearchSuggestion(e.Url,e.Title,e.Tick,true);
            }
            if(history!=null)foreach(var e in history)
            {
                if(e==null||!AddressResolver.IsStorableWeb(e.Url))continue;
                SearchSuggestion before;
                if(!unique.TryGetValue(e.Url,out before))unique[e.Url]=new SearchSuggestion(e.Url,e.Title,e.Tick,false);
                else if(e.Tick>before.Tick)
                    unique[e.Url]=new SearchSuggestion(e.Url,before.Bookmark?before.Title:e.Title,e.Tick,before.Bookmark);
            }
            entries=new SearchSuggestion[unique.Count];unique.Values.CopyTo(entries,0);
        }
        static int Rank(SearchSuggestion e,string q,string exactQuery,string[] terms)
        {
            const StringComparison ci=StringComparison.OrdinalIgnoreCase;
            bool titlePrefix=e.Title.StartsWith(q,ci),urlPrefix=e.Url.StartsWith(q,ci)||e.Address.StartsWith(q,ci);
            int score;
            if(String.Equals(e.Url,q,ci)||String.Equals(e.ExactAddress,exactQuery,ci))score=1000;
            else if(String.Equals(e.Title,q,ci))score=920;
            else if(urlPrefix)score=850;
            else if(titlePrefix)score=810;
            else
            {
                int title=e.Title.IndexOf(q,ci),url=e.Address.IndexOf(q,ci);
                if(title>=0)score=620+((title==0||!Char.IsLetterOrDigit(e.Title[title-1]))?40:0);
                else if(url>=0)score=580;
                else
                {
                    if(terms.Length<2)return -1;
                    int t=0;
                    foreach(string term in terms)
                    {
                        bool inTitle=e.Title.IndexOf(term,ci)>=0;
                        if(!inTitle&&e.Url.IndexOf(term,ci)<0)return -1;
                        if(inTitle)t++;
                    }
                    score=400+t*10;
                }
            }
            if(e.Bookmark)score+=25;
            return score;
        }
        static bool Better(SearchSuggestion a,int scoreA,SearchSuggestion b,int scoreB)
        {
            if(scoreA!=scoreB)return scoreA>scoreB;
            if(a.Tick!=b.Tick)return a.Tick>b.Tick;
            return StringComparer.Ordinal.Compare(a.Url,b.Url)<0;
        }
        internal SearchSuggestion[] Find(string query,int limit)
        {
            string q=(query??"").Trim();limit=Math.Max(0,Math.Min(12,limit));
            if(q.Length<2||q.Length>256||limit==0)return new SearchSuggestion[0];
            string exactQuery=q.TrimEnd('/');
            string[] terms=q.Split(new[]{' ','\t','\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            if(terms.Length>8)return new SearchSuggestion[0];
            var top=new SearchSuggestion[limit];var scores=new int[limit];int count=0;
            foreach(var entry in entries)
            {
                int score=Rank(entry,q,exactQuery,terms);if(score<0)continue;
                if(count==limit&&!Better(entry,score,top[count-1],scores[count-1]))continue;
                int pos=Math.Min(count,limit-1);
                while(pos>0&&Better(entry,score,top[pos-1],scores[pos-1])){top[pos]=top[pos-1];scores[pos]=scores[pos-1];pos--;}
                top[pos]=entry;scores[pos]=score;if(count<limit)count++;
            }
            if(count==top.Length)return top;
            var result=new SearchSuggestion[count];Array.Copy(top,result,count);return result;
        }
    }

    internal sealed class BrowserContext : ApplicationContext
    {
        readonly List<BrowserWindow> windows=new List<BrowserWindow>();
        readonly string profile;
        Task<CoreWebView2Environment> environment;
        SuggestionIndex suggestionIndex;
        bool warmRequested;
        internal readonly LocalLibrary Library;
        internal BrowserContext(string location)
        {
            profile=Path.Combine(location,"WebData");
            Library=new LocalLibrary(Path.Combine(location,"Library.tsv"));
            Library.Changed+=delegate{suggestionIndex=null;};
        }
        internal SearchSuggestion[] LocalSuggestions(string query,int limit)
        {
            if(suggestionIndex==null)suggestionIndex=new SuggestionIndex(Library.List(true),Library.List(false));
            return suggestionIndex.Find(query,limit);
        }
        internal async void PrewarmEnvironment()
        {
            if(warmRequested||environment!=null)return;
            warmRequested=true;
            // Return to the UI message loop first. Only the shared environment is
            // prepared; no controller, webpage, navigation or network search is issued.
            await Task.Yield();
            try{if(windows.Count!=0)await EnvironmentAsync();}
            catch{} // An actual submitted navigation retries a failed environment.
        }
        internal Task<CoreWebView2Environment> EnvironmentAsync()
        {
            if(environment==null||environment.IsFaulted||environment.IsCanceled)
                environment=CoreWebView2Environment.CreateAsync(null,profile,null);
            return environment;
        }
        internal BrowserWindow Open(bool privateMode,string url=null)
        {
            var w=new BrowserWindow(this,privateMode);
            windows.Add(w);w.FormClosed+=delegate
            {
                windows.Remove(w);if(windows.Count==0){Library.Flush();ExitThread();}
            };
            w.Show();if(!String.IsNullOrEmpty(url))w.OpenAddress(url);
            return w;
        }
    }

    internal sealed class BrowserTab
    {
        internal readonly Panel Host=new Panel{Dock=DockStyle.Fill,BackColor=Theme.White};
        internal Panel Chip;internal Button TabButton,CloseButton;
        internal WebView2 Web;
        internal Task<bool> Initialization;
        internal string Title="Новая вкладка", Url="", PendingUrl;
        internal bool Closed, Loading, Failed;
    }

    internal sealed class BrowserWindow : Form
    {
        readonly BrowserContext context;
        readonly bool privateMode;
        readonly List<BrowserTab> tabs=new List<BrowserTab>();
        readonly Panel content=new Panel{Dock=DockStyle.Fill,BackColor=Theme.White};
        readonly FlowLayoutPanel strip=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,WrapContents=false,FlowDirection=FlowDirection.LeftToRight,Padding=new Padding(6,2,0,1),BackColor=Theme.Canvas};
        readonly TextBox address=new TextBox{Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,Font=new Font("Segoe UI",11f),BackColor=Theme.Canvas,ForeColor=Theme.Ink,AccessibleName="Адрес или поисковый запрос"};
        readonly ToolTip tips=new ToolTip{InitialDelay=400,ReshowDelay=100,AutoPopDelay=7000};
        readonly Label status=new Label{Dock=DockStyle.Bottom,Height=23,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(10,0,6,0),ForeColor=Theme.Muted,BackColor=Theme.Canvas,AutoEllipsis=true};
        readonly Button back,forward,reload,star,menuButton;
        readonly ContextMenuStrip menu=new ContextMenuStrip{BackColor=Theme.White,ForeColor=Theme.Ink,ShowImageMargin=false};
        readonly Panel suggestionPanel=new Panel{Visible=false,BorderStyle=BorderStyle.FixedSingle,BackColor=Theme.White,TabStop=false};
        readonly ListBox suggestionList=new ListBox{Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,DrawMode=DrawMode.OwnerDrawFixed,
            IntegralHeight=false,TabStop=false,BackColor=Theme.White,ForeColor=Theme.Ink,AccessibleName="Локальные подсказки сайтов"};
        readonly System.Windows.Forms.Timer suggestionTimer=new System.Windows.Forms.Timer{Interval=85};
        readonly Font suggestionTitleFont=new Font("Segoe UI Semibold",10f);
        readonly Font suggestionUrlFont=new Font("Segoe UI",8.5f);
        TextBox suggestionSource;BrowserTab suggestionTab;string suggestionQuery;
        bool ignoreSuggestionText;
        sealed class DownloadRequest
        {
            internal CoreWebView2DownloadStartingEventArgs Args;
            internal CoreWebView2Deferral Deferral;
            internal bool Done;
        }
        readonly List<DownloadRequest> pendingDownloads=new List<DownloadRequest>();
        BrowserTab active;bool closing,disposing;
        int tabHeight=34;
        string privateEngine;
        internal BrowserWindow(BrowserContext context,bool privateMode)
        {
            this.context=context;this.privateMode=privateMode;privateEngine=context.Library.Engine;
            Font=new Font("Segoe UI",10f);AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            BackColor=Theme.Canvas;ForeColor=Theme.Ink;StartPosition=FormStartPosition.CenterScreen;
            Size=new Size(1200,790);MinimumSize=new Size(710,480);DoubleBuffered=true;
            Text=privateMode?"Horizon · Приватное окно":"Horizon";
            try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
            var tabRow=new Panel{Dock=DockStyle.Top,Height=47,BackColor=Theme.Canvas};
            var add=Theme.Button("+","Новая вкладка",delegate{NewTab(true);});add.Dock=DockStyle.Right;add.AutoSize=false;add.Width=40;add.Font=new Font("Segoe UI",18f);add.BackColor=Theme.Canvas;
            tabRow.Controls.Add(strip);tabRow.Controls.Add(add);tips.SetToolTip(add,"Новая вкладка (Ctrl+T)");
            strip.Resize+=delegate{LayoutTabs();};
            var toolbar=new TableLayoutPanel{Dock=DockStyle.Top,Height=48,ColumnCount=8,RowCount=1,Padding=new Padding(7,5,7,5),BackColor=Theme.White,Margin=new Padding(0)};
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,39));toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,39));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,39));toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,39));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,42));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,42));toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,44));
            toolbar.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            back=Tool("←","Назад (Alt+←)",delegate{SafeCore(c=>{if(c.CanGoBack)c.GoBack();});});
            forward=Tool("→","Вперёд (Alt+→)",delegate{SafeCore(c=>{if(c.CanGoForward)c.GoForward();});});
            reload=Tool("↻","Обновить или остановить (Ctrl+R)",Reload);
            var home=Tool("⌂","Новая стартовая страница",delegate{NewTab(true);});
            toolbar.Controls.Add(back,0,0);toolbar.Controls.Add(forward,1,0);toolbar.Controls.Add(reload,2,0);toolbar.Controls.Add(home,3,0);
            var addressBox=new Panel{Dock=DockStyle.Fill,BackColor=Theme.Canvas,Margin=new Padding(4,2,4,2),Padding=new Padding(10,7,10,4)};
            addressBox.Controls.Add(address);
            address.KeyDown+=delegate(object s,KeyEventArgs e)
            {
                if(HandleSuggestionKey(address,e.KeyData)){e.SuppressKeyPress=true;e.Handled=true;return;}
                if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;e.Handled=true;OpenAddress(address.Text);}
                else if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;UpdateAddress(true);if(active!=null&&active.Web!=null)active.Web.Focus();}
            };
            WireSearch(address,delegate{return active;});
            toolbar.Controls.Add(addressBox,4,0);
            star=Tool("☆","Добавить или убрать закладку (Ctrl+D)",ToggleBookmark);
            var books=Tool("☰","Закладки (Ctrl+Shift+B)",delegate{ShowLibrary(true);});
            menuButton=Tool("⋯","Меню Horizon",delegate{BuildMenu();menu.Show(menuButton,new Point(0,menuButton.Height));});
            toolbar.Controls.Add(star,5,0);toolbar.Controls.Add(books,6,0);toolbar.Controls.Add(menuButton,7,0);
            Controls.Add(content);Controls.Add(status);Controls.Add(toolbar);Controls.Add(tabRow);
            suggestionPanel.Controls.Add(suggestionList);Controls.Add(suggestionPanel);
            suggestionList.DrawItem+=DrawSuggestion;
            suggestionList.MouseDown+=delegate(object sender,MouseEventArgs e)
            {
                if(e.Button!=MouseButtons.Left)return;
                int i=suggestionList.IndexFromPoint(e.Location);
                if(i>=0&&i<suggestionList.Items.Count)CommitSuggestion(i);
            };
            suggestionList.KeyDown+=delegate(object sender,KeyEventArgs e)
            {
                if(suggestionSource!=null&&HandleSuggestionKey(suggestionSource,e.KeyData)){e.SuppressKeyPress=true;e.Handled=true;}
            };
            suggestionTimer.Tick+=delegate{RefreshSuggestions();};
            Deactivate+=delegate{HideSuggestions();};
            Resize+=delegate{HideSuggestions();};
            status.Text=privateMode?"Приватное окно: история Horizon не сохраняется. Скачанные файлы остаются на диске.":"Готово • Ctrl+L — адрес, Ctrl+T — вкладка";
            context.Library.Changed+=LibraryChanged;
            FormClosing+=delegate(object s,FormClosingEventArgs e)
            {
                closing=true;HideSuggestions();
                foreach(var request in pendingDownloads.ToArray())FinishDownload(request,true);
            }; // no queued download can survive a closed confirmation window
            FormClosed+=delegate
            {
                disposing=true;context.Library.Changed-=LibraryChanged;
                foreach(var t in tabs.ToArray())DisposeTab(t);
                tabs.Clear();suggestionTimer.Dispose();suggestionTitleFont.Dispose();suggestionUrlFont.Dispose();tips.Dispose();menu.Dispose();
            };
            Shown+=delegate
            {
                Rectangle area=Screen.FromControl(this).WorkingArea;
                MinimumSize=new Size(Math.Min(MinimumSize.Width,area.Width),Math.Min(MinimumSize.Height,area.Height));
                Size=new Size(Math.Min(Width,area.Width),Math.Min(Height,area.Height));
                Location=new Point(Math.Max(area.Left,Math.Min(Left,area.Right-Width)),Math.Max(area.Top,Math.Min(Top,area.Bottom-Height)));
                tabHeight=ScalePx(34);LayoutTabs();address.Focus();
            };
            NewTab(true);
        }
        int ScalePx(int n){using(var g=CreateGraphics())return Math.Max(1,(int)Math.Round(n*g.DpiX/96f));}
        Button Tool(string glyph,string description,Action action)
        {
            var b=Theme.Button(glyph,description,action);b.AutoSize=false;b.Dock=DockStyle.Fill;b.Margin=new Padding(1);b.Padding=new Padding(0);b.Font=new Font("Segoe UI Symbol",15f);
            tips.SetToolTip(b,description);return b;
        }
        void LibraryChanged()
        {
            if(IsDisposed||closing)return;UpdateStar();
            // A removed bookmark / cleared history invalidates an already visible list;
            // never let obsolete rows be committed.
            if(!privateMode&&suggestionSource!=null)
            {
                var box=suggestionSource;var tab=suggestionTab;string query=suggestionQuery;
                bool retry=ValidSuggestionOwner(true)&&box.Focused;
                HideSuggestions();
                if(retry&&!box.IsDisposed&&active==tab)
                {suggestionSource=box;suggestionTab=tab;suggestionQuery=query;suggestionTimer.Start();}
            }
        }
        void WireSearch(TextBox box,Func<BrowserTab> owner)
        {
            box.TextChanged+=delegate
            {
                if(ignoreSuggestionText||closing||!box.Focused)return;
                BrowserTab tab=owner();if(tab==null||tab.Closed||active!=tab)return;
                string q=box.Text.Trim();
                if(q.Length>=2)context.PrewarmEnvironment();
                // Never use normal history/bookmarks to autocomplete a private window.
                if(privateMode){HideSuggestions();return;}
                HideSuggestions();
                if(q.Length<2||q.Length>256)return;
                suggestionSource=box;suggestionTab=tab;suggestionQuery=q;
                suggestionTimer.Start();
            };
            box.PreviewKeyDown+=delegate(object s,PreviewKeyDownEventArgs e)
            {
                if(e.KeyCode==Keys.Down||e.KeyCode==Keys.Up||e.KeyCode==Keys.Escape)e.IsInputKey=true;
            };
            box.LostFocus+=delegate
            {
                if(suggestionSource!=box||closing||!IsHandleCreated)return;
                try{BeginInvoke(new Action(delegate
                {
                    if(!closing&&suggestionSource==box&&!box.Focused&&!suggestionList.Focused)HideSuggestions();
                }));}catch{}
            };
            box.Disposed+=delegate{if(suggestionSource==box&&!closing)HideSuggestions();};
        }
        bool ValidSuggestionOwner(bool requireFocus)
        {
            return !privateMode&&!closing&&!IsDisposed&&suggestionSource!=null&&!suggestionSource.IsDisposed&&
                suggestionTab!=null&&!suggestionTab.Closed&&active==suggestionTab&&suggestionSource.Text.Trim()==suggestionQuery&&
                (!requireFocus||suggestionSource.Focused||suggestionList.Focused);
        }
        void HideSuggestions()
        {
            suggestionSource=null;suggestionTab=null;suggestionQuery=null;
            if(disposing)return;
            suggestionTimer.Stop();suggestionPanel.Visible=false;
            suggestionList.Items.Clear();
        }
        void RefreshSuggestions()
        {
            suggestionTimer.Stop();
            if(!ValidSuggestionOwner(true)){HideSuggestions();return;}
            var results=context.LocalSuggestions(suggestionQuery,7);
            if(results.Length==0){HideSuggestions();return;}
            int row=ScalePx(44),padding=ScalePx(2);
            Point point=PointToClient(suggestionSource.PointToScreen(new Point(0,suggestionSource.Height+ScalePx(5))));
            int width=Math.Min(Math.Max(suggestionSource.Width,ScalePx(345)),ClientSize.Width-ScalePx(14));
            if(width<=0){HideSuggestions();return;}
            int x=Math.Max(ScalePx(5),Math.Min(point.X,ClientSize.Width-width-ScalePx(5)));
            int below=ClientSize.Height-point.Y-status.Height-ScalePx(5);
            int above=point.Y-suggestionSource.Height-ScalePx(12);
            bool openAbove=below<row*3&&above>below;
            int available=openAbove?above:below;
            int count=Math.Min(results.Length,Math.Max(0,(available-padding)/row));
            if(count<1){HideSuggestions();return;}
            suggestionList.BeginUpdate();
            try
            {
                suggestionList.Items.Clear();suggestionList.ItemHeight=row;
                for(int i=0;i<count;i++)suggestionList.Items.Add(results[i]);
                suggestionList.SelectedIndex=-1; // Enter still submits the typed query by default
            }finally{suggestionList.EndUpdate();}
            int height=count*row+padding;
            int y=openAbove?point.Y-suggestionSource.Height-ScalePx(10)-height:point.Y;
            suggestionPanel.Bounds=new Rectangle(x,Math.Max(0,y),width,height);
            suggestionPanel.Visible=true;suggestionPanel.BringToFront();
        }
        void DrawSuggestion(object sender,DrawItemEventArgs e)
        {
            if(e.Index<0||e.Index>=suggestionList.Items.Count)return;
            var item=suggestionList.Items[e.Index] as SearchSuggestion;if(item==null)return;
            bool selected=(e.State&DrawItemState.Selected)!=0;
            using(var fill=new SolidBrush(selected?Theme.Selected:Theme.White))e.Graphics.FillRectangle(fill,e.Bounds);
            int pad=Math.Max(6,(int)Math.Round(9*e.Graphics.DpiX/96f)),left=e.Bounds.Left+pad;
            int mid=e.Bounds.Top+e.Bounds.Height/2;
            TextRenderer.DrawText(e.Graphics,(item.Bookmark?"★  ":"")+item.Title,suggestionTitleFont,
                new Rectangle(left,e.Bounds.Top+2,Math.Max(1,e.Bounds.Width-2*pad),Math.Max(1,mid-e.Bounds.Top)),Theme.Ink,
                TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(e.Graphics,item.Url,suggestionUrlFont,
                new Rectangle(left,mid,Math.Max(1,e.Bounds.Width-2*pad),Math.Max(1,e.Bounds.Bottom-mid-3)),Theme.Muted,
                TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            if(selected&&(e.State&DrawItemState.Focus)!=0)e.DrawFocusRectangle();
        }
        bool HandleSuggestionKey(TextBox box,Keys key)
        {
            if(box!=suggestionSource||!ValidSuggestionOwner(false))return false;
            if(key==Keys.Escape){HideSuggestions();box.Focus();return true;}
            if(key==Keys.Down||key==Keys.Up)
            {
                if(!suggestionPanel.Visible&&suggestionTimer.Enabled)RefreshSuggestions();
                if(!suggestionPanel.Visible||suggestionList.Items.Count==0)return false;
                int count=suggestionList.Items.Count,i=suggestionList.SelectedIndex;
                if(i<0)i=key==Keys.Down?0:count-1;
                else if(key==Keys.Down)i=Math.Min(count-1,i+1);
                else i=Math.Max(-1,i-1);
                suggestionList.SelectedIndex=i;return true;
            }
            if(key==Keys.Enter&&suggestionPanel.Visible&&suggestionList.SelectedIndex>=0)
            {CommitSuggestion(suggestionList.SelectedIndex);return true;}
            return false;
        }
        void CommitSuggestion(int index)
        {
            if(!suggestionPanel.Visible||!ValidSuggestionOwner(false)||index<0||index>=suggestionList.Items.Count){HideSuggestions();return;}
            var item=suggestionList.Items[index] as SearchSuggestion;var tab=suggestionTab;
            HideSuggestions();
            // Commit only a specific, deliberately chosen item, in the same active tab.
            if(item!=null&&tab!=null&&!tab.Closed&&active==tab&&AddressResolver.IsStorableWeb(item.Url))
                Navigate(tab,item.Url);
        }
        BrowserTab NewTab(bool select)
        {
            if(closing||tabs.Count>=50){SetStatus("Достигнут предел 50 вкладок.");return null;}
            var t=new BrowserTab();
            t.Chip=new Panel{Width=160,Height=tabHeight,BackColor=Theme.Canvas,Margin=new Padding(2,1,2,1)};
            t.TabButton=Theme.Button(t.Title,"Вкладка: "+t.Title,delegate{SelectTab(t);});
            t.TabButton.AutoSize=false;t.TabButton.Dock=DockStyle.Fill;t.TabButton.TextAlign=ContentAlignment.MiddleLeft;t.TabButton.Padding=new Padding(9,0,3,0);t.TabButton.AutoEllipsis=true;
            t.CloseButton=Theme.Button("×","Закрыть вкладку",delegate{CloseTab(t);});t.CloseButton.AutoSize=false;t.CloseButton.Dock=DockStyle.Right;t.CloseButton.Width=ScalePx(28);t.CloseButton.Padding=new Padding(0);
            t.TabButton.MouseUp+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Middle)CloseTab(t);};
            t.Chip.Controls.Add(t.TabButton);t.Chip.Controls.Add(t.CloseButton);
            strip.Controls.Add(t.Chip);tabs.Add(t);
            t.Host.Visible=false;content.Controls.Add(t.Host);
            ShowHome(t);
            LayoutTabs();if(select)SelectTab(t);
            return t;
        }
        void LayoutTabs()
        {
            if(tabs.Count==0||disposing)return;
            int min=ScalePx(106), max=ScalePx(196), margin=ScalePx(4);
            int available=Math.Max(1,strip.ClientSize.Width-strip.Padding.Horizontal);
            int width=Math.Max(min,Math.Min(max,available/tabs.Count-margin));
            strip.SuspendLayout();
            try{foreach(var t in tabs){if(t.Chip.Width!=width)t.Chip.Width=width;t.Chip.Height=tabHeight;}}
            finally{strip.ResumeLayout();}
        }
        void SelectTab(BrowserTab t)
        {
            if(t==null||t.Closed||closing)return;
            HideSuggestions();
            if(active!=null&&active!=t){active.Host.Visible=false;Theme.Select(active.TabButton,false);Theme.Select(active.CloseButton,false);}
            active=t;t.Host.Visible=true;t.Host.BringToFront();Theme.Select(t.TabButton,true);Theme.Select(t.CloseButton,true);
            strip.ScrollControlIntoView(t.Chip);UpdateTitle(t);UpdateAddress(true);UpdateButtons();
            if(t.Web!=null&&t.Web.CoreWebView2!=null)t.Web.Focus();else address.Focus();
        }
        void DisposeTab(BrowserTab t)
        {
            if(t.Closed)return;t.Closed=true;
            if(t.Web!=null){try{t.Web.Dispose();}catch{}t.Web=null;}
            t.Host.Dispose();t.Chip.Dispose();
        }
        void CloseTab(BrowserTab t)
        {
            if(t==null||t.Closed)return;
            int index=tabs.IndexOf(t);if(index<0)return;
            bool was=t==active;tabs.RemoveAt(index);if(was){HideSuggestions();active=null;}
            DisposeTab(t);
            if(tabs.Count==0){NewTab(true);return;}
            if(was)SelectTab(tabs[Math.Min(index,tabs.Count-1)]);
            LayoutTabs();UpdateButtons();
        }
        void ClearHost(BrowserTab t){while(t.Host.Controls.Count>0){var c=t.Host.Controls[0];t.Host.Controls.RemoveAt(0);c.Dispose();}}
        void ShowHome(BrowserTab t)
        {
            ClearHost(t);
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,BackColor=Theme.White,Padding=new Padding(16)};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,34));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,65));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Percent,66));
            var label=new Label{Text=privateMode?"Приватное окно":"Horizon",Dock=DockStyle.Fill,AutoSize=true,TextAlign=ContentAlignment.MiddleCenter,Font=new Font("Segoe UI Semibold",31f),ForeColor=Theme.Ink,Margin=new Padding(2,5,2,14)};
            layout.Controls.Add(label,0,1);
            var searchRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};
            searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,18));searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,64));searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,18));
            var input=new TextBox{Dock=DockStyle.Fill,Font=new Font("Segoe UI",13f),BorderStyle=BorderStyle.FixedSingle,AccessibleName="Введите адрес или запрос",Margin=new Padding(4,10,4,5)};
            input.KeyDown+=delegate(object sender,KeyEventArgs e)
            {
                if(HandleSuggestionKey(input,e.KeyData)){e.SuppressKeyPress=true;e.Handled=true;return;}
                if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;if(active==t)OpenAddress(input.Text);}
            };
            WireSearch(input,delegate{return t;});
            searchRow.Controls.Add(input,1,0);layout.Controls.Add(searchRow,0,2);
            var note=new Label{Text=privateMode?"История Horizon не записывается. Сайты, сеть и сохранённые файлы не становятся анонимными.":"Введите адрес или запрос. Enter — поиск, ↓ — локальные подсказки.",
                Dock=DockStyle.Fill,AutoSize=true,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Theme.Muted,Margin=new Padding(12,4,12,4)};
            layout.Controls.Add(note,0,3);t.Host.Controls.Add(layout);
        }
        void ShowError(BrowserTab t,string message)
        {
            if(t.Closed||closing)return;
            ClearHost(t);t.Web=null;t.Failed=true;t.Loading=false;
            var box=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,BackColor=Theme.White,Padding=new Padding(24)};
            box.RowStyles.Add(new RowStyle(SizeType.Percent,40));box.RowStyles.Add(new RowStyle(SizeType.AutoSize));box.RowStyles.Add(new RowStyle(SizeType.Absolute,44));box.RowStyles.Add(new RowStyle(SizeType.Percent,60));
            var label=new Label{Text=message,Dock=DockStyle.Fill,AutoSize=true,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Theme.Ink,Margin=new Padding(10)};
            var button=Theme.Button("Повторить","Повторить загрузку",delegate{if(active==t)Reload();});button.Anchor=AnchorStyles.None;
            box.Controls.Add(label,0,1);box.Controls.Add(button,0,2);t.Host.Controls.Add(box);
            if(active==t){SetStatus("Ошибка запуска страницы.");UpdateButtons();}
        }
        async Task<bool> CreateWeb(BrowserTab t)
        {
            try
            {
                var env=await context.EnvironmentAsync();
                if(t.Closed||closing)return false;
                ClearHost(t);
                t.Web=new WebView2{Dock=DockStyle.Fill,DefaultBackgroundColor=Theme.White};t.Host.Controls.Add(t.Web);
                var options=env.CreateCoreWebView2ControllerOptions();
                options.ProfileName=privateMode?"HorizonPrivate":"Default";
                options.IsInPrivateModeEnabled=privateMode;
                await t.Web.EnsureCoreWebView2Async(env,options);
                if(t.Closed||closing||t.Web==null)return false;
                var core=t.Web.CoreWebView2;
                if(core==null||core.Profile.IsInPrivateModeEnabled!=privateMode)
                    throw new InvalidOperationException("Не удалось подтвердить режим профиля.");
                Hook(t,core);
                t.Failed=false;return true;
            }
            catch(Exception ex)
            {
                if(!t.Closed&&!closing)ShowError(t,"Не удалось запустить WebView2. Проверьте наличие Microsoft Edge WebView2 Runtime и повторите попытку.\n"+ex.Message);
                return false;
            }
        }
        Task<bool> EnsureWeb(BrowserTab t)
        {
            if(t.Web!=null&&t.Web.CoreWebView2!=null&&!t.Failed)return Task.FromResult(true);
            if(t.Initialization!=null&&!t.Initialization.IsCompleted)return t.Initialization;
            t.Initialization=CreateWeb(t);return t.Initialization;
        }
        internal void OpenAddress(string value)
        {
            HideSuggestions();
            string uri;
            try{uri=AddressResolver.Resolve(value,privateMode?privateEngine:context.Library.Engine);}
            catch(Exception ex){SetStatus(ex.Message);return;}
            if(String.IsNullOrEmpty(uri)||active==null)return;
            Navigate(active,uri);
        }
        async void Navigate(BrowserTab t,string uri)
        {
            if(t==null||t.Closed||closing)return;
            if(active==t)HideSuggestions();
            t.PendingUrl=uri;t.Url=uri;t.Loading=true;
            if(active==t){UpdateAddress(true);UpdateButtons();SetStatus("Открываем "+uri);}
            if(!await EnsureWeb(t)||t.Closed||closing||t.PendingUrl!=uri)return;
            t.PendingUrl=null;
            try{t.Web.CoreWebView2.Navigate(uri);}
            catch(Exception ex){ShowError(t,"Не удалось открыть страницу.\n"+ex.Message);}
        }
        void Hook(BrowserTab tab,CoreWebView2 core)
        {
            // WebView2's certificate, sandbox, permission and external protocol defaults remain intact.
            // Do not expose host objects or enable unusual runtime flags.
            core.NavigationStarting+=delegate(object s,CoreWebView2NavigationStartingEventArgs e)
            {
                if(tab.Closed||closing)return;tab.Loading=true;tab.Url=e.Uri;
                if(active==tab){UpdateAddress(false);UpdateButtons();SetStatus("Загрузка…");}
            };
            core.SourceChanged+=delegate(object s,CoreWebView2SourceChangedEventArgs e)
            {
                if(tab.Closed||closing)return;tab.Url=core.Source;
                if(!privateMode&&!e.IsNewDocument&&AddressResolver.IsWeb(tab.Url))context.Library.Visit(tab.Url,tab.Title,false);
                if(active==tab){UpdateAddress(false);UpdateButtons();}
            };
            core.DocumentTitleChanged+=delegate
            {
                if(tab.Closed||closing)return;
                tab.Title=String.IsNullOrWhiteSpace(core.DocumentTitle)?"Вкладка":core.DocumentTitle;
                if(!privateMode&&!tab.Loading)context.Library.Visit(tab.Url,tab.Title,true);
                UpdateTitle(tab);
            };
            core.HistoryChanged+=delegate{if(active==tab&&!tab.Closed&&!closing)UpdateButtons();};
            core.NavigationCompleted+=delegate(object s,CoreWebView2NavigationCompletedEventArgs e)
            {
                if(tab.Closed||closing)return;tab.Loading=false;tab.Url=core.Source;
                if(e.IsSuccess&&!privateMode)context.Library.Visit(tab.Url,tab.Title,false);
                if(active==tab){UpdateAddress(false);UpdateButtons();SetStatus(e.IsSuccess?"Готово":"Ошибка загрузки: "+e.WebErrorStatus);}
            };
            core.NewWindowRequested+=async delegate(object s,CoreWebView2NewWindowRequestedEventArgs e)
            {
                // A user-initiated popup gets a same-profile tab; unsolicited popups are blocked.
                e.Handled=true;
                if(tab.Closed||closing||!e.IsUserInitiated){SetStatus("Всплывающее окно заблокировано.");return;}
                var deferral=e.GetDeferral();
                try
                {
                    var child=NewTab(true);
                    if(child!=null&&await EnsureWeb(child)&&!child.Closed&&!closing)e.NewWindow=child.Web.CoreWebView2;
                }
                catch(Exception ex){if(!closing)SetStatus("Не удалось открыть вкладку: "+ex.Message);}
                finally{deferral.Complete();}
            };
            core.DownloadStarting+=delegate(object s,CoreWebView2DownloadStartingEventArgs e)
            {
                var request=new DownloadRequest{Args=e,Deferral=e.GetDeferral()};
                pendingDownloads.Add(request);
                try
                {
                    // Post the modal file chooser outside the WebView2 event callback.
                    BeginInvoke(new Action(delegate{ConfirmDownload(request);}));
                }
                catch{FinishDownload(request,true);}
            };
            core.ProcessFailed+=delegate(object s,CoreWebView2ProcessFailedEventArgs e)
            {
                if(tab.Closed||closing)return;
                if(e.ProcessFailedKind==CoreWebView2ProcessFailedKind.BrowserProcessExited||e.ProcessFailedKind==CoreWebView2ProcessFailedKind.RenderProcessExited)
                {
                    tab.Failed=true;tab.Loading=false;
                    if(active==tab){SetStatus("Процесс страницы завершился. Нажмите «Обновить».");UpdateButtons();}
                }
            };
            tab.Web.KeyDown+=delegate(object s,KeyEventArgs e)
            {
                Action command=Shortcut(e.KeyData);
                if(command!=null){e.Handled=true;e.SuppressKeyPress=true;try{BeginInvoke(command);}catch{}}
            };
        }
        void FinishDownload(DownloadRequest request,bool cancel)
        {
            if(request.Done)return;request.Done=true;pendingDownloads.Remove(request);
            if(cancel)try{request.Args.Cancel=true;}catch{}
            try{request.Deferral.Complete();}catch{}
        }
        void ConfirmDownload(DownloadRequest request)
        {
            if(request.Done)return;
            var e=request.Args;
            bool accepted=false;
            try
            {
                if(closing||IsDisposed)return;
                string file;try{file=Path.GetFileName(e.ResultFilePath);}catch{file="download";}
                if(String.IsNullOrEmpty(file))file="download";
                using(var dialog=new SaveFileDialog{Title="Сохранить скачиваемый файл",FileName=file,Filter="Все файлы (*.*)|*.*",AddExtension=false,OverwritePrompt=true,CheckPathExists=true})
                {
                    string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
                    if(Directory.Exists(folder))dialog.InitialDirectory=folder;
                    if(dialog.ShowDialog(this)!=DialogResult.OK||request.Done||closing)return;
                    e.ResultFilePath=dialog.FileName;
                    // The native download flyout remains enabled, including progress and cancel.
                    e.Handled=false;accepted=true;
                    SetStatus("Скачивание: "+Path.GetFileName(dialog.FileName));
                }
            }
            catch{}
            finally{FinishDownload(request,!accepted);}
        }
        void SetStatus(string s){if(!closing&&!IsDisposed)status.Text=s;}
        void UpdateTitle(BrowserTab t)
        {
            if(t==null||t.Closed)return;
            string title=t.Title??"Вкладка";if(title.Length>140)title=title.Substring(0,140)+"…";
            t.TabButton.Text=title;t.TabButton.AccessibleName="Вкладка: "+title;tips.SetToolTip(t.TabButton,title);
            if(active==t)Text="Horizon"+(privateMode?" · Приватное окно":"")+" — "+title;
        }
        void UpdateAddress(bool force)
        {
            if(active==null)return;
            if(force||!address.Focused)
            {
                if(suggestionSource==address)HideSuggestions();
                ignoreSuggestionText=true;
                try{address.Text=active.Url=="about:blank"?"":active.Url??"";}
                finally{ignoreSuggestionText=false;}
            }
        }
        void UpdateStar()
        {
            bool available=active!=null&&!privateMode&&AddressResolver.IsStorableWeb(active.Url);
            star.Enabled=available;star.Text=available&&context.Library.Contains(active.Url)?"★":"☆";
        }
        void UpdateButtons()
        {
            var t=active;CoreWebView2 c=null;
            if(t!=null&&t.Web!=null&&!t.Failed)try{c=t.Web.CoreWebView2;}catch{}
            try{back.Enabled=c!=null&&c.CanGoBack;forward.Enabled=c!=null&&c.CanGoForward;}catch{back.Enabled=forward.Enabled=false;}
            reload.Enabled=t!=null&&(c!=null||t.Loading||t.Failed||!String.IsNullOrEmpty(t.Url));
            reload.Text=t!=null&&t.Loading?"×":"↻";
            UpdateStar();
        }
        void SafeCore(Action<CoreWebView2> command)
        {
            var t=active;if(t==null||t.Web==null||t.Failed)return;
            try{var c=t.Web.CoreWebView2;if(c!=null)command(c);}catch(Exception ex){SetStatus("Действие недоступно: "+ex.Message);}
        }
        void Reload()
        {
            var t=active;if(t==null)return;
            if(t.Failed){t.Failed=false;if(t.Web!=null){t.Web.Dispose();t.Web=null;}t.Initialization=null;string url=t.PendingUrl??t.Url;if(!String.IsNullOrEmpty(url))Navigate(t,url);else ShowHome(t);return;}
            if(t.Loading&&(t.Initialization!=null&&!t.Initialization.IsCompleted||t.Web==null||t.Web.CoreWebView2==null))
            {t.PendingUrl=null;t.Loading=false;UpdateButtons();SetStatus("Загрузка остановлена.");return;}
            if(t.Web!=null)
            {
                if(t.Loading){t.PendingUrl=null;SafeCore(c=>c.Stop());t.Loading=false;UpdateButtons();}
                else SafeCore(c=>c.Reload());
            }
            else if(!String.IsNullOrEmpty(t.Url))Navigate(t,t.Url);
        }
        void ToggleBookmark()
        {
            if(active==null||privateMode||!AddressResolver.IsStorableWeb(active.Url))return;
            context.Library.ToggleBookmark(active.Url,active.Title);UpdateStar();
        }
        void ShowLibrary(bool bookmark)
        {
            if(privateMode&&!bookmark){SetStatus("История в приватном окне не сохраняется.");return;}
            using(var dialog=new LibraryWindow(context.Library,bookmark,privateMode))
            {
                if(dialog.ShowDialog(this)==DialogResult.OK&&!String.IsNullOrEmpty(dialog.Chosen))
                    Navigate(active,dialog.Chosen);
            }
        }
        void BuildMenu()
        {
            while(menu.Items.Count>0){var old=menu.Items[0];menu.Items.RemoveAt(0);old.Dispose();}
            menu.Items.Add("Новая вкладка   Ctrl+T",null,delegate{NewTab(true);});
            menu.Items.Add("Новое окно   Ctrl+N",null,delegate{context.Open(false);});
            menu.Items.Add("Приватное окно   Ctrl+Shift+N",null,delegate{context.Open(true);});
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Закладки",null,delegate{ShowLibrary(true);});
            var historyItem=menu.Items.Add("История   Ctrl+H",null,delegate{ShowLibrary(false);});historyItem.Enabled=!privateMode;
            menu.Items.Add("Загрузки",null,delegate{SafeCore(c=>c.OpenDefaultDownloadDialog());});
            menu.Items.Add(new ToolStripSeparator());
            var search=new ToolStripMenuItem("Поисковая система");
            foreach(string name in new[]{"Яндекс","Google","DuckDuckGo"})
            {
                string engine=name;var item=new ToolStripMenuItem(engine){Checked=(privateMode?privateEngine:context.Library.Engine)==engine};
                item.Click+=delegate{if(privateMode)privateEngine=engine;else context.Library.SetEngine(engine);};
                search.DropDownItems.Add(item);
            }
            menu.Items.Add(search);
            menu.Items.Add("О браузере",null,delegate{MessageBox.Show(this,"Horizon\nДвижок Microsoft Edge WebView2 (Chromium).\nЗакладки и история хранятся локально. Приватный режим использует отдельный профиль.", "Horizon",MessageBoxButtons.OK,MessageBoxIcon.Information);});
        }
        Action Shortcut(Keys keys)
        {
            Keys code=keys&Keys.KeyCode;bool ctrl=(keys&Keys.Control)!=0,shift=(keys&Keys.Shift)!=0,alt=(keys&Keys.Alt)!=0;
            if(alt&&!ctrl){if(code==Keys.Left)return delegate{SafeCore(c=>{if(c.CanGoBack)c.GoBack();});};if(code==Keys.Right)return delegate{SafeCore(c=>{if(c.CanGoForward)c.GoForward();});};}
            if(code==Keys.F5&&!ctrl&&!alt)return Reload;
            if(!ctrl||alt)return null;
            if(code==Keys.T&&!shift)return delegate{NewTab(true);};
            if(code==Keys.W&&!shift)return delegate{CloseTab(active);};
            if(code==Keys.L&&!shift)return delegate{address.Focus();address.SelectAll();};
            if(code==Keys.R&&!shift)return Reload;
            if(code==Keys.D&&!shift)return ToggleBookmark;
            if(code==Keys.H&&!shift)return delegate{ShowLibrary(false);};
            if(code==Keys.B&&shift)return delegate{ShowLibrary(true);};
            if(code==Keys.N)return delegate{context.Open(shift);};
            if(code==Keys.Tab)return delegate{if(tabs.Count>0){int i=tabs.IndexOf(active);SelectTab(tabs[(i+(shift?tabs.Count-1:1))%tabs.Count]);}};
            if(!shift&&code>=Keys.D1&&code<=Keys.D9)return delegate{int i=code==Keys.D9?tabs.Count-1:(int)code-(int)Keys.D1;if(i>=0&&i<tabs.Count)SelectTab(tabs[i]);};
            return null;
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
        {
            if(suggestionSource!=null&&(suggestionSource.Focused||suggestionList.Focused)&&HandleSuggestionKey(suggestionSource,keyData))return true;
            var action=Shortcut(keyData);if(action!=null){action();return true;}return base.ProcessCmdKey(ref msg,keyData);
        }
    }

    internal sealed class LibraryWindow:Form
    {
        readonly LocalLibrary library;readonly bool bookmarks,readOnly;
        readonly ListView list=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,BorderStyle=BorderStyle.None};
        readonly TextBox query=new TextBox{Width=245,AccessibleName="Поиск"};
        internal string Chosen;
        internal LibraryWindow(LocalLibrary library,bool bookmarks,bool privateMode)
        {
            this.library=library;this.bookmarks=bookmarks;readOnly=privateMode;
            Font=new Font("Segoe UI",10f);AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            Size=new Size(840,510);MinimumSize=new Size(500,320);StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
            Text=bookmarks?"Закладки · Horizon":"История · Horizon";BackColor=Theme.Canvas;ForeColor=Theme.Ink;
            var tools=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,Padding=new Padding(9),BackColor=Theme.White,WrapContents=true};
            tools.Controls.Add(query);query.Margin=new Padding(3,6,5,3);
            tools.Controls.Add(Theme.Button("Открыть","Открыть выбранную страницу",Open));
            if(bookmarks&&!readOnly)tools.Controls.Add(Theme.Button("Удалить","Удалить закладку",delegate{var e=Selected();if(e!=null){library.RemoveBookmark(e.Url);RefreshList();}}));
            if(!bookmarks)tools.Controls.Add(Theme.Button("Очистить историю","Очистить локальную историю Horizon",delegate
            {
                if(MessageBox.Show(this,"Удалить локальную историю Horizon? Закладки сохранятся. Данные сайтов, cookies и журнал движка WebView2 не затрагиваются.","Очистка истории",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
                {library.ClearHistory();RefreshList();}
            }));
            list.BackColor=Theme.White;list.ForeColor=Theme.Ink;list.Columns.Add("Название",235);list.Columns.Add("Адрес",350);if(!bookmarks)list.Columns.Add("Посещение",145);
            list.DoubleClick+=delegate{Open();};list.KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Enter){Open();e.SuppressKeyPress=true;}};
            list.Resize+=delegate{int w=Math.Max(100,list.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-5);list.Columns[0].Width=Math.Max(120,w*35/100);list.Columns[1].Width=Math.Max(140,w*(bookmarks?65:45)/100);if(!bookmarks)list.Columns[2].Width=Math.Max(110,w*20/100);};
            query.TextChanged+=delegate{RefreshList();};
            Controls.Add(list);Controls.Add(tools);RefreshList();
        }
        LibraryEntry Selected(){return list.SelectedItems.Count==0?null:list.SelectedItems[0].Tag as LibraryEntry;}
        void Open(){var entry=Selected();if(entry==null)return;Chosen=entry.Url;DialogResult=DialogResult.OK;Close();}
        void RefreshList()
        {
            string q=query.Text.Trim();list.BeginUpdate();
            try
            {
                list.Items.Clear();
                foreach(var e in library.List(bookmarks))
                {
                    if(q.Length>0&&e.Title.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)<0&&e.Url.IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)continue;
                    string[] fields=bookmarks?new[]{e.Title,e.Url}:new[]{e.Title,e.Url,new DateTime(e.Tick,DateTimeKind.Utc).ToLocalTime().ToString("g")};
                    var item=new ListViewItem(fields){Tag=e};list.Items.Add(item);
                }
            }finally{list.EndUpdate();}
        }
    }

    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            string data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Horizon");
            string user;
            using(var identity=WindowsIdentity.GetCurrent())user=identity.User==null?Environment.UserName:identity.User.Value;
            using(var mutex=new Mutex(false,@"Local\Horizon.Browser."+user))
            {
                bool owns=false;
                try
                {
                    try{owns=mutex.WaitOne(0);}catch(AbandonedMutexException){owns=true;}
                    if(!owns)
                    {
                        MessageBox.Show("Horizon уже открыт. Используйте Ctrl+N для нового окна или Ctrl+T для новой вкладки.", "Horizon",MessageBoxButtons.OK,MessageBoxIcon.Information);
                        return;
                    }
                    var app=new BrowserContext(data);
                    string url=args.Length>0&&AddressResolver.IsWeb(args[0])?args[0]:null;
                    app.Open(false,url);
                    Application.Run(app);
                }
                finally{if(owns)mutex.ReleaseMutex();}
            }
        }
    }
}
