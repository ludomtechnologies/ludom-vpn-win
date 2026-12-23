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
                        throw new Exception(path=="login"?"Sign-in failed. Check your credentials.":"Access inactive or expired. Sign in again.");
                    }
                    if(res!=null && (int)res.StatusCode==403)throw new Exception("Device limit or access restriction. Contact your admin.");
                    if(res!=null && (int)res.StatusCode==429)throw new Exception("Too many attempts. Try again later.");
                    throw new Exception("Server unavailable. Refresh and try again.");
                }
            }
        }
    }
    async Task Sync(){
        RequireDown();
        if(token==null){
            using(var dlg=new Form{Text="Sign in to Ludom VPN",BackColor=Night,ForeColor=Color.White,
                  StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
                  ClientSize=new Size(368,265),MaximizeBox=false,MinimizeBox=false,Font=Face(16,false)}){
                var email=new TextBox{Top=54,Left=24,Width=320,MaxLength=254};
                var password=new TextBox{Top=132,Left=24,Width=320,UseSystemPasswordChar=true,MaxLength=256};
                foreach(var box in new[]{email,password}){
                    box.BackColor=Color.FromArgb(29,30,36);box.ForeColor=dlg.ForeColor;
                    dlg.Controls.Add(new Label{Text=box==email?"Email or username":"Password",Left=24,Top=box.Top-30,Width=320});
                    dlg.Controls.Add(box);
                }
                var submit=new Button{Text="Sign in",Left=24,Top=190,Height=48,Width=320,BackColor=Color.FromArgb(211,34,40),
                    FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.OK};
                submit.FlatAppearance.BorderSize=0;dlg.Controls.Add(submit);dlg.AcceptButton=submit;
                if(dlg.ShowDialog(this)!=DialogResult.OK)return;
                username=email.Text.Trim();
                if(username.Contains("@"))username=username.ToLowerInvariant();
                var body=new {username=username,password=password.Text};
                password.Clear();status.Text="Signing in...";
                token=await Task.Run(()=>Request<Dictionary<string,object>>("login",body)["access_token"].ToString());
            }
        }
        status.Text="Loading servers...";
        var list=await Task.Run(()=>Request<Server[]>("servers"));
        profiles.Clear();
        foreach(var server in list){
            var name=(String.IsNullOrEmpty(server.country)?"":server.country+" - ")+server.name;
            while(profiles.Any(p=>p.Text==name))name+=" ["+server.id+"]";
            profiles.Add(new ListViewItem(new[]{name,server.endpoint,"-"}){Tag=server});
        }
        Reload();Open(2);
        status.Text=list.Length==0?"No enabled servers. Contact your admin.":"Signed in as "+username;
    }
    async Task SignOut(){
        RequireDown();
        try{if(token!=null)await Task.Run(()=>Request<object>("logout",new {}));}
        finally{token=null;username=null;profiles.Clear();Reload();Open(1);}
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
