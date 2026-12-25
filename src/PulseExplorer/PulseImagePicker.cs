using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PulseExplorer
{
    // The application-native image chooser. It only returns a path; actual
    // content validation and safe decoding happen in FolderIcons.SetCustom.
    public sealed class PulseImagePicker : Form
    {
        static readonly Color Canvas=Color.FromArgb(245,248,252), Surface=Color.White,
            Ink=Color.FromArgb(24,36,53), Muted=Color.FromArgb(100,112,132),
            Accent=Color.FromArgb(35,105,207), SoftBlue=Color.FromArgb(231,240,253),
            Line=Color.FromArgb(220,229,241);
        static readonly HashSet<string> Formats=new HashSet<string>(
            new[]{".png",".ico",".jpg",".jpeg"},StringComparer.OrdinalIgnoreCase);
        readonly TextBox address=new TextBox(), search=new TextBox();
        readonly ListBox places=new ListBox();
        readonly ListView files=new ListView();
        readonly ComboBox types=new ComboBox();
        readonly Label status=new Label(), empty=new Label(), selection=new Label();
        readonly System.Windows.Forms.Timer searchTimer=new System.Windows.Forms.Timer();
        readonly Button back,up,choose,cancel;
        readonly ImageList images=new ImageList();
        readonly List<Bitmap> ownedIcons=new List<Bitmap>();
        readonly Stack<string> history=new Stack<string>();
        readonly Dictionary<int,ListViewItem> rowCache=new Dictionary<int,ListViewItem>();
        readonly Queue<int> rowOrder=new Queue<int>();
        int placesUiQueued,sortedColumn; bool sortedAscending,snapshotSorted;
        readonly string initial;
        List<FileEntry> all=new List<FileEntry>(), shown=new List<FileEntry>();
        CancellationTokenSource scanJob,filterJob;
        int scanSerial,filterSerial,sortColumn;
        bool ascending=true,loading,folderReady,closed,changingPlaces,syncingSearch;
        string folder;
        bool filtering;
        public string SelectedPath {get; private set;}

        public PulseImagePicker(string startFolder=null)
        {
            initial=startFolder;
            SuspendLayout();
            Text="Выбор изображения";
            AccessibleName="Выбор изображения для значка папки";
            AutoScaleDimensions=new SizeF(96,96); AutoScaleMode=AutoScaleMode.Dpi;
            Font=new Font("Segoe UI",10f);
            StartPosition=FormStartPosition.CenterParent;
            Size=new Size(940,610); MinimumSize=new Size(640,420);
            ShowInTaskbar=false; MaximizeBox=true; MinimizeBox=false;
            BackColor=Canvas; KeyPreview=true; DoubleBuffered=true;

            var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(12),Margin=new Padding(0),BackColor=Canvas};
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute,47));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute,58));
            var title=new Label{Dock=DockStyle.Fill,Text="Выберите изображение",TextAlign=ContentAlignment.MiddleLeft,ForeColor=Ink,Font=new Font("Segoe UI Semibold",16f),Margin=new Padding(4,0,0,2)};
            shell.Controls.Add(title,0,0);

            var nav=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=5,RowCount=1,BackColor=Surface,Padding=new Padding(6,5,6,5),Margin=new Padding(0,0,0,8)};
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,39));
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,39));
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,39));
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,67));
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33));
            back=MakeButton("←","Назад",delegate {Back();},false);
            up=MakeButton("↑","На уровень выше",delegate {Up();},false);
            var refresh=MakeButton("⟳","Обновить папку",delegate {if(folder!=null)Navigate(folder,false);},false);
            nav.Controls.Add(back,0,0);nav.Controls.Add(up,1,0);nav.Controls.Add(refresh,2,0);
            nav.Controls.Add(InputFrame(address,"Путь",35),3,0);
            nav.Controls.Add(InputFrame(search,"Поиск",49),4,0);
            shell.Controls.Add(nav,0,1);
            address.KeyDown+=delegate(object s,KeyEventArgs e){
                if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Navigate(address.Text,true);}
            };
            searchTimer.Interval=180;
            searchTimer.Tick+=delegate {searchTimer.Stop(); ApplyFilter();};
            search.TextChanged+=delegate {
                if(syncingSearch)return;
                Cancel(ref filterJob);++filterSerial;
                if(folderReady&&!loading){filtering=true;UpdateCommands();}
                searchTimer.Stop();searchTimer.Start();
            };
            search.KeyDown+=delegate(object s,KeyEventArgs e){
                if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;searchTimer.Stop();ApplyFilter();}
            };

            var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0),BackColor=Canvas};
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,220));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            places.Dock=DockStyle.Fill;places.Margin=new Padding(0,0,10,0);
            places.BackColor=Surface;places.ForeColor=Ink;places.BorderStyle=BorderStyle.None;
            places.DrawMode=DrawMode.OwnerDrawFixed;places.ItemHeight=31;places.IntegralHeight=false;
            places.FormattingEnabled=true;places.AccessibleName="Диски, системные и закреплённые папки";
            places.Format+=delegate(object s,ListControlConvertEventArgs e){var p=e.ListItem as PlaceEntry;if(p!=null)e.Value=p.Title;};
            places.DrawItem+=DrawPlace;
            places.MouseClick+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left&&places.IndexFromPoint(e.Location)>=0)OpenPlace();};
            places.KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Enter){OpenPlace();e.SuppressKeyPress=true;}};
            body.Controls.Add(places,0,0);

            var content=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=new Padding(0),BackColor=Surface};
            content.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
            content.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute,29));
            var header=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Padding=new Padding(10,4,9,2),Margin=new Padding(0),BackColor=Surface};
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,170));
            status.Dock=DockStyle.Fill;status.AutoEllipsis=true;status.ForeColor=Muted;status.TextAlign=ContentAlignment.MiddleLeft;
            types.Dock=DockStyle.Fill;types.Margin=new Padding(4,3,0,0);types.DropDownStyle=ComboBoxStyle.DropDownList;types.FlatStyle=FlatStyle.Flat;
            types.AccessibleName="Тип изображения";
            types.Items.AddRange(new object[]{"Все изображения","PNG (.png)","ICO (.ico)","JPEG (.jpg, .jpeg)"});
            types.SelectedIndex=0;types.SelectedIndexChanged+=delegate {ApplyFilter();};
            header.Controls.Add(status,0,0);header.Controls.Add(types,1,0);content.Controls.Add(header,0,0);

            BuildImages();
            files.Dock=DockStyle.Fill;files.View=View.Details;files.VirtualMode=true;files.FullRowSelect=true;
            files.MultiSelect=false;files.HideSelection=false;files.BorderStyle=BorderStyle.None;
            files.BackColor=Surface;files.ForeColor=Ink;files.SmallImageList=images;
            files.AccessibleName="Папки и изображения";files.HeaderStyle=ColumnHeaderStyle.Clickable;
            try{typeof(ListView).GetProperty("DoubleBuffered",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(files,true,null);}catch{}
            files.Columns.Add("Имя",300);files.Columns.Add("Тип",105);files.Columns.Add("Размер",100,HorizontalAlignment.Right);files.Columns.Add("Изменён",135);
            files.RetrieveVirtualItem+=Retrieve;
            files.ColumnClick+=delegate(object s,ColumnClickEventArgs e){
                if(sortColumn==e.Column)ascending=!ascending;else{sortColumn=e.Column;ascending=true;}
                ApplyFilter();
            };
            files.SizeChanged+=delegate {FitColumns();};
            files.SelectedIndexChanged+=delegate {UpdateSelection();};
            files.DoubleClick+=delegate {OpenEntry();};
            files.KeyDown+=delegate(object s,KeyEventArgs e){
                if(e.KeyCode==Keys.Enter){OpenEntry();e.SuppressKeyPress=true;}
            };
            var listHost=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),BackColor=Surface};
            empty.Dock=DockStyle.Fill;empty.TextAlign=ContentAlignment.MiddleCenter;empty.ForeColor=Muted;empty.BackColor=Surface;empty.Visible=false;
            listHost.Controls.Add(files);listHost.Controls.Add(empty);empty.BringToFront();
            content.Controls.Add(listHost,0,1);
            selection.Dock=DockStyle.Fill;selection.Margin=new Padding(10,0,8,0);selection.AutoEllipsis=true;
            selection.ForeColor=Muted;selection.TextAlign=ContentAlignment.MiddleLeft;content.Controls.Add(selection,0,2);
            body.Controls.Add(content,1,0);shell.Controls.Add(body,0,2);

            var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Padding=new Padding(3,9,1,4),Margin=new Padding(0),BackColor=Canvas};
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,125));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,105));
            var hint=new Label{Text="PNG, ICO, JPG, JPEG  ·  до 10 МБ",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Muted,AutoEllipsis=true};
            choose=MakeButton("Выбрать","Выбрать изображение",OpenEntry,true);
            choose.Enabled=false;
            cancel=MakeButton("Отмена","Закрыть без выбора",delegate {DialogResult=DialogResult.Cancel;Close();},false);
            cancel.DialogResult=DialogResult.Cancel;
            footer.Controls.Add(hint,0,0);footer.Controls.Add(choose,1,0);footer.Controls.Add(cancel,2,0);
            shell.Controls.Add(footer,0,3);Controls.Add(shell);
            CancelButton=cancel;
            // The list handles Enter directly; no default button intercepts
            // the address/search text boxes.
            KeyDown+=KeysHandler;
            Load+=delegate {
                Rectangle r=Screen.FromControl(this).WorkingArea;
                int w=Math.Max(320,r.Width-20),h=Math.Max(240,r.Height-25);
                MinimumSize=new Size(Math.Min(MinimumSize.Width,w),Math.Min(MinimumSize.Height,h));
                Size=new Size(Math.Min(Width,w),Math.Min(Height,h));
            };
            Shown+=delegate {
                KnownPlaces.PlacesChanged+=PlacesChanged;
                FillPlaces(); KnownPlaces.RequestRefresh();
                string target=String.IsNullOrWhiteSpace(initial)?Environment.GetFolderPath(Environment.SpecialFolder.UserProfile,Environment.SpecialFolderOption.DoNotVerify):initial;
                if(String.IsNullOrWhiteSpace(target))target=AppDomain.CurrentDomain.BaseDirectory;
                Navigate(target,false);address.Focus();
            };
            FormClosed+=delegate {
                closed=true;KnownPlaces.PlacesChanged-=PlacesChanged;
                Cancel(ref scanJob);Cancel(ref filterJob);searchTimer.Stop();searchTimer.Dispose();
                files.SmallImageList=null;images.Dispose();foreach(Bitmap icon in ownedIcons)icon.Dispose();ownedIcons.Clear();
                // Explicitly owned custom fonts (the controls do not own them).
                title.Font.Dispose();Font.Dispose();
            };
            ResumeLayout(true);
            UpdateCommands();
        }

        static Button MakeButton(string text,string name,Action click,bool primary)
        {
            var b=new Button{Text=text,AccessibleName=name,Dock=DockStyle.Fill,Margin=new Padding(2,1,2,1),
                FlatStyle=FlatStyle.Flat,UseVisualStyleBackColor=false,Cursor=Cursors.Hand,
                BackColor=primary?Accent:Surface,ForeColor=primary?Color.White:Ink};
            b.FlatAppearance.BorderColor=Line;b.FlatAppearance.BorderSize=primary?0:1;
            b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(28,89,179):SoftBlue;
            b.Click+=delegate {click();};return b;
        }
        static Control InputFrame(TextBox input,string caption,int captionWidth)
        {
            var frame=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=new Padding(4,0,3,0),Padding=new Padding(7,2,5,2),BackColor=Canvas,ColumnCount=2,RowCount=1};
            frame.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,captionWidth));frame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            var label=new Label{Text=caption,Dock=DockStyle.Fill,ForeColor=Muted,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(0)};
            input.Dock=DockStyle.Fill;input.Margin=new Padding(0,1,0,0);input.BorderStyle=BorderStyle.None;input.BackColor=Canvas;
            input.ForeColor=Ink;input.AccessibleName=caption;
            frame.Controls.Add(label,0,0);frame.Controls.Add(input,1,0);
            frame.Paint+=delegate(object s,PaintEventArgs e){using(var pen=new Pen(Line))e.Graphics.DrawRectangle(pen,0,0,frame.Width-1,frame.Height-1);};
            return frame;
        }
        void BuildImages()
        {
            images.ColorDepth=ColorDepth.Depth32Bit;images.ImageSize=new Size(22,22);
            for(int i=0;i<2;i++)
            {
                var image=new Bitmap(22,22);
                using(var g=Graphics.FromImage(image))
                {
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    if(i==0)
                    {
                        using(var dark=new SolidBrush(Color.FromArgb(219,158,53)))g.FillRectangle(dark,3,3,8,5);
                        using(var light=new SolidBrush(Color.FromArgb(244,190,86)))g.FillRectangle(light,2,7,18,13);
                    }
                    else
                    {
                        using(var brush=new SolidBrush(Color.FromArgb(55,148,133)))g.FillRectangle(brush,3,2,16,18);
                        g.FillEllipse(Brushes.White,12,5,4,4);
                        g.FillPolygon(Brushes.White,new[]{new Point(5,16),new Point(9,10),new Point(13,15),new Point(16,12),new Point(17,16)});
                    }
                }
                ownedIcons.Add(image);images.Images.Add(image);
            }
        }
        void DrawPlace(object sender,DrawItemEventArgs e)
        {
            if(e.Index<0||e.Index>=places.Items.Count)return;
            var p=(PlaceEntry)places.Items[e.Index];
            bool selected=!p.Heading&&(e.State&DrawItemState.Selected)!=0;
            using(var b=new SolidBrush(selected?SoftBlue:Surface))e.Graphics.FillRectangle(b,e.Bounds);
            if(p.Heading)
                TextRenderer.DrawText(e.Graphics,p.Title,Font,Rectangle.Inflate(e.Bounds,-10,0),Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            else
            {
                if(selected)using(var b=new SolidBrush(Accent))e.Graphics.FillRectangle(b,e.Bounds.X,e.Bounds.Y+4,3,e.Bounds.Height-8);
                images.Draw(e.Graphics,e.Bounds.X+10,e.Bounds.Y+(e.Bounds.Height-images.ImageSize.Height)/2,0);
                TextRenderer.DrawText(e.Graphics,p.Title,Font,new Rectangle(e.Bounds.X+37,e.Bounds.Y,Math.Max(1,e.Bounds.Width-43),e.Bounds.Height),selected?Accent:Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            }
            if(selected&&places.Focused)e.DrawFocusRectangle();
        }
        static bool Same(string a,string b)
        {
            return a!=null&&b!=null&&String.Equals(a.TrimEnd('\\','/'),b.TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase);
        }
        protected override void WndProc(ref Message message)
        {
            if(message.Msg==0x0219 && !closed) KnownPlaces.RequestRefresh(true);
            base.WndProc(ref message);
        }
        void FillPlaces()
        {
            if(closed)return;
            PlaceEntry[] cached=KnownPlaces.GetCachedPlaces();
            if(cached.Length==0)return;
            bool unchanged=places.Items.Count==cached.Length;
            if(unchanged)
                for(int i=0;i<cached.Length;i++)
                {
                    PlaceEntry old=places.Items[i] as PlaceEntry,p=cached[i];
                    if(old==null || old.Heading!=p.Heading || !String.Equals(old.Title,p.Title,StringComparison.Ordinal) || !String.Equals(old.Path,p.Path,StringComparison.OrdinalIgnoreCase))
                    {unchanged=false;break;}
                }
            if(unchanged)return;
            changingPlaces=true;places.BeginUpdate();
            int top=places.TopIndex;
            try
            {
                places.Items.Clear();foreach(PlaceEntry p in cached)places.Items.Add(p);
                MarkPlace();if(places.Items.Count>0)places.TopIndex=Math.Min(top,places.Items.Count-1);
            }
            finally{places.EndUpdate();changingPlaces=false;}
        }
        void PlacesChanged(object sender,EventArgs e)
        {
            if(closed||!IsHandleCreated||Interlocked.Exchange(ref placesUiQueued,1)!=0)return;
            try{BeginInvoke((MethodInvoker)delegate {Interlocked.Exchange(ref placesUiQueued,0);if(!closed)FillPlaces();});}
            catch(InvalidOperationException){Interlocked.Exchange(ref placesUiQueued,0);}
        }
        void MarkPlace()
        {
            places.ClearSelected();
            for(int i=0;i<places.Items.Count;i++)
            {
                var p=(PlaceEntry)places.Items[i];
                if(!p.Heading&&Same(p.Path,folder)){places.SelectedIndex=i;break;}
            }
        }
        void OpenPlace()
        {
            if(changingPlaces)return;
            var p=places.SelectedItem as PlaceEntry;
            if(p!=null&&!p.Heading)Navigate(p.Path,true);
        }
        void Back()
        {
            if(history.Count>0)Navigate(history.Pop(),false);
        }
        void Up()
        {
            if(folder==null)return;
            try{var p=Directory.GetParent(folder);if(p!=null)Navigate(p.FullName,true);}
            catch(Exception ex){status.Text=ex.Message;}
        }
        static void Cancel(ref CancellationTokenSource source)
        {
            var old=source;source=null;
            if(old!=null)try{old.Cancel();}catch(ObjectDisposedException){}
        }
        void SetRows(List<FileEntry> next)
        {
            files.BeginUpdate();
            try{files.SelectedIndices.Clear();rowCache.Clear();rowOrder.Clear();shown=next;if(files.VirtualListSize!=shown.Count)files.VirtualListSize=shown.Count;files.Invalidate();}
            finally{files.EndUpdate();}
            UpdateSelection();
        }
        void ShowEmpty(string text)
        {
            empty.Text=text;empty.Visible=true;empty.BringToFront();
        }
        async void Navigate(string text,bool keepHistory)
        {
            if(closed||String.IsNullOrWhiteSpace(text))return;
            string path;
            try
            {
                text=Environment.ExpandEnvironmentVariables(text.Trim().Trim('"'));
                if(!Path.IsPathRooted(text)&&folder!=null)text=Path.Combine(folder,text);
                path=Path.GetFullPath(text);
            }
            catch(Exception ex){status.Text="Неверный путь: "+ex.Message;return;}
            if(keepHistory&&folder!=null&&!Same(folder,path))history.Push(folder);
            bool changed=!Same(folder,path);
            folder=path;address.Text=path;MarkPlace();
            if(changed){syncingSearch=true;search.Clear();syncingSearch=false;}
            Cancel(ref scanJob);Cancel(ref filterJob);searchTimer.Stop();
            int generation=++scanSerial;++filterSerial;
            var cts=new CancellationTokenSource();scanJob=cts;
            loading=true;filtering=false;folderReady=false;snapshotSorted=false;
            bool retain=!changed && shown.Count>0;
            if(!retain){all=new List<FileEntry>();SetRows(new List<FileEntry>());ShowEmpty("Загружаем изображения и папки…");}
            else {empty.Visible=false;files.BringToFront();}
            status.Text=retain?"Обновление папки · показан предыдущий список…":"Загрузка папки…";UpdateCommands();
            string initialQuery=search.Text.Trim(); int initialType=types.SelectedIndex,initialColumn=sortColumn; bool initialAscending=ascending;
            try
            {
                PickerSnapshot result=await Task.Run(delegate{
                    List<FileEntry> entries=FileEngine.Scan(path,false,cts.Token);
                    var visible=new List<FileEntry>();
                    foreach(FileEntry entry in entries)
                    {
                        cts.Token.ThrowIfCancellationRequested();
                        if(entry.IsDirectory||Formats.Contains(entry.Extension??""))visible.Add(entry);
                    }
                    FileEngine.Sort(visible,initialColumn,initialAscending,cts.Token);
                    return new PickerSnapshot {Entries=visible,View=FilterView(visible,initialQuery,initialType,initialColumn,initialAscending,true,cts.Token)};
                },cts.Token);
                if(closed||generation!=scanSerial||cts.IsCancellationRequested||!Same(folder,path))return;
                all=result.Entries;loading=false;folderReady=true;filtering=true;snapshotSorted=true;sortedColumn=initialColumn;sortedAscending=initialAscending;
                if(String.Equals(search.Text.Trim(),initialQuery,StringComparison.Ordinal)&&types.SelectedIndex==initialType&&sortColumn==initialColumn&&ascending==initialAscending)
                { searchTimer.Stop();CommitFilter(result.View,initialQuery,initialColumn,initialAscending); }
                else ApplyFilter();
            }
            catch(OperationCanceledException){}
            catch(Exception ex)
            {
                if(closed||generation!=scanSerial)return;
                loading=false;filtering=false;folderReady=false;status.Text=retain?"Не удалось обновить · предыдущий список сохранён":"Папка недоступна";
                if(!retain)ShowEmpty("Не удалось открыть папку.\n\n"+ex.Message+"\n\nМожно перейти назад, выше или ввести другой путь.");
                else {empty.Visible=false;files.BringToFront();}
                UpdateCommands();
            }
            finally{if(scanJob==cts)scanJob=null;cts.Dispose();}
        }
        static bool FilterType(FileEntry entry,int type)
        {
            if(entry.IsDirectory||type==0)return true;
            string ext=entry.Extension??"";
            if(type==1)return String.Equals(ext,".png",StringComparison.OrdinalIgnoreCase);
            if(type==2)return String.Equals(ext,".ico",StringComparison.OrdinalIgnoreCase);
            return String.Equals(ext,".jpg",StringComparison.OrdinalIgnoreCase)||String.Equals(ext,".jpeg",StringComparison.OrdinalIgnoreCase);
        }
        sealed class PickerSnapshot {internal List<FileEntry> Entries,View;}
        static List<FileEntry> FilterView(List<FileEntry> source,string query,int type,int column,bool asc,bool alreadySorted,CancellationToken token)
        {
            bool allTypes=type==0 && query.Length==0;
            if(allTypes && alreadySorted)return source;
            var filtered=new List<FileEntry>(allTypes?source.Count:Math.Min(source.Count,512));
            if(allTypes)filtered.AddRange(source);
            else
                foreach(FileEntry entry in source)
                {
                    token.ThrowIfCancellationRequested();
                    if(FilterType(entry,type)&&(query.Length==0||entry.Name.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0))filtered.Add(entry);
                }
            token.ThrowIfCancellationRequested();
            if(!alreadySorted)FileEngine.Sort(filtered,column,asc,token);
            return filtered;
        }
        async void ApplyFilter()
        {
            if(closed||loading||!folderReady)return;
            Cancel(ref filterJob);
            int generation=++filterSerial,scan=scanSerial;
            var cts=new CancellationTokenSource();filterJob=cts;
            string query=search.Text.Trim();int type=types.SelectedIndex,column=sortColumn;bool asc=ascending;
            List<FileEntry> source=all;
            bool alreadySorted=snapshotSorted&&sortedColumn==column&&sortedAscending==asc;
            status.Text="Обновляем список…";filtering=true;UpdateCommands();
            try
            {
                List<FileEntry> result=await Task.Run(delegate{return FilterView(source,query,type,column,asc,alreadySorted,cts.Token);},cts.Token);
                if(closed||generation!=filterSerial||scan!=scanSerial||!Object.ReferenceEquals(source,all)||cts.IsCancellationRequested)return;
                CommitFilter(result,query,column,asc);
            }
            catch(OperationCanceledException){}
            catch(Exception ex){if(!closed&&generation==filterSerial){status.Text="Не удалось отобразить список: "+ex.Message;filtering=true;UpdateCommands();}}
            finally{if(filterJob==cts)filterJob=null;cts.Dispose();}
        }
        void CommitFilter(List<FileEntry> result,string query,int column,bool asc)
        {
            FileEntry retainEntry=SelectedEntry();filtering=false;
            if(!Object.ReferenceEquals(result,shown))
            {
                SetRows(result);
                if(retainEntry!=null)for(int i=0;i<result.Count;i++)if(Same(result[i].Path,retainEntry.Path)){files.SelectedIndices.Add(i);break;}
            }
            string[] headers={"Имя","Тип","Размер","Изменён"};
            for(int i=0;i<headers.Length;i++)files.Columns[i].Text=headers[i]+(i==column?(asc?" ↑":" ↓"):"");
            status.Text="Объектов: "+result.Count.ToString("N0");
            if(result.Count==0)ShowEmpty(query.Length>0?"Ничего не найдено":"В папке нет подходящих изображений.");
            else{empty.Visible=false;files.BringToFront();}
            UpdateCommands();
        }
        void FitColumns()
        {
            if(files.Columns.Count!=4)return;
            int available=files.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-8;
            string[] examples={"Длинное имя изображения","Изображение JPEG","999,9 МБ","31.12.2026 23:59"};
            int[] min={180,130,95,152};int[] weight={52,22,10,16};int[] widths=new int[4];int total=0;
            for(int i=0;i<4;i++){widths[i]=Math.Max((int)(min[i]*DeviceDpi/96f),TextRenderer.MeasureText(examples[i],files.Font).Width+18);total+=widths[i];}
            int excess=Math.Max(0,available-total),used=0;
            for(int i=0;i<4;i++){int extra=i==3?excess-used:excess*weight[i]/100;used+=extra;if(files.Columns[i].Width!=widths[i]+extra)files.Columns[i].Width=widths[i]+extra;}
        }
        void Retrieve(object sender,RetrieveVirtualItemEventArgs e)
        {
            if(e.ItemIndex<0||e.ItemIndex>=shown.Count){e.Item=new ListViewItem(new[]{"","","",""});return;}
            ListViewItem item;
            if(rowCache.TryGetValue(e.ItemIndex,out item)){e.Item=item;return;}
            FileEntry f=shown[e.ItemIndex];
            string time=f.Modified==DateTime.MinValue?"":f.Modified.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
            item=new ListViewItem(new[]{f.Name,f.Type,f.IsDirectory?"":FileEngine.FormatSize(f.Size),time},f.IsDirectory?0:1);
            if(rowCache.Count>=256)rowCache.Remove(rowOrder.Dequeue());
            rowCache.Add(e.ItemIndex,item);rowOrder.Enqueue(e.ItemIndex);e.Item=item;
        }
        FileEntry SelectedEntry()
        {
            if(files.SelectedIndices.Count!=1)return null;
            int i=files.SelectedIndices[0];return i>=0&&i<shown.Count?shown[i]:null;
        }
        void UpdateSelection()
        {
            FileEntry f=SelectedEntry();
            selection.Text=f==null?"":f.IsDirectory?f.Name:f.Name+"  ·  "+FileEngine.FormatSize(f.Size);
            UpdateCommands();
        }
        void UpdateCommands()
        {
            if(back==null||up==null||choose==null)return;
            back.Enabled=history.Count>0;
            // Lexical parent determination, never ask the drive whether ready.
            up.Enabled=false;
            if(folder!=null)try{up.Enabled=Path.GetDirectoryName(folder.TrimEnd('\\','/'))!=null&&!Same(Path.GetPathRoot(folder),folder);}catch(ArgumentException){}
            FileEntry item=SelectedEntry();
            choose.Enabled=!loading&&!filtering&&folderReady&&item!=null;
            choose.Text=item!=null&&item.IsDirectory?"Открыть":"Выбрать";
        }
        void OpenEntry()
        {
            if(closed||loading||filtering||!folderReady)return;
            FileEntry entry=SelectedEntry();if(entry==null)return;
            if(entry.IsDirectory){Navigate(entry.Path,true);return;}
            if(!Formats.Contains(entry.Extension??""))return;
            SelectedPath=entry.Path;DialogResult=DialogResult.OK;Close();
        }
        void KeysHandler(object sender,KeyEventArgs e)
        {
            bool handled=true;
            if(e.Alt&&e.KeyCode==Keys.Left)Back();
            else if(e.Alt&&e.KeyCode==Keys.Up)Up();
            else if(e.Control&&e.KeyCode==Keys.L){address.Focus();address.SelectAll();}
            else if(e.Control&&e.KeyCode==Keys.F){search.Focus();search.SelectAll();}
            else if(e.KeyCode==Keys.F5){if(folder!=null)Navigate(folder,false);}
            else handled=false;
            if(handled){e.Handled=true;e.SuppressKeyPress=true;}
        }
    }
}
