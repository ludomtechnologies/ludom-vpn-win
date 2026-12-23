using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Drawing;

partial class Ludom {
    class Server { public string id{get;set;} public string name{get;set;} public string country{get;set;} public string endpoint{get;set;} }
    class Peer {
        public string address{get;set;} public string server_public_key{get;set;} public string endpoint{get;set;}
        public string[] dns{get;set;} public string[] allowed_ips{get;set;}
    }
    string token,username,savedChoice;
    class Api:WebClient {
        protected override WebRequest GetWebRequest(Uri uri){
            var req=(HttpWebRequest)base.GetWebRequest(uri);
            req.AllowAutoRedirect=false;req.Timeout=45000;req.ReadWriteTimeout=45000;
            req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            return req;
        }
    }
    T Request<T>(string path,object body=null){
        var json=new JavaScriptSerializer();
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        using(var api=new Api{BaseAddress="https://vpn.ludomtech.com/api/v1/",Encoding=Encoding.UTF8}){
            api.Headers["Content-Type"]="application/json";
            if(token!=null)api.Headers["Authorization"]="Bearer "+token;
            try {
                var text=body==null?api.DownloadString(path):api.UploadString(path,json.Serialize(body));
                return json.Deserialize<T>(text);
            }catch(WebException err){
                using(var res=err.Response as HttpWebResponse){
                    if(res!=null && (int)res.StatusCode==401){
                        token=null;
                        File.Delete(sessionPath);
                        throw new Exception(path=="login"?"Sign-in failed. Check your credentials.":"Access inactive or expired. Sign in again.");
                    }
                    if(res!=null && (int)res.StatusCode==403)throw new Exception("Device limit or access restriction. Contact your admin.");
                    if(res!=null && (int)res.StatusCode==429)throw new Exception("Too many attempts. Try again later.");
                    throw new Exception("Server unavailable. Refresh and try again.");
                }
            }
        }
    }
    readonly string sessionPath=Path.Combine(Folder,System.Security.Principal.WindowsIdentity.GetCurrent().User.Value+".session");
    void SaveSession(){
        var data=new JavaScriptSerializer().Serialize(new[]{username,token});
        var bytes=ProtectedData.Protect(Encoding.UTF8.GetBytes(data),null,DataProtectionScope.CurrentUser);
        File.WriteAllBytes(sessionPath,bytes);
    }
    void RestoreSession(){
        if(!File.Exists(sessionPath))return;
        try{
            var bytes=ProtectedData.Unprotect(File.ReadAllBytes(sessionPath),null,DataProtectionScope.CurrentUser);
            var data=new JavaScriptSerializer().Deserialize<string[]>(Encoding.UTF8.GetString(bytes));
            if(data.Length!=2||String.IsNullOrEmpty(data[0])||String.IsNullOrEmpty(data[1]))throw new InvalidDataException();
            username=data[0];token=data[1];
        }catch(Exception){
            status.Text="Please sign in again.";
        }
    }
    async Task SignIn(){
        username=email.Text.Trim();
        if(username.Contains("@"))username=username.ToLowerInvariant();
        if(username.Length==0||password.Text.Length==0)throw new Exception("Enter your email or username and password.");
        var body=new {username=username,password=password.Text,remember_device=true};
        password.Clear();status.Text="Signing in...";
        token=await Task.Run(()=>Request<Dictionary<string,object>>("login",body)["access_token"].ToString());
        bool saved=false;
        try{SaveSession();saved=true;}
        catch(IOException){}
        catch(UnauthorizedAccessException){}
        catch(CryptographicException){}
        if(!saved){
            await Task.Run(()=>{try{Request<object>("logout",new {});}catch{}});
            token=null;
            throw new Exception("Unable to save the session on this PC.");
        }
        email.Clear();
        await LoadServers(true);
    }
    Task Sync(){
        RequireDown();
        return LoadServers(false);
    }
    async Task LoadServers(bool home){
        if(token==null){Open(3);return;}
        if(home)Open(1);
        status.Text="Loading servers...";
        var list=await Task.Run(()=>Request<Server[]>("servers"));
        profiles.Clear();
        foreach(var server in list){
            var name=(String.IsNullOrEmpty(server.country)?"":server.country+" - ")+server.name;
            while(profiles.Any(p=>p.Text==name))name+=" ["+server.id+"]";
            profiles.Add(new ListViewItem(new[]{name,server.endpoint,"-"}){Tag=server});
        }
        Reload();
        if(installed)activeName=savedChoice??Tunnel;
        Open(home?1:2);
        status.Text=list.Length==0?"No enabled servers. Contact your admin.":"";
    }
    async Task SignOut(){
        RequireDown();
        File.Delete(sessionPath);
        try{if(token!=null)await Task.Run(()=>Request<object>("logout",new {}));}
        finally{token=null;username=null;profiles.Clear();Reload();Open(3);}
        status.Text="Signed out.";
    }
    static string WgKey(string input){
        var path=Path.Combine(Root,@"WireGuard\wg.exe");
        if(!File.Exists(path))throw new Exception("Install WireGuard for Windows first.");
        using(var p=Process.Start(new ProcessStartInfo(path,input==null?"genkey":"pubkey"){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true})){
            if(input!=null)p.StandardInput.WriteLine(input);
            p.StandardInput.Close();
            var key=p.StandardOutput.ReadToEnd().Trim();p.WaitForExit();
            if(p.ExitCode!=0||Convert.FromBase64String(key).Length!=32)throw new Exception("WireGuard key setup failed.");
            return key;
        }
    }
    string Enroll(Server server){
        if(!System.Text.RegularExpressions.Regex.IsMatch(server.id,@"\A[a-zA-Z0-9_-]+\z"))throw new Exception("Invalid server.");
        string path;
        using(var hash=SHA256.Create()){
            var id=BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(Environment.UserDomainName+"\\"+Environment.UserName+"\n"+username)));
            path=Path.Combine(Folder,id+".device");
        }
        const DataProtectionScope scope=DataProtectionScope.CurrentUser;
        string secret;
        if(File.Exists(path))secret=Encoding.ASCII.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),null,scope));
        else{
            secret=WgKey(null);
            File.WriteAllBytes(path,ProtectedData.Protect(Encoding.ASCII.GetBytes(secret),null,scope));
        }
        var peer=Request<Peer>("servers/"+server.id+"/enroll",new {label="Windows",public_key=WgKey(secret)});
        var routes=String.Join(", ",peer.allowed_ips);
        var dns=String.Join(", ",peer.dns);
        if(new[]{peer.address,peer.server_public_key,peer.endpoint,routes,dns}.Any(x=>x.Contains("\r")||x.Contains("\n")))
            throw new Exception("Invalid server settings.");
        return "[Interface]\nPrivateKey = "+secret+"\nAddress = "+peer.address+
            (dns.Length>0?"\nDNS = "+dns:"")+"\n[Peer]\nPublicKey = "+peer.server_public_key+
            "\nEndpoint = "+peer.endpoint+"\nAllowedIPs = "+routes+"\nPersistentKeepalive = 25\n";
    }
}
