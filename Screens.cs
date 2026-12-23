using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Ludom {
    static readonly Color Night=Color.FromArgb(9,10,12), Soft=Color.FromArgb(186,187,197),
        Accent=Color.FromArgb(255,101,107), Red=Color.FromArgb(255,69,76);
    static readonly Dictionary<string,Image> art=new Dictionary<string,Image>();
    static Stream Resource(string name){return typeof(Ludom).Assembly.GetManifestResourceStream(name);}
    static Image Art(string name){
        if(!art.ContainsKey(name))using(var stream=Resource(name+".png"))
        using(var source=Image.FromStream(stream))art[name]=new Bitmap(source);
        return art[name];
    }
    static readonly string[] codes=new StreamReader(Resource("codes.txt")).ReadToEnd().Split(' ');
    static readonly string[] countries=new StreamReader(Resource("countries.txt")).ReadToEnd().Split('\n');
    static int CountryId(string name){
        return name!=null && name.Length>2 && " _-".Contains(name[2])?Array.IndexOf(codes,name.Substring(0,2)):-1;
    }
    static string Country(string name){int i=CountryId(name);return i<0?"":countries[i];}
    static void Flag(Graphics g,string name,int x,int y){
        int id=CountryId(name);
        if(id<0)g.DrawImage(Art("servers"),x+2,y-10,20,20);
        else g.DrawImage(Art("flags"),new Rectangle(x,y-9,24,18),new Rectangle(id%16*64,id/16*48,64,48),GraphicsUnit.Pixel);
    }
    static Font Face(float size,bool bold=true){return new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    static void Draw(Graphics g,string s,Font font,Rectangle rect,Color color,bool center=true){
        TextRenderer.DrawText(g,s,font,rect,color,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|
            TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
    }
    class Banner:Panel {
        public Banner(){DoubleBuffered=true;BackColor=Night;}
        protected override void OnPaintBackground(PaintEventArgs e){
            e.Graphics.Clear(Night);
            var img=Art("globe");
            using(var attr=new System.Drawing.Imaging.ImageAttributes()){
                var matrix=new System.Drawing.Imaging.ColorMatrix();
                matrix.Matrix00=matrix.Matrix11=0;
                matrix.Matrix20=.85f; matrix.Matrix21=.16f; matrix.Matrix22=.21f;
                matrix.Matrix41=.027f; matrix.Matrix42=.031f;
                attr.SetColorMatrix(matrix);
                e.Graphics.DrawImage(img,new Rectangle(0,0,Width,(int)(Width*.97)),0,0,img.Width,img.Height,GraphicsUnit.Pixel,attr);
            }
            using(var fade=new LinearGradientBrush(ClientRectangle,Color.FromArgb(50,Night),Night,90f))
                e.Graphics.FillRectangle(fade,ClientRectangle);
            int size=Math.Min(76,Height-16),x=(Width-size)/2,y=(Height-size)/2;
            using(var path=Rounded(new Rectangle(x,y,size,size),16)){
                e.Graphics.SetClip(path);
                e.Graphics.DrawImage(Art("logo"),x,y,size,size);
                e.Graphics.ResetClip();
            }
        }
    }
    static GraphicsPath Rounded(Rectangle rect,int radius){
        int d=2*radius;
        var path=new GraphicsPath();
        path.AddArc(rect.Left,rect.Top,d,d,180,90);
        path.AddArc(rect.Right-d,rect.Top,d,d,270,90);
        path.AddArc(rect.Right-d,rect.Bottom-d,d,d,0,90);
        path.AddArc(rect.Left,rect.Bottom-d,d,d,90,90);
        path.CloseFigure();return path;
    }
    class Tile:Button {
        public string Symbol,Profile;
        public bool Filled,Outline;
        bool hover;
        public Tile(){
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;BackColor=Color.Transparent;
            ForeColor=Color.White;Font=Face(16);Cursor=Cursors.Hand;DoubleBuffered=true;
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            // Repaint every pixel, including the corners and plain text buttons.
            g.Clear(BackColor.A==255?BackColor:Parent==null?Night:Parent.BackColor);
            if(!Filled&&!Outline&&BackColor.A==255){
                using(var brush=new SolidBrush(hover?Color.FromArgb(40,41,47):BackColor))
                    g.FillRectangle(brush,ClientRectangle);
                if(Profile!=null)using(var pen=new Pen(Soft,1.8f)){
                    int x=Width-27,y=Height/2;
                    g.DrawLines(pen,new[]{new Point(x-6,y+3),new Point(x,y-3),new Point(x+6,y+3)});
                }
            }
            if(Filled||Outline){
                using(var p=Rounded(new Rectangle(1,1,Width-3,Height-3),8)){
                    using(var brush=new LinearGradientBrush(ClientRectangle,Color.FromArgb(237,54,61),Color.FromArgb(190,28,34),0f))
                    using(var pen=new Pen(Color.FromArgb(237,54,61),1.6f)){
                        g.FillPath(Filled?(Brush)brush:Brushes.Black,p);
                        if(Outline)g.DrawPath(pen,p);
                    }
                    if(hover)using(var b=new SolidBrush(Color.FromArgb(24,255,255,255)))g.FillPath(b,p);
                }
            }
            var color=hover&&!Filled?Accent:ForeColor;
            if(Symbol!=null){
                int top=(Height-23)/2;
                using(var attributes=new ImageAttributes()){
                    attributes.SetColorMatrix(new ColorMatrix{Matrix00=color.R/255f,Matrix11=color.G/255f,Matrix22=color.B/255f});
                    g.DrawImage(Art(Symbol),new Rectangle((Width-23)/2,top,23,23),0,0,84,84,GraphicsUnit.Pixel,attributes);
                }
            }
            if(Profile!=null)Flag(g,Profile,18,Height/2);
            int pad=Profile==null?0:46;
            Draw(g,Text,Font,new Rectangle(pad,0,Width-pad*2,Height),color);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(4,4,Width-8,Height-8),Accent,Night);
        }
    }
    readonly Panel actions=new Panel{BackColor=Night};
    readonly Label status=new Label {ForeColor=Soft,BackColor=Color.Transparent,TextAlign=ContentAlignment.MiddleCenter,Font=Face(13,false)};
    static readonly Color Mint=Color.FromArgb(80,224,177);
    sealed class Dial:Button{
        public bool Up,Installed;
        public string Duration="00:00:00";
        public Dial(){DoubleBuffered=true;Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(Night);
            var tint=Up?Mint:Red;
            int c=Height/2,r=(int)(c*.72);
            using(var halo=new SolidBrush(Color.FromArgb(12,tint)))
            using(var pen=new Pen(tint,5)){
                foreach(int radius in new[]{c-1,(r+c)/2,r})
                    g.FillEllipse(halo,c-radius,c-radius,radius*2,radius*2);
                g.DrawEllipse(pen,c-r,c-r,2*r,2*r);
            }
            using(var font=Face(20))Draw(g,Text,font,new Rectangle(0,c-35,Width,34),Color.White);
            using(var font=new Font("Consolas",18,FontStyle.Regular,GraphicsUnit.Pixel))
                Draw(g,Duration,font,new Rectangle(0,c,Width,35),Soft);
            int n=c+(int)(r*.71);
            g.FillEllipse(Brushes.White,n-24,n-24,48,48);
            using(var p=new Pen(Night,2)){
                if(Installed){g.DrawLine(p,n-8,n-8,n+8,n+8);g.DrawLine(p,n-8,n+8,n+8,n-8);}
                else{g.DrawArc(p,n-9,n-9,18,18,-50,280);g.DrawLine(p,n,n-11,n,n);}
            }
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
        }
    }
    public static string Amount(double bytes){
        var units=new[]{"B","KB","MB","GB","TB"};
        int i=0;
        while(bytes>=1000&&i<4){i++;bytes/=1000;}
        return bytes.ToString(i==0||bytes>=100?"0":"0.0",System.Globalization.CultureInfo.InvariantCulture)+" "+units[i];
    }
    public static double Speed(long old,long value,double seconds){
        return seconds>0&&seconds<=3.5&&value>=old?(value-old)/seconds:0;
    }
    readonly Label[] metrics={new Label(),new Label(),new Label(),new Label()};
    readonly Dial dial=new Dial();
    readonly TextBox email=new TextBox(),password=new TextBox();
    readonly Label identity=new Label();
    Tile gear,back,quick,submit;
    int page;
    double lastSample;
    long rx,tx;
    bool sampling;
    int generation;
    void ClearTraffic(){
        lastSample=0;
        metrics[0].Text=metrics[1].Text=up?"\u2014":"0 B/s";
        metrics[2].Text=metrics[3].Text=up?"\u2014":"0 B total";
    }
    void DisplayTraffic(long received,long sent,double at){
        double seconds=lastSample==0?0:at-lastSample;
        metrics[0].Text=Amount(Speed(rx,received,seconds))+"/s";
        metrics[1].Text=Amount(Speed(tx,sent,seconds))+"/s";
        metrics[2].Text=Amount(received)+" total";
        metrics[3].Text=Amount(sent)+" total";
        lastSample=at;rx=received;tx=sent;
    }
    async void Sample(){
        if(sampling||!up||page!=1||WindowState==FormWindowState.Minimized)return;
        sampling=true;
        int id=generation;
        try{
            var data=await Task.Run(()=>{
                var nic=System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
                    .FirstOrDefault(n=>String.Equals(n.Name,Tunnel,StringComparison.OrdinalIgnoreCase));
                if(nic==null)return null;
                var stats=nic.GetIPStatistics();
                return new[]{stats.BytesReceived,stats.BytesSent,System.Diagnostics.Stopwatch.GetTimestamp()};
            });
            if(IsDisposed||generation!=id)return;
            if(data==null)ClearTraffic();
            else DisplayTraffic(data[0],data[1],data[2]/(double)System.Diagnostics.Stopwatch.Frequency);
        }catch(Exception){if(!IsDisposed&&generation==id)ClearTraffic();}
        finally{sampling=false;}
    }
    void LoginPanel(Panel panel,int w,int h){
        int left=46,width=w-left*2;
        int banner=Math.Min(192,h-388);
        panel.Controls.Add(new Banner{Bounds=new Rectangle(0,0,w,banner)});
        Caption(panel,"Sign in",banner,28,Color.White);
        int row=banner+60;
        foreach(var field in new[]{email,password}){
            string name=field==email?"Email or username":"Password";
            var title=Caption(panel,name,row,15,Color.White);
            title.SetBounds(left,row,width-155,28);title.TextAlign=ContentAlignment.MiddleLeft;
            field.AccessibleName=name;field.MaxLength=field==email?254:256;
            field.UseSystemPasswordChar=field==password;field.BorderStyle=BorderStyle.None;
            field.Font=Face(17,false);field.ForeColor=Color.White;field.BackColor=Color.FromArgb(25,26,31);
            var box=new Panel{BackColor=Night,Bounds=new Rectangle(left,row+34,width,48)};
            box.Paint+=(s,e)=>{
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var path=Rounded(new Rectangle(1,1,box.Width-3,box.Height-3),9))
                using(var fill=new SolidBrush(field.BackColor))
                using(var border=new Pen(field.Focused?Red:Color.FromArgb(62,64,73),1.5f)){
                    g.FillPath(fill,path);g.DrawPath(border,path);
                }
            };
            field.Enter+=(s,e)=>box.Invalidate();field.Leave+=(s,e)=>box.Invalidate();
            field.SetBounds(14,(48-field.PreferredHeight)/2,width-28,field.PreferredHeight);
            box.Controls.Add(field);panel.Controls.Add(box);
            box.Click+=(s,e)=>field.Focus();
            row+=99;
        }
        var reset=ButtonAt(panel,"Forgot password?",w-left-150,row-99,150,28,()=>System.Diagnostics.Process.Start("https://vpn.ludomtech.com/#forgot"));
        reset.ForeColor=Accent;reset.Font=Face(14);
        submit=ButtonAt(panel,"Sign in",left,row+11,width,52,()=>InvokeAction(SignIn),1);
        var register=ButtonAt(panel,"Create an account",left,row+77,width,44,()=>System.Diagnostics.Process.Start("https://vpn.ludomtech.com/#register"));
        register.Font=Face(15);register.ForeColor=Soft;
    }

    readonly Panel[] views=new Panel[4];
    readonly TextBox search=new TextBox();
    readonly ListBox rows=new ListBox();
    readonly List<ListViewItem> profiles=new List<ListViewItem>();
    readonly HashSet<string> favorites=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly Timer timer=new Timer {Interval=1000};
    readonly Tile updateButton=new Tile();
    Tile selected,sort,current;
    int order;
    bool up,installed;
    DateTime since;
    string choice,activeName;
    static readonly string Preferences=Path.Combine(Folder,"selection.txt");
    void Save(){
        File.WriteAllLines(Preferences,new[]{choice??"",order.ToString()}.Concat(favorites).ToArray());
    }
    void LoadChoice(){
        if(!File.Exists(Preferences))return;
        string[] lines=File.ReadAllLines(Preferences);
        if(lines.Length>0)choice=lines[0];
        if(lines.Length>1)int.TryParse(lines[1],out order);
        if(order<0||order>2)order=0;
        foreach(string name in lines.Skip(2))favorites.Add(name);
    }
    async void InvokeAction(Func<Task> action){
        if(busy)return;
        busy=true;actions.Enabled=false;status.Text="";
        try {await action();}
        catch(Exception ex){if(token==null){profiles.Clear();Reload();Open(3);}status.Text=ex.Message;}
        finally{busy=false;actions.Enabled=true;Render();if(page==3)(email.Text.Length==0?email:password).Focus();}
    }
    Tile ButtonAt(Control parent,string text,int x,int y,int w,int h,Action fn,int style=0){
        Tile t=new Tile{Text=text,Bounds=new Rectangle(x,y,w,h),Filled=style==1,Outline=style==2,ForeColor=style==2?Accent:Color.White};
        t.Click+=(s,e)=>{if(!busy)fn();};parent.Controls.Add(t);return t;
    }
    Label Caption(Control parent,string text,int y,int size,Color color,Label target=null){
        var t=target??new Label();
        t.Text=text;t.ForeColor=color;t.Font=Face(size);t.AutoEllipsis=true;t.BackColor=Color.Transparent;
        t.TextAlign=ContentAlignment.MiddleCenter;t.SetBounds(10,y,parent.Width-20,size+18);
        parent.Controls.Add(t);return t;
    }
    void Open(int index){
        if(token==null)index=installed?1:3;
        page=index;
        for(int i=0;i<views.Length;i++)views[i].Visible=i==index;
        gear.Visible=index==1&&token!=null;
        back.Visible=index==0||index==2;
        AcceptButton=index==3?submit:null;
        if(index==2){Filter();search.Focus();}
        if(index==3)email.Focus();
        status.Text="";
    }
    void BestPing(){InvokeAction(()=>profiles.Count==0?Sync():Test(true));}
    void BuildScreen(){
        Text="Ludom VPN";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=Night;Font=Face(15,false);AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        int w=476,h=Math.Min(758,Screen.PrimaryScreen.WorkingArea.Height-52);
        h=Math.Max(600,h);
        ClientSize=new Size(w,h);actions.Dock=DockStyle.Fill;Controls.Add(actions);
        int body=h-102,mid=Math.Max(0,(body-480)/2);
        var top=new Panel{BackColor=Color.FromArgb(16,17,20),Bounds=new Rectangle(0,0,w,60)};
        actions.Controls.Add(top);
        top.Paint+=(s,e)=>{
            using(var font=Face(24)){
                Draw(e.Graphics,"LUDOM",font,new Rectangle(w/2-83,0,103,60),Color.White);
                Draw(e.Graphics,"VPN",font,new Rectangle(w/2+16,0,70,60),Red);
            }
        };
        back=ButtonAt(top,"\u00d7",6,0,54,60,()=>Open(1));back.Font=Face(26);back.AccessibleName="Close";
        gear=ButtonAt(top,"",w-60,0,54,60,()=>Open(0));gear.Symbol="settings";gear.AccessibleName="Settings";
        for(int i=0;i<views.Length;i++){
            views[i]=new Panel{Bounds=new Rectangle(0,60,w,body),BackColor=Night};
            actions.Controls.Add(views[i]);
        }
        status.SetBounds(15,h-42,w-30,42);actions.Controls.Add(status);
        LoginPanel(views[3],w,body);
        var home=views[1];
        int diameter=Math.Min(360,body-286);
        int offset=Math.Max(0,(body-diameter-274)/2);
        dial.SetBounds((w-diameter)/2,offset,diameter,diameter);
        dial.Click+=(s,e)=>InvokeAction(()=>installed?Disconnect():choice==null?Sync():Connect(Selected()));
        home.Controls.Add(dial);
        int y=offset+diameter+10;
        for(int i=0;i<2;i++){
            var title=Caption(home,i==0?"\u2193  Download":"\u2191  Upload",y,15,i==0?Mint:Accent);
            title.SetBounds(i*w/2,y,w/2,25);
            Caption(home,"",y+26,22,Color.White,metrics[i]).SetBounds(i*w/2,y+26,w/2,35);
            Caption(home,"",y+63,14,Soft,metrics[i+2]).SetBounds(i*w/2,y+63,w/2,24);
        }
        home.Controls.Add(new Panel{Bounds=new Rectangle(w/2,y+12,1,63),BackColor=Color.FromArgb(52,53,59)});
        ClearTraffic();
        Caption(home,"Server location",y+103,15,Soft);
        selected=ButtonAt(home,"",34,y+143,w-68,54,()=>{if(installed)status.Text="Disconnect before switching.";else Open(2);});
        selected.BackColor=Color.FromArgb(24,25,30);
        quick=ButtonAt(home,"Best ping",w/2-75,y+209,150,38,BestPing);quick.ForeColor=Accent;
        var settings=views[0];
        Caption(settings,"Settings",mid+5,26,Color.White);
        Caption(settings,"Signed in as",mid+62,14,Soft);
        Caption(settings,"",mid+94,17,Color.White,identity);
        ButtonAt(settings,"Refresh servers",35,mid+156,w-70,54,()=>InvokeAction(Sync),1);
        ButtonAt(settings,"Sign out",35,mid+228,w-70,54,()=>InvokeAction(SignOut),2);
        updateButton.Text="Check for updates";updateButton.SetBounds(35,mid+295,w-70,52);
        updateButton.Outline=true;updateButton.ForeColor=Accent;settings.Controls.Add(updateButton);
        Caption(settings,"Ludom VPN "+Updates.Version+"   ·   PotatoRui",mid+366,14,Soft);
        SetupUpdates();
        var servers=views[2];Caption(servers,"Choose a server",8,24,Color.White);
        Caption(servers,"Search",62,14,Soft).SetBounds(18,60,68,32);
        search.SetBounds(92,60,w-114,32);search.Font=Face(18,false);search.BackColor=Night;
        search.ForeColor=Color.White;search.BorderStyle=BorderStyle.FixedSingle;search.AccessibleName="Search servers";
        search.TextChanged+=(s,e)=>Filter();servers.Controls.Add(search);
        current=ButtonAt(servers,"",17,103,w-34,46,()=>Open(1));current.BackColor=Color.FromArgb(24,25,30);
        Caption(servers,"Available servers",154,15,Color.White).SetBounds(15,154,152,40);
        sort=ButtonAt(servers,"",w-190,154,170,40,()=>{order=(order+1)%3;Save();Filter();});
        sort.ForeColor=Accent;sort.Font=Face(14);
        rows.SetBounds(18,200,w-36,body-262);rows.DrawMode=DrawMode.OwnerDrawFixed;rows.ItemHeight=55;
        rows.IntegralHeight=false;rows.BorderStyle=BorderStyle.None;rows.BackColor=Night;rows.ForeColor=Color.White;
        rows.Font=Face(16);rows.DrawItem+=PaintRow;rows.AccessibleName="Available servers";
        rows.MouseClick+=(s,e)=>{int i=rows.IndexFromPoint(e.Location);if(i>=0)Pick(i,e.X>=rows.ClientSize.Width-48);};
        rows.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space){Pick(rows.SelectedIndex,e.KeyCode==Keys.Space);e.Handled=true;}};
        servers.Controls.Add(rows);
        ButtonAt(servers,"Refresh",18,body-53,w/2-24,49,()=>InvokeAction(Sync),2);
        ButtonAt(servers,"Test ping",w/2+6,body-53,w/2-24,49,()=>InvokeAction(()=>profiles.Count==0?Sync():Test(false)),1);
        timer.Tick+=(s,e)=>{if(!busy){try{UpdateState();Sample();}catch(IOException){status.Text="Retrying tunnel status?";}}};
        FormClosed+=(s,e)=>timer.Dispose();
        Open(1);
    }
    void PaintRow(object sender,DrawItemEventArgs e){
        if(e.Index<0)return;
        var item=(ListViewItem)rows.Items[e.Index];string n=item.Text;
        var g=e.Graphics;var r=e.Bounds;int w=r.Width;
        using(var bg=new SolidBrush((e.State&DrawItemState.Selected)!=0?Color.FromArgb(65,21,25):Night))g.FillRectangle(bg,r);
        Flag(g,n,9,r.Top+r.Height/2);
        Draw(g,n,rows.Font,new Rectangle(43,r.Top,w-178,r.Height),n==choice?Red:Color.White,false);
        using(var small=Face(13,false))Draw(g,item.SubItems[2].Text,small,new Rectangle(w-135,r.Top,86,r.Height),Soft);
        using(var star=new Font("Segoe UI Symbol",23,FontStyle.Regular,GraphicsUnit.Pixel))
            Draw(g,favorites.Contains(n)?"★":"☆",star,new Rectangle(w-48,r.Top,48,r.Height),favorites.Contains(n)?Red:Soft);
    }
    void Pick(int i,bool star){
        if(i<0||busy)return;
        string name=((ListViewItem)rows.Items[i]).Text;
        if(star){
            if(!favorites.Add(name))favorites.Remove(name);
            Save();Filter();return;
        }
        if(installed){status.Text="Disconnect before switching.";return;}
        choice=name;Save();Render();Open(1);status.Text="";
    }
    void Filter(){
        var options=profiles.Where(x=>(x.Text+" "+Country(x.Text)).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0);
        if(order==0)options=options.OrderBy(x=>Country(x.Text));
        if(order==1)options=options.OrderByDescending(x=>favorites.Contains(x.Text));
        if(order==2)options=options.OrderBy(x=>{int ms;return int.TryParse(x.SubItems[2].Text.Split(' ')[0],out ms)?ms:int.MaxValue;});
        rows.BeginUpdate();rows.Items.Clear();
        foreach(var item in options)rows.Items.Add(item);
        rows.EndUpdate();rows.Invalidate();sort.Text=new[]{"Sort: Country","Sort: Favorites","Sort: Ping"}[order];
    }
    void Render(){
        string name=installed?activeName:choice;
        identity.Text=username??"";
        dial.Text=up?"Connected":installed?"Tunnel stopped":choice==null?"Refresh":"Connect";
        dial.AccessibleName=installed?"Disconnect":dial.Text;
        dial.Up=up;dial.Installed=installed;dial.Invalidate();
        quick.Visible=!installed;
        selected.Text=name??"Choose a server";current.Text="Current: "+(name??"None");
        selected.Profile=current.Profile=name;
        selected.Invalidate();current.Invalidate();Filter();
    }
    void UpdateState(){
        bool wasUp=up,wasInstalled=installed;
        using(var svc=new System.ServiceProcess.ServiceController("WireGuardTunnel$"+Tunnel)){
            try{up=svc.Status==System.ServiceProcess.ServiceControllerStatus.Running;installed=true;}
            catch(InvalidOperationException){installed=up=false;}
        }
        if(installed&&(!wasInstalled||!wasUp&&up)){
            since=DateTime.UtcNow;
            activeName=Tunnel;
            if(File.Exists(Active)){
                var match=profiles.FirstOrDefault(p=>p.Text==choice);
                if(match!=null)activeName=choice=match.Text;
                since=File.GetLastWriteTimeUtc(Active);
            }
        }
        if(up!=wasUp||installed!=wasInstalled){generation++;ClearTraffic();Render();if(token==null)Open(3);}
        var span=up?DateTime.UtcNow-since:TimeSpan.Zero;
        dial.Duration=string.Format("{0:00}:{1:00}:{2:00}",Math.Max(0,(int)span.TotalHours),Math.Max(0,span.Minutes),Math.Max(0,span.Seconds));dial.Invalidate();
    }
}
