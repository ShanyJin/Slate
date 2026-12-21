using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

sealed class SlateMenu:ContextMenuStrip {
    readonly int width;
    readonly float scale;
    string theme="dark";
    readonly string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SlatePanel","tray.theme");
    readonly bool test;
    readonly ToolStripItem status;
    public SlateMenu(bool preview){
        test=preview;
        if(!test)Machine.Try(()=>theme=File.ReadAllText(file));
        using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=g.DpiX/96f;
        width=Px(304);
        MinimumSize=new Size(width,0);
        ShowImageMargin=false;ShowCheckMargin=false;ShowItemToolTips=false;
        Padding=new Padding(Px(6));Font=new Font("Microsoft YaHei UI",10);
        Renderer=new PaintMenu(this);
        status=Action(()=>"Slate","status",null);
        status.Enabled=false;status.Height=Px(56);
        Items.Add(new ToolStripSeparator());
    }
    int Px(int n){return (int)Math.Round(n*scale);}
    public ToolStripItem Action(Func<string> text,string glyph,EventHandler click){
        var item=new ToolStripMenuItem(text(),null,click){AutoSize=false,Size=new Size(width,Px(38)),Tag=glyph};
        Opening+=(s,e)=>item.Text=text();
        Items.Add(item);return item;
    }
    public void Theme(string value){
        if(value!="dark"&&value!="light"&&value!="system"||theme==value)return;
        theme=value;
        if(!test)Machine.Try(()=>{Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllText(file,value);});
    }
    bool light;
    public void Prepare(bool fan,bool sharing,bool managed=false){
        light=theme=="light";
        if(theme=="system")Machine.Try(()=>light=Convert.ToInt32(Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))!=0);
        BackColor=Tone(0x27292D,0xFAFAFC);
        status.Text=(fan?Locale.T("风扇接管中","Fan control on"):Locale.T("EC 自动","EC auto"))+"   ·   "+(sharing?Locale.T("共享已开启","Sharing on"):Locale.T("共享已关闭","Sharing off"));
        foreach(ToolStripItem item in Items){
            if((string)item.Tag=="\uE9CA")item.Enabled=fan||managed;
            if((string)item.Tag=="\uE72D")item.Enabled=sharing;
        }
        PerformLayout();
    }
    Color Tone(int dark,int white){return Color.FromArgb(unchecked((int)0xff000000)|(light?white:dark));}
    static GraphicsPath Round(Rectangle b,int r){
        var path=new GraphicsPath();int d=2*r;
        path.AddArc(b.Left,b.Top,d,d,180,90);path.AddArc(b.Right-d,b.Top,d,d,270,90);
        path.AddArc(b.Right-d,b.Bottom-d,d,d,0,90);path.AddArc(b.Left,b.Bottom-d,d,d,90,90);
        path.CloseFigure();return path;
    }
    protected override void OnSizeChanged(EventArgs e){
        base.OnSizeChanged(e);
        if(scale>0&&Width>Px(24)&&Height>Px(24))
            using(var path=Round(ClientRectangle,Px(12)))Region=new Region(path);
    }
    sealed class PaintMenu:ToolStripRenderer {
        readonly SlateMenu menu;
        public PaintMenu(SlateMenu owner){menu=owner;}
        int P(int n){return menu.Px(n);}
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(menu.BackColor);}
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
            var b=e.ToolStrip.ClientRectangle;b.Width--;b.Height--;
            using(var path=Round(b,P(12)))using(var pen=new Pen(menu.Tone(0x43464C,0xD3D6DA)))e.Graphics.DrawPath(pen,path);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){
            int y=e.Item.Height/2;
            using(var pen=new Pen(menu.Tone(0x404348,0xDFE2E6)))e.Graphics.DrawLine(pen,P(9),y,e.Item.Width-P(9),y);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
            if(!e.Item.Enabled||!e.Item.Selected)return;
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Round(new Rectangle(P(5),1,Math.Min(menu.Width,e.Item.Width)-P(10),e.Item.Height-2),P(7)))
            using(var brush=new SolidBrush(menu.Tone(0x383C42,0xE7ECEF)))e.Graphics.FillPath(brush,path);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
            var g=e.Graphics;var item=e.Item;var glyph=(string)item.Tag;
            var fg=menu.Tone(0xF1F3F6,0x202328);var muted=menu.Tone(0xA5ACB7,0x59616C);
            var accent=menu.Tone(0x81DFC6,0x08745C);
            var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding;
            if(glyph=="status"){
                using(var icon=Logo(P(29),menu.light))g.DrawImageUnscaled(icon,P(10),P(13));
                using(var bold=new Font(menu.Font,FontStyle.Bold))TextRenderer.DrawText(g,"Slate",bold,new Rectangle(P(50),P(5),P(210),P(22)),fg,flags);
                using(var small=new Font(menu.Font.FontFamily,9))TextRenderer.DrawText(g,item.Text,small,new Rectangle(P(50),P(26),P(222),P(22)),muted,flags);
                return;
            }
            if(!item.Enabled)fg=menu.Tone(0x969DA7,0x7D858D);
            using(var font=new Font("Segoe MDL2 Assets",12))
                TextRenderer.DrawText(g,glyph,font,new Rectangle(P(9),0,P(25),item.Height),item.Enabled?accent:fg,flags|TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g,item.Text,menu.Font,new Rectangle(P(44),0,item.Width-P(47),item.Height),fg,flags);
        }
    }
    static Bitmap Logo(int size,bool light){
        var bmp=new Bitmap(size,size);
        using(var g=Graphics.FromImage(bmp)){
            g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(size/128f,size/128f);
            using(var a=new SolidBrush(ColorTranslator.FromHtml(light?"#08745C":"#81DFC6")))
            using(var b=new SolidBrush(ColorTranslator.FromHtml(light?"#235AAA":"#97BAFF"))){
                g.FillPolygon(a,new[]{new Point(4,68),new Point(38,9),new Point(124,9),new Point(106,40),new Point(58,40),new Point(42,68)});
                g.FillPolygon(b,new[]{new Point(124,60),new Point(90,119),new Point(4,119),new Point(22,88),new Point(70,88),new Point(86,60)});
            }
        }
        return bmp;
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr handle);
    public static Icon TrayIcon(){
        bool bright=false;
        Machine.Try(()=>bright=Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",0))!=0);
        using(var image=Logo(SystemInformation.SmallIconSize.Width,bright)){
            var h=image.GetHicon();
            try{using(var icon=Icon.FromHandle(h))return (Icon)icon.Clone();}finally{DestroyIcon(h);}
        }
    }
}
