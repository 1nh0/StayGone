using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Shared colors, fonts and the few custom-painted controls the window uses.
static class Ui {
    public static readonly Color Canvas=Color.FromArgb(241,244,243);
    public static readonly Color Ink=Color.FromArgb(27,31,30);
    public static readonly Color Muted=Color.FromArgb(75,82,80);
    public static readonly Color Line=Color.FromArgb(223,227,226);
    public static readonly Color Accent=Color.FromArgb(0,105,92);
    public static readonly Color AccentDark=Color.FromArgb(0,87,76);
    public static readonly Color Amber=Color.FromArgb(138,67,0);
    public static readonly Color AmberInk=Color.FromArgb(92,46,0);
    public static readonly Color AmberFill=Color.FromArgb(255,241,220);
    public static readonly Color Danger=Color.FromArgb(168,32,26);
    public static float Scale=1;
    public static int S(int value){return (int)Math.Round(value*Scale);}
    public static Font Font(float size,bool strong){
        return new Font(strong?"Segoe UI Semibold":"Segoe UI",size*Scale,FontStyle.Regular,GraphicsUnit.Pixel);
    }
    public static Label Text(string text,float size,bool strong,Color color){
        return new Label{Text=text,AutoSize=false,Font=Font(size,strong),ForeColor=color,BackColor=Color.Transparent,UseMnemonic=false};
    }
    public static int Height(Label label,int width){
        return TextRenderer.MeasureText(label.Text.Length==0?" ":label.Text,label.Font,new Size(width-S(6),0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+S(2);
    }
    public static int Width(string text,Font font){return TextRenderer.MeasureText(text,font).Width;}
    public static GraphicsPath Round(RectangleF r,float radius){
        float d=radius*2;
        var path=new GraphicsPath();
        path.AddArc(r.X,r.Y,d,d,180,90);
        path.AddArc(r.Right-d,r.Y,d,d,270,90);
        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
        path.AddArc(r.X,r.Bottom-d,d,d,90,90);
        path.CloseFigure();
        return path;
    }
    // mark: 0 watching, 1 restricted, 2 needs attention
    public static void Shield(Graphics g,RectangleF box,int mark){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        var saved=g.Save();
        g.TranslateTransform(box.X,box.Y);
        g.ScaleTransform(box.Width/52f,box.Height/52f);
        using(var path=new GraphicsPath()){
            path.AddLine(26,3,45,10);
            path.AddLine(45,10,45,25);
            path.AddBezier(45,25,45,37,37,45,26,49);
            path.AddBezier(26,49,15,45,7,37,7,25);
            path.AddLine(7,25,7,10);
            path.CloseFigure();
            using(var fill=new SolidBrush(mark==2?Color.FromArgb(181,88,0):Accent))g.FillPath(fill,path);
            g.SetClip(new RectangleF(26,0,26,52),CombineMode.Intersect);
            using(var shade=new SolidBrush(mark==2?Color.FromArgb(158,76,0):AccentDark))g.FillPath(shade,path);
            g.ResetClip();
        }
        using(var pen=new Pen(Color.White,mark==0?3f:4f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
            if(mark==1)g.DrawLines(pen,new[]{new PointF(17,26),new PointF(23.5f,32.5f),new PointF(36,20)});
            else if(mark==2){
                g.DrawLine(pen,26,15,26,28);
                g.FillEllipse(Brushes.White,23.5f,33.5f,5,5);
            }else{
                g.DrawEllipse(pen,17,16,18,18);
                g.FillEllipse(Brushes.White,23,22,6,6);
            }
        }
        g.Restore(saved);
    }
    public static Icon AppIcon(){
        using(var image=new Bitmap(32,32)){
            using(var g=Graphics.FromImage(image))Shield(g,new RectangleF(0,0,32,32),1);
            return Icon.FromHandle(image.GetHicon());
        }
    }
}

enum Look { Primary, Secondary, Segment, Nav, Link }

// A real Button, so keyboard access and screen readers keep working.
class FlatButton : Button {
    readonly Look look;
    bool hover,down,chosen;
    string badge="";
    public FlatButton(string text,Look style){
        look=style;Text=text;UseMnemonic=false;
        Font=Ui.Font(14,style==Look.Primary);
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        AccessibleName=text;
    }
    public bool Chosen{
        get{return chosen;}
        set{
            if(chosen==value)return;
            chosen=value;Font=Ui.Font(14,value);
            AccessibleName=value?Text+", selected":Text;Invalidate();
        }
    }
    public string Badge{
        get{return badge;}
        set{if(badge==value)return;badge=value;AccessibleDescription=value;Invalidate();}
    }
    public int Fit(){return Ui.Width(Text,Font)+(look==Look.Link?Ui.S(4):Ui.S(28));}
    protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hover=down=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){down=true;Invalidate();base.OnMouseDown(e);}
    protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
    protected override void OnEnabledChanged(EventArgs e){hover=down=false;Invalidate();base.OnEnabledChanged(e);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        g.Clear(Parent==null?Ui.Canvas:Parent.BackColor);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        Color fill=Color.Transparent,edge=Color.Transparent,ink=Ui.Ink;
        bool active=Enabled&&hover;
        if(look==Look.Primary){
            fill=!Enabled?Color.FromArgb(200,208,206):down||active?Ui.AccentDark:Ui.Accent;
            ink=Enabled?Color.White:Color.FromArgb(75,82,80);
        }else if(look==Look.Secondary){
            fill=!Enabled?Color.FromArgb(243,245,244):active?Color.FromArgb(238,242,241):Color.White;
            edge=Enabled?Color.FromArgb(197,203,201):Color.FromArgb(226,230,229);
            ink=Enabled?Ui.Ink:Color.FromArgb(102,112,109);
        }else if(look==Look.Segment){
            fill=chosen?(Enabled?Ui.Accent:Color.FromArgb(90,120,115)):active?Color.FromArgb(222,227,225):Color.Transparent;
            ink=chosen?Color.White:Enabled?Color.FromArgb(58,63,62):Color.FromArgb(102,112,109);
        }else if(look==Look.Nav){
            fill=chosen?Color.White:active?Color.FromArgb(228,233,231):Color.Transparent;
            ink=chosen?Ui.Accent:Enabled?Color.FromArgb(45,51,49):Color.FromArgb(102,112,109);
        }else ink=!Enabled?Color.FromArgb(102,112,109):active?Ui.AccentDark:ForeColor;
        using(var path=Ui.Round(new RectangleF(0.5f,0.5f,Width-1.5f,Height-1.5f),Ui.S(6))){
            if(fill!=Color.Transparent)using(var brush=new SolidBrush(fill))g.FillPath(brush,path);
            if(edge!=Color.Transparent)using(var pen=new Pen(edge))g.DrawPath(pen,path);
        }
        var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
        var area=ClientRectangle;
        if(look==Look.Nav){
            area=new Rectangle(Ui.S(10),0,Width-Ui.S(20),Height);
            TextRenderer.DrawText(g,Text,Font,area,ink,flags|TextFormatFlags.Left);
            if(badge.Length>0)using(var small=Ui.Font(12,true))TextRenderer.DrawText(g,badge,small,area,Ui.Amber,flags|TextFormatFlags.Right);
        }else if(look==Look.Link){
            using(var under=new Font(Font,FontStyle.Underline))TextRenderer.DrawText(g,Text,under,area,ink,flags|TextFormatFlags.HorizontalCenter);
        }else TextRenderer.DrawText(g,Text,Font,area,ink,flags|TextFormatFlags.HorizontalCenter);
        if(Focused&&ShowFocusCues)using(var path=Ui.Round(new RectangleF(2.5f,2.5f,Width-5.5f,Height-5.5f),Ui.S(4)))
        using(var pen=new Pen(look==Look.Primary||(look==Look.Segment&&chosen)?Color.White:Ui.Accent,2))g.DrawPath(pen,path);
    }
}

// Rounded surface. Child controls sit on the fill color.
class Card : Panel {
    readonly Color edge;
    public Card(Color fill,Color border){
        BackColor=fill;edge=border;
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
    }
    protected override void OnPaintBackground(PaintEventArgs e){
        e.Graphics.Clear(Parent==null?Ui.Canvas:Parent.BackColor);
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using(var path=Ui.Round(new RectangleF(0.5f,0.5f,Width-1.5f,Height-1.5f),Ui.S(9)))
        using(var brush=new SolidBrush(BackColor))
        using(var pen=new Pen(edge)){e.Graphics.FillPath(brush,path);e.Graphics.DrawPath(pen,path);}
    }
}

// Arranges its content before the scrollbars are measured, so a shrinking window
// never leaves a stray horizontal bar behind.
class ScrollPage : Panel {
    public Action Arrange;
    public ScrollPage(){AutoScroll=true;}
    protected override void OnLayout(LayoutEventArgs e){if(Arrange!=null)Arrange();base.OnLayout(e);}
}

class ShieldMark : Control {
    int mark;
    public ShieldMark(){
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        SetStyle(ControlStyles.Selectable,false);
        AccessibleRole=AccessibleRole.Graphic;
    }
    public int Mark{get{return mark;}set{if(mark==value)return;mark=value;Invalidate();}}
    protected override void OnPaint(PaintEventArgs e){
        e.Graphics.Clear(Parent.BackColor);
        Ui.Shield(e.Graphics,new RectangleF(0,0,Width-1,Height-1),mark);
    }
}

// The newest history lines, with a time for today and a date for older ones.
class RecentList : Control {
    string[] lines=new string[0];
    public RecentList(){
        Font=Ui.Font(13,false);
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        SetStyle(ControlStyles.Selectable,false);
        AccessibleRole=AccessibleRole.StaticText;
    }
    public static int RowHeight{get{return Ui.S(23);}}
    public string[] Lines{set{lines=value;AccessibleName="Recent activity. "+String.Join(". ",value);Invalidate();}}
    protected override void OnPaint(PaintEventArgs e){
        e.Graphics.Clear(Parent.BackColor);
        var flags=TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding;
        int row=RowHeight,left=Ui.S(76);
        if(lines.Length==0)TextRenderer.DrawText(e.Graphics,"Nothing recorded yet.",Font,new Rectangle(0,0,Width,row),Ui.Muted,flags);
        for(int i=0;i<lines.Length && (i+1)*row<=Height;i++){
            string when="",what=lines[i];
            DateTime stamp;
            if(what.Length>22 && DateTime.TryParseExact(what.Substring(0,19),"yyyy-MM-dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out stamp)){
                when=stamp.Date==DateTime.Today?stamp.ToShortTimeString():stamp.ToString("d MMM");
                what=what.Substring(19).Trim();
            }
            TextRenderer.DrawText(e.Graphics,when,Font,new Rectangle(0,i*row,left,row),Ui.Muted,flags);
            TextRenderer.DrawText(e.Graphics,what,Font,new Rectangle(left,i*row,Math.Max(0,Width-left),row),Ui.Ink,flags);
        }
    }
}
