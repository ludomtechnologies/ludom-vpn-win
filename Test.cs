using System;
class Test {
    static void Main(){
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

