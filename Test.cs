using System;
using System.IO;
partial class Ludom {
    sealed class PaintProbe:Tile {
        public void Verify(bool hover) {
            if(hover)OnMouseEnter(EventArgs.Empty);else OnMouseLeave(EventArgs.Empty);
            using(var image=new System.Drawing.Bitmap(Width,Height))
            using(var graphics=System.Drawing.Graphics.FromImage(image)){
                graphics.Clear(System.Drawing.Color.Red);
                OnPaint(new System.Windows.Forms.PaintEventArgs(graphics,ClientRectangle));
                for(int y=0;y<Height;y++)
                    for(int x=0;x<Width;x++)
                        if(image.GetPixel(x,y).ToArgb()==System.Drawing.Color.Red.ToArgb())
                            throw new Exception("Stale button background");
            }
        }
    }
    public static void VerifyPaint(){
        using(var parent=new System.Windows.Forms.Panel{BackColor=Night})
        using(var link=new PaintProbe{Text="Forgot password?",Width=150,Height=28}){
            parent.Controls.Add(link);
            link.Verify(true);link.Verify(false);
            link.Text="Create an account";link.Width=384;link.Height=44;
            link.Verify(true);link.Verify(false);
        }
    }
}
class Test {
    static string EngineCommand(string host,string command,string input=null,bool reject=false){
        var info=new System.Diagnostics.ProcessStartInfo(host,command){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
            RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Path.GetDirectoryName(host)
        };
        using(var p=System.Diagnostics.Process.Start(info)){
            if(input!=null)p.StandardInput.WriteLine(input);
            p.StandardInput.Close();
            if(!p.WaitForExit(15000))throw new Exception("Timed out running "+command);
            if((p.ExitCode!=0)!=reject)throw new Exception("Unexpected result for "+command);
            return p.StandardOutput.ReadToEnd().Trim();
        }
    }
    static void VerifyEngine(){
        var assembly=System.Reflection.Assembly.LoadFile(Path.GetFullPath("LudomVPN.exe"));
        var extract=assembly.GetType("Ludom").GetMethod("PrepareEngine",
            System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
        var root=Path.Combine(Path.GetTempPath(),"Ludom test "+Guid.NewGuid().ToString("N"));
        var engine=Path.Combine(root,"Engine");
        var host=Path.Combine(engine,"LudomTunnel.exe");
        var config=Path.Combine(root,"LudomVPN.conf");
        try{
            extract.Invoke(null,new object[]{engine});
            var key=EngineCommand(host,"genkey");
            var pub=EngineCommand(host,"pubkey",key);
            if(Convert.FromBase64String(pub).Length!=32||pub==key)throw new Exception("Invalid key setup");
            File.WriteAllText(config,"[Interface]\nPrivateKey = "+key+"\nAddress = 10.99.0.2/32\nDNS = 1.1.1.1\n[Peer]\nPublicKey = "+
                EngineCommand(host,"pubkey",EngineCommand(host,"genkey"))+
                "\nAllowedIPs = 0.0.0.0/0\nEndpoint = 192.0.2.1:51820\nPersistentKeepalive = 25\n");
            EngineCommand(host,"check");
            File.WriteAllText(config,"Invalid profile");
            EngineCommand(host,"check",null,true);
            Console.WriteLine("Packaged engine, driver load and profile tests passed");
        }finally{
            File.Delete(config);
            foreach(string file in new[]{"LudomTunnel.exe","wireguard.dll","Tunnel-Licenses.txt"})
                File.Delete(Path.Combine(engine,file));
            if(Directory.Exists(engine))Directory.Delete(engine);
            if(Directory.Exists(root))Directory.Delete(root);
        }
    }

    [STAThread] static void Main(string[] args){
        string notice=File.ReadAllText("update.txt");
        var release=new Updates(notice);
        byte[] dataFile=File.ReadAllBytes("LudomVPN.exe");
        bool verifyAsset=Array.IndexOf(args,"--release")>=0;
        if((verifyAsset && !release.Matches(dataFile)) || release.Build!=Updates.Code || release.Tag!="v"+Updates.Version)
            throw new Exception("Release mismatch");
        dataFile[0]^=1;
        if(release.Matches(dataFile))throw new Exception("Tampered download accepted");
        try {
            new Updates(notice.Replace(" "+release.Build+" "," 9999999 "));
            throw new Exception("Tampered notice accepted");
        } catch(InvalidDataException){}
        if(Array.IndexOf(args,"--live")>=0 && Updates.Check().Tag!=release.Tag)
            throw new Exception("Published notice mismatch");
        if(Array.IndexOf(args,"--replace-test")>=0){
            string path=System.Reflection.Assembly.GetExecutingAssembly().Location;
            if(Path.GetFileName(path)!="DisposableTest.exe")throw new Exception("Use a disposable copy");
            Updates.Replace(path,File.ReadAllBytes("LudomVPN.exe"));
            if(!release.Matches(File.ReadAllBytes(path)))throw new Exception("Replacement failed");
        }
        Console.WriteLine("Updater tests passed");
        if(Ludom.Speed(1000,4000,1.5)!=2000 || Ludom.Speed(300,0,1)!=0 ||
           Ludom.Speed(0,9000,6)!=0 || Ludom.Amount(1500000)!="1.5 MB")
           throw new Exception("Traffic counter test failed");
        string data="[Interface]\nPrivateKey = dummy\n[Peer]\nPublicKey = dummy\nEndpoint = ";
        foreach(string ep in new[]{"127.0.0.1:51820","[::1]:51820","router.example.com:12345"})
            Console.WriteLine(Ludom.Parse(data+ep).DnsSafeHost);
        try{Ludom.Parse(data+"localhost:1111\nPostUp = malicious");throw new Exception("hook accepted");}catch(Exception e){if(e.Message=="hook accepted")throw;}
        if(Ludom.Median(new System.Collections.Generic.List<long>{11,1000,19})!=19 ||
           Ludom.Median(new System.Collections.Generic.List<long>{10})!=-1 ||
           Ludom.Best(new long[]{-1,25,15,15})!=2 || Ludom.Best(new long[]{-1,-1})!=-1)
             throw new Exception("Latency test failed");
        var ping=Ludom.PingHost("127.0.0.1").Result;
        if(ping<0)throw new Exception("Loopback ping failed");
        Console.WriteLine("Loopback ping "+ping+" ms");
        if(verifyAsset)VerifyEngine();
        Ludom.VerifyPaint();
        Console.WriteLine("Button repaint tests passed");
    }
}

