using System;
using System.IO;
class Test {
    static void Main(string[] args){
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
    }
}

