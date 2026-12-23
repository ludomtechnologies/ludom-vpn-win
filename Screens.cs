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
    class Surface:Panel {
        public Surface(){DoubleBuffered=true;BackColor=Night;}
        protected override void OnPaintBackground(PaintEventArgs e){
            e.Graphics.Clear(Night);
            var img=Art("globe");
            using(var attr=new System.Drawing.Imaging.ImageAttributes()){
                var matrix=new System.Drawing.Imaging.ColorMatrix();
                matrix.Matrix00=matrix.Matrix11=0;
                matrix.Matrix20=.85f; matrix.Matrix21=.16f; matrix.Matrix22=.21f;
                matrix.Matrix41=.027f; matrix.Matrix42=.031f;
                attr.SetColorMatrix(matrix);
                e.Graphics.DrawImage(img,new Rectangle(0,0,Width,Math.Min(Height,(int)(Width*.97))),0,0,img.Width,img.Height,GraphicsUnit.Pixel,attr);
            }
        }
    }
    class Tile:Button {
        public string Symbol,Profile;
        public bool Filled,Outline,Tab,Chosen;
        bool hover;
        public Tile(){
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;BackColor=Color.Transparent;
            ForeColor=Color.White;Font=Face(16);Cursor=Cursors.Hand;DoubleBuffered=true;
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            if(Filled||Outline){
                using(var p=new GraphicsPath()){
                    p.AddArc(1,1,16,16,180,90);p.AddArc(Width-18,1,16,16,270,90);
                    p.AddArc(Width-18,Height-18,16,16,0,90);p.AddArc(1,Height-18,16,16,90,90);p.CloseFigure();
                    using(var brush=new LinearGradientBrush(ClientRectangle,Color.FromArgb(237,54,61),Color.FromArgb(190,28,34),0f))
                    using(var pen=new Pen(Color.FromArgb(237,54,61),1.6f)){
                        g.FillPath(Filled?(Brush)brush:Brushes.Black,p);
                        if(Outline)g.DrawPath(pen,p);
                    }
                    if(hover)using(var b=new SolidBrush(Color.FromArgb(24,255,255,255)))g.FillPath(b,p);
                }
            }
            var color=Chosen||hover&&!Filled?Accent:ForeColor;
            if(Symbol!=null){
                int top=Tab?10:(Height-23)/2;
                using(var attributes=new ImageAttributes()){
                    attributes.SetColorMatrix(new ColorMatrix{Matrix00=color.R/255f,Matrix11=color.G/255f,Matrix22=color.B/255f});
                    g.DrawImage(Art(Symbol),new Rectangle((Width-23)/2,top,23,23),0,0,84,84,GraphicsUnit.Pixel,attributes);
                }
            }
            if(Profile!=null)Flag(g,Profile,18,Height/2);
            int pad=Profile==null?0:46;
            Draw(g,Text,Font,new Rectangle(pad,Tab?34:0,Width-pad*2,Tab?24:Height),color);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(4,4,Width-8,Height-8),Accent,Night);
        }
    }
    readonly Surface actions=new Surface();
    readonly Label status=new Label {ForeColor=Soft,BackColor=Color.Transparent,TextAlign=ContentAlignment.MiddleCenter,Font=Face(13,false)};
    readonly Label serverState=new Label(), detail=new Label(), elapsed=new Label();
    readonly Panel[] views=new Panel[3];
    readonly Tile[] tabs=new Tile[3];
    readonly TextBox search=new TextBox();
    readonly ListBox rows=new ListBox();
    readonly List<ListViewItem> profiles=new List<ListViewItem>();
    readonly HashSet<string> favorites=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly Timer timer=new Timer {Interval=1000};
    readonly Tile updateButton=new Tile();
    Tile selected,connect,sort,current;
    Panel logo;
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
        catch(Exception ex){if(token==null){profiles.Clear();Reload();}status.Text=ex.Message;}
        finally{busy=false;actions.Enabled=true;Render();}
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
        for(int i=0;i<3;i++){views[i].Visible=i==index;tabs[i].Chosen=i==index;tabs[i].Invalidate();}
        if(index==2){Filter();search.Focus();}
    }
    void BestPing(){InvokeAction(()=>profiles.Count==0?Sync():Test(true));}
    void BuildScreen(){
        Text="Ludom VPN";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=Night;Font=Face(15,false);AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        int w=476,h=Math.Min(758,Screen.PrimaryScreen.WorkingArea.Height-52);
        h=Math.Max(600,h);
        ClientSize=new Size(w,h);actions.Dock=DockStyle.Fill;Controls.Add(actions);
        int body=h-170,mid=Math.Max(0,(body-480)/2);
        int compact=Math.Max(0,480-body);
        var top=new Panel{BackColor=Color.FromArgb(16,17,20),Bounds=new Rectangle(0,0,w,60)};
        actions.Controls.Add(top);
        top.Paint+=(s,e)=>{
            using(var font=Face(24)){
                Draw(e.Graphics,"LUDOM",font,new Rectangle(w/2-83,0,103,60),Color.White);
                Draw(e.Graphics,"VPN",font,new Rectangle(w/2+16,0,70,60),Red);
            }
        };
        var menu=ButtonAt(top,"",6,0,54,60,()=>Open(0));menu.Symbol="menu";menu.AccessibleName="Customize";
        var bolt=ButtonAt(top,"",w-60,0,54,60,BestPing);bolt.Symbol="bolt";bolt.ForeColor=Red;bolt.AccessibleName="Best ping";
        string[] labels={"Customize","Connection","Servers"};
        for(int i=0;i<3;i++){
            int index=i;
            views[i]=new Panel{Bounds=new Rectangle(0,60,w,body),BackColor=Color.Transparent};
            actions.Controls.Add(views[i]);
            var t=ButtonAt(actions,labels[i],i*w/3,h-68,w/3,68,()=>Open(index));
            t.Symbol=labels[i].ToLowerInvariant();if(i==0)t.Symbol="settings";
            t.Tab=true;t.Font=Face(13);t.ForeColor=Soft;t.BackColor=Color.FromArgb(16,17,20);tabs[i]=t;
        }
        status.SetBounds(15,h-110,w-30,42);actions.Controls.Add(status);
        var home=views[1];
        logo=new Panel{Bounds=new Rectangle(w/2-79,mid+6,158,158),BackColor=Color.Transparent};
        logo.Paint+=(s,e)=>{
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var pen=new Pen(up?Color.FromArgb(80,224,177):Color.FromArgb(237,54,61),5))
            using(var path=new GraphicsPath()){
                path.AddEllipse(4,4,150,150);g.SetClip(path);g.DrawImage(Art("logo"),4,4,150,150);
                g.ResetClip();g.DrawPath(pen,path);
            }
        };
        home.Controls.Add(logo);
        Caption(home,"",mid+177,31,Color.White,serverState);
        Caption(home,"",mid+227,16,Soft,detail);detail.Font=Face(16,false);
        Caption(home,"",mid+262,17,Color.White,elapsed);elapsed.Font=new Font("Consolas",18,FontStyle.Regular,GraphicsUnit.Pixel);
        selected=ButtonAt(home,"",34,mid+317-compact/2,w-68,54,()=>Open(2),1);
        connect=ButtonAt(home,"",34,mid+385-compact/2,w-68,54,()=>InvokeAction(()=>installed?Disconnect():choice==null?Sync():Connect(Selected())),2);
        var quick=ButtonAt(home,"Best ping",w/2-75,mid+439-compact/2,150,38,BestPing);quick.Visible=compact==0;quick.ForeColor=Accent;quick.Font=Face(14);
        var settings=views[0];
        Caption(settings,"Customize",mid+32,26,Color.White);
        ButtonAt(settings,"Sign in / Refresh servers",35,mid+102,w-70,54,()=>InvokeAction(Sync),1);
        ButtonAt(settings,"Sign out",35,mid+172,w-70,54,()=>InvokeAction(SignOut),2);
        Caption(settings,"Servers are managed by your superadmin.",mid+242,14,Soft);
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
        ButtonAt(servers,"Sign in / Refresh",18,body-53,w/2-24,49,()=>InvokeAction(Sync),2);
        ButtonAt(servers,"Test ping",w/2+6,body-53,w/2-24,49,()=>InvokeAction(()=>profiles.Count==0?Sync():Test(false)),1);
        timer.Tick+=(s,e)=>{if(!busy){try{UpdateState();}catch(IOException){status.Text="Retrying tunnel status?";}}};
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
        serverState.Text=up?"Connected":installed?"Tunnel stopped":"Disconnected";
        serverState.ForeColor=up?Color.FromArgb(80,224,177):Color.White;
        detail.Text=name==null?"Sign in to load your servers":"Server location: "+name;
        selected.Text=name??"Choose a server";current.Text="Current: "+(name??"None");
        selected.Profile=current.Profile=name;connect.Text=installed?"Disconnect":choice==null?"Sign in":"Connect";
        logo.Invalidate();selected.Invalidate();current.Invalidate();Filter();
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
        if(up!=wasUp||installed!=wasInstalled)Render();
        var span=up?DateTime.UtcNow-since:TimeSpan.Zero;
        elapsed.Text=string.Format("{0:00}:{1:00}:{2:00}",Math.Max(0,(int)span.TotalHours),Math.Max(0,span.Minutes),Math.Max(0,span.Seconds));
    }
}
