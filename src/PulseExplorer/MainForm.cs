using System;
using System.Collections.Generic;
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
    public sealed class MainForm : Form
    {
        static readonly Color Canvas = Color.FromArgb(239, 243, 249);
        static readonly Color Surface = Color.White;
        static readonly Color Ink = Color.FromArgb(29, 40, 58);
        static readonly Color Secondary = Color.FromArgb(96, 111, 133);
        static readonly Color Accent = Color.FromArgb(30, 101, 213);
        static readonly Color SoftBlue = Color.FromArgb(230, 240, 255);
        static readonly Color Line = Color.FromArgb(223, 230, 239);

        sealed class TabState
        {
            public string Folder;
            public string RevealPath;
            public readonly List<string> Back = new List<string>();
            public readonly List<string> Forward = new List<string>();
            public string Query = "";
            public int SortColumn;
            public int Filter;
            public bool Ascending = true;
        }

        sealed class MenuPalette : ProfessionalColorTable
        {
            public override Color MenuItemSelected { get { return SoftBlue; } }
            public override Color MenuItemBorder { get { return SoftBlue; } }
            public override Color ToolStripDropDownBackground { get { return Surface; } }
            public override Color ImageMarginGradientBegin { get { return Surface; } }
            public override Color ImageMarginGradientMiddle { get { return Surface; } }
            public override Color ImageMarginGradientEnd { get { return Surface; } }
            public override Color SeparatorDark { get { return Line; } }
            public override Color SeparatorLight { get { return Surface; } }
            public override Color MenuBorder { get { return Line; } }
        }

        readonly List<TabState> states = new List<TabState>();
        readonly Stack<string> closedTabs = new Stack<string>();
        readonly TableLayoutPanel body = new TableLayoutPanel();
        readonly ComboBox filterChoice = new ComboBox();
        readonly ContextMenuStrip createMenu = new ContextMenuStrip(), moreMenu = new ContextMenuStrip(), placeMenu = new ContextMenuStrip(), tabsMenu = new ContextMenuStrip();
        static readonly string[] columnNames={"Имя","Тип","Размер","Изменён","Расширение"};
        readonly FlowLayoutPanel tabsView = new FlowLayoutPanel();
        readonly ContextMenuStrip openTabsMenu = new ContextMenuStrip();
        int selectedTab=-1;
        readonly FlowLayoutPanel breadcrumb = new FlowLayoutPanel();
        readonly Panel addressEditor = new Panel();
        readonly ContextMenuStrip breadcrumbMenu = new ContextMenuStrip();
        string lastBreadPath; int lastBreadWidth;
        int sidebarHover=-1;
        readonly HashSet<string> collapsedPlaceGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool deferredPlaces,pinBusy;
        int placesUiQueued;
        readonly FlowLayoutPanel toolbar = new FlowLayoutPanel();
        readonly ListBox sidebar = new ListBox();
        readonly TextBox address = new TextBox(), search = new TextBox();
        readonly PaintAwareListView files = new PaintAwareListView();
        readonly Dictionary<int,RowPresentation> rowCache=new Dictionary<int,RowPresentation>();
        readonly Queue<int> rowCacheOrder=new Queue<int>();
        readonly Dictionary<int,uint> paintStates=new Dictionary<int,uint>();
        Rectangle[] headerGeometry=new Rectangle[0]; bool headerGeometryValid;
        readonly ImageList images = new ImageList();
        readonly List<Bitmap> iconSources = new List<Bitmap>();
        readonly FolderIconCache folderIconCache = new FolderIconCache(96);
        readonly Label title = new Label(), subtitle = new Label(), empty = new Label(), status = new Label(), selection = new Label();
        readonly Button back, forward, up, refresh;
        readonly Button open, copy, cut, paste, rename, remove, props, newFolder, globalSearch, storage;
        readonly CheckBox hidden = new CheckBox();
        readonly System.Windows.Forms.Timer queryTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer selectionTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer watchTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer dropScrollTimer = new System.Windows.Forms.Timer();
        bool selectionPaintQueued,dragSourceActive,dropTracking,deferredView;
        int dragMouseRow=-1,dropRow=-1,dropPlace=-1,dropScrollDirection;
        List<FileEntry> dragMouseList;
        DragSourcePath[] dropSources;
        string dropCachedTarget,dropHint,dropPriorStatus;
        int dropCachedKeys;
        DragDropEffects dropCachedAllowed;
        DropPlan dropCachedPlan;
        ModernButton dropTab;
        WatchRegistration watcher;
        string watchedFolder;
        bool watchPending;
        readonly ContextMenuStrip context = new ContextMenuStrip();
        List<FileEntry> all = new List<FileEntry>(), shown = new List<FileEntry>();
        CancellationTokenSource scanJob, filterJob;
        int scanSerial, filterSerial;
        string snapshotFolder, displayedFolder;
        bool snapshotSorted; int snapshotSortColumn; bool snapshotSortAscending;
        bool viewPending, deferredSelectAll;
        DateTime dragLastActivity;
        readonly System.Windows.Forms.Timer dragRecoveryTimer=new System.Windows.Forms.Timer();
        bool syncing, loading, folderReady, closed, operationBusy;
        string home;
        TabState Active { get { int i=selectedTab; return i>=0 && i<states.Count ? states[i] : null; } }

        public MainForm() : this(null) { }

        public MainForm(string startPath)
        {
            Text="Pulse Explorer "+Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            Font=new Font("Segoe UI", 10f);
            AutoScaleMode=AutoScaleMode.Dpi;
            AutoScaleDimensions=new SizeF(96,96);
            BackColor=Canvas;
            ForeColor=Ink;
            Size=new Size(1280,800);
            MinimumSize=new Size(820,530);
            StartPosition=FormStartPosition.CenterScreen;
            KeyPreview=true;
            DoubleBuffered=true;
            home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile,Environment.SpecialFolderOption.DoNotVerify);
            if (String.IsNullOrEmpty(home)) home=AppDomain.CurrentDomain.BaseDirectory;
            try { Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // Three independent horizontal bands: tabs, address/search, command bar.
            var top=new TableLayoutPanel { Dock=DockStyle.Top, Height=141, ColumnCount=1, RowCount=3, BackColor=Surface, Margin=new Padding(0) };
            top.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
            top.RowStyles.Add(new RowStyle(SizeType.Absolute,52));
            top.RowStyles.Add(new RowStyle(SizeType.Absolute,47));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));

            var tabsRow=new TableLayoutPanel { Dock=DockStyle.Fill, Margin=new Padding(0), ColumnCount=3, RowCount=1, BackColor=Canvas };
            tabsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,48));
            tabsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            tabsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,80));
            var mark=new Panel { Dock=DockStyle.Fill, BackColor=Canvas, Margin=new Padding(7,5,6,5) };
            mark.Paint+=delegate(object sender,PaintEventArgs e)
            {
                if(mark.Width<4 || mark.Height<4) return;
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                int sz=Math.Min(Math.Min(mark.Width,mark.Height)-2,Px(28));
                if(sz>0 && Icon!=null) e.Graphics.DrawIcon(Icon,new Rectangle((mark.Width-sz)/2,(mark.Height-sz)/2,sz,sz));
                else if(sz>0) DrawGlyph(e.Graphics,"folder",new Rectangle((mark.Width-sz)/2,(mark.Height-sz)/2,sz,sz),Accent);
            };
            tooltip.SetToolTip(mark,"Pulse Explorer");
            tabsRow.Controls.Add(mark,0,0);
            tabsView.Dock=DockStyle.Fill; tabsView.Margin=new Padding(0); tabsView.Padding=new Padding(2,3,2,2);
            tabsView.WrapContents=false; tabsView.AutoScroll=false; tabsView.BackColor=Canvas;
            tabsView.AccessibleName="Вкладки открытых папок";
            tabsView.Resize+=delegate { RenderTabs(); };
            tabsView.ContextMenuStrip=tabsMenu;
            tabsRow.Controls.Add(tabsView,1,0);
            var tabTools=new FlowLayoutPanel { Dock=DockStyle.Fill, Padding=new Padding(1,3,0,0), Margin=new Padding(0), WrapContents=false };
            tabTools.Controls.Add(MakeButton("+","Новая вкладка • Ctrl+T",delegate { AddTab(Active==null?home:Active.Folder); },34));
            var tabList=(ModernButton)MakeButton("Вкладки","Показать все открытые вкладки",delegate {},34);
            tabList.Glyph="down"; tabList.IconOnly=true;
            tabList.Click+=delegate { ShowTabsMenu(tabList); };
            tabTools.Controls.Add(tabList);
            tabsRow.Controls.Add(tabTools,2,0);

            top.Controls.Add(tabsRow,0,0);

            var navRow=new TableLayoutPanel { Dock=DockStyle.Fill, Margin=new Padding(0), Padding=new Padding(10,4,10,4), ColumnCount=6, RowCount=1, BackColor=Surface };
            for(int i=0;i<4;i++) navRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,38));
            navRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,67));
            navRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33));
            back=MakeButton("←","Назад • Alt+←",delegate { GoHistory(false); },34);
            forward=MakeButton("→","Вперёд • Alt+→",delegate { GoHistory(true); },34);
            up=MakeButton("↑","На уровень выше • Alt+↑",delegate { GoUp(); },34);
            refresh=MakeButton("⟳","Обновить • F5",Reload,34);
            navRow.Controls.Add(back,0,0); navRow.Controls.Add(forward,1,0);
            navRow.Controls.Add(up,2,0); navRow.Controls.Add(refresh,3,0);
            navRow.Controls.Add(BuildAddressBar(),4,0);
            navRow.Controls.Add(BuildSearchBar(),5,0);
            address.KeyDown += delegate(object sender,KeyEventArgs e)
            {
                if(e.KeyCode==Keys.Enter) { e.SuppressKeyPress=true; Navigate(address.Text,true); }
                else if(e.KeyCode==Keys.Escape && Active!=null) { address.Text=Active.Folder; CloseAddressEditor(); files.Focus(); e.SuppressKeyPress=true; }
            };
            search.TextChanged += delegate
            {
                if(syncing || Active==null) return;
                Active.Query=search.Text; deferredSelectAll=false;
                Cancel(ref filterJob); ++filterSerial;
                SetViewPending("Поиск в текущей папке…");
                queryTimer.Stop(); queryTimer.Start();
            };
            search.KeyDown += delegate(object sender,KeyEventArgs e)
            {
                if(e.KeyCode==Keys.Enter) { queryTimer.Stop(); ApplyView(); e.SuppressKeyPress=true; }
                else if(e.KeyCode==Keys.Escape) { search.Clear(); files.Focus(); e.SuppressKeyPress=true; }
            };
            queryTimer.Interval=220; queryTimer.Tick+=delegate { queryTimer.Stop(); ApplyView(); };
            top.Controls.Add(navRow,0,1);

            toolbar.Dock=DockStyle.Fill; toolbar.Padding=new Padding(11,3,8,2);
            toolbar.Margin=new Padding(0); toolbar.WrapContents=false; toolbar.AutoScroll=true;
            toolbar.BackColor=Surface;
            toolbar.Paint+=delegate(object sender,PaintEventArgs e) { if(toolbar.Height>1) using(var pen=new Pen(Line)) e.Graphics.DrawLine(pen,0,toolbar.Height-1,toolbar.Width,toolbar.Height-1); };
            newFolder=MakeButton("+ Создать ▾","Создать папку или текстовый файл",delegate {createMenu.Show(newFolder,new Point(0,newFolder.Height));},105);
            newFolder.BackColor=Accent; newFolder.ForeColor=Color.White;
            ((ModernButton)newFolder).Primary=true; newFolder.Text="Создать ▾";
            newFolder.FlatAppearance.BorderColor=Accent;
            newFolder.FlatAppearance.MouseOverBackColor=Color.FromArgb(31,91,182);
            newFolder.FlatAppearance.MouseDownBackColor=Color.FromArgb(27,76,151);
            open=MakeButton("Открыть","Открыть • Enter",OpenSelected,75);
            cut=MakeButton("Вырезать","Вырезать • Ctrl+X",delegate { CopySelection(true); },76);
            copy=MakeButton("Копировать","Копировать • Ctrl+C",delegate { CopySelection(false); },97);
            paste=MakeButton("Вставить","Вставить • Ctrl+V",delegate { Paste(); },82);
            rename=MakeButton("Переименовать","Переименовать • F2",RenameSelected,118);
            remove=MakeButton("Удалить","Удалить • Delete",delegate { DeleteSelected(); },70);
            props=MakeButton("Свойства","Свойства • Alt+Enter",PropertiesSelected,79);
            remove.ForeColor=Color.FromArgb(163,57,53);
            var more=MakeButton("Ещё ▾","Дополнительные команды и настройки",delegate {},68);
            more.Click+=delegate { moreMenu.Show(more,new Point(0,more.Height)); };
            globalSearch=MakeButton("Поиск ПК","Pulse Search • Ctrl+Shift+F",OpenGlobalSearch,112);
            ((ModernButton)globalSearch).Glyph="search";
            storage=MakeButton("Диски","Pulse Storage • Ctrl+Shift+S",OpenStorage,94);
            ((ModernButton)storage).Glyph="storage";
            toolbar.Controls.AddRange(new Control[] {newFolder,open,cut,copy,paste,rename,remove,globalSearch,storage,more});
            toolbar.Resize+=delegate { FitCommands(); };
            hidden.Text="Скрытые";
            hidden.AutoSize=true; hidden.Margin=new Padding(12,8,2,0); hidden.Cursor=Cursors.Hand;
            hidden.CheckedChanged += delegate { Reload(); };
            SetupMenus();
            top.Controls.Add(toolbar,0,2);

            // Sidebar with real Windows folders and mounted drives.
            body.Dock=DockStyle.Fill; body.Margin=new Padding(0); body.ColumnCount=2; body.RowCount=1; body.BackColor=Canvas; body.Padding=new Padding(12,10,12,10);
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,233));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            sidebar.Dock=DockStyle.Fill;
            sidebar.Margin=new Padding(0,0,9,0);
            sidebar.BorderStyle=BorderStyle.None; sidebar.BackColor=Surface; sidebar.ForeColor=Ink; sidebar.DisplayMember="Title"; sidebar.AccessibleName="Быстрый доступ и диски Windows";
            sidebar.DrawMode=DrawMode.OwnerDrawFixed; sidebar.ItemHeight=38; sidebar.IntegralHeight=false;
            sidebar.DrawItem+=DrawPlace;
            sidebar.MouseMove+=delegate(object sender,MouseEventArgs e)
            {
                int index=sidebar.IndexFromPoint(e.Location);
                if(index==sidebarHover) return;
                int previous=sidebarHover; sidebarHover=index;
                if(previous>=0 && previous<sidebar.Items.Count) sidebar.Invalidate(sidebar.GetItemRectangle(previous));
                if(index>=0 && index<sidebar.Items.Count) sidebar.Invalidate(sidebar.GetItemRectangle(index));
                UpdatePlaceTooltip(index);
            };
            sidebar.MouseLeave+=delegate { if(sidebarHover>=0 && sidebarHover<sidebar.Items.Count) sidebar.Invalidate(sidebar.GetItemRectangle(sidebarHover)); sidebarHover=-1; tooltip.SetToolTip(sidebar,""); };
            sidebar.MouseClick+=delegate(object sender,MouseEventArgs e) { if(e.Button==MouseButtons.Left && sidebar.IndexFromPoint(e.Location)>=0) ActivatePlace(); };
            sidebar.MouseDown+=delegate(object sender,MouseEventArgs e) { if(e.Button==MouseButtons.Right) sidebar.SelectedIndex=sidebar.IndexFromPoint(e.Location); };
            sidebar.ContextMenuStrip=placeMenu;
            sidebar.KeyDown+=delegate(object sender,KeyEventArgs e) { if(e.KeyCode==Keys.Enter) { ActivatePlace(); e.SuppressKeyPress=true; } };
            body.Controls.Add(sidebar,0,0);
            BuildImages();
            FillPlaces();
            KnownPlaces.RequestRefresh();
            
            var content=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=3, BackColor=Surface, Margin=new Padding(0), Padding=new Padding(0) };
            content.RowStyles.Add(new RowStyle(SizeType.Absolute,54));
            content.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute,31));
            var summary=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=3, RowCount=1, Padding=new Padding(15,4,13,3), Margin=new Padding(0), BackColor=Surface };
            summary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,52));
            summary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,48));
            summary.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,158));
            title.Dock=DockStyle.Fill; title.Font=new Font("Segoe UI Semibold",17f); title.AutoEllipsis=true;
            title.ForeColor=Ink; title.TextAlign=ContentAlignment.MiddleLeft;
            subtitle.Dock=DockStyle.Fill; subtitle.AutoEllipsis=true; subtitle.BackColor=Surface;
            subtitle.ForeColor=Secondary; subtitle.TextAlign=ContentAlignment.MiddleRight;
            summary.Controls.Add(title,0,0); summary.Controls.Add(subtitle,1,0);
            filterChoice.DropDownStyle=ComboBoxStyle.DropDownList;
            filterChoice.FlatStyle=FlatStyle.Flat; filterChoice.BackColor=Surface; filterChoice.ForeColor=Ink;
            filterChoice.Dock=DockStyle.Fill; filterChoice.Margin=new Padding(8,8,0,0);
            filterChoice.Items.AddRange(new object[]{"Все объекты","Только папки","Только файлы","Изображения","Документы","Архивы","Медиа"});
            filterChoice.SelectedIndex=0;
            filterChoice.AccessibleName="Фильтр типов файлов";
            filterChoice.DrawMode=DrawMode.OwnerDrawFixed;
            filterChoice.ItemHeight=Px(24);
            filterChoice.DrawItem+=delegate(object sender,DrawItemEventArgs e)
            {
                if(e.Index<0) return;
                bool selected=(e.State&DrawItemState.Selected)!=0;
                using(var fill=new SolidBrush(selected?SoftBlue:Surface)) e.Graphics.FillRectangle(fill,e.Bounds);
                TextRenderer.DrawText(e.Graphics,filterChoice.Items[e.Index].ToString(),Font,Rectangle.Inflate(e.Bounds,-Px(5),0),Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
                e.DrawFocusRectangle();
            };
            Action fitFilter=delegate {
                int width=0; foreach(object caption in filterChoice.Items) width=Math.Max(width,TextRenderer.MeasureText(caption.ToString(),Font).Width);
                width+=Px(44); if(summary.ColumnStyles[2].Width!=width) summary.ColumnStyles[2].Width=width;
            };
            filterChoice.SelectedIndexChanged+=delegate { if(syncing || Active==null) return; Active.Filter=filterChoice.SelectedIndex; deferredSelectAll=false; ApplyView(); };
            summary.Controls.Add(filterChoice,2,0);
            content.Controls.Add(summary,0,0);
            files.Dock=DockStyle.Fill; files.Margin=new Padding(0);
            files.PaintBeginning=delegate { headerGeometryValid=false; paintStates.Clear(); };
            files.BackColor=Surface; files.ForeColor=Ink; files.BorderStyle=BorderStyle.None;
            files.View=View.Details; files.FullRowSelect=true; files.HideSelection=false;
            files.MultiSelect=true; files.AllowColumnReorder=true; files.VirtualMode=true;
            files.SmallImageList=images; files.HeaderStyle=ColumnHeaderStyle.Clickable;
            try { typeof(ListView).GetProperty("DoubleBuffered",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(files,true,null); } catch {}
            files.Columns.Add("Имя",290); files.Columns.Add("Тип",118); files.Columns.Add("Размер",95,HorizontalAlignment.Right); files.Columns.Add("Изменён",154); files.Columns.Add("Расширение",95);
            files.ShowItemToolTips=true;
            files.OwnerDraw=true;
            files.DrawColumnHeader+=delegate(object sender,DrawListViewColumnHeaderEventArgs e)
            {
                if(SystemInformation.HighContrast || e.Bounds.Width<2 || e.Bounds.Height<2) { e.DrawDefault=true; return; }
                using(var fill=new SolidBrush(Canvas)) e.Graphics.FillRectangle(fill,e.Bounds);
                using(var pen=new Pen(Line))
                {
                    e.Graphics.DrawLine(pen,e.Bounds.Left,e.Bounds.Bottom-1,e.Bounds.Right,e.Bounds.Bottom-1);
                    e.Graphics.DrawLine(pen,e.Bounds.Right-1,e.Bounds.Top+Px(4),e.Bounds.Right-1,e.Bounds.Bottom-Px(4));
                }
                bool sorted=Active!=null && Active.SortColumn==e.ColumnIndex;
                TextRenderer.DrawText(e.Graphics,e.Header.Text,Font,Rectangle.Inflate(e.Bounds,-Px(7),0),sorted?Accent:Secondary,
                    TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
            };
            // Only the visible cells are drawn. Native ListView owns selection/focus/input.
            files.DrawItem+=DrawFileRow;
            files.DrawSubItem+=DrawFileCell;
            // Extension sits next to the original filename, while sort index 4 stays unchanged.
            files.Columns[4].DisplayIndex=1;
            files.RetrieveVirtualItem+=RetrieveRow;
            files.ColumnClick+=delegate(object sender,ColumnClickEventArgs e) 
            {
                if(Active==null) return;
                if(Active.SortColumn==e.Column) Active.Ascending=!Active.Ascending;
                else { Active.SortColumn=e.Column; Active.Ascending=true; }
                deferredSelectAll=false; ApplyView();
            };
            files.SizeChanged+=delegate { FitNameColumn(); };
            files.DoubleClick+=delegate { OpenSelected(); };
            selectionTimer.Interval=60;
            selectionTimer.Tick+=delegate { selectionTimer.Stop(); UpdateCommands(); UpdateSelection(); };
            files.SelectedIndexChanged+=delegate { QueueSelectionRefresh(); };
            files.VirtualItemsSelectionRangeChanged+=delegate { QueueSelectionRefresh(); };
            files.GotFocus+=delegate { QueueSelectionRefresh(); };
            files.LostFocus+=delegate { QueueSelectionRefresh(); };
            // Left mouse selection (including range, Ctrl, and native blank-area
            // marquee) stays with the Windows common control.
            files.MouseDown+=delegate(object sender,MouseEventArgs e)
            {
                dragMouseRow=e.Button==MouseButtons.Left?HitFile(e.Location):-1;
                dragMouseList=dragMouseRow>=0?shown:null;
            };
            files.ItemDrag+=StartFileDrag;
            files.MouseUp+=delegate(object sender,MouseEventArgs e)
            {
                if(e.Button==MouseButtons.Left) { dragMouseRow=-1; dragMouseList=null; }
                if(e.Button!=MouseButtons.Right) return;
                int row=HitFile(e.Location);
                if(row>=0 && (NativeItemState(row,2)&2)==0) { ClearRowsSelection(); files.SelectedIndices.Add(row); }
                else if(row<0) ClearRowsSelection();
                UpdateCommands(); UpdateSelection();
            };
            var listHost=new Panel { Dock=DockStyle.Fill, Margin=new Padding(0), BackColor=Surface };
            empty.Dock=DockStyle.Fill; empty.ForeColor=Secondary; empty.BackColor=Surface;
            empty.Font=new Font("Segoe UI Semibold",12f); empty.TextAlign=ContentAlignment.MiddleCenter; empty.Visible=false;
            // Overlay only when content is loading or no results.
            listHost.Controls.Add(files); listHost.Controls.Add(empty); empty.BringToFront();
            RegisterDropTarget(files,ListDestination);
            RegisterDropTarget(empty,EmptyDestination);
            RegisterDropTarget(sidebar,PlaceDestination);
            dropScrollTimer.Interval=100;
            dropScrollTimer.Tick+=delegate
            {
                if(closed || !dropTracking || dropScrollDirection==0) { dropScrollTimer.Stop(); return; }
                int row=Math.Max(Px(24),images.ImageSize.Height+Px(2));
                SendMessage(files.Handle,0x1014,IntPtr.Zero,new IntPtr(row*dropScrollDirection));
            };
            content.Controls.Add(listHost,0,1);
            var footer=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=2, RowCount=1, BackColor=Surface, Padding=new Padding(12,0,12,0), Margin=new Padding(0) };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,55)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));
            status.Dock=DockStyle.Fill; status.AutoEllipsis=true; status.TextAlign=ContentAlignment.MiddleLeft; status.ForeColor=Secondary;
            status.TextChanged+=delegate { tooltip.SetToolTip(status,status.Text); };
            selection.Dock=DockStyle.Fill; selection.AutoEllipsis=true; selection.TextAlign=ContentAlignment.MiddleRight; selection.ForeColor=Secondary;
            footer.Controls.Add(status,0,0); footer.Controls.Add(selection,1,0);
            footer.Paint+=delegate(object sender,PaintEventArgs e) { using(var pen=new Pen(Line)) e.Graphics.DrawLine(pen,0,0,footer.Width,0); };
            content.Controls.Add(footer,0,2);
            body.Controls.Add(content,1,0);
            body.Resize+=delegate
            {
                int logical=(int)(body.ClientSize.Width*96f/Math.Max(96,DeviceDpi));
                int width=Px(logical<640?140:logical<820?185:233);
                if(body.ColumnStyles[0].Width!=width) body.ColumnStyles[0].Width=width;
            };
            Controls.Add(body); Controls.Add(top);

            BuildMenu();
            StyleMenu(openTabsMenu);
            context.Closed+=delegate { UpdateCommands(); };
            files.ContextMenuStrip=context;
            empty.ContextMenuStrip=context;
            watchTimer.Interval=500;
            watchTimer.Tick+=delegate
            {
                watchTimer.Stop();
                if(closed || Active==null || !SamePath(watchedFolder,Active.Folder)) { watchPending=false; return; }
                if(operationBusy || loading || viewPending || filterJob!=null || dragSourceActive || dropTracking) { watchPending=true; return; }
                if(!folderReady) { watchPending=false; return; }
                watchPending=false; BeginLoad(true);
            };
            dragRecoveryTimer.Interval=250;
            dragRecoveryTimer.Tick+=delegate
            {
                if(closed) { dragRecoveryTimer.Stop(); return; }
                if(dropTracking && !dragSourceActive && Control.MouseButtons==MouseButtons.None &&
                   (DateTime.UtcNow-dragLastActivity).TotalMilliseconds>=500)
                { EndDropTracking(); ResumeDeferredView(); }
                else if(!dropTracking) dragRecoveryTimer.Stop();
            };
            Load+=delegate
            {
                Rectangle working=Screen.FromControl(this).WorkingArea;
                int availW=Math.Max(300,working.Width-16), availH=Math.Max(300,working.Height-16);
                MinimumSize=new Size(Math.Min(MinimumSize.Width,availW),Math.Min(MinimumSize.Height,availH));
                Size=new Size(Math.Min(Width,availW),Math.Min(Height,availH));
            };
            FormClosing+=delegate(object sender,FormClosingEventArgs e)
            {
                if((operationBusy || dragSourceActive) && e.CloseReason==CloseReason.UserClosing)
                {
                    e.Cancel=true;
                    MessageBox.Show(this,"Дождитесь завершения операции с файлами.", "Операция выполняется",MessageBoxButtons.OK,MessageBoxIcon.Information);
                }
            };
            FormClosed+=delegate
            {
                closed=true;
                EndDropTracking(); dropScrollTimer.Dispose(); dragRecoveryTimer.Dispose();
                KnownPlaces.PlacesChanged-=KnownPlacesChanged;
                Cancel(ref scanJob); Cancel(ref filterJob); StopWatching(); watchTimer.Dispose();
                queryTimer.Stop(); queryTimer.Dispose(); selectionTimer.Stop(); selectionTimer.Dispose(); images.Dispose();
                foreach(Bitmap bitmap in iconSources) bitmap.Dispose(); iconSources.Clear();
                ClearAsyncThumbs();iconPaintTimer.Dispose();folderIconCache.Dispose();
                context.Dispose(); breadcrumbMenu.Dispose(); openTabsMenu.Dispose(); createMenu.Dispose(); moreMenu.Dispose(); placeMenu.Dispose(); tabsMenu.Dispose(); hidden.Dispose(); props.Dispose(); tooltip.Dispose();
            };
            iconPaintTimer.Interval=45;
            iconPaintTimer.Tick+=delegate { iconPaintTimer.Stop(); if(!closed){files.Invalidate();sidebar.Invalidate();tabsView.Invalidate(true);} };
            Activated+=delegate { if(!closed) KnownPlaces.RequestRefresh(); };
            KeyDown+=HandleKeys;
            DpiChanged+=delegate
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if(closed) return;
                    BuildImages(); sidebar.ItemHeight=Px(38); filterChoice.ItemHeight=Px(26);
                    UpdateBands(top,navRow,tabTools); fitFilter(); RenderTabs(); FitCommands(); RebuildBreadcrumb(true);
                    FitNameColumn(); sidebar.Invalidate(); files.Invalidate();
                });
            };
            Shown+=delegate
            {
                WarmFolderIcons();
                UpdateBands(top,navRow,tabTools); fitFilter(); FitCommands(); FitNameColumn();
                KnownPlaces.PlacesChanged+=KnownPlacesChanged;
                FillPlaces(); KnownPlaces.RequestRefresh();
                string initial=String.IsNullOrWhiteSpace(startPath)?home:startPath;
                AddTab(initial);
            };
        }

        readonly ToolTip tooltip = new ToolTip { InitialDelay=450, ReshowDelay=100, AutoPopDelay=5000 };
        int Px(int logical) { return Math.Max(1,(int)Math.Round(logical*Math.Max(96,DeviceDpi)/96.0)); }
        static Color Mix(Color a,Color b,float t) { return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t)); }

        // The glyphs are vector strokes. No third-party font, bitmaps, or network resources.
        static void DrawGlyph(Graphics g,string id,Rectangle bounds,Color color)
        {
            if(String.IsNullOrEmpty(id) || bounds.Width<2 || bounds.Height<2) return;
            GraphicsState previous=g.Save();
            g.TranslateTransform(bounds.Left,bounds.Top);
            g.ScaleTransform(bounds.Width/20f,bounds.Height/20f);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=new Pen(color,1.6f) { StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round })
            {
                switch(id)
                {
                    case "back": g.DrawLines(p,new[]{new PointF(10,4),new PointF(4,10),new PointF(10,16)}); g.DrawLine(p,4,10,17,10); break;
                    case "forward": g.DrawLines(p,new[]{new PointF(10,4),new PointF(16,10),new PointF(10,16)}); g.DrawLine(p,3,10,16,10); break;
                    case "up": g.DrawLines(p,new[]{new PointF(4,10),new PointF(10,4),new PointF(16,10)}); g.DrawLine(p,10,4,10,17); break;
                    case "refresh": g.DrawArc(p,3,3,14,14,35,295); g.DrawLines(p,new[]{new PointF(13,4),new PointF(17,4),new PointF(17,8)}); break;
                    case "plus": g.DrawLine(p,10,4,10,16); g.DrawLine(p,4,10,16,10); break;
                    case "close": g.DrawLine(p,5,5,15,15); g.DrawLine(p,15,5,5,15); break;
                    case "open": g.DrawLines(p,new[]{new PointF(3,16),new PointF(3,6),new PointF(8,6),new PointF(10,8),new PointF(16,8),new PointF(16,11)}); g.DrawLines(p,new[]{new PointF(3,16),new PointF(6,10),new PointF(18,10),new PointF(15,16),new PointF(3,16)}); break;
                    case "copy": g.DrawRectangle(p,7,6,10,11); g.DrawLines(p,new[]{new PointF(13,3),new PointF(3,3),new PointF(3,14)}); break;
                    case "cut": g.DrawEllipse(p,2,12,5,5); g.DrawEllipse(p,13,12,5,5); g.DrawLine(p,6,12,15,3); g.DrawLine(p,14,12,5,3); break;
                    case "paste": g.DrawRectangle(p,5,5,11,13); g.DrawRectangle(p,7,2,7,5); g.DrawLine(p,8,11,13,11); g.DrawLine(p,8,14,13,14); break;
                    case "rename":
                    case "edit": g.DrawLines(p,new[]{new PointF(4,13),new PointF(14,3),new PointF(17,6),new PointF(7,16),new PointF(3,17),new PointF(4,13)}); g.DrawLine(p,12,5,15,8); break;
                    case "delete": g.DrawLine(p,3,5,17,5); g.DrawLines(p,new[]{new PointF(6,5),new PointF(7,17),new PointF(13,17),new PointF(14,5)}); g.DrawLines(p,new[]{new PointF(8,5),new PointF(8,3),new PointF(12,3),new PointF(12,5)}); g.DrawLine(p,9,8,9,14); g.DrawLine(p,11,8,11,14); break;
                    case "more": using(var b=new SolidBrush(color)) { g.FillEllipse(b,3,8,3,3); g.FillEllipse(b,9,8,3,3); g.FillEllipse(b,15,8,3,3); } break;
                    case "search": g.DrawEllipse(p,3,3,11,11); g.DrawLine(p,12,12,17,17); break;
                    case "chevron": g.DrawLines(p,new[]{new PointF(7,4),new PointF(13,10),new PointF(7,16)}); break;
                    case "down": g.DrawLines(p,new[]{new PointF(4,7),new PointF(10,13),new PointF(16,7)}); break;
                    case "folder": g.DrawLines(p,new[]{new PointF(2,5),new PointF(8,5),new PointF(10,7),new PointF(18,7),new PointF(18,16),new PointF(2,16),new PointF(2,5)}); break;
                    case "drive": g.DrawLines(p,new[]{new PointF(3,12),new PointF(5,5),new PointF(15,5),new PointF(17,12),new PointF(17,16),new PointF(3,16),new PointF(3,12),new PointF(17,12)}); g.DrawLine(p,13,14,14,14); break;
                    case "storage": g.DrawEllipse(p,3,3,14,5); g.DrawArc(p,3,7,14,5,0,180); g.DrawArc(p,3,12,14,5,0,180); g.DrawLine(p,3,5.5f,3,14.5f); g.DrawLine(p,17,5.5f,17,14.5f); break;
                    case "star": g.DrawPolygon(p,new[]{new PointF(10,2),new PointF(12.5f,7),new PointF(18,8),new PointF(14,12),new PointF(15,18),new PointF(10,15),new PointF(5,18),new PointF(6,12),new PointF(2,8),new PointF(7.5f,7)}); break;
                    case "info": g.DrawEllipse(p,3,3,14,14); g.DrawLine(p,10,9,10,14); g.DrawLine(p,10,6,10,6.5f); break;
                }
            }
            g.Restore(previous);
        }

        sealed class ModernButton : Button
        {
            public string Glyph;
            internal string FolderDescriptor;
            internal Func<Graphics,string,Rectangle,bool> FolderDraw;
            public bool IconOnly, Primary, Compact, TailChevron, Selected, DropTarget;
            bool hovered,down;
            public ModernButton()
            {
                SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.ResizeRedraw,true);
            }
            protected override void OnMouseEnter(EventArgs e) { hovered=true; base.OnMouseEnter(e); Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { hovered=false; down=false; base.OnMouseLeave(e); Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e) { if(e.Button==MouseButtons.Left) down=true; base.OnMouseDown(e); Invalidate(); }
            protected override void OnMouseUp(MouseEventArgs e) { down=false; base.OnMouseUp(e); Invalidate(); }
            protected override void OnMouseCaptureChanged(EventArgs e) { if(!Capture) { down=false; Invalidate(); } base.OnMouseCaptureChanged(e); }
            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); down=false; Invalidate(); }
            protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); down=false; Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g=e.Graphics;
                g.Clear(Parent==null?Surface:Parent.BackColor);
                if(Width<3 || Height<3) return;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                float scale=Math.Max(96,DeviceDpi)/96f;
                int pad=Math.Max(2,(int)(6*scale)), gap=Math.Max(3,(int)(5*scale));
                int size=Math.Max(8,(int)(17*scale));
                Color ink=Enabled?(Primary?Color.White:Selected?Accent:ForeColor):Color.FromArgb(155,164,177);
                Color fill=Primary?(Enabled?(down?Color.FromArgb(25,69,150):hovered?Color.FromArgb(29,82,177):Accent):Color.FromArgb(224,230,238))
                    :Enabled?(down?Color.FromArgb(218,230,247):hovered?SoftBlue:Selected?Color.FromArgb(230,238,252):Parent==null?Surface:Parent.BackColor):Parent==null?Surface:Parent.BackColor;
                if(DropTarget) { fill=Color.FromArgb(215,242,232); ink=Color.FromArgb(24,111,83); }
                Rectangle rect=new Rectangle(1,1,Width-3,Height-3);
                using(var path=Rounded(rect,Math.Max(4,(int)(7*scale))))
                using(var b=new SolidBrush(fill))
                {
                    g.FillPath(b,path);
                    if(DropTarget) using(var p=new Pen(Color.FromArgb(46,151,114),Math.Max(1,scale))) g.DrawPath(p,path);
                    else if(Focused && ShowFocusCues) using(var p=new Pen(Primary?Color.White:Accent,Math.Max(1,scale))) g.DrawPath(p,path);
                }
                bool only=IconOnly || Compact;
                if(!String.IsNullOrEmpty(Glyph))
                {
                    int x=only?(Width-size)/2:pad;
                    var glyphBounds=new Rectangle(x,(Height-size)/2,size,size);
                    bool custom=Glyph=="folder" && FolderDraw!=null && !SystemInformation.HighContrast && FolderDraw(g,FolderDescriptor,glyphBounds);
                    if(!custom) DrawGlyph(g,Glyph,glyphBounds,ink);
                }
                if(!only)
                {
                    int x=String.IsNullOrEmpty(Glyph)?pad:pad+size+gap;
                    int reserve=TailChevron?Math.Max(5,(int)(13*scale)):0;
                    TextRenderer.DrawText(g,Text,Font,new Rectangle(x,0,Math.Max(1,Width-x-pad-reserve),Height),ink,
                        TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine);
                    if(TailChevron) DrawGlyph(g,"chevron",new Rectangle(Width-reserve-pad,(Height-reserve)/2,reserve,reserve),Secondary);
                }
            }
        }

        static string GlyphForButton(string text)
        {
            if(text=="←") return "back"; if(text=="→") return "forward"; if(text=="↑") return "up"; if(text=="⟳") return "refresh";
            if(text=="+" || text.StartsWith("+ Создать")) return "plus"; if(text=="×") return "close";
            if(text.StartsWith("Открыть")) return "open"; if(text.StartsWith("Вырезать")) return "cut";
            if(text.StartsWith("Копировать")) return "copy"; if(text.StartsWith("Вставить")) return "paste";
            if(text.StartsWith("Переименовать")) return "rename"; if(text.StartsWith("Удалить")) return "delete";
            if(text.StartsWith("Ещё")) return "more"; if(text.StartsWith("Свойства")) return "info";
            return null;
        }
        Button MakeButton(string text,string help,Action action,int width)
        {
            string glyph=GlyphForButton(text);
            var b=new ModernButton { Text=text, AccessibleName=help, Width=width, Height=34, Margin=new Padding(1,3,3,0),
                FlatStyle=FlatStyle.Flat, BackColor=Surface, ForeColor=Ink, Cursor=Cursors.Hand,UseVisualStyleBackColor=false,
                AutoEllipsis=true, TabStop=true, Glyph=glyph, IconOnly=text.Length==1 };
            b.FlatAppearance.BorderSize=0; b.Click+=delegate { action(); };
            tooltip.SetToolTip(b,help); return b;
        }
        void UpdateBands(TableLayoutPanel top,TableLayoutPanel navRow,FlowLayoutPanel tabTools)
        {
            top.RowStyles[0].Height=Px(42); top.RowStyles[1].Height=Px(52); top.RowStyles[2].Height=Px(47);
            top.Height=Px(42)+Px(52)+Px(47);
            navRow.Padding=new Padding(Px(10),Px(5),Px(10),Px(5));
            for(int i=0;i<4;i++) navRow.ColumnStyles[i].Width=Px(39);
            toolbar.Padding=new Padding(Px(11),Px(4),Px(8),Px(3));
            foreach(Control c in tabTools.Controls) { c.Width=Px(34); c.Height=Px(33); c.Margin=new Padding(Px(1),Px(2),Px(3),0); }
            foreach(Button b in new[]{back,forward,up,refresh}) { b.Width=Px(34); b.Height=Px(34); b.Margin=new Padding(Px(1),Px(2),Px(3),0); }
        }
        void FitCommands()
        {
            if(toolbar.Controls.Count<10 || storage==null || globalSearch==null || open==null) return;
            Button[] candidates={newFolder,open,cut,copy,paste,rename,remove,globalSearch,storage,(Button)toolbar.Controls[toolbar.Controls.Count-1]};
            int n=candidates.Length, available=Math.Max(0,toolbar.ClientSize.Width-toolbar.Padding.Horizontal-Px(2));
            int compactWidth=Px(38), margin=Px(1)+Px(3);
            int[] widths=new int[n]; bool[] compact=new bool[n], visible=new bool[n];
            for(int i=0;i<n;i++)
            {
                var b=(ModernButton)candidates[i];
                // Match paint geometry, including the actual rasterized text at the active DPI.
                int pad=Math.Max(2,(int)(6*Math.Max(96,b.DeviceDpi)/96f));
                int glyph=String.IsNullOrEmpty(b.Glyph)?0:Math.Max(8,(int)(17*Math.Max(96,b.DeviceDpi)/96f))+Math.Max(3,(int)(5*Math.Max(96,b.DeviceDpi)/96f));
                widths[i]=TextRenderer.MeasureText(b.Text,b.Font,new Size(Int32.MaxValue,Int32.MaxValue),TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width+pad*2+glyph+Px(5);
                compact[i]=false; visible[i]=true;
            }
            // Every command is labelled at sufficient width; otherwise selectively switch least
            // important long labels to icons, never squeeze text into an undersized rectangle.
            int used=0; foreach(int w in widths) used+=w+margin;
            foreach(int i in new[]{5,2,1,3,6,4,9,0,7,8})
            {
                if(used<=available) break;
                compact[i]=true; used-=widths[i]-compactWidth;
            }
            // Ultra-compact windows preserve core commands and keep the overflow menu reachable.
            foreach(int i in new[]{5,2,1})
            {
                if(used<=available) break;
                used-=(compact[i]?compactWidth:widths[i])+margin; visible[i]=false;
            }
            toolbar.SuspendLayout();
            try
            {
                for(int i=0;i<n;i++)
                {
                    var b=(ModernButton)candidates[i];
                    b.Compact=compact[i]; b.Visible=visible[i]; b.Width=compact[i]?compactWidth:widths[i]; b.Height=Px(35);
                    b.Margin=new Padding(Px(1),Px(2),Px(3),0); b.Invalidate();
                }
            }
            finally { toolbar.ResumeLayout(); }
        }

        sealed class FramePanel : Panel
        {
            public bool Highlight;
            public FramePanel()
            { DoubleBuffered=true; ResizeRedraw=true; SetStyle(ControlStyles.AllPaintingInWmPaint,true); }
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if(Width<4 || Height<4) return;
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                using(var shape=Rounded(new Rectangle(0,0,Width-1,Height-1),Math.Max(4,(int)(8*DeviceDpi/96f))))
                using(var pen=new Pen(Highlight?Accent:Line)) e.Graphics.DrawPath(pen,shape);
            }
        }
        Control BuildAddressBar()
        {
            var frame=new FramePanel { Dock=DockStyle.Fill, BackColor=Surface, Margin=new Padding(5,2,4,2), Padding=new Padding(5,2,5,2) };
            var editorButton=(ModernButton)MakeButton("Путь","Редактировать путь • Ctrl+L",ShowAddressEditor,34);
            editorButton.Glyph="edit"; editorButton.IconOnly=true; editorButton.Dock=DockStyle.Right;
            editorButton.Margin=new Padding(0);
            var slots=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=2,RowCount=1, Margin=new Padding(0),BackColor=Surface };
            slots.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); slots.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,Px(34)));
            var host=new Panel {Dock=DockStyle.Fill,Margin=new Padding(0),BackColor=Surface};
            slots.Controls.Add(host,0,0); slots.Controls.Add(editorButton,1,0); frame.Controls.Add(slots);
            breadcrumb.Dock=DockStyle.Fill; breadcrumb.Margin=new Padding(0); breadcrumb.WrapContents=false;
            breadcrumb.Padding=new Padding(1,0,0,0); breadcrumb.BackColor=Surface;
            addressEditor.Dock=DockStyle.Fill; addressEditor.Padding=new Padding(Px(6),Px(5),0,0); addressEditor.BackColor=Surface;
            address.AccessibleName="Полный путь папки"; address.BorderStyle=BorderStyle.None; address.BackColor=Surface; address.ForeColor=Ink; address.Dock=DockStyle.Top;
            addressEditor.Controls.Add(address);
            addressEditor.Resize+=delegate { addressEditor.Padding=new Padding(Px(6),Math.Max(0,(addressEditor.ClientSize.Height-address.Height)/2),0,0); };
            host.Controls.Add(breadcrumb); host.Controls.Add(addressEditor);
            addressEditor.Visible=false; breadcrumb.Visible=true;
            breadcrumb.Resize+=delegate { RebuildBreadcrumb(false); };
            address.Enter+=delegate { frame.Highlight=true; frame.Invalidate(); };
            address.Leave+=delegate
            {
                frame.Highlight=false; frame.Invalidate();
                if(addressEditor.Visible && Active!=null && SamePath(address.Text,Active.Folder)) CloseAddressEditor();
            };
            return frame;
        }
        Control BuildSearchBar()
        {
            var frame=new FramePanel { Dock=DockStyle.Fill, BackColor=Surface, Margin=new Padding(4,2,0,2), Padding=new Padding(4,2,4,2) };
            var icon=new Panel { Dock=DockStyle.Left, Width=28, BackColor=Surface };
            icon.Paint+=delegate(object sender,PaintEventArgs e) { int sz=Px(18); DrawGlyph(e.Graphics,"search",new Rectangle((icon.Width-sz)/2,(icon.Height-sz)/2,sz,sz),Secondary); };
            icon.Click+=delegate { search.Focus(); };
            var clearButton=(ModernButton)MakeButton("×","Очистить поиск",delegate { search.Clear(); search.Focus(); },28);
            clearButton.Dock=DockStyle.Right; clearButton.Margin=new Padding(0); clearButton.Visible=false;
            var editor=new Panel { Dock=DockStyle.Fill, Padding=new Padding(1,5,1,0), BackColor=Surface };
            search.BorderStyle=BorderStyle.None; search.BackColor=Surface; search.ForeColor=Ink; search.Dock=DockStyle.Top; search.AccessibleName="Поиск в текущей папке";
            editor.Controls.Add(search);
            editor.Resize+=delegate { editor.Padding=new Padding(Px(1),Math.Max(0,(editor.ClientSize.Height-search.Height)/2),Px(1),0); };
            var hint=new Label { Text="Поиск в папке", ForeColor=Secondary, BackColor=Surface, Dock=DockStyle.Fill, TextAlign=ContentAlignment.TopLeft, Padding=new Padding(1,0,0,0), Cursor=Cursors.IBeam };
            hint.Click+=delegate { search.Focus(); }; editor.Controls.Add(hint); hint.BringToFront();
            Action state=delegate { hint.Visible=search.TextLength==0 && !search.Focused; clearButton.Visible=search.TextLength!=0; frame.Highlight=search.Focused; frame.Invalidate(); };
            search.Enter+=delegate { state(); }; search.Leave+=delegate { state(); }; search.TextChanged+=delegate { state(); };
            var slots=new TableLayoutPanel { Dock=DockStyle.Fill,Margin=new Padding(0),ColumnCount=3,RowCount=1,BackColor=Surface };
            slots.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,Px(28))); slots.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); slots.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,Px(28)));
            icon.Margin=new Padding(0); editor.Margin=new Padding(0); clearButton.Margin=new Padding(0);
            slots.Controls.Add(icon,0,0); slots.Controls.Add(editor,1,0); slots.Controls.Add(clearButton,2,0); frame.Controls.Add(slots); return frame;
        }
        void ShowAddressEditor()
        {
            if(Active==null) return;
            address.Text=Active.Folder; addressEditor.Visible=true; addressEditor.BringToFront(); breadcrumb.Visible=false; address.Focus(); address.SelectAll();
        }
        void CloseAddressEditor()
        {
            addressEditor.Visible=false; breadcrumb.Visible=true; breadcrumb.BringToFront(); RebuildBreadcrumb(true);
        }
        sealed class Crumb { public string Text,Path; public int Width; }
        void RebuildBreadcrumb(bool force)
        {
            if(Active==null || breadcrumb.IsDisposed || addressEditor.Visible) return;
            string full=Active.Folder;
            int available=breadcrumb.ClientSize.Width-Px(5);
            if(available<Px(35)) return;
            if(!force && String.Equals(lastBreadPath,full,StringComparison.Ordinal) && lastBreadWidth==available) return;
            lastBreadPath=full; lastBreadWidth=available;
            var parts=new List<Crumb>();
            string root;
            try
            {
                root=Path.GetPathRoot(full); if(String.IsNullOrEmpty(root)) root=full;
                string current=root;
                parts.Add(new Crumb{Text=root.TrimEnd('\\').Length==0?root:root.TrimEnd('\\'),Path=root});
                string tail=full.Substring(Math.Min(root.Length,full.Length));
                foreach(string piece in tail.Split(new[]{'\\','/'},StringSplitOptions.RemoveEmptyEntries))
                { current=Path.Combine(current,piece); parts.Add(new Crumb{Text=piece,Path=current}); }
            }
            catch { parts.Clear(); parts.Add(new Crumb{Text=full,Path=full}); }
            int total=0;
            foreach(var crumb in parts)
            {
                crumb.Width=Math.Min(Px(175),Math.Max(Px(40),TextRenderer.MeasureText(crumb.Text,Font).Width+Px(26)));
                total+=crumb.Width+Px(3);
            }
            int first=0, used=total;
            if(used>available) while(first<parts.Count-1 && used+Px(40)>available) {used-=parts[first++].Width+Px(3);}
            breadcrumb.SuspendLayout();
            try
            {
                while(breadcrumb.Controls.Count>0) { var old=breadcrumb.Controls[0]; breadcrumb.Controls.RemoveAt(0); old.Dispose(); }
                if(first>0)
                {
                    var menuButton=(ModernButton)MakeButton("…","Показать скрытые уровни пути",delegate {},Px(35));
                    menuButton.IconOnly=true; menuButton.Glyph="more"; menuButton.Height=Px(31); menuButton.Margin=new Padding(0,Px(1),Px(3),0);
                    menuButton.Click+=delegate
                    {
                        while(breadcrumbMenu.Items.Count>0) { var old=breadcrumbMenu.Items[0]; breadcrumbMenu.Items.RemoveAt(0); old.Dispose(); }
                        for(int n=0;n<first;n++)
                        { var hiddenPart=parts[n]; MenuItem(breadcrumbMenu,hiddenPart.Text,"",delegate { Navigate(hiddenPart.Path,true); }); }
                        breadcrumbMenu.Show(menuButton,new Point(0,menuButton.Height));
                    };
                    breadcrumb.Controls.Add(menuButton);
                }
                for(int n=first;n<parts.Count;n++)
                {
                    var part=parts[n];
                    int width=n==parts.Count-1?Math.Min(part.Width,Math.Max(Px(22),available-(first>0?Px(39):0)-(used-part.Width-Px(3)))):part.Width;
                    var b=(ModernButton)MakeButton(part.Text,part.Path,delegate { Navigate(part.Path,true); },width);
                    b.Glyph=null; b.IconOnly=false; b.TailChevron=n<parts.Count-1; b.Height=Px(31); b.Margin=new Padding(0,Px(1),Px(3),0); b.ForeColor=n==parts.Count-1?Accent:Ink;
                    breadcrumb.Controls.Add(b);
                }
            }
            finally { breadcrumb.ResumeLayout(); }
        }

        void UpdatePlaceTooltip(int index)
        {
            var p=index>=0 && index<sidebar.Items.Count?sidebar.Items[index] as PlaceEntry:null;
            tooltip.SetToolTip(sidebar,p==null?"":p.Heading?
                (collapsedPlaceGroups.Contains(p.Title)?"Развернуть: ":"Свернуть: ")+p.Title:p.Path);
        }
        protected override void WndProc(ref Message message)
        {
            // Drive insertion/removal only schedules a worker snapshot; no drive query here.
            if(message.Msg==0x0219 && !closed) KnownPlaces.RequestRefresh(true);
            base.WndProc(ref message);
        }
        void FillPlaces()
        {
            if(dragSourceActive || dropTracking) { deferredPlaces=true; return; }
            deferredPlaces=false;
            PlaceEntry[] source=KnownPlaces.GetCachedPlaces();
            if(source.Length==0) return;
            var visible=new List<PlaceEntry>(source.Length);
            bool expanded=true;
            foreach(PlaceEntry p in source)
            {
                if(p.Heading) {expanded=!collapsedPlaceGroups.Contains(p.Title);visible.Add(p);}
                else if(expanded) visible.Add(p);
            }
            // Label updates and activation must not reconstruct an identical list.
            bool identical=sidebar.Items.Count==visible.Count;
            if(identical)
                for(int i=0;i<visible.Count;i++)
                {
                    PlaceEntry old=sidebar.Items[i] as PlaceEntry,p=visible[i];
                    if(old==null || old.Heading!=p.Heading || !String.Equals(old.Title,p.Title,StringComparison.Ordinal) || !String.Equals(old.Path,p.Path,StringComparison.OrdinalIgnoreCase))
                    {identical=false;break;}
                }
            if(identical) { sidebar.Invalidate(); return; }
            PlaceEntry previous=sidebar.SelectedItem as PlaceEntry;
            string previousPath=previous!=null && !previous.Heading?previous.Path:null;
            string previousHeading=previous!=null && previous.Heading?previous.Title:null;
            int top=sidebar.TopIndex; sidebarHover=-1;
            sidebar.BeginUpdate();
            try
            {
                sidebar.Items.Clear();
                foreach(PlaceEntry p in visible)
                {
                    int index=sidebar.Items.Add(p);
                    if(p.Heading && String.Equals(previousHeading,p.Title,StringComparison.OrdinalIgnoreCase)) sidebar.SelectedIndex=index;
                }
                if(previousPath!=null) MatchPlace(previousPath);
                if(sidebar.SelectedIndex<0 && Active!=null) MatchPlace(Active.Folder);
                if(sidebar.Items.Count>0) sidebar.TopIndex=Math.Min(top,sidebar.Items.Count-1);
                UpdatePlaceTooltip(sidebar.SelectedIndex);
            }
            finally { sidebar.EndUpdate(); }
        }
        static GraphicsPath Rounded(Rectangle r,int radius)
        {
            int d=Math.Max(1,Math.Min(radius*2,Math.Min(r.Width,r.Height)));
            var p=new GraphicsPath();
            p.AddArc(r.Left,r.Top,d,d,180,90); p.AddArc(r.Right-d,r.Top,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            p.CloseFigure(); return p;
        }
        void DrawPlace(object sender,DrawItemEventArgs e)
        {
            if(e.Index<0 || e.Index>=sidebar.Items.Count) return;
            var p=(PlaceEntry)sidebar.Items[e.Index];
            bool selected=(e.State & DrawItemState.Selected)!=0;
            bool hover=e.Index==sidebarHover;
            bool dropping=e.Index==dropPlace && !p.Heading;
            var original=e.Graphics.Save(); e.Graphics.SetClip(e.Bounds,CombineMode.Intersect);
            e.Graphics.FillRectangle(Brushes.White,e.Bounds);
            if(selected || hover || dropping)
            {
                Rectangle r=Rectangle.Inflate(e.Bounds,-Px(6),-Px(2));
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                using(var shape=Rounded(r,Px(8)))
                using(var b=new SolidBrush(dropping?Color.FromArgb(215,242,232):selected?SoftBlue:Canvas)) e.Graphics.FillPath(b,shape);
                if(dropping) using(var pDrop=new Pen(Color.FromArgb(46,151,114))) using(var shape=Rounded(r,Px(8))) e.Graphics.DrawPath(pDrop,shape);
                if(selected) using(var b=new SolidBrush(Accent)) e.Graphics.FillRectangle(b,e.Bounds.X+Px(8),e.Bounds.Y+Px(8),Px(3),Math.Max(1,e.Bounds.Height-Px(16)));
            }
            if(p.Heading)
            {
                int glyph=Px(14);
                DrawGlyph(e.Graphics,collapsedPlaceGroups.Contains(p.Title)?"chevron":"down",
                    new Rectangle(e.Bounds.Left+Px(13),e.Bounds.Top+(e.Bounds.Height-glyph)/2,glyph,glyph),Secondary);
                using(var f=new Font(Font.FontFamily,8f,FontStyle.Bold))
                    TextRenderer.DrawText(e.Graphics,p.Title.ToUpperInvariant(),f,
                        new Rectangle(e.Bounds.Left+Px(34),e.Bounds.Top,Math.Max(1,e.Bounds.Width-Px(42)),e.Bounds.Height),
                        Secondary,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine);
            }
            else
            {
                bool drive=false;
                try { drive=String.Equals(Path.GetPathRoot(p.Path),p.Path,StringComparison.OrdinalIgnoreCase); } catch {}
                int size=Px(20);
                var iconBounds=new Rectangle(e.Bounds.Left+Px(14),e.Bounds.Top+(e.Bounds.Height-size)/2,size,size);
                if(SystemInformation.HighContrast || !DrawFolderIcon(e.Graphics,GetFolderDescriptor(p.Path),iconBounds))
                    DrawGlyph(e.Graphics,drive?"drive":"folder",iconBounds,selected?Accent:Secondary);
                TextRenderer.DrawText(e.Graphics,p.Title,Font,new Rectangle(e.Bounds.X+Px(43),e.Bounds.Y,Math.Max(1,e.Bounds.Width-Px(47)),e.Bounds.Height),selected?Accent:Ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
            }
            if(selected && sidebar.Focused && ShowFocusCues) e.DrawFocusRectangle();
            e.Graphics.Restore(original);
        }
        void ActivatePlace()
        {
            var p=sidebar.SelectedItem as PlaceEntry;
            if(p==null) return;
            if(p.Heading)
            {
                if(!collapsedPlaceGroups.Add(p.Title)) collapsedPlaceGroups.Remove(p.Title);
                FillPlaces();
            }
            else Navigate(p.Path,true);
        }
        void MatchPlace(string folder)
        {
            sidebar.ClearSelected();
            for(int i=0;i<sidebar.Items.Count;i++)
            {
                var p=(PlaceEntry)sidebar.Items[i];
                if(!p.Heading && SamePath(p.Path,folder)) { sidebar.SelectedIndex=i; break; }
            }
        }
        void ShowTabsMenu(Control owner)
        {
            while(openTabsMenu.Items.Count>0) { var old=openTabsMenu.Items[0]; openTabsMenu.Items.RemoveAt(0); old.Dispose(); }
            for(int i=0;i<states.Count;i++)
            {
                int index=i;
                var item=MenuItem(openTabsMenu,FolderName(states[i].Folder),"",delegate { SelectTab(index); });
                item.ToolTipText=states[i].Folder; item.Checked=i==selectedTab;
            }
            openTabsMenu.Show(owner,new Point(0,owner.Height));
        }
        void RenderTabs()
        {
            if(tabsView.IsDisposed || tabsView.ClientSize.Width<=0) return;
            int available=tabsView.ClientSize.Width-tabsView.Padding.Horizontal;
            int count=Math.Max(1,Math.Min(states.Count,available/Math.Max(1,Px(120))));
            int first=Math.Max(0,Math.Min(states.Count-count,selectedTab-count+1));
            int width=Math.Max(Px(75),Math.Min(Px(205),(available-Px(4)*count)/count));
            tabsView.SuspendLayout();
            try
            {
                while(tabsView.Controls.Count>0) { Control old=tabsView.Controls[0]; tabsView.Controls.RemoveAt(0); old.Dispose(); }
                for(int k=first;k<Math.Min(states.Count,first+count);k++)
                {
                    int i=k; bool selected=i==selectedTab;
                    var chip=new TableLayoutPanel { Width=width,Height=Px(35),ColumnCount=2,RowCount=1,Margin=new Padding(0,0,Px(4),0),Padding=new Padding(0),BackColor=Canvas };
                    chip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                    chip.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,Px(31)));
                    var main=(ModernButton)MakeButton(FolderName(states[i].Folder),states[i].Folder,delegate { SelectTab(i); },width-Px(31));
                    main.Glyph="folder"; main.IconOnly=false; main.Selected=selected; main.Dock=DockStyle.Fill; main.Margin=new Padding(0);
                    main.FolderDescriptor=GetFolderDescriptor(states[i].Folder); main.FolderDraw=DrawFolderIcon;
                    string tabFolder=states[i].Folder;
                    RegisterDropTarget(main,delegate(Point point) { return new DropDestination{Path=tabFolder,Tab=main}; });
                    main.AccessibleName="Вкладка "+states[i].Folder; main.ContextMenuStrip=tabsMenu;
                    main.MouseUp+=delegate(object sender,MouseEventArgs e) { if(e.Button==MouseButtons.Middle) CloseTab(i); };
                    var close=(ModernButton)MakeButton("×","Закрыть вкладку "+FolderName(states[i].Folder),delegate { CloseTab(i); },Px(31));
                    close.Glyph="close"; close.IconOnly=true; close.Selected=selected; close.Dock=DockStyle.Fill; close.Margin=new Padding(0);
                    chip.Controls.Add(main,0,0); chip.Controls.Add(close,1,0);
                    tabsView.Controls.Add(chip);
                }
            }
            finally { tabsView.ResumeLayout(); }
        }
        void SelectTab(int index)
        {
            if(index<0 || index>=states.Count || selectedTab==index) return;
            selectedTab=index; ActivateTab();
        }

        static string FolderName(string folder)
        {
            string t=folder.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            string name=Path.GetFileName(t);
            return String.IsNullOrEmpty(name)?folder:name;
        }
        void AddTab(string folder) { AddTab(folder,null); }
        void AddTab(string folder,string revealPath)
        {
            states.Add(new TabState { Folder=String.IsNullOrWhiteSpace(folder)?home:folder, RevealPath=revealPath });
            selectedTab=states.Count-1; ActivateTab();
        }
        void CloseTab(int index)
        {
            if(index<0 || index>=states.Count) return;
            if(states.Count==1) { Navigate(home,true); return; }
            closedTabs.Push(states[index].Folder);
            if(closedTabs.Count>20)
            {
                var recent=closedTabs.ToArray(); closedTabs.Clear();
                for(int i=19;i>=0;i--) closedTabs.Push(recent[i]);
            }
            int previous=selectedTab;
            states.RemoveAt(index);
            selectedTab=index<previous?previous-1:index==previous?Math.Min(index,states.Count-1):previous;
            if(index==previous) ActivateTab(); else { RenderTabs(); UpdateCommands(); }
        }

        void ActivateTab() { ActivateTab(null,null); }
        void ActivateTab(bool? historyNext,string historyOrigin)
        {
            TabState state=Active;
            if(state==null) return;
            syncing=true;
            address.Text=state.Folder; search.Text=state.Query; filterChoice.SelectedIndex=state.Filter;
            CloseAddressEditor();
            syncing=false;
            title.Text=FolderName(state.Folder);
            tooltip.SetToolTip(title,state.Folder);
            RenderTabs();
            MatchPlace(state.Folder);
            BeginLoad(false,historyNext,historyOrigin);
        }
        static bool SamePath(string a,string b)
        {
            if(a==null || b==null) return false;
            return String.Equals(a.TrimEnd('\\','/'),b.TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase);
        }
        void Navigate(string text,bool keepHistory)
        {
            if(Active==null || String.IsNullOrWhiteSpace(text)) return;
            string folder;
            try
            {
                text=Environment.ExpandEnvironmentVariables(text.Trim().Trim('"'));
                if(!Path.IsPathRooted(text)) text=Path.Combine(Active.Folder,text);
                folder=Path.GetFullPath(text);
            }
            catch(Exception ex) { ShowError("Неверный путь",ex); return; }
            TabState state=Active;
            if(keepHistory && !SamePath(folder,state.Folder))
            {
                state.Back.Add(state.Folder); state.Forward.Clear(); state.Filter=0;
            }
            state.Folder=folder; state.Query=""; state.RevealPath=null;
            ActivateTab();
        }
        void GoHistory(bool next)
        {
            TabState state=Active;
            if(state==null) return;
            var source=next?state.Forward:state.Back;
            var target=next?state.Back:state.Forward;
            if(source.Count==0) return;
            string path=source[source.Count-1]; source.RemoveAt(source.Count-1);
            string origin=state.Folder;
            target.Add(origin); state.Folder=path; state.Query=""; state.Filter=0; state.RevealPath=null;
            ActivateTab(next,origin);
        }
        void GoUp()
        {
            if(Active==null) return;
            try { DirectoryInfo parent=Directory.GetParent(Active.Folder); if(parent!=null) Navigate(parent.FullName,true); }
            catch(Exception ex) { ShowError("Не удалось перейти выше",ex); }
        }
        void Reload() { if(Active!=null) BeginLoad(); }
        static void Cancel(ref CancellationTokenSource source)
        {
            var s=source; source=null;
            if(s!=null) try { s.Cancel(); } catch(ObjectDisposedException) {}
        }

        void BeginLoad() { BeginLoad(false,null,null); }
        void BeginLoad(bool background) { BeginLoad(background,null,null); }

        // Watch starts before enumeration so a change during enumeration is not lost.
        // A pending watcher event is consumed only after the current scan AND view commit.
        sealed class WatchRegistration
        {
            internal FileSystemWatcher Instance;
            internal string Folder;
            internal volatile bool Active;
            internal int Dirty,Posted;
        }
        sealed class ScanBundle
        {
            internal List<FileEntry> Entries,View;
            internal WatchRegistration Watch;
            internal bool Sorted;
        }
        // Dispose can involve cancelling I/O; retire on a worker, not the UI.
        static void DisposeWatcher(WatchRegistration registration)
        {
            if(registration==null) return;
            registration.Active=false;
            try { if(registration.Instance!=null) registration.Instance.Dispose(); } catch {}
        }
        void RetireWatcher(WatchRegistration registration)
        {
            if(registration==null) return;
            registration.Active=false;
            ThreadPool.QueueUserWorkItem(delegate { DisposeWatcher(registration); });
        }
        void StopWatching()
        {
            watchTimer.Stop(); watchPending=false; watchedFolder=null;
            var previous=watcher; watcher=null;
            RetireWatcher(previous);
        }
        WatchRegistration BuildWatcher(string folder)
        {
            WatchRegistration registration=null;
            try
            {
                if(folder.StartsWith("\\",StringComparison.Ordinal) || new DriveInfo(Path.GetPathRoot(folder)).DriveType==DriveType.Network) return null;
                registration=new WatchRegistration {Folder=folder};
                var instance=new FileSystemWatcher(folder){NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite|NotifyFilters.Size,IncludeSubdirectories=false};
                registration.Instance=instance;
                instance.Changed+=delegate { OnWatchSignal(registration); };
                instance.Created+=delegate { OnWatchSignal(registration); };
                instance.Deleted+=delegate { OnWatchSignal(registration); };
                instance.Renamed+=delegate { OnWatchSignal(registration); };
                instance.Error+=delegate { OnWatchSignal(registration); };
                instance.EnableRaisingEvents=true;
                return registration;
            }
            catch { DisposeWatcher(registration); return null; }
        }
        void OnWatchSignal(WatchRegistration registration)
        {
            // Worker signals before the scan finishes are retained, even before
            // the registration is adopted by the UI.
            Interlocked.Exchange(ref registration.Dirty,1);
            if(!registration.Active || closed || !IsHandleCreated || Interlocked.Exchange(ref registration.Posted,1)!=0) return;
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    Interlocked.Exchange(ref registration.Posted,0);
                    if(closed || !Object.ReferenceEquals(watcher,registration)) return;
                    if(Interlocked.Exchange(ref registration.Dirty,0)!=0) QueueWatch();
                });
            }
            catch(InvalidOperationException) { Interlocked.Exchange(ref registration.Posted,0); }
        }
        void AdoptWatcher(WatchRegistration registration)
        {
            if(registration==null) return;
            RetireWatcher(watcher);
            watcher=registration; watchedFolder=registration.Folder; registration.Active=true;
            if(Interlocked.Exchange(ref registration.Dirty,0)!=0) QueueWatch();
        }
        static List<FileEntry> BuildView(List<FileEntry> input,string query,int filter,int column,bool asc,bool alreadySorted,CancellationToken token)
        {
            bool unfiltered=query.Length==0 && filter==0;
            if(unfiltered && alreadySorted) return input;
            var next=new List<FileEntry>(unfiltered?input.Count:Math.Min(input.Count,1024));
            if(unfiltered) next.AddRange(input);
            else
                foreach(FileEntry entry in input)
                {
                    token.ThrowIfCancellationRequested();
                    if(entry!=null && Matches(entry,query,filter)) next.Add(entry);
                }
            token.ThrowIfCancellationRequested();
            if(!alreadySorted) FileEngine.Sort(next,column,asc,token);
            token.ThrowIfCancellationRequested();
            return next;
        }
        static List<FileEntry> ReuseEquivalentRows(List<FileEntry> next,List<FileEntry> previous,CancellationToken token)
        {
            if(previous==null || next.Count!=previous.Count || Object.ReferenceEquals(next,previous)) return next;
            for(int i=0;i<next.Count;i++)
            {
                if((i&255)==0) token.ThrowIfCancellationRequested();
                FileEntry a=next[i],b=previous[i];
                if(Object.ReferenceEquals(a,b)) continue;
                if(a==null || b==null || a.IsDirectory!=b.IsDirectory || a.Size!=b.Size || a.Modified.ToBinary()!=b.Modified.ToBinary() ||
                   !String.Equals(a.Path,b.Path,StringComparison.Ordinal) || !String.Equals(a.Name,b.Name,StringComparison.Ordinal) ||
                   !String.Equals(a.Type,b.Type,StringComparison.Ordinal) || !String.Equals(a.Extension,b.Extension,StringComparison.Ordinal))
                    return next;
            }
            return previous; // exact metadata equality, not an age/path-based cache.
        }

        void QueueWatch()
        {
            if(closed || watcher==null) return;
            watchPending=true;
            // First event starts a coalescing window; a continuous write stream
            // must not continually postpone all refreshes.
            if(!watchTimer.Enabled) watchTimer.Start();
        }
        void SchedulePendingWatch()
        {
            if(closed || !watchPending || Active==null || !SamePath(watchedFolder,Active.Folder)) return;
            if(loading || viewPending || filterJob!=null || operationBusy || dragSourceActive || dropTracking) return;
            if(!watchTimer.Enabled) watchTimer.Start();
        }
        void ShowListOverlay(string text)
        {
            empty.Text=text; empty.Visible=true; empty.BringToFront();
        }
        void ShowCommittedRows()
        {
            empty.Visible=false; files.Visible=true; files.BringToFront();
        }
        void SetViewPending(string message)
        {
            viewPending=true; folderReady=false;
            subtitle.Text=message;
            if(Active!=null && SamePath(displayedFolder,Active.Folder) && shown.Count>0)
            {
                ShowCommittedRows();
                status.Text="Объектов: "+shown.Count.ToString("N0")+"  ·  обновление…";
            }
            else
            {
                ShowListOverlay(message);
                status.Text="Загрузка…";
            }
            UpdateCommands();
        }
        async void BeginLoad(bool background,bool? historyNext,string historyOrigin)
        {
            TabState state=Active;
            if(state==null || closed) return;
            string folder=state.Folder;
            bool keep=SamePath(displayedFolder,folder);
            if(!SamePath(watchedFolder,folder)) StopWatching();
            Cancel(ref scanJob); Cancel(ref filterJob); queryTimer.Stop();
            int generation=++scanSerial; ++filterSerial;
            var cts=new CancellationTokenSource(); scanJob=cts;
            loading=true; viewPending=true; folderReady=false;
            snapshotFolder=null; snapshotSorted=false; all=new List<FileEntry>();
            deferredView=false;
            watchPending=false; watchTimer.Stop();
            if(!keep)
            {
                displayedFolder=null; deferredSelectAll=false;
                SetRows(new List<FileEntry>());
            }
            SetViewPending(keep?"Обновление списка…":"Чтение файлов…");
            bool show=hidden.Checked, needWatcher=watcher==null;
            string initialQuery=state.Query.Trim(); int initialColumn=state.SortColumn,initialFilter=state.Filter; bool initialAsc=state.Ascending;
            List<FileEntry> previous=keep?shown:null;
            try
            {
                ScanBundle result=await Task.Run(delegate
                {
                    var bundle=new ScanBundle();
                    try
                    {
                        if(needWatcher) bundle.Watch=BuildWatcher(folder);
                        cts.Token.ThrowIfCancellationRequested();
                        bundle.Entries=FileEngine.Scan(folder,show,cts.Token)??new List<FileEntry>();
                        try
                        {
                            // A common open (scan, sort, filter) completes in one worker job
                            // and only posts one result to the UI. Unfiltered view shares snapshot.
                            bool full=initialQuery.Length==0 && initialFilter==0;
                            if(full) {FileEngine.Sort(bundle.Entries,initialColumn,initialAsc,cts.Token);bundle.Sorted=true;}
                            bundle.View=ReuseEquivalentRows(BuildView(bundle.Entries,initialQuery,initialFilter,initialColumn,initialAsc,bundle.Sorted,cts.Token),previous,cts.Token);
                        }
                        catch(OperationCanceledException) { throw; }
                        catch(Exception) { bundle.View=null;bundle.Sorted=false; }
                        cts.Token.ThrowIfCancellationRequested();
                        return bundle;
                    }
                    catch { DisposeWatcher(bundle.Watch); throw; }
                },cts.Token);
                if(closed || generation!=scanSerial || cts.IsCancellationRequested || state!=Active || !SamePath(state.Folder,folder))
                { RetireWatcher(result.Watch); return; }
                AdoptWatcher(result.Watch);
                all=result.Entries; snapshotFolder=folder;
                snapshotSorted=result.Sorted;snapshotSortColumn=initialColumn;snapshotSortAscending=initialAsc;
                loading=false;
                if(result.View!=null && !dragSourceActive && !dropTracking &&
                    state.SortColumn==initialColumn && state.Ascending==initialAsc && state.Filter==initialFilter &&
                    String.Equals(state.Query.Trim(),initialQuery,StringComparison.Ordinal))
                {
                    try { CommitView(result.View,all.Count,initialQuery,initialFilter,initialColumn,initialAsc,folder); }
                    catch(Exception) { ApplyView(); }
                }
                else ApplyView();
            }
            catch(OperationCanceledException) {}
            catch(Exception ex)
            {
                if(closed || generation!=scanSerial || state!=Active || !SamePath(state.Folder,folder)) return;
                loading=false; folderReady=false; viewPending=false; deferredView=false; deferredSelectAll=false;
                StopWatching();
                if(ex is DirectoryNotFoundException && historyNext.HasValue)
                {
                    var source=historyNext.Value?state.Forward:state.Back;
                    var dest=historyNext.Value?state.Back:state.Forward;
                    if(source.Count>0)
                    {
                        state.Folder=source[source.Count-1]; source.RemoveAt(source.Count-1);
                        ActivateTab(historyNext,historyOrigin); return;
                    }
                    if(!String.IsNullOrEmpty(historyOrigin) && !SamePath(state.Folder,historyOrigin))
                    {
                        if(dest.Count>0 && SamePath(dest[dest.Count-1],historyOrigin)) dest.RemoveAt(dest.Count-1);
                        state.Folder=historyOrigin; ActivateTab(); return;
                    }
                }
                snapshotFolder=null; displayedFolder=null; all=new List<FileEntry>(); SetRows(new List<FileEntry>());
                ShowListOverlay("Не удалось открыть папку.\n\n"+ex.Message+"\n\nПопробуйте перейти назад или обновить.");
                subtitle.Text="Ошибка доступа"; status.Text="Файлы недоступны";
                UpdateCommands();
            }
            finally
            {
                if(scanJob==cts) scanJob=null;
                cts.Dispose();
                SchedulePendingWatch();
            }
        }

        void ApplyView() { ApplyView(false); }
        async void ApplyView(bool selectAll)
        {
            if(closed || Active==null) return;
            if(selectAll) deferredSelectAll=true;
            SetViewPending("Подготовка списка…");
            if(loading || dragSourceActive || dropTracking)
            {
                deferredView=true; return;
            }
            TabState state=Active;
            string folder=state.Folder;
            if(!SamePath(snapshotFolder,folder))
            {
                // No usable snapshot: retain the explicit loading/error state and let
                // the scan, not a stale filter, establish a new list.
                deferredView=false; viewPending=false;
                if(scanJob==null)
                {
                    ShowListOverlay("Список недоступен. Обновите папку (F5).");
                    subtitle.Text="Нет данных"; status.Text="Требуется обновление";
                    UpdateCommands();
                }
                return;
            }
            deferredView=false;
            Cancel(ref filterJob);
            int generation=++filterSerial, scanGeneration=scanSerial;
            var cts=new CancellationTokenSource(); filterJob=cts;
            List<FileEntry> input=all;
            string q=state.Query.Trim(); int column=state.SortColumn; bool asc=state.Ascending; int filter=state.Filter;
            try
            {
                bool alreadySorted=snapshotSorted && snapshotSortColumn==column && snapshotSortAscending==asc;
                List<FileEntry> previous=SamePath(displayedFolder,folder)?shown:null;
                List<FileEntry> result=await Task.Run(delegate
                {
                    return ReuseEquivalentRows(BuildView(input,q,filter,column,asc,alreadySorted,cts.Token),previous,cts.Token);
                },cts.Token);
                if(closed || generation!=filterSerial || scanGeneration!=scanSerial || state!=Active ||
                   !SamePath(state.Folder,folder) || !Object.ReferenceEquals(input,all) || cts.IsCancellationRequested) return;
                if(dragSourceActive || dropTracking) { deferredView=true; return; }
                CommitView(result,input.Count,q,filter,column,asc,folder);
            }
            catch(OperationCanceledException) {}
            catch(Exception ex)
            {
                if(closed || generation!=filterSerial || scanGeneration!=scanSerial || Active!=state ||
                   !SamePath(state.Folder,folder) || !Object.ReferenceEquals(input,all)) return;
                if(dragSourceActive || dropTracking) { deferredView=true; return; }
                // Preserve the actual directory contents on a failed sort/filter.
                // Clear the controls to match this explicitly unfiltered fallback.
                syncing=true;
                state.Query=""; state.Filter=0; search.Clear(); filterChoice.SelectedIndex=0;
                syncing=false; deferredSelectAll=false;
                try
                {
                    CommitView(new List<FileEntry>(input),input.Count,"",0,column,asc,folder);
                    subtitle.Text="Показан полный список без фильтра";
                    status.Text="Сортировка или фильтр не применены  ·  "+ex.Message;
                }
                catch
                {
                    folderReady=false; viewPending=false; displayedFolder=null;
                    ShowListOverlay("Не удалось отобразить список.\n\n"+ex.Message+"\n\nНажмите F5.");
                    subtitle.Text="Ошибка отображения"; status.Text="Требуется обновление"; UpdateCommands();
                }
            }
            finally
            {
                if(filterJob==cts) filterJob=null;
                cts.Dispose();
                SchedulePendingWatch();
            }
        }
        void CommitView(List<FileEntry> result,int total,string query,int filter,int column,bool asc,string folder)
        {
            bool same=SamePath(displayedFolder,folder);
            bool unchanged=same && Object.ReferenceEquals(shown,result);
            string[] retain=!unchanged && same && files.SelectedIndices.Count<=1000?SelectedPaths():new string[0];
            if(!unchanged) SetRows(result);
            displayedFolder=folder; folderReady=true; viewPending=false; deferredView=false;
            if(retain.Length>0)
            {
                var selectedPaths=new HashSet<string>(retain,StringComparer.OrdinalIgnoreCase);
                for(int i=0;i<result.Count && selectedPaths.Count>0;i++)
                    if(selectedPaths.Remove(result[i].Path)) files.SelectedIndices.Add(i);
            }
            for(int i=0;i<files.Columns.Count;i++)
                files.Columns[i].Text=columnNames[i]+(i==column?(asc?"  ↑":"  ↓"):"");
            bool filtered=query.Length>0 || filter!=0;
            if(result.Count==0)
            {
                string message=filtered?"Ничего не найдено по выбранным условиям.":"В папке нет отображаемых объектов.";
                if(!hidden.Checked) message+="\n\nСкрытые объекты не показываются.";
                ShowListOverlay(message);
            }
            else ShowCommittedRows();
            subtitle.Text=filtered?"Найдено: "+result.Count.ToString("N0")+" из "+total.ToString("N0"):"Всего объектов: "+total.ToString("N0");
            status.Text="Объектов: "+result.Count.ToString("N0")+(filtered?" / "+total.ToString("N0")+"  ·  Фильтр активен":"")+
                (hidden.Checked?"  ·  Скрытые показаны":"  ·  Скрытые выключены");
            if(Active!=null && !String.IsNullOrEmpty(Active.RevealPath))
            {
                string reveal=Active.RevealPath;
                Active.RevealPath=null;
                int index=result.FindIndex(x=>SamePath(x.Path,reveal));
                if(index>=0)
                {
                    LVITEM clear=new LVITEM {state=0,stateMask=3};
                    SendMessage(files.Handle,0x102B,new IntPtr(-1),ref clear);
                    files.SelectedIndices.Add(index);
                    files.EnsureVisible(index);
                }
                else status.Text+="  ·  Объект не отображается в этой папке";
            }
            if(deferredSelectAll) { deferredSelectAll=false; SelectAllRows(); }
            UpdateCommands(); UpdateSelection();
        }

        void SetRows(List<FileEntry> next)
        {
            next=next??new List<FileEntry>();
            files.BeginUpdate();
            try
            {
                // One atomic backing-list change and one native count update.
                // Never transiently set count=0 for a nonempty replacement.
                if(files.IsHandleCreated && files.VirtualListSize>0)
                {
                    LVITEM clear=new LVITEM {state=0,stateMask=3};
                    SendMessage(files.Handle,0x102B,new IntPtr(-1),ref clear);
                }
                ClearRowCache(); shown=next;
                if(files.VirtualListSize!=shown.Count) files.VirtualListSize=shown.Count;
                if(files.IsHandleCreated && shown.Count>0)
                {
                    int top=SendMessage(files.Handle,0x1027,IntPtr.Zero,IntPtr.Zero).ToInt32();
                    if(top>=shown.Count) files.EnsureVisible(shown.Count-1);
                    top=Math.Max(0,Math.Min(top,shown.Count-1));
                    int visible=Math.Max(2,files.ClientSize.Height/Math.Max(1,images.ImageSize.Height)+3);
                    SendMessage(files.Handle,0x1015,new IntPtr(top),new IntPtr(Math.Min(shown.Count-1,top+visible)));
                }
                files.Invalidate();
            }
            finally { files.EndUpdate(); }
            UpdateSelection();
        }

        // The native custom-draw callbacks in a paint cycle share header
        // geometry and selection state. Outside WM_PAINT we always query live.
        sealed class ThumbEntry { internal string Key; internal Bitmap Bitmap; }
        sealed class ThumbRequest { internal string Key,Descriptor; internal int Size,Epoch; }
        readonly Dictionary<string,LinkedListNode<ThumbEntry>> customThumbs=new Dictionary<string,LinkedListNode<ThumbEntry>>(StringComparer.Ordinal);
        readonly LinkedList<ThumbEntry> thumbLru=new LinkedList<ThumbEntry>();
        readonly Queue<ThumbRequest> thumbQueue=new Queue<ThumbRequest>();
        readonly HashSet<string> thumbPending=new HashSet<string>(StringComparer.Ordinal);
        readonly System.Windows.Forms.Timer iconPaintTimer=new System.Windows.Forms.Timer();
        int thumbWorkers,thumbEpoch;
        bool folderIconsReady;
        async void WarmFolderIcons()
        {
            try { await Task.Run(delegate { FolderIcons.Get(home); }); }
            catch { }
            if(closed) return;
            folderIconsReady=true;
            ClearRowCache();files.Invalidate();sidebar.Invalidate();RenderTabs();
        }
        string GetFolderDescriptor(string path)
        {
            // First metadata load happens on a worker, not in native painting.
            return folderIconsReady?FolderIcons.Get(path):null;
        }
        bool DrawFolderIcon(Graphics g,string descriptor,Rectangle bounds)
        {
            if(String.IsNullOrEmpty(descriptor)) return false;
            if(!descriptor.StartsWith("custom:",StringComparison.Ordinal)) return folderIconCache.Draw(g,descriptor,bounds);
            int size=Math.Min(128,Math.Min(bounds.Width,bounds.Height));
            if(size<2) return false;
            string key=descriptor+"@"+size.ToString(System.Globalization.CultureInfo.InvariantCulture);
            LinkedListNode<ThumbEntry> node;
            if(customThumbs.TryGetValue(key,out node))
            {
                thumbLru.Remove(node);thumbLru.AddFirst(node);
                if(node.Value.Bitmap==null) return false;
                g.DrawImageUnscaled(node.Value.Bitmap,bounds.X+(bounds.Width-size)/2,bounds.Y+(bounds.Height-size)/2);
                return true;
            }
            // Bounded queue and two workers: scrolling thousands of folders never
            // decodes all their images nor reads user icon files on the paint thread.
            if(thumbPending.Count<64 && thumbPending.Add(key))
            {
                thumbQueue.Enqueue(new ThumbRequest{Key=key,Descriptor=descriptor,Size=size,Epoch=thumbEpoch});
                StartThumbWorkers();
            }
            return false;
        }
        void StartThumbWorkers()
        {
            while(!closed && thumbWorkers<2 && thumbQueue.Count>0)
            {
                ThumbRequest request=thumbQueue.Dequeue();
                thumbWorkers++;LoadThumb(request);
            }
        }
        static Bitmap PrepareCustomThumb(ThumbRequest request)
        {
            Bitmap target=null;
            try
            {
                using(var source=FolderIcons.LoadCustom(request.Descriptor))
                {
                    if(source==null || source.Width<1 || source.Height<1) return null;
                    target=new Bitmap(request.Size,request.Size,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    using(var g=Graphics.FromImage(target))
                    {
                        g.Clear(Color.Transparent);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                        float scale=Math.Min(request.Size/(float)source.Width,request.Size/(float)source.Height);
                        int w=Math.Max(1,(int)Math.Round(source.Width*scale)),h=Math.Max(1,(int)Math.Round(source.Height*scale));
                        g.DrawImage(source,new Rectangle((request.Size-w)/2,(request.Size-h)/2,w,h));
                    }
                    return target;
                }
            }
            catch { if(target!=null)target.Dispose();return null; }
        }
        async void LoadThumb(ThumbRequest request)
        {
            Bitmap bitmap=null;
            try { bitmap=await Task.Run(delegate{return PrepareCustomThumb(request);}); }
            catch { }
            finally
            {
                thumbWorkers--;
                if(!closed && request.Epoch==thumbEpoch)
                {
                    thumbPending.Remove(request.Key);
                    var entry=new ThumbEntry{Key=request.Key,Bitmap=bitmap};
                    var node=thumbLru.AddFirst(entry);customThumbs[request.Key]=node;
                    while(thumbLru.Count>96)
                    {
                        var last=thumbLru.Last;thumbLru.RemoveLast();customThumbs.Remove(last.Value.Key);
                        if(last.Value.Bitmap!=null)last.Value.Bitmap.Dispose();
                    }
                    if(!iconPaintTimer.Enabled)iconPaintTimer.Start();
                }
                else if(bitmap!=null)bitmap.Dispose();
                StartThumbWorkers();
            }
        }
        void ClearAsyncThumbs()
        {
            ++thumbEpoch;thumbQueue.Clear();thumbPending.Clear();
            foreach(ThumbEntry entry in thumbLru)if(entry.Bitmap!=null)entry.Bitmap.Dispose();
            thumbLru.Clear();customThumbs.Clear();
            iconPaintTimer.Stop();
        }

        sealed class PaintAwareListView : ListView
        {
            int paintDepth;
            internal Action PaintBeginning;
            internal bool InPaintCycle { get { return paintDepth>0; } }
            protected override void WndProc(ref Message m)
            {
                bool painting=m.Msg==0x000F || m.Msg==0x0318; // WM_PAINT / WM_PRINTCLIENT
                if(painting)
                {
                    if(paintDepth++==0 && PaintBeginning!=null) PaintBeginning();
                }
                try { base.WndProc(ref m); }
                finally { if(painting) paintDepth--; }
            }
        }
        sealed class RowPresentation
        {
            internal ListViewItem Item;
            internal string FolderDescriptor;
        }
        RowPresentation RowAt(int index)
        {
            List<FileEntry> snapshot=shown;
            if(index<0 || index>=snapshot.Count || snapshot[index]==null) return null;
            RowPresentation result;
            if(rowCache.TryGetValue(index,out result)) return result;
            FileEntry f=snapshot[index];
            string modified=f.Modified==DateTime.MinValue?"":f.Modified.ToLocalTime().ToString("dd.MM.yyyy  HH:mm");
            string size=f.IsDirectory?"":FileEngine.FormatSize(f.Size);
            var item=new ListViewItem(new[]{f.Name??"",f.Type??"",size,modified,f.IsDirectory?"":f.Extension??""},IconFor(f));
            item.ToolTipText=f.Name+"\n"+f.Path+"\nТип: "+f.Type+"\nРазмер: "+(f.IsDirectory?"Папка":size)+"\nИзменён: "+modified;
            item.BackColor=index%2==0?Surface:Color.FromArgb(248,250,253);
            result=new RowPresentation {Item=item,FolderDescriptor=f.IsDirectory?GetFolderDescriptor(f.Path):null};
            if(rowCache.Count>=512)
            {
                int old=rowCacheOrder.Dequeue(); rowCache.Remove(old);
            }
            rowCache.Add(index,result);rowCacheOrder.Enqueue(index);
            return result;
        }
        void ClearRowCache()
        {
            rowCache.Clear();rowCacheOrder.Clear();
        }
        void RetrieveRow(object sender,RetrieveVirtualItemEventArgs e)
        {
            var row=RowAt(e.ItemIndex);
            e.Item=row==null?new ListViewItem(new[]{"","","","",""},-1):row.Item;
        }

        [DllImport("user32.dll",EntryPoint="SendMessageW",CharSet=CharSet.Unicode)]
        static extern IntPtr SendHeaderRect(IntPtr hwnd,uint msg,IntPtr wParam,ref NativeRect rect);
        [DllImport("user32.dll")]
        static extern int MapWindowPoints(IntPtr from,IntPtr to,ref NativeRect rect,uint points);

        bool EnsureHeaderGeometry()
        {
            if(files.InPaintCycle && headerGeometryValid) return true;
            if(!files.IsHandleCreated || files.Columns.Count==0) return false;
            int count=files.Columns.Count;
            if(headerGeometry.Length!=count) headerGeometry=new Rectangle[count];
            IntPtr header=SendMessage(files.Handle,0x101F,IntPtr.Zero,IntPtr.Zero);
            if(header==IntPtr.Zero) return false;
            for(int i=0;i<count;i++)
            {
                NativeRect r=new NativeRect();
                if(SendHeaderRect(header,0x1207,new IntPtr(i),ref r)==IntPtr.Zero) return false;
                MapWindowPoints(header,files.Handle,ref r,2);
                if(r.Right<=r.Left) return false;
                headerGeometry[i]=new Rectangle(r.Left,0,r.Right-r.Left,1);
            }
            headerGeometryValid=files.InPaintCycle;
            return true;
        }
        Rectangle CachedColumnBounds(int index,Rectangle row)
        {
            if(index<0 || index>=headerGeometry.Length || row.Height<=0) return Rectangle.Empty;
            Rectangle h=headerGeometry[index];
            return new Rectangle(h.X,row.Y,h.Width,row.Height);
        }
        uint PaintItemState(int index)
        {
            if(!files.InPaintCycle) return NativeItemState(index,3);
            uint native;
            if(!paintStates.TryGetValue(index,out native))
            { native=NativeItemState(index,3);paintStates[index]=native; }
            return native;
        }

        void DrawFileRow(object sender,DrawListViewItemEventArgs e)
        {
            if(SystemInformation.HighContrast || e.ItemIndex<0 || e.ItemIndex>=shown.Count ||
               e.Item==null || e.Item.SubItems.Count<files.Columns.Count || e.Bounds.Height<1)
            { e.DrawDefault=true; return; }
            try
            {
                if(!EnsureHeaderGeometry()) { e.DrawDefault=true; return; }
                uint native=PaintItemState(e.ItemIndex);
                // Common-controls can notify DrawItem without DrawSubItem on hover
                // or partial invalidation. Always paint the whole visible row here.
                for(int i=0;i<files.Columns.Count;i++)
                {
                    Rectangle bounds=CachedColumnBounds(i,e.Bounds);
                    if(bounds.IntersectsWith(files.ClientRectangle))
                        PaintFileCell(e.Graphics,e.Item,e.ItemIndex,i,bounds,native);
                }
            }
            catch(Exception) { e.DrawDefault=true; }
        }
        void DrawFileCell(object sender,DrawListViewSubItemEventArgs e)
        {
            if(SystemInformation.HighContrast || e.ItemIndex<0 || e.ItemIndex>=shown.Count ||
               e.Item==null || e.SubItem==null || e.ColumnIndex<0 || e.ColumnIndex>=files.Columns.Count)
            { e.DrawDefault=true; return; }
            try
            {
                if(!EnsureHeaderGeometry()) { e.DrawDefault=true; return; }
                Rectangle bounds=CachedColumnBounds(e.ColumnIndex,e.Bounds);
                if(bounds.Width<1 || bounds.Height<1) { e.DrawDefault=true; return; }
                if(!bounds.IntersectsWith(files.ClientRectangle)) return;
                PaintFileCell(e.Graphics,e.Item,e.ItemIndex,e.ColumnIndex,bounds,PaintItemState(e.ItemIndex));
            }
            catch(Exception) { e.DrawDefault=true; }
        }
        void PaintFileCell(Graphics g,ListViewItem item,int index,int column,Rectangle bounds,uint native)
        {
            bool selected=(native&2)!=0;
            bool focused=files.Focused && (native&1)!=0;
            bool dropping=index==dropRow;
            Color fill=dropping?Color.FromArgb(215,242,232):selected?(files.Focused?Color.FromArgb(222,236,255):Color.FromArgb(234,241,251)):
                (index%2==0?Surface:Color.FromArgb(249,251,253));
            Rectangle viewport=Rectangle.Intersect(files.ClientRectangle,bounds);
            if(viewport.Width<1 || viewport.Height<1) return;
            var clip=g.Save();
            try
            {
                g.SetClip(viewport,CombineMode.Intersect);
                using(var brush=new SolidBrush(fill)) g.FillRectangle(brush,bounds);
                int left=bounds.Left+Px(9), right=bounds.Right-Px(9);
                if(column==0)
                {
                    int sz=images.ImageSize.Width;
                    if(selected) using(var b=new SolidBrush(Accent)) g.FillRectangle(b,bounds.Left+Px(2),bounds.Top+Px(4),Px(2),Math.Max(1,bounds.Height-Px(8)));
                    bool custom=false;
                    if(index>=0 && index<shown.Count)
                    {
                        RowPresentation row=RowAt(index);
                        if(row!=null) custom=DrawFolderIcon(g,row.FolderDescriptor,new Rectangle(left,bounds.Top+(bounds.Height-sz)/2,sz,sz));
                    }
                    if(!custom && item.ImageIndex>=0 && item.ImageIndex<images.Images.Count) images.Draw(g,left,bounds.Top+(bounds.Height-sz)/2,item.ImageIndex);
                    left+=sz+Px(7);
                }
                string text=column<item.SubItems.Count?item.SubItems[column].Text:"";
                Color ink=column==0?Ink:Color.FromArgb(69,85,109);
                if(right>left)
                    TextRenderer.DrawText(g,text,files.Font,new Rectangle(left,bounds.Top,right-left,bounds.Height),ink,
                        TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.PreserveGraphicsClipping|
                        (column==2?TextFormatFlags.Right:TextFormatFlags.Left));
                if(focused || dropping)
                {
                    using(var pen=new Pen(dropping?Color.FromArgb(46,151,114):Color.FromArgb(166,192,230)))
                    { g.DrawLine(pen,bounds.Left,bounds.Top,bounds.Right,bounds.Top); g.DrawLine(pen,bounds.Left,bounds.Bottom-1,bounds.Right,bounds.Bottom-1); }
                }
            }
            finally { g.Restore(clip); }
        }

        void FitNameColumn()
        {
            if(files.Columns.Count!=5) return;
            int available=files.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-Px(6);
            string[] contentExamples={"Длинное имя файла", "DOCX-файл", "1024,9 МБ", "31.12.2026  23:59", "Расширение  ↓"};
            int[] minLogical={225,125,108,166,120};
            int[] widths=new int[5];
            int total=0;
            for(int i=0;i<5;i++)
            {
                int label=TextRenderer.MeasureText(columnNames[i]+"  ↓",files.Font).Width+Px(18);
                int example=TextRenderer.MeasureText(contentExamples[i],files.Font).Width+Px(20);
                widths[i]=Math.Max(Px(minLogical[i]),Math.Max(label,example+(i==0?images.ImageSize.Width:0)));
                total+=widths[i];
            }
            int excess=Math.Max(0,available-total), used=0;
            int[] weight={52,17,9,14,8};
            for(int i=0;i<5;i++)
            {
                int extra=i==4?excess-used:excess*weight[i]/100; used+=extra;
                int width=widths[i]+extra;
                if(files.Columns[i].Width!=width) files.Columns[i].Width=width;
            }
        }

        string[] SelectedPaths()
        {
            var result=new List<string>();
            foreach(int i in files.SelectedIndices) if(i>=0 && i<shown.Count) result.Add(shown[i].Path);
            return result.ToArray();
        }
        void UpdateSelection()
        {
            int count=files.SelectedIndices.Count;
            if(count==0) { selection.Text=""; return; }
            long bytes=0; int sizeCount=0;
            // Avoid O(N) work on every event during a Ctrl+A selection of huge lists.
            if(count<=2500)
                foreach(int i in files.SelectedIndices) if(i>=0 && i<shown.Count && !shown[i].IsDirectory) { long size=Math.Max(0,shown[i].Size); if(bytes<=long.MaxValue-size) bytes+=size; sizeCount++; }
            selection.Text="Выбрано: "+count.ToString("N0")+(sizeCount==0?"":"  ·  "+FileEngine.FormatSize(bytes));
        }
        void UpdateCommands()
        {
            TabState state=Active;
            bool ready=state!=null && !loading && folderReady && !operationBusy;
            bool canSelect=ready && files.SelectedIndices.Count>0;
            back.Enabled=state!=null && state.Back.Count>0;
            forward.Enabled=state!=null && state.Forward.Count>0;
            up.Enabled=state!=null;
            refresh.Enabled=state!=null;
            newFolder.Enabled=ready; paste.Enabled=ready; open.Enabled=canSelect;
            copy.Enabled=canSelect; cut.Enabled=canSelect; remove.Enabled=canSelect;
            rename.Enabled=canSelect && files.SelectedIndices.Count==1;
            props.Enabled=canSelect && files.SelectedIndices.Count==1;
            if(globalSearch!=null && storage!=null) globalSearch.Enabled=storage.Enabled=!operationBusy && !dragSourceActive && !dropTracking;
        }
        async void OpenSelected()
        {
            if(loading || !folderReady || operationBusy || files.SelectedIndices.Count==0) return;
            int i=files.SelectedIndices[0];
            if(i<0 || i>=shown.Count) return;
            FileEntry f=shown[i];
            if(f.IsDirectory) Navigate(f.Path,true);
            else
            {
                try { await FileOps.OpenAsync(this,f.Path); }
                catch(Exception ex) { if(!closed) ShowError("Не удалось открыть объект",ex); }
            }
        }
        void RunAction(Action action)
        {
            try { action(); } catch(Exception ex) { ShowError("Не удалось выполнить действие",ex); }
        }
        void CopySelection(bool isCut)
        {
            if(loading || !folderReady || operationBusy) return;
            string[] paths=SelectedPaths();
            if(paths.Length==0) return;
            RunAction(delegate { FileOps.CopyPaths(paths,isCut); status.Text=(isCut?"Вырезано: ":"Скопировано: ")+paths.Length; });
        }
        async void Paste()
        {
            if(Active==null || loading || !folderReady || operationBusy) return;
            string folder=Active.Folder;
            operationBusy=true; UpdateCommands();
            try { await FileOps.PasteAsync(folder,this); }
            catch(Exception ex) { if(!closed) ShowError("Ошибка вставки",ex); }
            finally { operationBusy=false; if(!closed) { UpdateCommands(); if(Active!=null && SamePath(Active.Folder,folder)) { watchPending=false; watchTimer.Stop(); Reload(); } else ResumeDeferredView(); } }
        }
        async void DeleteSelected()
        {
            if(Active==null || loading || !folderReady || operationBusy) return;
            string folder=Active.Folder; string[] paths=SelectedPaths();
            if(paths.Length==0) return;
            operationBusy=true; UpdateCommands();
            try { await FileOps.DeleteAsync(paths,this); }
            catch(Exception ex) { if(!closed) ShowError("Ошибка удаления",ex); }
            finally { operationBusy=false; if(!closed) { UpdateCommands(); if(Active!=null && SamePath(Active.Folder,folder)) { watchPending=false; watchTimer.Stop(); Reload(); } else ResumeDeferredView(); } }
        }
        void RenameSelected()
        {
            if(loading || !folderReady || operationBusy) return;
            string[] paths=SelectedPaths();
            if(paths.Length!=1) return;
            RunFileActionAndReload(delegate { FileOps.Rename(paths[0],this); });
        }
        void CreateFolder()
        {
            if(Active==null || loading || !folderReady || operationBusy) return;
            string folder=Active.Folder;
            RunFileActionAndReload(delegate { FileOps.NewFolder(folder,this); });
        }
        void RunFileActionAndReload(Action action)
        {
            if(operationBusy) return;
            operationBusy=true; UpdateCommands();
            try { RunAction(action); }
            finally
            {
                operationBusy=false;
                if(!closed) { UpdateCommands(); watchPending=false; watchTimer.Stop(); Reload(); }
            }
        }
        async void UndoFileAction()
        {
            if(closed || operationBusy || dragSourceActive || dropTracking) return;
            bool shouldRefresh=FileOps.CanUndo;
            operationBusy=true; UpdateCommands();
            try { await FileOps.UndoAsync(this); }
            catch(Exception ex) { if(!closed) ShowError("Не удалось отменить действие",ex); }
            finally
            {
                operationBusy=false;
                if(!closed)
                {
                    UpdateCommands();
                    if(shouldRefresh && Active!=null) { watchPending=false; watchTimer.Stop(); Reload(); }
                    else ResumeDeferredView();
                }
            }
        }
        void PropertiesSelected()
        {
            if(loading || !folderReady || operationBusy) return;
            string[] paths=SelectedPaths();
            if(paths.Length==1) RunAction(delegate { FileOps.Properties(paths[0],this); });
        }
        void ShowError(string text,Exception ex)
        { MessageBox.Show(this,ex.Message,text,MessageBoxButtons.OK,MessageBoxIcon.Warning); }

        void KnownPlacesChanged(object sender,EventArgs e)
        {
            if(closed || !IsHandleCreated || Interlocked.Exchange(ref placesUiQueued,1)!=0) return;
            try { BeginInvoke((MethodInvoker)delegate { Interlocked.Exchange(ref placesUiQueued,0); if(!closed) FillPlaces(); }); }
            catch(InvalidOperationException) { Interlocked.Exchange(ref placesUiQueued,0); }
        }
        static bool Matches(FileEntry item,string q,int filter)
        {
            if(filter==1 && !item.IsDirectory) return false;
            if(filter>=2 && item.IsDirectory) return false;
            if(filter>=3)
            {
                int icon=IconFor(item);
                if(filter==3 && icon!=3 || filter==4 && icon!=6 || filter==5 && icon!=7 || filter==6 && icon!=4) return false;
            }
            if(q.Length==0) return true;
            if(q.StartsWith("ext:",StringComparison.OrdinalIgnoreCase) || q.StartsWith("*.",StringComparison.Ordinal))
            {
                string ext=q.StartsWith("ext:",StringComparison.OrdinalIgnoreCase)?q.Substring(4).Trim():q.Substring(1);
                if(ext.Length>0 && ext[0]!='.') ext="."+ext;
                return !item.IsDirectory && String.Equals(item.Extension,ext,StringComparison.OrdinalIgnoreCase);
            }
            return item.Name.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0;
        }
        FileEntry SelectedEntry()
        {
            if(files.SelectedIndices.Count!=1) return null;
            int i=files.SelectedIndices[0];
            return i>=0 && i<shown.Count?shown[i]:null;
        }
        string FolderForPin()
        {
            if(files.SelectedIndices.Count==0) return Active==null?null:Active.Folder;
            var f=SelectedEntry(); return f!=null && f.IsDirectory?f.Path:null;
        }
        void ChangeSelectedFolderIcon()
        {
            if(Active==null || !folderReady || loading || operationBusy) return;
            ChangeFolderIcon(FolderForPin());
        }
        async void ChangeFolderIcon(string folder)
        {
            if(String.IsNullOrWhiteSpace(folder) || operationBusy) return;
            operationBusy=true; UpdateCommands();
            try
            {
                string imported,preset; bool reset;
                using(var dialog=new FolderIconDialog(folder,FolderIcons.Get(folder),folderIconCache))
                {
                    if(dialog.ShowDialog(this)!=DialogResult.OK || !dialog.Changed) return;
                    imported=dialog.ImportPath; preset=dialog.PresetId; reset=dialog.ResetSelected;
                }
                if(imported!=null)
                {
                    status.Text="Проверка и сохранение значка…";
                    await Task.Run(delegate { FolderIcons.SetCustom(folder,imported); });
                    if(closed) return;
                    // Retry a previously cached failure if the same content was restored.
                    folderIconCache.Invalidate(FolderIcons.Get(folder));
                }
                else if(reset) FolderIcons.Reset(folder);
                else if(preset!=null) FolderIcons.SetPreset(folder,preset);
                else return;
                if(!closed)
                {
                    folderIconsReady=true;ClearAsyncThumbs();ClearRowCache(); files.Invalidate(); sidebar.Invalidate(); RenderTabs();
                    status.Text="Значок обновлён только в Pulse Explorer";
                }
            }
            catch(Exception ex) { if(!closed) ShowError("Не удалось сохранить значок папки",ex); }
            finally
            {
                operationBusy=false;
                if(!closed)
                {
                    UpdateCommands();
                    ResumeDeferredView();
                }
            }
        }
        void ReopenTab() { if(closedTabs.Count>0) AddTab(closedTabs.Pop()); }
        void CreateText()
        {
            if(Active==null || loading || !folderReady || operationBusy) return;
            string folder=Active.Folder;
            RunFileActionAndReload(delegate { FileOps.NewTextFile(folder,this); });
        }
        void OpenInTab()
        {
            FileEntry f=SelectedEntry();
            if(f!=null && f.IsDirectory) AddTab(f.Path);
            else if(files.SelectedIndices.Count==0 && Active!=null) AddTab(Active.Folder);
        }
        void CopyPathSelection()
        {
            if(Active==null || !folderReady || loading || operationBusy) return;
            var paths=SelectedPaths();
            if(paths.Length==0) paths=new[]{Active.Folder};
            RunAction(delegate { FileOps.CopyFullPath(paths); status.Text="Скопированы пути: "+paths.Length; });
        }
        void OpenSystemExplorer()
        {
            if(Active==null || !folderReady || loading || operationBusy || files.SelectedIndices.Count>1) return;
            FileEntry f=SelectedEntry();
            RunAction(delegate { FileOps.OpenInExplorer(f==null?Active.Folder:f.Path); });
        }
        void OpenBuiltInExplorer()
        {
            RunAction(delegate
            {
                if(Active!=null && folderReady && !loading)
                {
                    FileOps.OpenInExplorer(Active.Folder);
                    return;
                }
                string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
                using(var process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe){UseShellExecute=false})) {}
            });
        }

        void ShowWindowsIntegration()
        {
            if(closed || operationBusy || dragSourceActive || dropTracking) return;
            operationBusy=true; UpdateCommands();
            try
            {
                using(var dialog=new Form())
                using(var headingFont=new Font("Segoe UI Semibold",17f))
                using(var stateFont=new Font("Segoe UI Semibold",12f))
                {
                    dialog.Text="Интеграция с Windows";
                    dialog.Font=Font; dialog.BackColor=Canvas; dialog.ForeColor=Ink;
                    dialog.AutoScaleMode=AutoScaleMode.Dpi; dialog.AutoScaleDimensions=new SizeF(96,96);
                    dialog.ClientSize=new Size(620,455); dialog.MinimumSize=new Size(480,410);
                    dialog.StartPosition=FormStartPosition.CenterParent;
                    dialog.MinimizeBox=false; dialog.MaximizeBox=false; dialog.ShowInTaskbar=false;
                    var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(18),Margin=new Padding(0),BackColor=Canvas};
                    layout.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
                    layout.RowStyles.Add(new RowStyle(SizeType.Absolute,58));
                    layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                    layout.RowStyles.Add(new RowStyle(SizeType.Absolute,83));
                    layout.RowStyles.Add(new RowStyle(SizeType.Absolute,32));
                    layout.RowStyles.Add(new RowStyle(SizeType.Absolute,45));

                    var heading=new Label{Text="Открытие обычных папок",Font=headingFont,ForeColor=Ink,Dock=DockStyle.Fill,Margin=new Padding(0),TextAlign=ContentAlignment.MiddleLeft};
                    layout.Controls.Add(heading,0,0);
                    var stateLabel=new Label{Text="Проверка состояния…",Font=stateFont,BackColor=Surface,ForeColor=Secondary,Dock=DockStyle.Fill,
                        Margin=new Padding(0,4,0,10),TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(13,0,0,0)};
                    layout.Controls.Add(stateLabel,0,1);

                    var explanation=new TextBox
                    {
                        Text="Экспериментальная интеграция для текущего пользователя Windows. Некоторые обычные папки смогут открываться в Pulse Explorer по умолчанию.\r\n\r\nВстроенный Проводник Windows остаётся доступным, в том числе через Win+E и меню «Ещё». Системные диалоги открытия и сохранения файлов в других приложениях не заменяются. Другие способы запуска папок могут по-прежнему пользоваться системным Проводником.",
                        Multiline=true,ReadOnly=true,BorderStyle=BorderStyle.None,BackColor=Canvas,ForeColor=Ink,Dock=DockStyle.Fill,
                        ScrollBars=ScrollBars.Vertical,TabStop=false,Margin=new Padding(0,0,0,8)
                    };
                    layout.Controls.Add(explanation,0,2);

                    var rescue=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,Padding=new Padding(10,7,9,7),Margin=new Padding(0,3,0,3),BackColor=Surface};
                    rescue.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                    rescue.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,135));
                    rescue.RowStyles.Add(new RowStyle(SizeType.Absolute,22));
                    rescue.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                    var recoveryCaption=new Label{Text="Аварийный возврат настроек",ForeColor=Secondary,Dock=DockStyle.Fill,Margin=new Padding(0,0,0,2),AutoEllipsis=true};
                    rescue.Controls.Add(recoveryCaption,0,0); rescue.SetColumnSpan(recoveryCaption,2);
                    var recoveryPath=new TextBox{ReadOnly=true,BackColor=Canvas,ForeColor=Ink,Dock=DockStyle.Fill,Margin=new Padding(0,4,5,2),BorderStyle=BorderStyle.FixedSingle,AccessibleName="Путь к файлу аварийного возврата"};
                    rescue.Controls.Add(recoveryPath,0,1);
                    var rescueActions=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=false,Margin=new Padding(0),BackColor=Surface};
                    var copyPathButton=(ModernButton)MakeButton("Путь","Скопировать путь файла аварийного возврата",delegate {},61);
                    copyPathButton.Glyph="copy"; copyPathButton.IconOnly=true; copyPathButton.Width=43;
                    var openFolderButton=(ModernButton)MakeButton("Папка","Открыть папку аварийного возврата во встроенном Проводнике",delegate {},61);
                    openFolderButton.Glyph="open"; openFolderButton.IconOnly=true; openFolderButton.Width=43;
                    rescueActions.Controls.Add(copyPathButton); rescueActions.Controls.Add(openFolderButton); rescue.Controls.Add(rescueActions,1,1);
                    layout.Controls.Add(rescue,0,3);
                    var note=new Label{Text="Файл возврата создаётся перед включением интеграции.",ForeColor=Secondary,Dock=DockStyle.Fill,AutoEllipsis=true,Margin=new Padding(0),TextAlign=ContentAlignment.MiddleLeft};
                    layout.Controls.Add(note,0,4);

                    var actions=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=new Padding(0),BackColor=Canvas};
                    actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                    actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,182));
                    actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,94));
                    var toggle=new Button {Text="Включить интеграцию",Dock=DockStyle.Fill,Margin=new Padding(4,3,4,3),FlatStyle=FlatStyle.Flat,ForeColor=Color.White,BackColor=Accent,Cursor=Cursors.Hand,Enabled=false,UseVisualStyleBackColor=false,AccessibleName="Включить или выключить интеграцию с Windows"};
                    toggle.FlatAppearance.BorderSize=0; toggle.FlatAppearance.MouseOverBackColor=Color.FromArgb(27,88,183);
                    var done=new Button{Text="Закрыть",DialogResult=DialogResult.Cancel,Dock=DockStyle.Fill,Margin=new Padding(4,3,0,3),FlatStyle=FlatStyle.Flat,BackColor=Surface,ForeColor=Ink,Cursor=Cursors.Hand,UseVisualStyleBackColor=false};
                    done.FlatAppearance.BorderColor=Line;
                    actions.Controls.Add(toggle,1,0);actions.Controls.Add(done,2,0);layout.Controls.Add(actions,0,5);
                    dialog.Controls.Add(layout);dialog.CancelButton=done;
                    bool? enabled=null; bool executing=false;
                    Action refreshState=delegate
                    {
                        try
                        {
                            enabled=ShellIntegration.IsEnabled();
                            stateLabel.Text=enabled.Value?"●  Включено для текущего пользователя":"○  Выключено";
                            stateLabel.ForeColor=enabled.Value?Color.FromArgb(26,122,86):Secondary;
                            toggle.Text=enabled.Value?"Выключить интеграцию":"Включить интеграцию";
                            toggle.Enabled=!executing;
                        }
                        catch(Exception ex)
                        {
                            enabled=null; toggle.Enabled=false; stateLabel.Text="Не удалось определить состояние";
                            stateLabel.ForeColor=Color.FromArgb(169,67,60); note.Text=ex.Message;
                        }
                        try
                        {
                            string path=ShellIntegration.RecoveryPath;
                            recoveryPath.Text=path??"";
                            copyPathButton.Enabled=!String.IsNullOrEmpty(path);
                            bool recoveryExists=!String.IsNullOrEmpty(path)&&File.Exists(path);
                            openFolderButton.Enabled=!String.IsNullOrEmpty(path)&&Directory.Exists(Path.GetDirectoryName(path));
                            if(enabled.HasValue) note.Text=recoveryExists?
                                "Если Pulse Explorer не запускается, используйте этот файл для возврата.":"Файл возврата создаётся перед включением интеграции.";
                        }
                        catch(Exception ex) { recoveryPath.Text=""; copyPathButton.Enabled=openFolderButton.Enabled=false; note.Text="Путь возврата недоступен: "+ex.Message; }
                    };
                    copyPathButton.Click+=delegate { if(!String.IsNullOrEmpty(recoveryPath.Text)) try { Clipboard.SetText(recoveryPath.Text); note.Text="Путь скопирован."; } catch(Exception ex) {MessageBox.Show(dialog,ex.Message,"Не удалось скопировать",MessageBoxButtons.OK,MessageBoxIcon.Warning);} };
                    openFolderButton.Click+=delegate
                    {
                        try { string folder=Path.GetDirectoryName(recoveryPath.Text); if(!String.IsNullOrEmpty(folder)) FileOps.OpenInExplorer(folder); }
                        catch(Exception ex) {MessageBox.Show(dialog,ex.Message,"Не удалось открыть папку",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
                    };
                    dialog.FormClosing+=delegate(object sender,FormClosingEventArgs e) { if(executing && e.CloseReason==CloseReason.UserClosing) e.Cancel=true; };
                    toggle.Click+=async delegate
                    {
                        if(executing || !enabled.HasValue) return;
                        bool turnOn=!enabled.Value;
                        if(turnOn && MessageBox.Show(dialog,
                            "Включить экспериментальное открытие обычных папок через Pulse Explorer?\r\n\r\nИзменение касается только текущего пользователя. Оно не охватывает все способы открытия папок, системные диалоги или Win+E. Встроенный Проводник не удаляется и не отключается. Перед изменением будет подготовлен файл аварийного возврата; отключить режим можно в этом же меню.",
                            "Подтвердите интеграцию",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                        executing=true; toggle.Enabled=false; done.Enabled=false; copyPathButton.Enabled=false; openFolderButton.Enabled=false;
                        stateLabel.Text=turnOn?"Включение…":"Возврат прежних настроек…"; stateLabel.ForeColor=Secondary;
                        try
                        {
                            await Task.Run(delegate { if(turnOn) ShellIntegration.Enable(); else ShellIntegration.Disable(); });
                            if(dialog.IsDisposed) return;
                            executing=false; done.Enabled=true; refreshState();
                            if(enabled.HasValue && enabled.Value==turnOn)
                            {
                                note.Text=turnOn?"Интеграция включена. Системный Проводник остаётся доступным.":"Интеграция выключена.";
                                status.Text=turnOn?"Интеграция с Windows включена":"Интеграция с Windows выключена";
                            }
                            else
                            {
                                note.Text="Windows не подтвердила ожидаемое состояние. Проверьте настройки.";
                                MessageBox.Show(dialog,note.Text,"Проверка интеграции",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                            }
                        }
                        catch(Exception ex)
                        {
                            if(!dialog.IsDisposed)
                            {
                                executing=false; done.Enabled=true; refreshState();
                                MessageBox.Show(dialog,ex.Message,"Не удалось изменить интеграцию",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                            }
                        }
                        finally { if(!dialog.IsDisposed) {executing=false;done.Enabled=true;toggle.Enabled=enabled.HasValue;} }
                    };
                    dialog.Load+=delegate
                    {
                        Rectangle work=Screen.FromControl(dialog).WorkingArea;
                        int w=Math.Max(320,work.Width-20),h=Math.Max(300,work.Height-20);
                        dialog.MinimumSize=new Size(Math.Min(dialog.MinimumSize.Width,w),Math.Min(dialog.MinimumSize.Height,h));
                        dialog.Size=new Size(Math.Min(dialog.Width,w),Math.Min(dialog.Height,h));
                    };
                    refreshState(); dialog.ShowDialog(this);
                }
            }
            catch(Exception ex) { if(!closed) ShowError("Не удалось открыть интеграцию с Windows",ex); }
            finally
            {
                operationBusy=false;
                if(!closed) { UpdateCommands(); ResumeDeferredView(); }
            }
        }

        async void TogglePin(string folder)
        {
            if(String.IsNullOrEmpty(folder) || pinBusy || !KnownPlaces.HasSnapshot) return;
            pinBusy=true;
            try
            {
                await Task.Run(delegate { if(KnownPlaces.IsPinned(folder)) KnownPlaces.Unpin(folder); else KnownPlaces.Pin(folder); });
                KnownPlaces.RequestRefresh();
            }
            catch(Exception ex) { if(!closed) ShowError("Не удалось изменить быстрый доступ",ex); }
            finally { pinBusy=false; }
        }
        void PinSelection() { if(folderReady && !loading) TogglePin(FolderForPin()); }
        async void HashSelected()
        {
            FileEntry f=SelectedEntry();
            if(f==null || f.IsDirectory || operationBusy || !folderReady || loading) return;
            operationBusy=true; UpdateCommands();
            try { await FileOps.CopyHashAsync(f.Path,this); }
            catch(Exception ex) { if(!closed) ShowError("Не удалось вычислить SHA-256",ex); }
            finally { operationBusy=false; if(!closed) { UpdateCommands(); ResumeDeferredView(); } }
        }
        void ClearRowsSelection()
        {
            if(!files.IsHandleCreated) return;
            LVITEM item=new LVITEM { state=0,stateMask=2 };
            SendMessage(files.Handle,0x102B,new IntPtr(-1),ref item);
            QueueSelectionRefresh(); UpdateCommands(); UpdateSelection();
        }
        void FilterSameExtension()
        {
            FileEntry f=SelectedEntry();
            if(f==null || f.IsDirectory || Active==null) return;
            // A fast filter, then select the resulting set after it has loaded; never loop
            // individual native rows on the UI thread.
            filterChoice.SelectedIndex=0;
            search.Text="ext:"+f.Extension;
            queryTimer.Stop();
            ApplyView(true);
        }
        void StyleMenu(ContextMenuStrip menu)
        {
            menu.Renderer=new ToolStripProfessionalRenderer(new MenuPalette()); menu.ShowImageMargin=false;
            menu.Font=Font; menu.ForeColor=Ink; menu.Padding=new Padding(3);
        }
        ToolStripMenuItem MenuItem(ContextMenuStrip menu,string text,string key,Action action)
        {
            var item=new ToolStripMenuItem(text) { ShortcutKeyDisplayString=key, Padding=new Padding(7,3,7,3) };
            item.Click+=delegate { action(); }; menu.Items.Add(item); return item;
        }
        void OpenGlobalSearch()
        {
            if(closed || operationBusy || dragSourceActive || dropTracking) return;
            using(var dialog=new PulseSearch(Active==null?home:Active.Folder,delegate(string folder,string item){ if(!closed) AddTab(folder,item); }))
                dialog.ShowDialog(this);
        }
        void OpenStorage() { OpenStorage(Active==null?home:Active.Folder); }
        void OpenStorage(string scope)
        {
            if(closed || operationBusy || dragSourceActive || dropTracking) return;
            using(var dialog=new PulseStorage(scope,delegate(string folder,string item){ if(!closed) AddTab(folder,item); }))
                dialog.ShowDialog(this);
        }
        void SetupMenus()
        {
            foreach(var menu in new[]{createMenu,moreMenu,placeMenu,tabsMenu,context,breadcrumbMenu}) StyleMenu(menu);
            MenuItem(createMenu,"Новая папка","Ctrl+Shift+N",CreateFolder);
            MenuItem(createMenu,"Текстовый файл (.txt)","",CreateText);
            var openMore=MenuItem(moreMenu,"Открыть","Enter",OpenSelected);
            var cutMore=MenuItem(moreMenu,"Вырезать","Ctrl+X",delegate {CopySelection(true);});
            var renameMore=MenuItem(moreMenu,"Переименовать","F2",RenameSelected);
            var undoMore=MenuItem(moreMenu,"Отменить действие","Ctrl+Z",UndoFileAction);
            moreMenu.Items.Add(new ToolStripSeparator());
            var path=MenuItem(moreMenu,"Копировать полный путь","Ctrl+Shift+C",CopyPathSelection);
            var shell=MenuItem(moreMenu,"Открыть в Проводнике","",OpenSystemExplorer);
            var pin=MenuItem(moreMenu,"Закрепить папку","",PinSelection);
            var folderIcon=MenuItem(moreMenu,"Изменить значок папки","",ChangeSelectedFolderIcon);
            var hash=MenuItem(moreMenu,"SHA-256 файла","",HashSelected);
            var prop=MenuItem(moreMenu,"Свойства","Alt+Enter",PropertiesSelected);
            moreMenu.Items.Add(new ToolStripSeparator());
            var allItem=MenuItem(moreMenu,"Выделить всё","Ctrl+A",SelectAllRows);
            var clear=MenuItem(moreMenu,"Снять выделение","Esc",ClearRowsSelection);
            moreMenu.Items.Add(new ToolStripSeparator());
            var showHidden=MenuItem(moreMenu,"Показывать скрытые файлы","",delegate {hidden.Checked=!hidden.Checked;});
            MenuItem(moreMenu,"Обновить папку","F5",Reload);
            moreMenu.Items.Add(new ToolStripSeparator());
            var searchMore=MenuItem(moreMenu,"Pulse Search • Поиск по ПК","Ctrl+Shift+F",OpenGlobalSearch);
            var storageMore=MenuItem(moreMenu,"Pulse Storage • Анализ дисков","Ctrl+Shift+S",OpenStorage);
            moreMenu.Items.Add(new ToolStripSeparator());
            MenuItem(moreMenu,"Открыть встроенный Проводник Windows","",OpenBuiltInExplorer);
            var integration=MenuItem(moreMenu,"Интеграция с Windows…","",ShowWindowsIntegration);
            moreMenu.Opening+=delegate
            {
                bool ready=Active!=null && folderReady && !loading && !operationBusy;
                FileEntry f=SelectedEntry(); string folder=FolderForPin();
                openMore.Enabled=ready && files.SelectedIndices.Count>0;
                cutMore.Enabled=openMore.Enabled; renameMore.Enabled=ready && f!=null;
                undoMore.Enabled=FileOps.CanUndo && !operationBusy && !dragSourceActive && !dropTracking;
                undoMore.Text=FileOps.CanUndo?"Отменить: "+FileOps.UndoLabel:"Отменить действие";
                undoMore.ToolTipText=FileOps.UndoLabel;
                path.Enabled=ready; shell.Enabled=ready && files.SelectedIndices.Count<=1; pin.Enabled=ready && folder!=null && !pinBusy && KnownPlaces.HasSnapshot;
                folderIcon.Enabled=ready && folder!=null; folderIcon.Text=files.SelectedIndices.Count==0?"Изменить значок текущей папки":"Изменить значок папки";
                if(folder!=null) pin.Text=KnownPlaces.IsPinnedCached(folder)?"Открепить папку":"Закрепить папку";
                hash.Enabled=ready && f!=null && !f.IsDirectory; prop.Enabled=ready && f!=null;
                allItem.Enabled=ready && shown.Count>0; clear.Enabled=files.SelectedIndices.Count>0;
                showHidden.Checked=hidden.Checked;
                integration.Enabled=searchMore.Enabled=storageMore.Enabled=!operationBusy && !dragSourceActive && !dropTracking;
            };
            var placeOpen=MenuItem(placeMenu,"Открыть","",ActivatePlace);
            var placeTab=MenuItem(placeMenu,"Открыть в новой вкладке","",delegate { var f=sidebar.SelectedItem as PlaceEntry; if(f!=null && !f.Heading) AddTab(f.Path); });
            var placeCopy=MenuItem(placeMenu,"Копировать путь","",delegate {var f=sidebar.SelectedItem as PlaceEntry; if(f!=null && !f.Heading) RunAction(delegate { FileOps.CopyFullPath(new[]{f.Path}); });});
            var placePin=MenuItem(placeMenu,"Закрепить в быстром доступе","",delegate {var f=sidebar.SelectedItem as PlaceEntry; if(f!=null && !f.Heading) TogglePin(f.Path);});
            var placeIcon=MenuItem(placeMenu,"Изменить значок папки","",delegate { var f=sidebar.SelectedItem as PlaceEntry; if(f!=null && !f.Heading) ChangeFolderIcon(f.Path); });
            var placeStorage=MenuItem(placeMenu,"Анализ места (Pulse Storage)","",delegate { var f=sidebar.SelectedItem as PlaceEntry; if(f!=null && !f.Heading) OpenStorage(f.Path); });
            placeMenu.Opening+=delegate
            {
                var f=sidebar.SelectedItem as PlaceEntry; bool valid=f!=null && !f.Heading;
                placeOpen.Enabled=placeTab.Enabled=placeCopy.Enabled=valid; placePin.Enabled=valid && !pinBusy && KnownPlaces.HasSnapshot; placeIcon.Enabled=placeStorage.Enabled=valid && !operationBusy && !dragSourceActive && !dropTracking;
                if(valid) placePin.Text=KnownPlaces.IsPinnedCached(f.Path)?"Открепить":"Закрепить в быстром доступе";
            };
            MenuItem(tabsMenu,"Новая вкладка","Ctrl+T",delegate { AddTab(Active==null?home:Active.Folder); });
            var reopen=MenuItem(tabsMenu,"Вернуть закрытую вкладку","Ctrl+Shift+T",ReopenTab);
            MenuItem(tabsMenu,"Закрыть текущую вкладку","Ctrl+W",delegate { CloseTab(selectedTab); });
            var tabIcon=MenuItem(tabsMenu,"Изменить значок текущей папки","",delegate {if(Active!=null && folderReady && !loading) ChangeFolderIcon(Active.Folder);});
            tabsMenu.Opening+=delegate { reopen.Enabled=closedTabs.Count>0; tabIcon.Enabled=Active!=null && folderReady && !loading && !operationBusy; };
        }

        void BuildMenu()
        {
            var mo=MenuItem(context,"Открыть","Enter",OpenSelected);
            var tab=MenuItem(context,"Открыть в новой вкладке","",OpenInTab);
            var shell=MenuItem(context,"Открыть в Проводнике","",OpenSystemExplorer);
            context.Items.Add(new ToolStripSeparator());
            var mx=MenuItem(context,"Вырезать","Ctrl+X",delegate {CopySelection(true);});
            var mc=MenuItem(context,"Копировать","Ctrl+C",delegate {CopySelection(false);});
            var mp=MenuItem(context,"Вставить","Ctrl+V",Paste);
            var path=MenuItem(context,"Копировать полный путь","Ctrl+Shift+C",CopyPathSelection);
            var mname=MenuItem(context,"Переименовать","F2",RenameSelected);
            var md=MenuItem(context,"Удалить","Delete",DeleteSelected);
            var undo=MenuItem(context,"Отменить действие","Ctrl+Z",UndoFileAction);
            context.Items.Add(new ToolStripSeparator());
            var pin=MenuItem(context,"Закрепить папку","",PinSelection);
            var folderIcon=MenuItem(context,"Изменить значок папки","",ChangeSelectedFolderIcon);
            var hash=MenuItem(context,"SHA-256 файла","",HashSelected);
            var same=MenuItem(context,"Выделить файлы этого расширения","",FilterSameExtension);
            var allItem=MenuItem(context,"Выделить всё","Ctrl+A",SelectAllRows);
            var none=MenuItem(context,"Снять выделение","Esc",ClearRowsSelection);
            context.Items.Add(new ToolStripSeparator());
            var mn=MenuItem(context,"Создать папку","Ctrl+Shift+N",CreateFolder);
            var mt=MenuItem(context,"Создать текстовый файл","",CreateText);
            MenuItem(context,"Анализ места (Pulse Storage)","",delegate { var f=SelectedEntry(); if(f!=null && f.IsDirectory) OpenStorage(f.Path); else OpenStorage(); });
            MenuItem(context,"Обновить","F5",Reload);
            var mprop=MenuItem(context,"Свойства","Alt+Enter",PropertiesSelected);
            context.Opening+=delegate
            {
                UpdateCommands();
                bool ready=Active!=null && folderReady && !loading && !operationBusy;
                int count=files.SelectedIndices.Count; FileEntry f=SelectedEntry(); string folder=FolderForPin();
                mo.Enabled=open.Enabled; mx.Enabled=cut.Enabled; mc.Enabled=copy.Enabled; mp.Enabled=paste.Enabled;
                mname.Enabled=rename.Enabled; md.Enabled=remove.Enabled; mn.Enabled=mt.Enabled=newFolder.Enabled;
                undo.Enabled=FileOps.CanUndo && !operationBusy && !dragSourceActive && !dropTracking;
                undo.Text=FileOps.CanUndo?"Отменить: "+FileOps.UndoLabel:"Отменить действие"; undo.ToolTipText=FileOps.UndoLabel;
                mprop.Enabled=props.Enabled; path.Enabled=ready; shell.Enabled=ready && count<=1; tab.Enabled=ready && (count==0 || f!=null && f.IsDirectory);
                pin.Enabled=ready && folder!=null && !pinBusy && KnownPlaces.HasSnapshot; if(folder!=null) pin.Text=KnownPlaces.IsPinnedCached(folder)?"Открепить папку":"Закрепить папку";
                folderIcon.Enabled=ready && folder!=null; folderIcon.Text=count==0?"Изменить значок текущей папки":"Изменить значок папки";
                hash.Enabled=same.Enabled=ready && f!=null && !f.IsDirectory;
                allItem.Enabled=ready && shown.Count>0; none.Enabled=count>0;
            };
        }

        // Native list-view state is authoritative, especially in LVS_OWNERDATA.
        // OwnerDraw event flags can be stale while Windows processes range selection.
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hwnd,uint message,IntPtr wParam,IntPtr lParam);
        uint NativeItemState(int index,uint mask)
        {
            if(!files.IsHandleCreated || index<0 || index>=files.VirtualListSize) return 0;
            return unchecked((uint)SendMessage(files.Handle,0x102C,new IntPtr(index),new IntPtr((long)mask)).ToInt64());
        }
        void QueueSelectionRefresh()
        {
            if(closed) return;
            selectionTimer.Stop(); selectionTimer.Start();
            // One repaint for a burst of native range/individual selection notifications.
            if(selectionPaintQueued || !files.IsHandleCreated) return;
            selectionPaintQueued=true;
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    selectionPaintQueued=false;
                    if(!closed && !files.IsDisposed) files.Invalidate();
                });
            }
            catch(InvalidOperationException) { selectionPaintQueued=false; }
        }
        int HitFile(Point at)
        {
            var item=files.HitTest(at).Item;
            return item!=null && item.Index>=0 && item.Index<shown.Count?item.Index:-1;
        }
        void StartFileDrag(object sender,ItemDragEventArgs e)
        {
            if(e.Button!=MouseButtons.Left || dragMouseRow<0 || dragMouseRow>=shown.Count ||
                !Object.ReferenceEquals(dragMouseList,shown) || loading || !folderReady || operationBusy) return;
            var item=e.Item as ListViewItem;
            int index=item!=null && item.Index>=0?item.Index:dragMouseRow;
            if(index<0 || index>=shown.Count || index!=dragMouseRow) return;
            // A drag on a selected row preserves the native Ctrl/Shift selection.
            if((NativeItemState(index,2)&2)==0)
            {
                ClearRowsSelection(); files.SelectedIndices.Add(index);
            }
            string[] selected=SelectedPaths();
            if(selected.Length==0) return;
            // Standard CF_HDROP only; never modify the clipboard or delete based on the OLE result.
            var data=new DataObject(); data.SetData(DataFormats.FileDrop,false,selected);
            dragSourceActive=true;
            try { files.DoDragDrop(data,DragDropEffects.Copy|DragDropEffects.Move); }
            catch(Exception ex) { if(!closed) ShowError("Не удалось начать перетаскивание",ex); }
            finally
            {
                dragSourceActive=false; dragMouseRow=-1; dragMouseList=null;
                EndDropTracking(); ResumeDeferredView();
            }
        }
        sealed class DragSourcePath
        {
            public string Path,Parent,Root;
        }
        sealed class DropDestination
        {
            public string Path;
            public int Row=-1,Place=-1;
            public ModernButton Tab;
        }
        sealed class DropPlan
        {
            public string[] Paths;
            public string Folder;
            public bool Move;
            public DragDropEffects Effect { get { return Move?DragDropEffects.Move:DragDropEffects.Copy; } }
        }
        static bool IsSelfOrDescendant(string source,string target)
        {
            string a=source.TrimEnd('\\','/'),b=target.TrimEnd('\\','/');
            return String.Equals(a,b,StringComparison.OrdinalIgnoreCase) ||
                b.StartsWith(a+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
        }
        static DragSourcePath[] ParseDragPaths(IDataObject data)
        {
            if(data==null) return null;
            try
            {
                if(!data.GetDataPresent(DataFormats.FileDrop,false)) return null;
                string[] raw=data.GetData(DataFormats.FileDrop,false) as string[];
                if(raw==null || raw.Length==0) return null;
                var unique=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var result=new List<DragSourcePath>();
                foreach(string path in raw)
                {
                    if(String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path)) return null;
                    string full=Path.GetFullPath(path),root=Path.GetPathRoot(full);
                    if(String.IsNullOrEmpty(root) || SamePath(full,root)) return null;
                    if(unique.Add(full.TrimEnd('\\','/')))
                        result.Add(new DragSourcePath {Path=full.TrimEnd('\\','/'),Parent=Path.GetDirectoryName(full.TrimEnd('\\','/')),Root=root});
                }
                return result.Count==0?null:result.ToArray();
            }
            catch(Exception) { return null; } // Unsupported/invalid drag data must not become an operation.
        }
        static DropPlan PlanDrop(DragSourcePath[] sources,string folder,int keyState,DragDropEffects allowed)
        {
            if(sources==null || sources.Length==0 || String.IsNullOrWhiteSpace(folder)) return null;
            string target,root;
            try { target=Path.GetFullPath(folder); root=Path.GetPathRoot(target); }
            catch { return null; }
            bool sameRoot=true;
            foreach(DragSourcePath source in sources)
            {
                // Reject the entire drag if any selected object would be dropped inside itself.
                if(IsSelfOrDescendant(source.Path,target)) return null;
                if(!SamePath(source.Root,root)) sameRoot=false;
            }
            bool ctrl=(keyState&8)!=0,shift=(keyState&4)!=0;
            bool move=!ctrl && (shift || sameRoot);
            if(move && (allowed&DragDropEffects.Move)==0)
            {
                if(shift || (allowed&DragDropEffects.Copy)==0) return null;
                move=false;
            }
            if(!move && (allowed&DragDropEffects.Copy)==0) return null;
            var paths=new List<string>(sources.Length);
            foreach(DragSourcePath source in sources)
                if(!move || !SamePath(source.Parent,target)) paths.Add(source.Path);
            if(paths.Count==0) return null; // same-directory move is a no-op
            return new DropPlan{Paths=paths.ToArray(),Folder=target,Move=move};
        }

        void RegisterDropTarget(Control control,Func<Point,DropDestination> resolve)
        {
            control.AllowDrop=true;
            control.DragEnter+=delegate(object sender,DragEventArgs e) { UpdateDrag(control,resolve,e,true); };
            control.DragOver+=delegate(object sender,DragEventArgs e) { UpdateDrag(control,resolve,e,false); };
            control.DragLeave+=delegate { EndDropTracking(); ResumeDeferredView(); };
            control.DragDrop+=delegate(object sender,DragEventArgs e) { CompleteDrop(control,resolve,e); };
        }
        DropDestination ListDestination(Point point)
        {
            if(Active==null || !folderReady || loading) return null;
            if(point.Y<listHeaderHeight()) return null;
            int row=HitFile(point);
            if(row>=0)
            {
                FileEntry item=shown[row];
                if(item.IsDirectory) return new DropDestination {Path=item.Path,Row=row};
                return null; // a file is not a folder; use actual blank space instead.
            }
            return new DropDestination {Path=Active.Folder};
        }
        [StructLayout(LayoutKind.Sequential)]
        struct NativeRect { public int Left,Top,Right,Bottom; }
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hwnd,out NativeRect rect);
        int listHeaderHeight()
        {
            // Use the actual report header size, including DPI and native font metrics.
            if(files.IsHandleCreated)
            {
                IntPtr header=SendMessage(files.Handle,0x101F,IntPtr.Zero,IntPtr.Zero);
                NativeRect r;
                if(header!=IntPtr.Zero && GetWindowRect(header,out r) && r.Bottom>r.Top) return r.Bottom-r.Top;
            }
            return Math.Max(Px(20),files.Font.Height+Px(4));
        }
        DropDestination EmptyDestination(Point point)
        { return Active!=null && folderReady && !loading?new DropDestination{Path=Active.Folder}:null; }
        DropDestination PlaceDestination(Point point)
        {
            int i=sidebar.IndexFromPoint(point);
            if(i<0 || i>=sidebar.Items.Count) return null;
            PlaceEntry place=sidebar.Items[i] as PlaceEntry;
            return place!=null && !place.Heading && !String.IsNullOrWhiteSpace(place.Path)?new DropDestination{Path=place.Path,Place=i}:null;
        }
        void UpdateDrag(Control control,Func<Point,DropDestination> resolve,DragEventArgs e,bool entered)
        {
            e.Effect=DragDropEffects.None;
            if(closed || operationBusy)
            { ClearDropMarker(); return; }
            dragLastActivity=DateTime.UtcNow;
            if(!dragRecoveryTimer.Enabled) dragRecoveryTimer.Start();
            if(entered || !dropTracking)
            {
                dropTracking=true; dropSources=ParseDragPaths(e.Data);
                dropCachedTarget=null; dropCachedPlan=null;
            }
            Point point=control.PointToClient(new Point(e.X,e.Y));
            DropDestination destination=resolve(point);
            DropPlan plan=GetDropPlan(destination,e.KeyState,e.AllowedEffect);
            if(plan==null)
            { ClearDropMarker(); return; }
            e.Effect=plan.Effect;
            SetDropMarker(destination,plan);
            // Keep native scrolling available while a pointer is held near the list edge.
            dropScrollDirection=0;
            if(control==files)
            {
                if(point.Y>=listHeaderHeight() && point.Y<listHeaderHeight()+Px(24)) dropScrollDirection=-1;
                else if(point.Y>files.ClientSize.Height-Px(25)) dropScrollDirection=1;
            }
            if(dropScrollDirection!=0) { if(!dropScrollTimer.Enabled) dropScrollTimer.Start(); }
            else dropScrollTimer.Stop();
        }
        DropPlan GetDropPlan(DropDestination destination,int keys,DragDropEffects allowed)
        {
            if(destination==null || dropSources==null) return null;
            keys &= 12;
            if(!SamePath(dropCachedTarget,destination.Path) || dropCachedKeys!=keys || dropCachedAllowed!=allowed)
            {
                dropCachedTarget=destination.Path; dropCachedKeys=keys; dropCachedAllowed=allowed;
                dropCachedPlan=PlanDrop(dropSources,destination.Path,keys,allowed);
            }
            return dropCachedPlan;
        }
        void InvalidateFileRow(int index)
        {
            if(index<0 || index>=files.VirtualListSize || !files.IsHandleCreated) return;
            try { files.Invalidate(files.GetItemRect(index)); } catch(ArgumentException) {}
        }
        void InvalidatePlaceRow(int index)
        {
            if(index>=0 && index<sidebar.Items.Count) sidebar.Invalidate(sidebar.GetItemRectangle(index));
        }
        void SetDropMarker(DropDestination destination,DropPlan plan)
        {
            int row=destination.Row,place=destination.Place;
            ModernButton tab=destination.Tab;
            if(dropRow!=row) { int old=dropRow; dropRow=row; InvalidateFileRow(old); InvalidateFileRow(row); }
            if(dropPlace!=place) { int old=dropPlace; dropPlace=place; InvalidatePlaceRow(old); InvalidatePlaceRow(place); }
            if(dropTab!=tab)
            {
                if(dropTab!=null && !dropTab.IsDisposed) { dropTab.DropTarget=false; dropTab.Invalidate(); }
                dropTab=tab;
                if(tab!=null && !tab.IsDisposed) { tab.DropTarget=true; tab.Invalidate(); }
            }
            if(dropHint==null) dropPriorStatus=status.Text;
            string hint=(plan.Move?"Переместить":"Копировать")+" "+plan.Paths.Length.ToString("N0")+" → "+FolderName(plan.Folder)+"  ·  Ctrl — копия, Shift — перенос";
            if(dropHint!=hint) {dropHint=hint; status.Text=hint;}
        }
        void ClearDropMarker()
        {
            if(dropRow!=-1) { int old=dropRow; dropRow=-1; InvalidateFileRow(old); }
            if(dropPlace!=-1) { int old=dropPlace; dropPlace=-1; InvalidatePlaceRow(old); }
            if(dropTab!=null)
            {
                if(!dropTab.IsDisposed) { dropTab.DropTarget=false; dropTab.Invalidate(); }
                dropTab=null;
            }
            if(dropHint!=null && status.Text==dropHint) status.Text=dropPriorStatus??"";
            dropHint=null; dropPriorStatus=null;
            dropScrollDirection=0; dropScrollTimer.Stop();
        }
        void EndDropTracking()
        {
            ClearDropMarker();
            dropTracking=false; dropSources=null; dropCachedTarget=null; dropCachedPlan=null; dragRecoveryTimer.Stop();
        }
        void ResumeDeferredView()
        {
            if(closed || operationBusy || dragSourceActive || dropTracking) return;
            if(deferredPlaces) FillPlaces();
            if(deferredView && !loading) { ApplyView(); return; }
            SchedulePendingWatch();
        }
        async void CompleteDrop(Control control,Func<Point,DropDestination> resolve,DragEventArgs e)
        {
            // DropAsync owns all copying/moving. NEVER tell an external OLE source a
            // deferred MOVE has completed: it might delete files on its side.
            e.Effect=DragDropEffects.None;
            if(closed || operationBusy) { EndDropTracking(); return; }
            Point point=control.PointToClient(new Point(e.X,e.Y));
            DropDestination destination=resolve(point);
            var sources=dropTracking?dropSources:ParseDragPaths(e.Data);
            DropPlan plan=destination==null?null:PlanDrop(sources,destination.Path,e.KeyState,e.AllowedEffect);
            EndDropTracking();
            if(plan==null) { ResumeDeferredView(); return; }
            operationBusy=true; UpdateCommands();
            string activeBefore=Active==null?null:Active.Folder;
            status.Text=(plan.Move?"Перемещение: ":"Копирование: ")+plan.Paths.Length.ToString("N0")+" → "+FolderName(plan.Folder);
            try { await FileOps.DropAsync(plan.Paths,plan.Folder,plan.Move,this); }
            catch(Exception ex) { if(!closed) ShowError("Не удалось перенести объекты",ex); }
            finally
            {
                operationBusy=false;
                if(!closed)
                {
                    UpdateCommands();
                    if(deferredPlaces && !dragSourceActive) FillPlaces();
                    if(Active!=null && SamePath(Active.Folder,activeBefore))
                    {
                        deferredView=false; watchPending=false; watchTimer.Stop(); BeginLoad(true);
                    }
                    else ResumeDeferredView();
                }
            }
        }

        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct LVITEM
        {
            public uint mask;
            public int iItem,iSubItem;
            public uint state,stateMask;
            public IntPtr pszText;
            public int cchTextMax,iImage;
            public IntPtr lParam;
            public int iIndent,iGroupId;
            public uint cColumns;
            public IntPtr puColumns,piColFmt;
            public int iGroup;
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hwnd,uint message,IntPtr wParam,ref LVITEM item);

        void SelectAllRows()
        {
            if(loading || !folderReady || shown.Count==0) return;
            LVITEM item=new LVITEM { state=2, stateMask=2 };
            SendMessage(files.Handle,0x102B,new IntPtr(-1),ref item);
            QueueSelectionRefresh();
        }

        void HandleKeys(object sender,KeyEventArgs e)
        {
            bool handled=true;
            if(e.Control && e.Shift && e.KeyCode==Keys.T) ReopenTab();
            else if(e.Control && e.KeyCode==Keys.T) AddTab(Active==null?home:Active.Folder);
            else if(e.Control && e.KeyCode==Keys.W) CloseTab(selectedTab);
            else if(e.Control && e.KeyCode==Keys.Tab && states.Count>1)
                SelectTab((selectedTab+(e.Shift?states.Count-1:1))%states.Count);
            else if(e.Control && (e.KeyCode==Keys.L || e.KeyCode==Keys.D)) { ShowAddressEditor(); }
            else if(e.Control && e.Shift && e.KeyCode==Keys.F) OpenGlobalSearch();
            else if(e.Control && e.Shift && e.KeyCode==Keys.S) OpenStorage();
            else if(e.Control && e.KeyCode==Keys.F) { search.Focus(); search.SelectAll(); }
            else if(e.Alt && e.KeyCode==Keys.Left) GoHistory(false);
            else if(e.Alt && e.KeyCode==Keys.Right) GoHistory(true);
            else if(e.Alt && e.KeyCode==Keys.Up) GoUp();
            else if(e.KeyCode==Keys.F5) Reload();
            else if(e.Control && e.Shift && e.KeyCode==Keys.N) CreateFolder();
            else if(address.Focused || search.Focused) handled=false; // native text editing
            else if(e.Control && !e.Shift && e.KeyCode==Keys.Z) UndoFileAction();
            else if(e.Control && e.Shift && e.KeyCode==Keys.C) CopyPathSelection();
            else if(e.KeyCode==Keys.Escape && files.Focused) ClearRowsSelection();
            else if(e.Control && e.KeyCode==Keys.A && files.Focused) SelectAllRows();
            else if(e.Control && e.KeyCode==Keys.C) CopySelection(false);
            else if(e.Control && e.KeyCode==Keys.X) CopySelection(true);
            else if(e.Control && e.KeyCode==Keys.V) Paste();
            else if(e.KeyCode==Keys.F2) RenameSelected();
            else if(e.KeyCode==Keys.Delete) DeleteSelected();
            else if(e.Alt && e.KeyCode==Keys.Enter) PropertiesSelected();
            else if(e.KeyCode==Keys.Enter && files.Focused) OpenSelected();
            else handled=false;
            if(handled) { e.Handled=true; e.SuppressKeyPress=true; }
        }

        void BuildImages()
        {
            // Eight vector templates only, rebuilt at actual screen DPI, shared by all rows.
            images.Images.Clear();
            foreach(Bitmap old in iconSources) old.Dispose();
            iconSources.Clear();
            images.ColorDepth=ColorDepth.Depth32Bit;
            int size=Math.Min(72,Px(32));
            images.ImageSize=new Size(size,size);
            Color[] kinds={Color.FromArgb(223,155,45),Color.FromArgb(117,137,165),Color.FromArgb(116,143,181),
                Color.FromArgb(37,152,125),Color.FromArgb(145,91,190),Color.FromArgb(210,106,64),
                Color.FromArgb(42,118,205),Color.FromArgb(169,116,45)};
            for(int i=0;i<kinds.Length;i++)
            {
                var bmp=new Bitmap(size,size);
                using(var g=Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent); g.ScaleTransform(size/26f,size/26f);
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    Color shade=kinds[i];
                    if(i==0)
                    {
                        using(var back=new SolidBrush(Color.FromArgb(234,172,61)))
                        using(var front=new SolidBrush(Color.FromArgb(249,199,94)))
                        using(var path=Rounded(new Rectangle(3,6,20,16),3))
                        {
                            g.FillRectangle(back,5,4,8,5); g.FillPath(back,path);
                            using(var flap=Rounded(new Rectangle(3,9,20,13),3)) g.FillPath(front,flap);
                        }
                        using(var p=new Pen(Color.FromArgb(235,177,64),1.1f)) g.DrawLine(p,5,20,21,20);
                    }
                    else if(i==1)
                    {
                        using(var fill=new SolidBrush(Mix(shade,Color.White,.68f)))
                        using(var line=new Pen(shade,1.1f))
                        using(var outline=Rounded(new Rectangle(3,7,20,13),3))
                        { g.FillPath(fill,outline); g.DrawPath(line,outline); g.DrawLine(line,5,15,21,15); }
                        using(var led=new SolidBrush(Color.FromArgb(45,167,124))) g.FillEllipse(led,17,17,3,2);
                    }
                    else
                    {
                        PointF[] silhouette={new PointF(6,3),new PointF(15,3),new PointF(21,9),new PointF(21,23),new PointF(6,23)};
                        using(var fill=new SolidBrush(Mix(shade,Color.White,.91f)))
                        using(var outline=new Pen(Mix(shade,Color.White,.35f),1f) { LineJoin=LineJoin.Round })
                        { g.FillPolygon(fill,silhouette); g.DrawPolygon(outline,silhouette);
                          g.DrawLines(outline,new[]{new PointF(15,3),new PointF(15,9),new PointF(21,9)}); }
                        using(var p=new Pen(shade,1.45f) { StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round })
                        using(var b=new SolidBrush(shade))
                        {
                            if(i==3)
                            { g.DrawRectangle(p,9,12,9,7); g.FillEllipse(b,10,13,2,2); g.DrawLines(p,new[]{new PointF(10,18),new PointF(13,15),new PointF(15,17),new PointF(17,16)}); }
                            else if(i==4)
                            { g.FillPolygon(b,new[]{new PointF(10,11),new PointF(10,20),new PointF(17,15.5f)}); }
                            else if(i==5)
                            { g.DrawRectangle(p,9,11,9,8); g.DrawLines(p,new[]{new PointF(11,14),new PointF(13,16),new PointF(11,18)}); g.DrawLine(p,14,18,16,18); }
                            else if(i==7)
                            { for(int y=10;y<=17;y+=3) g.DrawLine(p,13,y,15,y); g.DrawRectangle(p,12,18,4,3); }
                            else
                            { g.DrawLine(p,9,12,18,12); g.DrawLine(p,9,15,18,15); g.DrawLine(p,9,18,15,18); }
                        }
                    }
                }
                iconSources.Add(bmp); images.Images.Add(bmp);
            }
        }
        static int IconFor(FileEntry file)
        {
            if(file.IsDirectory) return 0;
            string ext=(file.Extension??String.Empty).ToLowerInvariant();
            switch(ext)
            {
                case ".jpg": case ".jpeg": case ".png": case ".gif": case ".bmp": case ".webp": case ".svg": case ".tif": case ".tiff": case ".heic": case ".heif": case ".avif": case ".ico": return 3;
                case ".mp3": case ".wav": case ".mp4": case ".mov": case ".mkv": case ".flac": case ".avi": case ".webm": case ".ogg": case ".m4a": case ".aac": case ".mpeg": case ".mpg": case ".opus": return 4;
                case ".zip": case ".rar": case ".7z": case ".gz": case ".tar": case ".bz2": case ".xz": case ".iso": case ".cab": return 7;
                case ".exe": case ".msi": case ".bat": case ".cmd": return 5;
                case ".doc": case ".docx": case ".pdf": case ".txt": case ".md": case ".xls": case ".xlsx": case ".ppt": case ".pptx": case ".csv": case ".rtf": case ".odt": case ".ods": case ".odp": case ".epub": return 6;
                default: return 2;
            }
        }
    }
}
