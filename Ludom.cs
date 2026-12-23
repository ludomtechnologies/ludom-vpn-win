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

partial class Ludom : Form {
    const string Tunnel = "LudomVPN";
    static readonly string Root = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
    static readonly string Folder = Path.Combine(Root, @"Ludom VPN\Profiles");
    static readonly string Active = Path.Combine(Folder, Tunnel + ".conf");
    static readonly string Engine = Path.Combine(Folder,"Engine-"+Updates.Code);
    static readonly string Host = Path.Combine(Engine,"LudomTunnel.exe");
    internal static void PrepareEngine(string directory){
        var dir=Directory.CreateDirectory(directory);
        if((dir.Attributes & FileAttributes.ReparsePoint)!=0)throw new IOException("Invalid tunnel directory.");
        foreach(string file in new[]{"LudomTunnel.exe","wireguard.dll","Tunnel-Licenses.txt"}){
            string dest=Path.Combine(directory,file);
            using(var source=Resource(file))
            using(var buffer=new MemoryStream()){
                if(source==null)throw new InvalidDataException("Missing tunnel component. Download Ludom VPN again.");
                source.CopyTo(buffer);
                var bytes=buffer.ToArray();
                if(File.Exists(dest)){
                    if((File.GetAttributes(dest)&FileAttributes.ReparsePoint)!=0)throw new IOException("Invalid tunnel file.");
                    if(File.ReadAllBytes(dest).SequenceEqual(bytes))continue;
                }
                string temp=Path.Combine(directory,Guid.NewGuid().ToString("N")+".tmp");
                try{
                    File.WriteAllBytes(temp,bytes);
                    if(File.Exists(dest))File.Replace(temp,dest,null);
                    else File.Move(temp,dest);
                }finally{if(File.Exists(temp))File.Delete(temp);}
            }
        }
    }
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
        BuildScreen();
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
        LoadChoice();
        savedChoice=choice;
        Reload();
        UpdateState();
        RestoreSession();
        Render();
        Open(token!=null||installed?1:3);
        Shown+=(s,e)=>{if(token!=null)InvokeAction(()=>LoadServers(true));else if(!installed)email.Focus();};
        timer.Start();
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
        if(choice==null)choice=savedChoice;
        profiles.Sort((a,b)=>StringComparer.CurrentCultureIgnoreCase.Compare(a.Text,b.Text));
        if(!profiles.Any(x=>x.Text==choice))choice=profiles.Count==0?null:profiles[0].Text;
        Render();
    }
    ListViewItem Selected() {
        if(choice==null) throw new Exception("Select a server first.");
        return profiles.First(x=>x.Text==choice);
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
            var host=new Uri("udp://"+((Server)item.Tag).endpoint).DnsSafeHost;
            long ms=await PingHost(host);
            item.SubItems[2].Text=ms<0?"No result":ms+" ms"; return ms;
        } finally { slots.Release(); }
    }
    async Task Test(bool connect) {
        RequireDown(); status.Text="Testing servers...";
        var rows=profiles.ToArray();
        var times=await Task.WhenAll(rows.Select(Measure));
        var best=Best(times);
        if(best<0) throw new Exception("No reliable ping results. Select a server manually.");
        var item=rows[best]; choice=item.Text; Save();
        status.Text="Best ping: "+item.Text+" ("+times[best]+" ms)";
        if(connect) await Connect(item);
    }
    static async Task Run(string args) {

        await Task.Run(()=>{
            using(var p=Process.Start(new ProcessStartInfo(Host,args){WorkingDirectory=Engine,UseShellExecute=false,CreateNoWindow=true})) {
                p.WaitForExit();
                if(p.ExitCode!=0) throw new Exception("VPN service failed. Check administrator access and the tunnel configuration.");
            }
        });
    }
    async Task Connect(ListViewItem item) {
        RequireDown();
        status.Text="Setting up WireGuard...";
        await Task.Run(()=>PrepareEngine(Engine));
        var data=await Task.Run(()=>Enroll((Server)item.Tag)); Parse(data);
        File.WriteAllText(Active,data);
        try { await Run("start"); }
        finally { if(!Installed()) File.Delete(Active); }
        choice=savedChoice=item.Text;Save();UpdateState();Open(1);status.Text="";
    }
    async Task Disconnect() {
        if(Installed()){
            await Task.Run(()=>PrepareEngine(Engine));
            await Run("stop");
        }
        if(Installed()) throw new Exception("Service still stopping. Retry Disconnect shortly.");
        File.Delete(Active); UpdateState();Open(token==null?3:1);status.Text="";
    }
}


