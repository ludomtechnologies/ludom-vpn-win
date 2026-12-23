using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

class Ludom : Form {
    const string Tunnel = "LudomVPN";
    static readonly string Root = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
    static readonly string Wg = Path.Combine(Root, @"WireGuard\wireguard.exe");
    static readonly string Folder = Path.Combine(Root, @"Ludom VPN\Profiles");
    static readonly string Active = Path.Combine(Folder, Tunnel + ".conf");
    readonly ListView list = new ListView { View=View.Details, FullRowSelect=true, MultiSelect=false, HideSelection=false, Dock=DockStyle.Fill };
    readonly Label status = new Label { Dock=DockStyle.Bottom, Height=54, Padding=new Padding(0,10,0,0) };
    readonly FlowLayoutPanel actions = new FlowLayoutPanel { Dock=DockStyle.Top, Height=54 };
    readonly SemaphoreSlim slots = new SemaphoreSlim(8);
    bool busy;
    [STAThread] static void Main() {
        Application.EnableVisualStyles();
        using (var mutex = new Mutex(false, "Local\\LudomVPNClient")) {
            if (!mutex.WaitOne(0)) return;
            try { Application.Run(new Ludom()); }
            catch(Exception e) { MessageBox.Show(e.Message); }
        }
    }
    Ludom() {
        Text="Ludom VPN"; Width=820; Height=560; MinimumSize=new Size(780,400);
        Font=new Font("Segoe UI",10); Padding=new Padding(20); BackColor=Color.White;
        list.Columns.Add("Server",240); list.Columns.Add("Endpoint",340); list.Columns.Add("Ping",125);
        Controls.Add(list); Controls.Add(actions);
        Controls.Add(new Label { Text="Ludom VPN", Font=new Font("Segoe UI",20,FontStyle.Bold), Dock=DockStyle.Top, Height=58 });
        Controls.Add(status);
        Add("Import",Import); Add("Test ping",()=>Test(false)); Add("Best ping",()=>Test(true));
        Add("Connect",()=>Connect(Selected())); Add("Disconnect",Disconnect);
        Add("Remove",Remove);
        FormClosing += (s,e)=>e.Cancel=busy;
        var acl=new System.Security.AccessControl.DirectorySecurity();
        acl.SetAccessRuleProtection(true,false);
        foreach(var sid in new[]{"S-1-5-18","S-1-5-32-544"})
            acl.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(
                new System.Security.Principal.SecurityIdentifier(sid), System.Security.AccessControl.FileSystemRights.FullControl,
                System.Security.AccessControl.InheritanceFlags.ContainerInherit | System.Security.AccessControl.InheritanceFlags.ObjectInherit,
                System.Security.AccessControl.PropagationFlags.None,System.Security.AccessControl.AccessControlType.Allow));
        Directory.CreateDirectory(Folder,acl);
        Directory.SetAccessControl(Folder,acl);
        Reload();
        status.Text=Installed() ? "Ludom tunnel installed. Disconnect before switching." : "Import client .conf files to get started.";
    }
    void Add(string title,Func<Task> action) {
        var b=new Button {Text=title,AutoSize=true,Height=38,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(20,81,112),ForeColor=Color.White};
        b.Click+=async (s,e)=>{
            busy=true; actions.Enabled=false;
            try { await action(); } catch(Exception ex) { status.Text=ex.Message; }
            finally { busy=false; actions.Enabled=true; }
        };
        actions.Controls.Add(b);
    }
    static bool Installed() {
        return ServiceController.GetServices().Any(s=>s.ServiceName.Equals("WireGuardTunnel$"+Tunnel,StringComparison.OrdinalIgnoreCase));
    }
    static void RequireDown() {
        if(Installed()) throw new Exception("Disconnect the Ludom tunnel first.");
    }
    public static Uri Parse(string data) {
        var lines=data.Split('\n').Select(x=>x.Split('#')[0].Trim()).Where(x=>x.Length>0).ToArray();
        var fields=new List<string>();
        foreach(string line in lines) {
            string key=line.Split('=')[0].Trim().ToLowerInvariant();
            if(!Regex.IsMatch(key,@"^(\[interface\]|\[peer\]|privatekey|address|dns|mtu|listenport|publickey|presharedkey|allowedips|endpoint|persistentkeepalive)$"))
                throw new Exception("Unsupported configuration field.");
            fields.Add(key);
        }
        foreach(var key in new[]{"[interface]","[peer]","privatekey","publickey","endpoint"})
            if(fields.Count(k=>k==key)!=1) throw new Exception("Expected one client interface and one peer.");
        string ep=lines[fields.IndexOf("endpoint")].Split('=')[1].Trim();
        Uri uri;
        if(!Uri.TryCreate("udp://"+ep,UriKind.Absolute,out uri) || uri.Port<1 || uri.UserInfo!="" || uri.AbsolutePath!="/" || uri.Query!="" || uri.Fragment!="")
            throw new Exception("Invalid endpoint.");
        return uri;
    }
    void Reload() {
        list.Items.Clear();
        foreach(string file in Directory.GetFiles(Folder,"*.profile")) {
            var uri=Parse(File.ReadAllText(file));
            list.Items.Add(new ListViewItem(new[]{Path.GetFileNameWithoutExtension(file),uri.Authority,"-"}){Tag=file});
        }
    }
    Task Import() {
        using(var dlg=new OpenFileDialog { Multiselect=true, Filter="WireGuard profiles|*.conf" }) {
            if(dlg.ShowDialog()==DialogResult.OK) {
                int count=0;
                foreach(var file in dlg.FileNames) {
                    try {
                        var data=File.ReadAllText(file); Parse(data);
                        var dest=Path.Combine(Folder,Path.GetFileNameWithoutExtension(file)+".profile");
                        if(File.Exists(dest)) continue;
                        File.WriteAllText(dest,data); count++;
                    } catch(Exception) { }
                }
                Reload(); status.Text=count+" imported. "+(dlg.FileNames.Length-count)+" duplicate, invalid or unreadable.";
            }
        }
        return Task.FromResult(0);
    }
    ListViewItem Selected() {
        if(list.SelectedItems.Count==0) throw new Exception("Select a server first.");
        return list.SelectedItems[0];
    }
    Task Remove() {
        RequireDown(); var item=Selected();
        if(MessageBox.Show("Remove "+item.Text+" from Ludom?","Remove",MessageBoxButtons.YesNo)==DialogResult.Yes) {
            File.Delete((string)item.Tag); item.Remove(); status.Text="Profile removed.";
        }
        return Task.FromResult(0);
    }
    public static async Task<long> PingHost(string host) {
        var times=new List<long>();
        using(var ping=new Ping()) for(int i=0;i<3;i++) {
            try { var reply=await ping.SendPingAsync(host,1200); if(reply.Status==IPStatus.Success) times.Add(reply.RoundtripTime); }
            catch(PingException) { break; }
            if(i<2) await Task.Delay(200);
        }
        return Median(times);
    }
    public static long Median(List<long> times) {
        times.Sort(); return times.Count<2 ? -1 : (times.Count==2 ? (times[0]+times[1]+1)/2 : times[1]);
    }
    public static int Best(long[] times) {
        return Enumerable.Range(0,times.Length).Where(i=>times[i]>=0).OrderBy(i=>times[i]).DefaultIfEmpty(-1).First();
    }
    async Task<long> Measure(ListViewItem item) {
        await slots.WaitAsync();
        try {
            var host=Parse(File.ReadAllText((string)item.Tag)).DnsSafeHost;
            long ms=await PingHost(host);
            item.SubItems[2].Text=ms<0?"No result":ms+" ms"; return ms;
        } finally { slots.Release(); }
    }
    async Task Test(bool connect) {
        RequireDown(); status.Text="Testing servers...";
        var rows=list.Items.Cast<ListViewItem>().ToArray();
        var times=await Task.WhenAll(rows.Select(Measure));
        var best=Best(times);
        if(best<0) throw new Exception("No reliable ping results. Select a server manually.");
        var item=rows[best]; item.Selected=true; item.EnsureVisible();
        status.Text="Best ping: "+item.Text+" ("+times[best]+" ms)";
        if(connect) await Connect(item);
    }
    static async Task Run(string args) {
        if(!File.Exists(Wg)) throw new Exception("Install WireGuard for Windows in Program Files first.");
        await Task.Run(()=>{
            using(var p=Process.Start(new ProcessStartInfo(Wg,args){UseShellExecute=false,CreateNoWindow=true})) {
                p.WaitForExit();
                if(p.ExitCode!=0) throw new Exception("WireGuard operation failed. Check the WireGuard log.");
            }
        });
    }
    async Task Connect(ListViewItem item) {
        RequireDown();
        var data=File.ReadAllText((string)item.Tag); Parse(data);
        File.WriteAllText(Active,data);
        try { await Run("/installtunnelservice \""+Active+"\""); }
        finally { if(!Installed()) File.Delete(Active); }
        status.Text=item.Text+" - tunnel installed. Check handshake in WireGuard. Disconnect before switching.";
    }
    async Task Disconnect() {
        if(Installed()) await Run("/uninstalltunnelservice "+Tunnel);
        if(Installed()) throw new Exception("Service still stopping. Retry Disconnect shortly.");
        File.Delete(Active); status.Text="Disconnected.";
    }
}


