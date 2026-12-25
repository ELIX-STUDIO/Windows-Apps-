using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace PulseExplorer
{
    // Shared, original vector art; all colors and emblems are drawn locally.
    internal static class FolderIconPainter
    {
        internal static readonly string[] Ids={"blue","green","orange","purple","red","yellow","teal","gray","pink","cyan","work","game","music","photo","docs","code","star","lock"};
        internal static readonly string[] Captions={"Синий","Зелёный","Оранжевый","Фиолетовый","Красный","Жёлтый","Бирюзовый","Серый","Розовый","Голубой","Работа","Игры","Музыка","Фото","Документы","Код","Избранное","Личное"};
        static readonly Color[] Colors={
            Color.FromArgb(58,127,220),Color.FromArgb(50,153,104),Color.FromArgb(230,139,54),Color.FromArgb(145,105,210),
            Color.FromArgb(218,89,92),Color.FromArgb(219,158,43),Color.FromArgb(28,156,151),Color.FromArgb(116,134,158),
            Color.FromArgb(215,105,160),Color.FromArgb(58,159,210),Color.FromArgb(74,117,194),Color.FromArgb(115,93,197),
            Color.FromArgb(199,79,139),Color.FromArgb(41,151,123),Color.FromArgb(38,139,200),Color.FromArgb(83,111,144),
            Color.FromArgb(227,163,45),Color.FromArgb(101,123,153)};
        internal static string Caption(string id)
        {
            int i=Array.IndexOf(Ids,id);
            return i>=0?Captions[i]:"Стандартный";
        }
        static Color Mix(Color a,Color b,float t)
        {
            return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
        }
        static GraphicsPath Round(RectangleF r,float d)
        {
            var p=new GraphicsPath();
            p.AddArc(r.X,r.Y,d,d,180,90); p.AddArc(r.Right-d,r.Y,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); p.AddArc(r.X,r.Bottom-d,d,d,90,90);
            p.CloseFigure(); return p;
        }
        internal static void DrawPreset(Graphics g,string id,Rectangle target)
        {
            if(target.Width<2 || target.Height<2) return;
            int idx=Array.IndexOf(Ids,id);
            Color baseColor=idx<0?Color.FromArgb(233,165,51):Colors[idx];
            Color back=Mix(baseColor,Color.FromArgb(24,33,51),.16f);
            Color light=Mix(baseColor,Color.White,.27f);
            GraphicsState saved=g.Save();
            try
            {
                g.TranslateTransform(target.X,target.Y);
                g.ScaleTransform(target.Width/48f,target.Height/48f);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var body=Round(new RectangleF(4,12,40,29),7))
                using(var tab=Round(new RectangleF(5,7,19,11),5))
                using(var brush=new SolidBrush(back))
                { g.FillPath(brush,tab); g.FillPath(brush,body); }
                using(var flap=Round(new RectangleF(3,16,42,26),7))
                using(var fill=new LinearGradientBrush(new RectangleF(3,16,42,26),light,baseColor,LinearGradientMode.Vertical))
                using(var edge=new Pen(Mix(baseColor,Color.White,.12f),.65f))
                { g.FillPath(fill,flap); g.DrawPath(edge,flap); }
                using(var highlight=new Pen(Color.FromArgb(115,255,255,255),1.2f){StartCap=LineCap.Round,EndCap=LineCap.Round})
                    g.DrawLine(highlight,7,19,40,19);
                if(idx>=10)
                {
                    using(var badge=new SolidBrush(Color.FromArgb(45,20,31,53))) g.FillEllipse(badge,15,20,18,18);
                    DrawEmblem(g,id);
                }
            }
            finally { g.Restore(saved); }
        }
        static void DrawEmblem(Graphics g,string id)
        {
            using(var p=new Pen(Color.White,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
            using(var white=new SolidBrush(Color.White))
            {
                switch(id)
                {
                    case "work":
                        g.DrawRectangle(p,17,25,14,9); g.DrawRectangle(p,21,22,6,4); g.DrawLine(p,17,29,31,29); break;
                    case "game":
                        g.DrawLines(p,new[]{new PointF(18,25),new PointF(15.5f,32),new PointF(18,34),new PointF(22,31),new PointF(26,31),new PointF(30,34),new PointF(32.5f,32),new PointF(30,25),new PointF(18,25)});
                        g.DrawLine(p,19,28,23,28); g.DrawLine(p,21,26,21,30); g.FillEllipse(white,27,27,2,2); g.FillEllipse(white,29,29,2,2); break;
                    case "music":
                        g.DrawLine(p,22,24,22,34); g.DrawLine(p,22,24,29,22); g.DrawLine(p,29,22,29,31);
                        g.FillEllipse(white,17,31,5.5f,4.5f); g.FillEllipse(white,24,28,5.5f,4.5f); break;
                    case "photo":
                        g.DrawRectangle(p,17,23,14,13); g.FillEllipse(white,19,25,3,3);
                        g.DrawLines(p,new[]{new PointF(18,34),new PointF(22,29),new PointF(25,32),new PointF(28,28),new PointF(30,31)}); break;
                    case "docs":
                        g.DrawLines(p,new[]{new PointF(19,22),new PointF(26,22),new PointF(30,26),new PointF(30,36),new PointF(19,36),new PointF(19,22)});
                        g.DrawLines(p,new[]{new PointF(26,22),new PointF(26,26),new PointF(30,26)}); g.DrawLine(p,22,29,27,29); g.DrawLine(p,22,32,27,32); break;
                    case "code":
                        g.DrawLines(p,new[]{new PointF(21,25),new PointF(17,29),new PointF(21,33)});
                        g.DrawLines(p,new[]{new PointF(27,25),new PointF(31,29),new PointF(27,33)}); g.DrawLine(p,25,23,23,35); break;
                    case "star":
                        g.FillPolygon(white,new[]{new PointF(24,21),new PointF(26.5f,26.5f),new PointF(32.5f,27),new PointF(28,31),new PointF(29,37),new PointF(24,34),new PointF(19,37),new PointF(20,31),new PointF(15.5f,27),new PointF(21.5f,26.5f)}); break;
                    case "lock":
                        g.DrawArc(p,19,21,10,12,180,180); g.DrawRectangle(p,17.5f,27,13,9); g.DrawLine(p,24,30,24,33); break;
                }
            }
        }
    }

    // UI-thread cache. A descriptor and size map to a single small raster;
    // no per-file images and no storage reads after a cache hit.
    internal sealed class FolderIconCache : IDisposable
    {
        sealed class Entry { public string Key; public Bitmap Bitmap; }
        readonly int capacity;
        readonly Dictionary<string,LinkedListNode<Entry>> lookup=new Dictionary<string,LinkedListNode<Entry>>(StringComparer.Ordinal);
        readonly LinkedList<Entry> lru=new LinkedList<Entry>();
        bool disposed;
        internal FolderIconCache(int capacity) { this.capacity=Math.Max(8,capacity); }
        internal bool Draw(Graphics destination,string descriptor,Rectangle bounds)
        {
            if(disposed || String.IsNullOrEmpty(descriptor) || bounds.Width<2 || bounds.Height<2) return false;
            int size=Math.Min(128,Math.Min(bounds.Width,bounds.Height));
            string key=descriptor+"@"+size.ToString(System.Globalization.CultureInfo.InvariantCulture);
            LinkedListNode<Entry> node;
            if(lookup.TryGetValue(key,out node))
            { lru.Remove(node); lru.AddFirst(node); }
            else
            {
                var item=new Entry {Key=key,Bitmap=Build(descriptor,size)};
                node=lru.AddFirst(item); lookup.Add(key,node);
                while(lru.Count>capacity)
                {
                    var last=lru.Last; lru.RemoveLast(); lookup.Remove(last.Value.Key);
                    if(last.Value.Bitmap!=null) last.Value.Bitmap.Dispose();
                }
            }
            Bitmap bitmap=node.Value.Bitmap;
            if(bitmap==null) return false;
            destination.DrawImageUnscaled(bitmap,bounds.Left+(bounds.Width-size)/2,bounds.Top+(bounds.Height-size)/2);
            return true;
        }
        static Bitmap Build(string descriptor,int size)
        {
            Bitmap target=null;
            try
            {
                if(descriptor.StartsWith("preset:",StringComparison.Ordinal))
                {
                    string id=descriptor.Substring(7);
                    if(Array.IndexOf(FolderIconPainter.Ids,id)<0) return null;
                    target=new Bitmap(size,size,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    using(var g=Graphics.FromImage(target))
                    { g.Clear(Color.Transparent); FolderIconPainter.DrawPreset(g,id,new Rectangle(0,0,size,size)); }
                    return target;
                }
                if(descriptor.StartsWith("custom:",StringComparison.Ordinal))
                {
                    using(var source=FolderIcons.LoadCustom(descriptor))
                    {
                        if(source==null || source.Width<=0 || source.Height<=0) return null;
                        target=new Bitmap(size,size,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        using(var g=Graphics.FromImage(target))
                        {
                            g.Clear(Color.Transparent);
                            g.InterpolationMode=InterpolationMode.HighQualityBicubic; g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                            float scale=Math.Min(size/(float)source.Width,size/(float)source.Height);
                            int w=Math.Max(1,(int)Math.Round(source.Width*scale)), h=Math.Max(1,(int)Math.Round(source.Height*scale));
                            g.DrawImage(source,new Rectangle((size-w)/2,(size-h)/2,w,h));
                        }
                        return target;
                    }
                }
                return null;
            }
            catch(Exception)
            {
                if(target!=null) target.Dispose();
                return null; // A missing/corrupt custom icon falls back to the standard folder.
            }
        }
        internal void Invalidate(string descriptor)
        {
            if(String.IsNullOrEmpty(descriptor)) return;
            string prefix=descriptor+"@";
            var node=lru.First;
            while(node!=null)
            {
                var next=node.Next;
                if(node.Value.Key.StartsWith(prefix,StringComparison.Ordinal))
                {
                    lru.Remove(node); lookup.Remove(node.Value.Key);
                    if(node.Value.Bitmap!=null) node.Value.Bitmap.Dispose();
                }
                node=next;
            }
        }
        public void Dispose()
        {
            if(disposed) return;
            disposed=true;
            foreach(Entry item in lru) if(item.Bitmap!=null) item.Bitmap.Dispose();
            lru.Clear(); lookup.Clear();
        }
    }

    internal sealed class FolderIconDialog : Form
    {
        static readonly Color Canvas=Color.FromArgb(244,247,251), Ink=Color.FromArgb(29,40,58),
            Muted=Color.FromArgb(96,111,133), Accent=Color.FromArgb(30,101,213), Soft=Color.FromArgb(230,239,255),
            Border=Color.FromArgb(220,229,241);
        readonly FolderIconCache cache;
        readonly List<Tile> tiles=new List<Tile>();
        readonly Panel preview=new Panel();
        readonly Label detail=new Label();
        readonly Button apply=new Button();
        readonly string current,targetFolder;
        string chosen;
        internal string ImportPath { get; private set; }
        internal string PresetId { get { return chosen!=null && chosen.StartsWith("preset:",StringComparison.Ordinal)?chosen.Substring(7):null; } }
        internal bool ResetSelected { get { return chosen=="" && ImportPath==null; } }
        internal bool Changed { get { return ImportPath!=null || !String.Equals(chosen,current,StringComparison.Ordinal); } }

        sealed class Tile : Button
        {
            internal string Id;
            internal bool Picked, Hover;
            internal Tile()
            {
                SetStyle(ControlStyles.UserPaint|ControlStyles.ResizeRedraw|ControlStyles.OptimizedDoubleBuffer,true);
                FlatStyle=FlatStyle.Flat; FlatAppearance.BorderSize=0; Cursor=Cursors.Hand; TabStop=true;
            }
            protected override void OnMouseEnter(EventArgs e){Hover=true;Invalidate();base.OnMouseEnter(e);}
            protected override void OnMouseLeave(EventArgs e){Hover=false;Invalidate();base.OnMouseLeave(e);}
            protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
            protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Parent==null?Canvas:Parent.BackColor);
                if(Width<5 || Height<5) return;
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                var r=new Rectangle(1,1,Width-3,Height-3);
                using(var b=new SolidBrush(Picked?Soft:Hover?Color.FromArgb(237,242,250):Color.White)) e.Graphics.FillRectangle(b,r);
                using(var p=new Pen(Picked?Accent:Border,Picked?2:1)) e.Graphics.DrawRectangle(p,r);
                int sz=Math.Min(Width-12,Math.Max(16,(int)(42*DeviceDpi/96f)));
                FolderIconPainter.DrawPreset(e.Graphics,Id,new Rectangle((Width-sz)/2,Math.Max(4,(Height-sz-24)/2),sz,sz));
                TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(3,Height-Math.Max(24,Font.Height+8),Width-6,Math.Max(22,Font.Height+5)),Picked?Accent:Ink,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
                if(Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(r,-3,-3));
            }
        }

        internal FolderIconDialog(string folder,string descriptor,FolderIconCache iconCache)
        {
            cache=iconCache; current=descriptor??""; chosen=current; targetFolder=folder;
            Text="Значок папки";
            Font=new Font("Segoe UI",10f); BackColor=Canvas; ForeColor=Ink;
            AutoScaleMode=AutoScaleMode.Dpi; AutoScaleDimensions=new SizeF(96,96);
            ClientSize=new Size(650,565); MinimumSize=new Size(460,440);
            StartPosition=FormStartPosition.CenterParent;
            MinimizeBox=false; MaximizeBox=false; ShowInTaskbar=false;
            var layout=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(16),Margin=new Padding(0),BackColor=Canvas};
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,68));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,84));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,46));
            var header=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(0)};
            header.RowStyles.Add(new RowStyle(SizeType.Absolute,33)); header.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var title=new Label {Text="Персональный значок",Font=new Font("Segoe UI Semibold",17f),ForeColor=Ink,Dock=DockStyle.Fill,AutoEllipsis=true,Margin=new Padding(0)};
            string name=Path.GetFileName(folder.TrimEnd('\\','/')); if(String.IsNullOrEmpty(name)) name=folder;
            var sub=new Label {Text=name+"  ·  Изменение видно только в Pulse Explorer",Dock=DockStyle.Fill,ForeColor=Muted,AutoEllipsis=true,Margin=new Padding(0)};
            header.Controls.Add(title,0,0); header.Controls.Add(sub,0,1); layout.Controls.Add(header,0,0);
            var previewCard=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0,0,0,12),BackColor=Color.White,Padding=new Padding(10,4,8,4)};
            previewCard.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,65)); previewCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            preview.Dock=DockStyle.Fill; preview.Margin=new Padding(0); preview.BackColor=Color.White;
            preview.Paint+=delegate(object sender,PaintEventArgs e)
            {
                int sz=Math.Min(Math.Min(preview.Width,preview.Height)-4,Math.Max(32,(int)(55*DeviceDpi/96f)));
                if(sz<2) return;
                var bounds=new Rectangle((preview.Width-sz)/2,(preview.Height-sz)/2,sz,sz);
                if(ImportPath!=null)
                {
                    FolderIconPainter.DrawPreset(e.Graphics,"blue",bounds);
                    using(var pen=new Pen(Accent,2)) e.Graphics.DrawEllipse(pen,bounds.X+sz*2/3,bounds.Y+sz/2,sz/4,sz/4);
                }
                else if(!cache.Draw(e.Graphics,chosen,bounds))
                    FolderIconPainter.DrawPreset(e.Graphics,"",bounds);
            };
            detail.Dock=DockStyle.Fill; detail.Margin=new Padding(5,4,0,4); detail.TextAlign=ContentAlignment.MiddleLeft; detail.ForeColor=Ink; detail.AutoEllipsis=true;
            previewCard.Controls.Add(preview,0,0); previewCard.Controls.Add(detail,1,0); layout.Controls.Add(previewCard,0,1);
            var grid=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=true,AutoScroll=true,BackColor=Canvas,Margin=new Padding(0),Padding=new Padding(1,1,1,4)};
            AddTile(grid,"", "Стандартный");
            for(int i=0;i<FolderIconPainter.Ids.Length;i++) AddTile(grid,FolderIconPainter.Ids[i],FolderIconPainter.Captions[i]);
            layout.Controls.Add(grid,0,2);

            var footer=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Margin=new Padding(0),Padding=new Padding(0,6,0,0)};
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,165)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,100)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,116));
            var import=MakeButton("Импорт PNG / ICO / JPG",false);
            import.Click+=delegate { Import(); };
            var cancel=MakeButton("Отмена",false); cancel.DialogResult=DialogResult.Cancel;
            apply.Text="Применить"; apply.Dock=DockStyle.Fill; apply.Margin=new Padding(5,1,0,1); apply.FlatStyle=FlatStyle.Flat; apply.FlatAppearance.BorderSize=0; apply.BackColor=Accent; apply.ForeColor=Color.White; apply.Cursor=Cursors.Hand;
            apply.Click+=delegate { if(Changed) { DialogResult=DialogResult.OK; Close(); } };
            footer.Controls.Add(import,0,0); footer.Controls.Add(cancel,2,0); footer.Controls.Add(apply,3,0);
            layout.Controls.Add(footer,0,3); Controls.Add(layout);
            AcceptButton=apply; CancelButton=cancel;
            Load+=delegate
            {
                var area=Screen.FromControl(this).WorkingArea;
                int w=Math.Max(320,area.Width-20),h=Math.Max(300,area.Height-20);
                MinimumSize=new Size(Math.Min(MinimumSize.Width,w),Math.Min(MinimumSize.Height,h));
                Size=new Size(Math.Min(Width,w),Math.Min(Height,h));
            };
            UpdateChoice();
        }
        static Button MakeButton(string text,bool primary)
        {
            var b=new Button{Text=text,Dock=DockStyle.Fill,Margin=new Padding(1,1,4,1),FlatStyle=FlatStyle.Flat,BackColor=primary?Accent:Color.White,ForeColor=primary?Color.White:Ink,Cursor=Cursors.Hand,AutoEllipsis=true};
            b.FlatAppearance.BorderColor=Border; b.FlatAppearance.MouseOverBackColor=Soft; return b;
        }
        void AddTile(FlowLayoutPanel grid,string id,string caption)
        {
            var tile=new Tile {Id=id,Text=caption,AccessibleName="Значок: "+caption,Width=91,Height=76,Margin=new Padding(3),Font=Font};
            tile.Click+=delegate { chosen=String.IsNullOrEmpty(id)?"":"preset:"+id; ImportPath=null; UpdateChoice(); };
            tiles.Add(tile); grid.Controls.Add(tile);
        }
        void Import()
        {
            using(var dialog=new PulseImagePicker(targetFolder))
            {
                if(dialog.ShowDialog(this)!=DialogResult.OK || String.IsNullOrEmpty(dialog.SelectedPath))return;
                ImportPath=dialog.SelectedPath; chosen=null; UpdateChoice();
            }
        }
        void UpdateChoice()
        {
            foreach(Tile tile in tiles)
            { tile.Picked=ImportPath==null && String.Equals(chosen,String.IsNullOrEmpty(tile.Id)?"":"preset:"+tile.Id,StringComparison.Ordinal);
              tile.AccessibleDescription=tile.Picked?"Выбран":"Нажмите, чтобы выбрать"; tile.Invalidate(); }
            if(ImportPath!=null)
                detail.Text="Импорт: "+Path.GetFileName(ImportPath)+"\r\nИзображение будет проверено и применено после подтверждения.";
            else if(String.IsNullOrEmpty(chosen)) detail.Text="Стандартный значок папки\r\nИспользовать обычный вид Pulse Explorer";
            else if(chosen.StartsWith("preset:",StringComparison.Ordinal)) detail.Text=FolderIconPainter.Caption(chosen.Substring(7))+"\r\nГотовый векторный значок";
            else detail.Text="Пользовательский значок\r\nТекущее изображение";
            apply.Enabled=Changed; preview.Invalidate();
        }
    }
}
